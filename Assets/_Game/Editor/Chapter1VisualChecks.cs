using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Explicit saved-scene preview, never a device or Play Mode acceptance claim.
public static class Chapter1VisualChecks
{
    public static void Run() => RunScene(4);
    public static void RunAll()
    {
        for (int index = 1; index <= 5; index++) RunScene(index);
    }
    static void RunScene(int index)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) throw new InvalidOperationException("Visual review requires a graphics device; omit -nographics");
        EditorSceneManager.OpenScene("Assets/_Game/Scenes/PlayableLevels/Chapter1_" + index + ".unity");
        var table = UnityEngine.Object.FindAnyObjectByType<TabletopLevel>();
        if (table == null) throw new InvalidOperationException("Chapter1 board missing");
        foreach (var old in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) old.enabled = false;
        var go = new GameObject("Transient chapter review camera");
        var camera = go.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.035f,.045f,.065f);
        camera.nearClipPlane = .01f; camera.farClipPlane = 20; camera.fieldOfView = 60;
        var center = table.transform.position;
        camera.transform.position = center + new Vector3(.45f,1.0f,-1.7f);
        camera.transform.LookAt(center + new Vector3(.45f,.1f,0));
        Canvas.ForceUpdateCanvases();
        string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../SetupEvidence/chapter1-development-20261022/images"));
        Directory.CreateDirectory(folder);
        Capture(camera, Path.Combine(folder, "chapter1-" + index + "-perspective.png"));
        foreach (var canvas in table.GetComponentsInChildren<Canvas>(true)) canvas.enabled = false;
        camera.orthographic = true; camera.orthographicSize = .56f;
        camera.transform.SetPositionAndRotation(center + Vector3.up * 2, Quaternion.Euler(90,0,0));
        Capture(camera, Path.Combine(folder, "chapter1-" + index + "-board.png"));
        UnityEngine.Object.DestroyImmediate(go);
        Debug.Log("CH1_STATIC_VISUAL_PREVIEWS " + folder);
    }
    internal static void Capture(Camera camera, string path)
    {
        var texture = new RenderTexture(1600,1200,24);
        var pixels = new Texture2D(1600,1200,TextureFormat.RGB24,false);
        var previous = RenderTexture.active;
        bool previousAsync = ShaderUtil.allowAsyncCompilation;
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            camera.targetTexture = texture;
            camera.Render(); // Warm the render pipeline before the saved preview.
            camera.Render();
            RenderTexture.active = texture;
            pixels.ReadPixels(new Rect(0,0,1600,1200),0,0); pixels.Apply();
            File.WriteAllBytes(path,pixels.EncodeToPNG());
        }
        finally
        {
            ShaderUtil.allowAsyncCompilation = previousAsync;
            camera.targetTexture = null; RenderTexture.active = previous;
            texture.Release(); UnityEngine.Object.DestroyImmediate(texture); UnityEngine.Object.DestroyImmediate(pixels);
        }
    }
}
