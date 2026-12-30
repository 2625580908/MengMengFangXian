using System;
using System.Linq;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CuteDefense.EditorData
{
    [CustomEditor(typeof(NamedDataAsset),true)]
    public sealed class GameDataInspector : Editor
    {
        public override void OnInspectorGUI()
        {
            var data=(NamedDataAsset)target;
            EditorGUILayout.LabelField(data.displayName??"未命名数据",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("中文名称和用途说明可自由修改。稳定 ID 用于引用；运行时读取开局快照，调参后请重新进入 Play。",MessageType.Info);
            using(new EditorGUI.DisabledScope(Application.isPlaying)) DrawDefaultInspector();
            if(data is LevelDefinition level)
            {
                if(GUILayout.Button("校验本关配置")) RunValidation(level);
                if(GUILayout.Button("查看本关有效数值与来源")) GameDataOverview.Open(level);
            }
            if(GUILayout.Button("查找引用此资产的关卡"))
            {
                string path=AssetDatabase.GetAssetPath(data);
                var users=AssetDatabase.FindAssets("t:LevelDefinition").Select(AssetDatabase.GUIDToAssetPath)
                    .Where(p=>AssetDatabase.GetDependencies(p).Contains(path)).ToArray();
                Debug.Log(data.displayName+" 的引用关卡："+string.Join("、",users),data);
            }
        }
        static void RunValidation(LevelDefinition level)
        {
            try { GameDataValidation.Validate(level); Debug.Log("配置校验通过："+level.displayName,level); }
            catch(Exception e) { Debug.LogError(e.Message,level); }
        }
    }

    [CustomEditor(typeof(LevelContext))]
    public sealed class LevelContextInspector : Editor
    {
        public override void OnInspectorGUI()
        {
            using(new EditorGUI.DisabledScope(Application.isPlaying)) DrawDefaultInspector();
            var context=(LevelContext)target;
            if(context.definition==null) return;
            if(GUILayout.Button("打开本关配置总览")) GameDataOverview.Open(context.definition);
            if(GUILayout.Button("校验配置和场景绑定"))
                try { GameDataValidation.Validate(context.definition,context); Debug.Log("场景绑定校验通过",context); }
                catch(Exception e) { Debug.LogError(e.Message,context); }
        }
    }

    // These checks are side-effect free. Invalid data must not silently fall back to legacy values.
    [InitializeOnLoad]
    public static class GameDataPlayGuard
    {
        static GameDataPlayGuard() { EditorApplication.playModeStateChanged+=Check; }
        static void Check(PlayModeStateChange state)
        {
            if(state!=PlayModeStateChange.ExitingEditMode) return;
            try
            {
                var contexts=UnityEngine.Object.FindObjectsByType<LevelContext>(FindObjectsInactive.Include,FindObjectsSortMode.None);
                if(contexts.Length>1) throw new InvalidOperationException("当前支持单个活动关卡，请勿同时加载多个 LevelContext");
                foreach(var c in contexts) GameDataValidation.Validate(c.definition,c);
                foreach(var spawner in UnityEngine.Object.FindObjectsByType<RoundSpawner>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                    if(spawner.UsesConfiguredData&&!contexts.Any(c=>c.gameObject.scene==spawner.gameObject.scene)) throw new InvalidOperationException("配置出兵器缺少同场景 LevelContext");
            }
            catch(Exception e) { Debug.LogError("进入 Play 前配置校验失败："+e.Message); EditorApplication.isPlaying=false; }
        }
    }
    public sealed class GameDataBuildGuard : IProcessSceneWithReport
    {
        public int callbackOrder => 0;
        public void OnProcessScene(Scene scene,BuildReport report)
        {
            var contexts=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<LevelContext>(true)).ToArray();
            var spawners=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<RoundSpawner>(true)).ToArray();
            if(contexts.Length>1||(spawners.Any(s=>s.UsesConfiguredData)&&contexts.Length==0)) throw new BuildFailedException("配置场景必须只有一个 LevelContext："+scene.path);
            foreach(var root in scene.GetRootGameObjects()) foreach(var context in root.GetComponentsInChildren<LevelContext>(true))
                try { GameDataValidation.Validate(context.definition,context); }
                catch(Exception e) { throw new BuildFailedException(scene.path+"："+e.Message); }
        }
    }
}
