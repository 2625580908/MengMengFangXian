using UnityEngine;
using UnityEngine.UI;

// Scene-authored metre-sized panels. Only the menu receives a one-time head-relative placement.
public sealed class DemoWorldUI : MonoBehaviour
{
    public bool mainMenu;
    public Canvas[] panels;
    public Canvas[] modalPanels;
    bool placed;
    public void Place(Camera camera)
    {
#if !PICO_MS_SDK
        if (mainMenu && !placed)
        {
#if UNITY_ANDROID && !UNITY_EDITOR && USE_ROKID_OPENXR
            PlaceInStereoView(camera);
#else
            Vector3 forward = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
            transform.SetPositionAndRotation(camera.transform.position + forward * 1.15f - Vector3.up * .12f, Quaternion.LookRotation(forward));
#endif
            placed = true;
        }
#endif
        foreach (var panel in panels)
        {
            panel.worldCamera = camera;
            if (!mainMenu && TabletopLevel.Instance != null &&
                (TabletopLevel.Instance.gameObject.scene.name == "Level_4" || panel.gameObject.name == "WinUI"))
                foreach (var selectable in panel.GetComponentsInChildren<Selectable>(true))
                    if (selectable.GetComponent<TabletopUIHover>() == null) selectable.gameObject.AddComponent<TabletopUIHover>();
#if UNITY_EDITOR || UNITY_STANDALONE
            // TrackedDeviceGraphicRaycaster handles hand rays only. Mouse UI needs the standard raycaster too.
            var mouseRaycaster = panel.GetComponent<GraphicRaycaster>();
            if (mouseRaycaster == null) mouseRaycaster = panel.gameObject.AddComponent<GraphicRaycaster>();
            mouseRaycaster.enabled = true;
#endif
        }
    }

    void PlaceInStereoView(Camera camera)
    {
        const float distance = 1.15f;
        var corners = new Vector3[4];
        var bounds = new Bounds();
        bool hasBounds = false;
        foreach (var panel in panels)
        {
            ((RectTransform)panel.transform).GetWorldCorners(corners);
            foreach (var corner in corners)
            {
                var local = transform.InverseTransformPoint(corner);
                if (!hasBounds) { bounds = new Bounds(local, Vector3.zero); hasBounds = true; }
                else bounds.Encapsulate(local);
            }
        }
        var headFromWorld = camera.transform.worldToLocalMatrix;
        var left = ViewAtDistance(camera.GetStereoProjectionMatrix(Camera.StereoscopicEye.Left), headFromWorld * camera.GetStereoViewMatrix(Camera.StereoscopicEye.Left).inverse, distance);
        var right = ViewAtDistance(camera.GetStereoProjectionMatrix(Camera.StereoscopicEye.Right), headFromWorld * camera.GetStereoViewMatrix(Camera.StereoscopicEye.Right).inverse, distance);
        var fit = FitMenu(left, right, new Vector2(bounds.size.x, bounds.size.y));
        transform.localScale = Vector3.one * (fit.width / bounds.size.x);
        transform.rotation = camera.transform.rotation;
        transform.position = camera.transform.TransformPoint(new Vector3(fit.center.x, fit.center.y, distance)) - transform.TransformVector(bounds.center);
        if (gameObject.activeInHierarchy) Debug.Log($"[XR placement] Menu fitted to stereo view: size={fit.size}, offset={fit.center}, scale={transform.localScale.x}");
    }

    static Rect ViewAtDistance(Matrix4x4 projection, Matrix4x4 eyeToHead, float distance)
    {
        var origin = eyeToHead.MultiplyPoint3x4(Vector3.zero);
        var minimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        var maximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            {
                var ray = eyeToHead.MultiplyVector(new Vector3((projection.m02 + x) / projection.m00, (projection.m12 + y) / projection.m11, -1));
                var point = origin + ray * ((distance - origin.z) / ray.z);
                minimum = Vector2.Min(minimum, point);
                maximum = Vector2.Max(maximum, point);
            }
        return Rect.MinMaxRect(minimum.x, minimum.y, maximum.x, maximum.y);
    }

    static Rect FitMenu(Rect left, Rect right, Vector2 size)
    {
        var visible = Rect.MinMaxRect(Mathf.Max(left.xMin, right.xMin), Mathf.Max(left.yMin, right.yMin), Mathf.Min(left.xMax, right.xMax), Mathf.Min(left.yMax, right.yMax));
        if (visible.width <= 0 || visible.height <= 0 || size.x <= 0 || size.y <= 0)
            throw new System.InvalidOperationException("Stereo menu requires overlapping eye views and nonempty canvas bounds");
        // Ten percent of each eye-view intersection dimension remains clear on each edge.
        float scale = Mathf.Min(visible.width * .8f / size.x, visible.height * .8f / size.y);
        return new Rect(visible.center - size * scale * .5f, size * scale);
    }

#if UNITY_EDITOR
    public static void VerifyStereoMenuGeometry()
    {
        // Real Station Pro probe frusta: the visible centre is above the head-forward ray.
        var left = ViewAtDistance(Matrix4x4.Frustum(-.019281f, .019206f, -.006975f, .017079f, .0508f, 100), Matrix4x4.TRS(Vector3.left * .032f, Quaternion.identity, new Vector3(1, 1, -1)), 1.15f);
        var right = ViewAtDistance(Matrix4x4.Frustum(-.019849f, .018656f, -.006626f, .017439f, .0508f, 100), Matrix4x4.TRS(Vector3.right * .032f, Quaternion.identity, new Vector3(1, 1, -1)), 1.15f);
        var fit = FitMenu(left, right, new Vector2(.92f, .76f));
        if (fit.center.y <= 0 || fit.height >= .76f || Mathf.Abs(fit.width / fit.height - .92f / .76f) > .0001f ||
            fit.xMin < Mathf.Max(left.xMin, right.xMin) || fit.xMax > Mathf.Min(left.xMax, right.xMax) ||
            fit.yMin < Mathf.Max(left.yMin, right.yMin) || fit.yMax > Mathf.Min(left.yMax, right.yMax))
            throw new System.InvalidOperationException("Menu must fit both off-axis eye frusta with its aspect ratio preserved");
        var centred = FitMenu(new Rect(-1, -1, 2, 2), new Rect(-1, -1, 2, 2), new Vector2(4, 2));
        if (centred.center.sqrMagnitude > .000001f || Mathf.Abs(centred.width - 1.6f) > .0001f || Mathf.Abs(centred.height - .8f) > .0001f)
            throw new System.InvalidOperationException("Symmetric view must centre the menu and preserve ten percent margins");
        Debug.Log("ROKID_STEREO_MENU_GEOMETRY_PASS");
    }
#endif

    void LateUpdate()
    {
        Canvas modal = null;
        foreach (var panel in modalPanels) if (panel.gameObject.activeInHierarchy) modal = panel;
        foreach (var panel in panels)
        {
            var group = panel.GetComponent<CanvasGroup>();
            if (group != null)
            {
                bool visible = modal == null || panel == modal;
                group.interactable = group.blocksRaycasts = visible;
                group.alpha = visible ? 1 : 0;
            }
        }
    }
}
