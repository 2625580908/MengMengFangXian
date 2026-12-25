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

    public sealed class GameDataOverview : EditorWindow
    {
        LevelDefinition level;
        Vector2 scroll;
        [MenuItem("萌萌防线/数据/当前关卡配置总览")]
        static void OpenCurrent()
        {
            var context=UnityEngine.Object.FindAnyObjectByType<LevelContext>();
            Open(context!=null?context.definition:AssetDatabase.LoadAssetAtPath<LevelDefinition>(Level4DataMigration.LevelPath));
        }
        public static void Open(LevelDefinition definition) { var w=GetWindow<GameDataOverview>("关卡配置总览"); w.level=definition; w.Show(); }
        void Link(string title,UnityEngine.Object asset)
        {
            using(new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.ObjectField(title,asset,typeof(UnityEngine.Object),false);
                if(GUILayout.Button("定位",GUILayout.Width(45))&&asset!=null) { Selection.activeObject=asset; EditorGUIUtility.PingObject(asset); }
            }
        }
        void OnGUI()
        {
            level=(LevelDefinition)EditorGUILayout.ObjectField("关卡入口",level,typeof(LevelDefinition),false);
            if(level==null) return;
            scroll=EditorGUILayout.BeginScrollView(scroll);
            Link("波次",level.waves); Link("塔位与机关",level.deployment); Link("表现",level.presentation); Link("规则",level.rules);
            EditorGUILayout.HelpBox("以下为制作配置的解析预览。Play 中采用开局快照；公共定义修改影响所有引用者，局部调整请创建变体。",MessageType.Info);
            try
            {
                GameDataValidation.Validate(level);
                EditorGUILayout.LabelField($"起始金币 {level.startMoney} · 生命 {level.startLives} · 速度倍率 {level.enemySpeedScale}");
                foreach(var item in level.deployment.towers)
                {
                    var tower=new ResolvedTower(item.tower);
                    EditorGUILayout.Space(); EditorGUILayout.LabelField(item.displayName+" · "+item.slotId,EditorStyles.boldLabel);
                    Link("基础定义",item.tower.definition); if(item.tower.variant!=null) Link("显式变体",item.tower.variant);
                    for(int i=1;i<=tower.Count;i++) { var s=tower.Stage(i); EditorGUILayout.LabelField($"{s.node.displayName}：伤害 {s.damage} / 升级金币 {s.node.cost}"+(tower.Kind==AttackKind.Beam?$" / 灼烧 {s.burnDamage}×{s.burnDuration}秒":$" / 间隔 {s.cooldown}秒")); }
                }
                var enemies=level.waves.rounds.SelectMany(r=>r.groups).Select(g=>g.enemy).GroupBy(e=>e.Id).Select(g=>g.First());
                foreach(var enemy in enemies)
                {
                    var stats=enemy.Resolve(); EditorGUILayout.Space(); Link(enemy.Name,enemy.variant!=null?(UnityEngine.Object)enemy.variant:enemy.definition);
                    EditorGUILayout.LabelField($"速度来源：基础 {enemy.definition.stats.speed} → 变体后 {stats.speed} × 本关 {level.enemySpeedScale} = {stats.speed*level.enemySpeedScale}");
                    EditorGUILayout.LabelField($"生命 {stats.health} / 护甲 {stats.armorRatio:P0} / 击杀金币 {stats.killGold}");
                }
                EditorGUILayout.Space();
                foreach(var r in level.waves.rounds) EditorGUILayout.LabelField($"{r.displayName}：{r.groups.Sum(g=>g.count)} 名敌人 / 清波金币 {r.clearGold}");
            }
            catch(Exception e) { EditorGUILayout.HelpBox(e.Message,MessageType.Error); }
            EditorGUILayout.EndScrollView();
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
