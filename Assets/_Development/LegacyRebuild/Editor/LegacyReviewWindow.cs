// Historical/developer-only tool: intentionally has no MenuItem registration.
// See Docs/Engineering/Editor-Tools.md before invoking it.
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace CuteDefense.LegacyRebuild.Editor
{
    public sealed class LegacyReviewWindow:EditorWindow
    {
        Vector2 scroll;
        public static void Open()=>GetWindow<LegacyReviewWindow>("旧关卡重建");
        void OnGUI()
        {
            EditorGUILayout.HelpBox("22 张原布局修订关卡：直接读取 Assets/_Game/Scenes，道路与机关逐对象对应，局部修正有记录。运行可切档和测试通行；证据包含原场景对照图。",MessageType.Info);
            scroll=EditorGUILayout.BeginScrollView(scroll);
            foreach(var path in Directory.GetFiles(LegacyBuilder.Output,"*.unity").OrderBy(x=>x))
            {
                EditorGUILayout.BeginHorizontal();GUILayout.Label(Path.GetFileNameWithoutExtension(path));
                if(GUILayout.Button("定位",GUILayout.Width(48))){var asset=AssetDatabase.LoadAssetAtPath<SceneAsset>(path);Selection.activeObject=asset;EditorGUIUtility.PingObject(asset);}
                GUI.enabled=!EditorApplication.isPlayingOrWillChangePlaymode;
                if(GUILayout.Button("运行",GUILayout.Width(48)))Play(path);GUI.enabled=true;
                if(GUILayout.Button("证据",GUILayout.Width(48)))EditorUtility.RevealInFinder(SourceLayoutBuilder.Docs+"/"+Path.GetFileNameWithoutExtension(path).Replace("_Rebuilt","")+"/overview.png");
                EditorGUILayout.EndHorizontal();
            }EditorGUILayout.EndScrollView();
        }
        public static void Play(string path)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            SessionState.SetString("LegacyReview.previousPlayScene",AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
            EditorApplication.playModeStateChanged-=Restore;EditorApplication.playModeStateChanged+=Restore;EditorApplication.isPlaying=true;
        }
        [InitializeOnLoadMethod] static void Register(){EditorApplication.playModeStateChanged-=Restore;EditorApplication.playModeStateChanged+=Restore;}
        static void Restore(PlayModeStateChange state)
        {if(state!=PlayModeStateChange.EnteredEditMode)return;string path=SessionState.GetString("LegacyReview.previousPlayScene","__none__");if(path=="__none__")return;EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(path);SessionState.EraseString("LegacyReview.previousPlayScene");}
    }
}
