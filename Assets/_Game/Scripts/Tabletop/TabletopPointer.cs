using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
#if ENABLE_PICO_XR_SDK
using ByteDance.PICO.XR;
#endif

[DefaultExecutionOrder(250)]
public sealed class TabletopPointer : MonoBehaviour, IXRInputButtonReader
{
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
    TabletopManipulation manipulation;
    public Vector3 HandPosition { get; private set; }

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
            CancelGesture(); return true;
        }
        if (interactor.transform.parent.name.Contains("Hand Interactor")) Capture(interactor);
        inputHeld = held;
        inputPressed = held && !previousInputHeld;
        inputReleased = !held && previousInputHeld;
        previousInputHeld = held;
        if (!held) { Release(); waitForRelease = consumed = false; }
        if (pinchAnchor == null) pinchAnchor = interactor.transform.parent.Find("Pinch Point Stabilized");
        HandPosition = pinchAnchor != null ? pinchAnchor.position : origin.position;
        var selected = TabletopAim.Resolve(ray, level);
        interactor.TryGetCurrentUIRaycastResult(out RaycastResult uiHit);
        bool ui = uiHit.isValid;
        bool blocked = level.InteractionBlocked;
        if (blocked && manipulation != null && manipulation.Contains(this)) manipulation.Cancel();
        var target = !ui && !blocked ? selected.target : null;
        if (target != null && !consumed)
        {
            lastHit = selected; lastHoverTime = Time.unscaledTime;
            lastLocalPoint = target.transform.InverseTransformPoint(selected.physics.point);
        }
        // A brief lost aim is retained only while unobstructed; UI and another target always win.
        bool grace = !ui && !blocked && !consumed && target == null && lastHit.target != null &&
            lastHit.target.id >= 0 && Time.unscaledTime - lastHoverTime <= .1f &&
            lastHit.target.gameObject.activeInHierarchy && TabletopAim.Visible(ray.origin, lastHit.target.transform.TransformPoint(lastLocalPoint), lastHit.target, level);
        if (grace) { selected = lastHit; target = selected.target; }
        hovered = target;
        if (hovered != null) hovered.Hover(true);
        if (!ui && !blocked && selected.handle != null) selected.handle.Hover();
        if (pressed && !consumed && !waitForRelease)
        {
            consumed = true;
            if (!ui)
            {
                if (!blocked)
                {
                    bool startedManipulation = selected.handle != null && manipulation != null && manipulation.Begin(this);
                    if (!startedManipulation && target != null && !target.CoolingDown && (manipulation == null || manipulation.State == TabletopManipulation.Mode.Idle))
                    {
                        Debug.Log($"[MR input] {interactor.handedness} target={target.name} id={target.id}");
                        click(selected.physics);
                    }
                }
            }
        }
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
    public void CancelGesture() { waitForRelease = consumed = true; lastHit = default; }
    public void ClearVisual()
    {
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
