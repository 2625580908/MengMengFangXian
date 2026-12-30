using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;

[DefaultExecutionOrder(-5000)]
public sealed class TabletopLevel : MonoBehaviour
{
    public static TabletopLevel Instance { get; private set; }
    public static float UnitScale => Instance != null ? Instance.transform.lossyScale.x : 1f;
    public static float Metres(float localDistance) => localDistance * UnitScale;
    public static Vector3 Local(Vector3 world) => Instance != null ? Instance.transform.InverseTransformPoint(world) : world;
    public static Vector3 World(Vector3 local) => Instance != null ? Instance.transform.TransformPoint(local) : local;
    public TabletopRouteGraph Graph;
    public Transform poolRoot;
    public float referenceYaw;
    public float bottom;
    public float contentCenterHeight;
    public float depthMetres;
    public float enemySpeedScale = 1f;
    public bool Placed { get; private set; }
    public TabletopManipulation manipulation;
    public bool ChapterBoardControls => gameObject.scene.name is "Chapter1_1" or "Chapter1_3" or "Chapter1_4";
    public bool ImmediateChapterMechanisms => gameObject.scene.name is "Chapter1_3" or "Chapter1_4";
    DemoWorldUI worldUI;
    float modelTopLocal;
    Vector3 fullSizeScale;
    UniversalRenderPipelineAsset presentationPipeline;
    int previousMsaa;
    float previousEyeScale;
    public float SizeRatio { get; private set; } = 1f;
    public void SetSize(float ratio)
    {
        if (manipulation == null) return;
        var center = manipulation.handle.transform.position;
        SizeRatio = Mathf.Clamp(ratio, .5f, 1f);
        transform.localScale = fullSizeScale * SizeRatio;
        transform.position += center - manipulation.handle.transform.position;
        foreach (var proxy in GetComponentsInChildren<TabletopHitProxy>()) proxy.RefreshSize();
        Physics.SyncTransforms();
    }
    public bool InteractionBlocked
    {
        get
        {
            if (Time.timeScale == 0) return true;
            if (worldUI == null) worldUI = GetComponentInChildren<DemoWorldUI>(true);
            if (worldUI != null) foreach (var panel in worldUI.modalPanels)
                if (panel.gameObject.activeInHierarchy) return true;
            return false;
        }
    }
    public void SetWorldPose(Vector3 position, Quaternion rotation)
    {
        transform.SetPositionAndRotation(position, Quaternion.Euler(0, rotation.eulerAngles.y, 0));
        Physics.SyncTransforms();
    }
    void Awake()
    {
        Instance = this;
        fullSizeScale = transform.localScale;
        var context = GetComponent<CuteDefense.Runtime.LevelContext>();
        if (context != null) context.ApplyScene(this);
    }
    void OnDestroy()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (presentationPipeline != null) presentationPipeline.msaaSampleCount = previousMsaa;
        if (previousEyeScale > 0f) XRSettings.eyeTextureResolutionScale = previousEyeScale;
#endif
        if (Instance == this) Instance = null;
    }
    public void Place(Camera head)
    {
        if (Placed) return;
        Vector3 forward = Vector3.ProjectOnPlane(head.transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
        Quaternion yaw = Quaternion.LookRotation(forward);
        if (manipulation != null) SetSize(.75f);
        transform.rotation = yaw * Quaternion.Euler(0, -referenceYaw, 0);
        transform.position = head.transform.position + forward * (manipulation != null ? .9f : 1.2f) - Vector3.up * (0.35f + contentCenterHeight * SizeRatio);
        head.clearFlags = CameraClearFlags.SolidColor;
        head.backgroundColor = Color.clear;
        head.nearClipPlane = 0.01f;
        head.farClipPlane = 20f;
#if UNITY_ANDROID && !UNITY_EDITOR
        if (gameObject.scene.name == "Level_4")
        {
            presentationPipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (presentationPipeline != null)
            {
                previousMsaa = presentationPipeline.msaaSampleCount;
                presentationPipeline.msaaSampleCount = 4;
            }
            previousEyeScale = XRSettings.eyeTextureResolutionScale;
            XRSettings.eyeTextureResolutionScale = Mathf.Max(previousEyeScale, 1.1f);
            Debug.Log($"[MR quality] preset={QualitySettings.names[QualitySettings.GetQualityLevel()]}, MSAA={presentationPipeline?.msaaSampleCount}, eyeScale={XRSettings.eyeTextureResolutionScale:0.00}");
        }
#endif
        RenderSettings.skybox = null;
        RenderSettings.fog = false;
        foreach (var volume in FindObjectsByType<Volume>(FindObjectsSortMode.None))
            if (volume.gameObject.scene == gameObject.scene) volume.enabled = false;
        AdaptUI(head, yaw, forward);
        CaptureModelTop();
        Placed = true;
        Physics.SyncTransforms();
        Debug.Log($"[MR] {gameObject.scene.name} placed: scale={UnitScale}, root={transform.position}");
    }
    void CaptureModelTop()
    {
        modelTopLocal = 0f;
        foreach (var mesh in GetComponentsInChildren<MeshRenderer>())
            if (mesh.enabled && (poolRoot == null || !mesh.transform.IsChildOf(poolRoot)))
                modelTopLocal = Mathf.Max(modelTopLocal, transform.InverseTransformPoint(mesh.bounds.max).y);
    }

    public void PlaceSettlement(GameObject panel)
    {
        if (panel.transform is not RectTransform rect || Camera.main == null || !Placed) return;
        var head = Camera.main.transform;
        var handle = manipulation != null ? manipulation.handle : null;
        var center = handle != null ? handle.transform.position : transform.position;
        if (handle != null && handle.TryGetComponent<BoxCollider>(out var baseCollider))
            center = handle.transform.TransformPoint(baseCollider.center);
        float floor = transform.TransformPoint(Vector3.up * modelTopLocal).y + .055f;
        center.y = floor + .1f;
        var towardPanel = center - head.position;
        if (towardPanel.sqrMagnitude < .0025f) towardPanel = head.forward;
        rect.SetPositionAndRotation(center, Quaternion.LookRotation(towardPanel, Vector3.up));

        // Legacy result canvases extend well beyond their visible controls.
        var corners = new Vector3[4];
        var visible = new Bounds();
        bool found = false;
        foreach (var graphic in panel.GetComponentsInChildren<Graphic>())
        {
            if (!graphic.enabled || graphic.transform == rect || graphic.color.a <= .01f) continue;
            graphic.rectTransform.GetWorldCorners(corners);
            foreach (var corner in corners)
            {
                var local = rect.InverseTransformPoint(corner);
                if (!found) { visible = new Bounds(local, Vector3.zero); found = true; }
                else visible.Encapsulate(local);
            }
        }
        if (!found) visible = new Bounds(rect.rect.center, rect.rect.size);
        float width = rect.TransformVector(Vector3.right * visible.size.x).magnitude;
        if (width > .001f) rect.localScale *= .42f / width;
        var centerOffset = rect.TransformVector(visible.center);
        float halfHeight = Mathf.Abs(rect.TransformVector(Vector3.up * visible.extents.y).y)
            + Mathf.Abs(rect.TransformVector(Vector3.right * visible.extents.x).y);
        center.y = floor + halfHeight;
        rect.position = center - centerOffset;
    }
    void AdaptUI(Camera head, Quaternion yaw, Vector3 forward)
    {
        var ui = GetComponentInChildren<DemoWorldUI>(true);
        if (ui != null) ui.Place(head);
    }
    public void Rotate(float yaw) { transform.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * transform.rotation; Physics.SyncTransforms(); }
    public bool IsCoolingDown(int id)
    {
        foreach (var mechanism in GetComponentsInChildren<TabletopMechanism>())
            if (mechanism.id == id && mechanism.RemainingCooldown > 0) return true;
        return false;
    }
}
