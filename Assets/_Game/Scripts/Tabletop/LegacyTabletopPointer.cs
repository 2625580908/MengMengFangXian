using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;

public sealed class LegacyTabletopPointer : MonoBehaviour, IXRInputButtonReader
{
    static LegacyTabletopPointer owner;
    static readonly List<XRHandSubsystem> hands = new List<XRHandSubsystem>();
    LineRenderer line;
    Vector3 previous;
    TabletopTarget hovered;
    NearFarInteractor capturedInteractor;
    IXRInputButtonReader previousUIPress;
    bool waitForRelease = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOwner() { owner = null; }
    public bool Process(NearFarInteractor interactor, bool pressed, bool held, Action<RaycastHit> click)
    {
        bool tracked = interactor.isActiveAndEnabled;
#if !UNITY_EDITOR
        hands.Clear(); SubsystemManager.GetSubsystems(hands);
        bool handTracked = false;
        foreach (var subsystem in hands)
            if (subsystem.running) handTracked |= interactor.handedness == InteractorHandedness.Left
                ? subsystem.leftHand.isTracked : subsystem.rightHand.isTracked;
        bool controller = interactor.transform.parent != null && interactor.transform.parent.name.Contains("Controller");
        if (!controller) tracked &= handTracked;
#endif
        if (!tracked || TabletopLevel.Instance == null) { ClearVisual(); return true; }
        if (!held) { Release(); waitForRelease = false; }
        if (waitForRelease) pressed = false;
        if (line == null)
        {
            var go = new GameObject("MR hand ray"); go.transform.SetParent(transform, false);
            line = go.AddComponent<LineRenderer>(); line.positionCount = 2; line.startWidth = line.endWidth = 0.0015f;
            if (VRPointerInput.ApplyVstHandRayMaterial(line))
                line.startWidth = line.endWidth = .003f;
            else
                line.material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        }
        // Use the same stabilized origin as the XRI UI ray.
        var caster = interactor.farInteractionCaster as InteractionCasterBase;
        var origin = caster != null ? caster.effectiveCastOrigin : ((IXRRayProvider)interactor).GetOrCreateRayOrigin();
        Ray ray = new Ray(origin.position, origin.forward);
        var hits = Physics.RaycastAll(ray, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
        Array.Sort(hits, (a,b) => a.distance.CompareTo(b.distance));
        RaycastHit selected = default;
        foreach (var hit in hits)
        {
            if (hit.collider.GetComponentInParent<TabletopHandle>() != null || hit.collider.GetComponentInParent<TabletopTarget>() != null)
            { selected = hit; break; }
        }
        // XRI owns UI presses. Never also publish a world click for the same pinch.
        interactor.TryGetCurrentUIRaycastResult(out RaycastResult uiHit);
        bool ui = capturedInteractor == null && uiHit.isValid;
        bool blocked = Time.timeScale == 0;
        Vector3 end = ui ? uiHit.worldPosition : selected.collider != null ? selected.point : ray.GetPoint(3);
        var target = !ui && !blocked && selected.collider != null ? selected.collider.GetComponentInParent<TabletopTarget>() : null;
        if (hovered != target) { if (hovered != null) hovered.Hover(false); hovered = target; }
        if (hovered != null) hovered.Hover(true);
        line.enabled = true; line.SetPosition(0, ray.origin); line.SetPosition(1, end);
        line.startColor = line.endColor = hovered != null ? hovered.Color : selected.collider != null && !ui && !blocked ? new Color(.15f,1f,.85f) : new Color(.3f,.85f,1f,.75f);
        if (blocked && owner == this) owner = null;
        if (owner == this)
        {
            var plane = new Plane(Vector3.up, TabletopLevel.Instance.transform.position);
            if (plane.Raycast(ray, out float distance))
            {
                Vector3 current = ray.GetPoint(distance) - TabletopLevel.Instance.transform.position;
                if (current.sqrMagnitude > .01f && previous.sqrMagnitude > .01f)
                    TabletopLevel.Instance.Rotate(Vector3.SignedAngle(previous, current, Vector3.up));
                previous = current;
            }
        }
        else if (pressed && !ui && !blocked && selected.collider != null)
        {
            capturedInteractor = interactor;
            previousUIPress = interactor.uiPressInput.bypass;
            interactor.uiPressInput.bypass = this;
            if (owner != null) return true;
            if (selected.collider.GetComponentInParent<TabletopHandle>() != null)
            {
                Debug.Log($"[MR input] {interactor.handedness} rotation begin");
                owner = this;
                var plane = new Plane(Vector3.up, TabletopLevel.Instance.transform.position);
                previous = plane.Raycast(ray, out float distance) ? ray.GetPoint(distance) - TabletopLevel.Instance.transform.position : Vector3.zero;
            }
            else if (target != null && !target.CoolingDown)
            {
                Debug.Log($"[MR input] {interactor.handedness} target={target.name} id={target.id}");
                click(selected);
            }
        }
        return true;
    }
    void Release()
    {
        if (owner == this) { owner = null; Debug.Log("[MR input] rotation end"); }
        if (capturedInteractor != null) capturedInteractor.uiPressInput.bypass = previousUIPress;
        capturedInteractor = null;
    }
    public void ClearVisual() { if (line != null) line.enabled = false; if (hovered != null) hovered.Hover(false); hovered = null; Release(); waitForRelease = true; }
    // Keep the UI ray registered and hovering, but suppress its press for a world gesture.
    public bool ReadIsPerformed() => false;
    public bool ReadWasPerformedThisFrame() => false;
    public bool ReadWasCompletedThisFrame() => false;
    public float ReadValue() => 0;
    public bool TryReadValue(out float value) { value = 0; return true; }
    void OnDisable() { ClearVisual(); }
}
