using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Rebuild the static selection images from saved scenes. No scene edits are saved.
public static class LevelSelectPreviewCapture
{
    const string Output = "Assets/_Game/Art/Branding/LevelPreviews";
    const int Width = 768, Height = 432;

    public static void CaptureAll()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            throw new InvalidOperationException("Capture requires an editor with graphics in Edit Mode.");
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var setup = EditorSceneManager.GetSceneManagerSetup();
        Directory.CreateDirectory(Output);
        try
        {
            for (int i = 1; i <= 5; i++) CaptureBoard("Chapter1_" + i);
        }
        finally
        {
            if (setup.Any(scene => scene.isLoaded && !string.IsNullOrEmpty(scene.path)))
                EditorSceneManager.RestoreSceneManagerSetup(setup);
            else
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.Refresh();
        }
    }

    static void CaptureBoard(string sceneName)
    {
        EditorSceneManager.OpenScene($"Assets/_Game/Scenes/PlayableLevels/{sceneName}.unity");
        var board = Object.FindAnyObjectByType<TabletopLevel>();
        if (board == null) throw new InvalidOperationException($"{sceneName} has no tabletop.");
        var geometry = board.GetComponentsInChildren<Renderer>()
            .Where(r => r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer) &&
                r.GetComponentInParent<Canvas>() == null).ToArray();
        if (geometry.Length == 0) throw new InvalidOperationException($"{sceneName} has no visible tabletop geometry.");

        foreach (var canvas in Object.FindObjectsByType<Canvas>()) canvas.enabled = false;
        foreach (var renderer in Object.FindObjectsByType<Renderer>())
            if (!geometry.Contains(renderer)) renderer.enabled = false;

        var camera = new GameObject("Transient map preview camera").AddComponent<Camera>();
        try
        {
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(25, 67, 60, 255);
            camera.orthographic = true;
            camera.aspect = (float)Width / Height;
            camera.nearClipPlane = .01f;
            camera.farClipPlane = 30f;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            var direction = board.transform.rotation * Quaternion.Euler(0, board.referenceYaw, 0) * new Vector3(.9f, 1.45f, -1.35f);
            camera.transform.rotation = Quaternion.LookRotation(-direction);
            var rotation = camera.transform.rotation;
            var inverse = Quaternion.Inverse(rotation);
            var frame = new Bounds(inverse * geometry[0].bounds.center, Vector3.zero);
            foreach (var renderer in geometry)
            {
                var bounds = renderer.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? bounds.min.x : bounds.max.x,
                        (i & 2) == 0 ? bounds.min.y : bounds.max.y,
                        (i & 4) == 0 ? bounds.min.z : bounds.max.z);
                    frame.Encapsulate(inverse * corner);
                }
            }
            camera.orthographicSize = Mathf.Max(frame.extents.y, frame.extents.x / camera.aspect) * 1.08f;
            camera.transform.position = rotation * new Vector3(frame.center.x, frame.center.y, frame.min.z - 4f);
            Save(camera, $"{Output}/{sceneName}.png");
        }
        finally { Object.DestroyImmediate(camera.gameObject); }
    }

    static void Save(Camera camera, string path)
    {
        var previous = RenderTexture.active;
        bool asyncCompilation = ShaderUtil.allowAsyncCompilation;
        var target = new RenderTexture(Width, Height, 24) { antiAliasing = 4 };
        var pixels = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            camera.targetTexture = target;
            camera.Render();
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(path, pixels.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            ShaderUtil.allowAsyncCompilation = asyncCompilation;
            camera.targetTexture = null;
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(pixels);
        }
    }
}
