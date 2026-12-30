using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Visuals;
#if ENABLE_PICO_XR_SDK
using ByteDance.PICO.XR;
#endif

[DefaultExecutionOrder(250)]
public sealed class TabletopPointer : MonoBehaviour, IXRInputButtonReader, ICurveInteractionDataProvider
{
    ICurveInteractionDataProvider trackedRay;
    EndPointType lineEndType;
    Vector3 lineEnd, lineNormal;
    Transform pinchAnchor;
    TabletopTarget hovered;
    TabletopAim.Hit lastHit;
    Vector3 lastLocalPoint;
    float lastHoverTime = -1;
    NearFarInteractor capturedInteractor;
    IXRInputButtonReader previousUIPress;
    bool inputHeld, inputPressed, inputReleased, previousInputHeld;
#if UNITY_ANDROID && !UNITY_EDITOR && ENABLE_PICO_XR_SDK
    PXR_Hand nativeHand;
    Transform nativeRay;
    bool previousNativePinch;
#endif
    bool waitForRelease = true, consumed;
    bool worldGesture;
    TabletopManipulation manipulation;
    public Vector3 HandPosition { get; private set; }

    internal void BindRay(NearFarInteractor interactor) => trackedRay = interactor;

    bool ICurveInteractionDataProvider.isActive => lineEndType != EndPointType.None && trackedRay?.isActive == true;
    bool ICurveInteractionDataProvider.hasValidSelect => trackedRay?.hasValidSelect == true;
    Transform ICurveInteractionDataProvider.curveOrigin => trackedRay?.curveOrigin ?? transform;
    NativeArray<Vector3> ICurveInteractionDataProvider.samplePoints => trackedRay != null ? trackedRay.samplePoints : default;
    Vector3 ICurveInteractionDataProvider.lastSamplePoint => lineEnd;
    EndPointType ICurveInteractionDataProvider.TryGetCurveEndPoint(out Vector3 endPoint, bool snapToSelectedAttachIfAvailable, bool snapToSnapVolumeIfAvailable)
    {
        endPoint = lineEnd;
        return lineEndType;
    }
    EndPointType ICurveInteractionDataProvider.TryGetCurveEndNormal(out Vector3 endNormal, bool snapToSelectedAttachIfAvailable)
    {
        endNormal = lineNormal;
        return lineEndType;
    }

    public bool Process(NearFarInteractor interactor, bool pressed, bool held, Action<RaycastHit> click)
    {
        var level = TabletopLevel.Instance;
        manipulation = level != null ? level.manipulation : null;
        bool tracked = interactor.isActiveAndEnabled;
        var caster = interactor.farInteractionCaster as InteractionCasterBase;
        var origin = caster != null ? caster.effectiveCastOrigin : ((IXRRayProvider)interactor).GetOrCreateRayOrigin();
        Ray ray = new Ray(origin.position, origin.forward);
#if UNITY_ANDROID && !UNITY_EDITOR && ENABLE_PICO_XR_SDK
        if (interactor.transform.parent.name.Contains("Hand Interactor"))
        {
            if (nativeHand == null)
                foreach (var hand in FindObjectsByType<PXR_Hand>(FindObjectsInactive.Include))
                    if (hand.handType == (interactor.handedness == InteractorHandedness.Left ? HandType.HandLeft : HandType.HandRight))
                    { nativeHand = hand; nativeRay = hand.transform.Find("RayPose"); break; }
            if (nativeHand != null && nativeHand.isActiveAndEnabled)
            {
                tracked &= nativeHand.RayValid && nativeRay != null && nativeRay.gameObject.activeInHierarchy;
                if (tracked)
                {
                    if (caster != null && caster.castOrigin != nativeRay)
                    {
                        caster.castOrigin = nativeRay;
                        caster.enableStabilization = false;
                    }
                    ray = new Ray(nativeRay.position, nativeRay.forward);
                }
                pressed |= nativeHand.Pinch && !previousNativePinch;
                held |= nativeHand.Pinch;
                previousNativePinch = nativeHand.Pinch;
            }
        }
#endif
        if (!tracked || level == null)
        {
            if (manipulation != null && manipulation.Contains(this)) manipulation.Cancel();
            inputReleased = inputHeld;
            inputHeld = inputPressed = previousInputHeld = false;
            lineEndType = EndPointType.None;
            CancelGesture(); return true;
        }
        if (interactor.transform.parent.name.Contains("Hand Interactor")) Capture(interactor);
        if (!held) { Release(); waitForRelease = consumed = worldGesture = false; }
        if (pinchAnchor == null) pinchAnchor = interactor.transform.parent.Find("Pinch Point Stabilized");
        HandPosition = pinchAnchor != null ? pinchAnchor.position : origin.position;
        var selected = TabletopAim.Resolve(ray, level);
        interactor.TryGetCurrentUIRaycastResult(out RaycastResult uiHit);
        bool blocked = level.InteractionBlocked;
        bool chapterControls = level.ChapterBoardControls;
        bool ui = uiHit.isValid;
        if (chapterControls && ui && !blocked && selected.target != null)
        {
            // Passive graphics and panels behind the animal must not swallow its world hit.
            var button = uiHit.gameObject.GetComponentInParent<Selectable>();
            ui = button != null && button.IsInteractable() &&
                (uiHit.worldPosition - ray.origin).sqrMagnitude <= (selected.physics.point - ray.origin).sqrMagnitude;
        }
        // Feed the actual board hit to the XRI visual, independently of hover grace.
        // A modal UI keeps priority; ordinary UI behind the board cannot extend the ray through it.
        bool worldHit = selected.physics.collider != null;
        if (ui && (blocked || !worldHit ||
            (uiHit.worldPosition - ray.origin).sqrMagnitude <= (selected.physics.point - ray.origin).sqrMagnitude))
        {
            lineEndType = EndPointType.UI;
            lineEnd = uiHit.worldPosition;
            lineNormal = uiHit.worldNormal;
        }
        else
        {
            // AttachPoint makes XRI draw to the exact hit, including assisted hits off the ray axis.
            // On a miss explicitly restore the full length: XRI's None retains the last hit length.
            lineEndType = worldHit ? EndPointType.AttachPoint : EndPointType.EmptyCastHit;
            lineEnd = worldHit ? selected.physics.point : ray.GetPoint(TabletopAim.MaxDistance);
            lineNormal = worldHit ? selected.physics.normal : -ray.direction;
        }
        if (blocked && manipulation != null && manipulation.Contains(this)) manipulation.Cancel();
        var target = !ui && !blocked ? selected.target : null;
        if (target != null && !consumed)
        {
            lastHit = selected; lastHoverTime = Time.unscaledTime;
            lastLocalPoint = target.transform.InverseTransformPoint(selected.physics.point);
        }
        // A brief lost aim is retained only while unobstructed; UI and another target always win.
        bool grace = !ui && !blocked && !consumed && target == null && lastHit.target != null &&
            (!chapterControls || (selected.handle == null && !selected.blocked)) &&
            lastHit.target.id >= 0 && Time.unscaledTime - lastHoverTime <= .1f &&
            lastHit.target.gameObject.activeInHierarchy && TabletopAim.Visible(ray.origin, lastHit.target.transform.TransformPoint(lastLocalPoint), lastHit.target, level);
        if (grace) { selected = lastHit; target = selected.target; }
        hovered = target;
        if (hovered != null) hovered.Hover(true);
        if (!ui && !blocked && selected.handle != null) selected.handle.Hover();
        if ((chapterControls ? held : pressed) && !consumed && !waitForRelease)
        {
            consumed = true;
            if (!ui)
            {
                if (!blocked)
                {
                    bool canGrab = selected.handle != null || (chapterControls &&
                        (selected.blocked || manipulation?.State == TabletopManipulation.Mode.Moving));
                    bool startedManipulation = canGrab && manipulation != null && manipulation.Begin(this);
                    if (!startedManipulation && target != null && !target.CoolingDown && (manipulation == null || manipulation.State == TabletopManipulation.Mode.Idle))
                    {
                        Debug.Log($"[MR input] {interactor.handedness} target={target.name} id={target.id}");
                        worldGesture = chapterControls;
                        click(selected.physics);
                    }
                }
            }
        }
        inputHeld = held && !worldGesture && !(chapterControls && manipulation != null && manipulation.Contains(this));
        inputPressed = inputHeld && !previousInputHeld;
        inputReleased = !inputHeld && previousInputHeld;
        previousInputHeld = inputHeld;
        return true;
    }
    void Capture(NearFarInteractor interactor)
    {
        if (capturedInteractor != null) return;
        capturedInteractor = interactor; previousUIPress = interactor.uiPressInput.bypass;
        interactor.uiPressInput.bypass = this;
    }
    void Release()
    {
        if (manipulation != null && manipulation.Contains(this)) manipulation.End(this);
    }
    public void CancelGesture()
    {
        waitForRelease = consumed = true;
        worldGesture = false;
        lastHit = default;
    }
    public void ClearVisual()
    {
        lineEndType = EndPointType.None;
        if (manipulation != null && manipulation.Contains(this)) manipulation.Cancel();
        Release(); CancelGesture();
        if (capturedInteractor != null) capturedInteractor.uiPressInput.bypass = previousUIPress;
        capturedInteractor = null;
        inputHeld = inputPressed = inputReleased = previousInputHeld = false;
    }
    public bool ReadIsPerformed() => inputHeld;
    public bool ReadWasPerformedThisFrame() => inputPressed;
    public bool ReadWasCompletedThisFrame() => inputReleased;
    public float ReadValue() => inputHeld ? 1f : 0f;
    public bool TryReadValue(out float value) { value = ReadValue(); return true; }
    void OnDisable() { ClearVisual(); }
}
