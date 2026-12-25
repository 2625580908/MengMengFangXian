// Historical/developer-only tool: intentionally has no MenuItem registration.
// See Docs/Engineering/Editor-Tools.md before invoking it.
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;

internal static class CuteDefenseValidationMenu
{
    private static void OpenLevel9()
    {
        EditorSceneManager.OpenScene("Assets/_Game/Scenes/Level_9.unity");
    }
}
#endif
