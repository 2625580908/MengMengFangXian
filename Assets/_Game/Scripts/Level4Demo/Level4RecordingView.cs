using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR || UNITY_STANDALONE
using UnityEngine.InputSystem;
#endif

// Optional spectator output. It never changes the headset camera or its projection.
public sealed class Level4RecordingView : MonoBehaviour
{
    public bool spectatorEnabled;
    public bool desktopPreview;
    public Vector2Int resolution = new Vector2Int(1920, 1080);
    public Vector3 localViewDirection = new Vector3(-1, 1.3f, 1.4f);
    public RenderTexture Output { get; private set; }
    public Camera SpectatorCamera { get; private set; }
    public Camera CaptureCamera => SpectatorCamera;
    TabletopLevel table;
    Bounds board;
    Transform focus;
    readonly List<Vector3> boardPoints = new List<Vector3>();

    void Start()
    {
        if (gameObject.scene.name != "Level_4") { enabled = false; return; }
        table = GetComponent<TabletopLevel>();
        if (table != null) CacheBoard();
    }
    public void SetSpectatorEnabled(bool value) { spectatorEnabled = value; }
    public void SetEnabled(bool value) { spectatorEnabled = value; }
    public void SetFocus(Transform target) { focus = target; }
    public void ClearFocus() { focus = null; }
#if UNITY_EDITOR || UNITY_STANDALONE
    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame)
        {
            desktopPreview = !desktopPreview;
            if (desktopPreview) spectatorEnabled = true;
        }
    }
    void OnGUI()
    {
        if (desktopPreview && Output != null)
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Output, ScaleMode.ScaleToFit, false);
    }
#endif
    public Camera EnsureCamera()
    {
        spectatorEnabled = true;
        if (table == null) { table = GetComponent<TabletopLevel>(); if (table != null) CacheBoard(); }
        LateUpdate(); return SpectatorCamera;
    }
    void LateUpdate()
    {
        if (table == null || !spectatorEnabled)
        { if (SpectatorCamera != null) SpectatorCamera.enabled = false; return; }
        if (SpectatorCamera == null)
        {
            var go = new GameObject("Level4 spectator output"); go.transform.SetParent(transform, false);
            SpectatorCamera = go.AddComponent<Camera>(); SpectatorCamera.stereoTargetEye = StereoTargetEyeMask.None;
            SpectatorCamera.clearFlags = CameraClearFlags.SolidColor; SpectatorCamera.backgroundColor = new Color(.94f, .965f, .95f);
            SpectatorCamera.fieldOfView = 42; SpectatorCamera.nearClipPlane = .005f; SpectatorCamera.farClipPlane = 30;
            SpectatorCamera.allowHDR = false;
            Output = new RenderTexture(Mathf.Max(320, resolution.x), Mathf.Max(180, resolution.y), 24) { name = "Level4 clean gameplay view" };
            Output.Create(); SpectatorCamera.targetTexture = Output;
            SpectatorCamera.aspect = (float)Output.width / Output.height;
        }
        Vector3 direction = table.transform.TransformDirection(localViewDirection).normalized;
        var framing = focus != null ? new Bounds(table.transform.InverseTransformPoint(focus.position), new Vector3(6, 5, 6)) : board;
        Vector3 center = table.transform.TransformPoint(framing.center);
        var rotation = Quaternion.LookRotation(-direction, table.transform.up);
        Vector3 right = rotation * Vector3.right, up = rotation * Vector3.up, forward = rotation * Vector3.forward;
        float distance = .1f, tangent = Mathf.Tan(SpectatorCamera.fieldOfView * .5f * Mathf.Deg2Rad);
        int count = focus != null ? 8 : boardPoints.Count;
        for (int i = 0; i < count; i++)
        {
            var corner = focus != null ? framing.center + Vector3.Scale(framing.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)) : boardPoints[i];
            Vector3 delta = table.transform.TransformPoint(corner) - center;
            float depth = Vector3.Dot(delta, forward);
            distance = Mathf.Max(distance, Mathf.Abs(Vector3.Dot(delta, up)) / tangent - depth, Mathf.Abs(Vector3.Dot(delta, right)) / (tangent * SpectatorCamera.aspect) - depth);
        }
        SpectatorCamera.transform.SetPositionAndRotation(center + direction * (distance * 1.08f), rotation);
        SpectatorCamera.enabled = true;
    }
    void CacheBoard()
    {
        board = Level4DemoUI.MeasureBoard(table); boardPoints.Clear();
        foreach (var mesh in table.GetComponentsInChildren<MeshFilter>())
        {
            var renderer = mesh.GetComponent<MeshRenderer>();
            if (mesh.sharedMesh == null || renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy || mesh.GetComponentInParent<Canvas>() != null || mesh.name.Contains("Hover")) continue;
            var b = mesh.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                boardPoints.Add(table.transform.InverseTransformPoint(mesh.transform.TransformPoint(corner)));
            }
        }
    }
    void OnDestroy()
    {
        if (SpectatorCamera != null) SpectatorCamera.targetTexture = null;
        if (Output != null) { Output.Release(); Destroy(Output); }
    }
}
