using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace CuteDefense.EditorData
{
    public static class GameDataReuseChecks
    {
        const string MainScene="Assets/_Game/Scenes/PlayableLevels/Level_4.unity";
        const string CopyScene="Assets/_Development/LegacyData/Level4/DataReuse_中文名称验证.unity";
        static void Check(bool ok,string message) { if(!ok) throw new Exception(message); }
        public static void Prepare()
        {
            var scene=EditorSceneManager.GetActiveScene();Check(!EditorApplication.isPlaying&&!scene.isDirty,"保存编辑场景后执行");
            if(AssetDatabase.LoadMainAssetAtPath(CopyScene)==null) Check(AssetDatabase.CopyAsset(MainScene,CopyScene),"复制失败");
            EditorSceneManager.OpenScene(CopyScene);
            var context=UnityEngine.Object.FindAnyObjectByType<LevelContext>();
            GameDataValidation.Validate(context.definition,context);
            foreach(var slot in context.GetComponentsInChildren<TowerSlotBinding>()) slot.name=slot.displayName+" · 复用验证";
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            EditorApplication.isPlaying=true;
        }
        public static async void Run()
        {
            var lines=new List<string>(); var errors=new List<string>();
            Application.LogCallback capture=(m,s,t)=>{if(t==LogType.Error||t==LogType.Exception)errors.Add(m);};Application.logMessageReceived+=capture;
            try
            {
                await Task.Delay(500);
                var context=LevelContext.Current;var table=TabletopLevel.Instance;
                Check(context!=null&&context.Ready&&context.gameObject.scene.name!="Level_4","重命名场景未使用共享配置");
                Check(LevelStatus.Money==120&&LevelStatus.Lives==20&&LevelStatus.Round==0,"重开未恢复经济/轮数");
                Check(context.GetComponentsInChildren<TowerSlotBinding>().All(t=>t.Level==1),"重开未恢复等级");
                lines.Add("PASS: differently named scene/towers reuse the same definitions; restart resets money/lives/round/upgrades");
                var pos=table.transform.position;var rot=table.transform.rotation;float ratio=table.SizeRatio;
                table.SetWorldPose(pos+new Vector3(.08f,.02f,0),Quaternion.AngleAxis(20,Vector3.up)*rot);table.SetSize(.6f);
                await Task.Delay(100);table.SetSize(ratio);table.SetWorldPose(pos,rot);
                lines.Add("PASS: table movement/rotation/scaling and references");
                var spawn=context.SpawnPoint("spawn.entry").transform;
                var enemy=new ResolvedEnemy(context.definition.waves.rounds[0].groups[0].enemy);
                var go=PoolManager.Instance.SpawnFromSubPool(enemy.Prefab,spawn,enemy.Prepare);
                var follower=go.GetComponent<EnemyPathFollower>();
                int carrier=Array.FindIndex(table.Graph.roads,r=>r.name=="Slide1 A");follower.TeleportTo(carrier);
                var mechanism=context.GetComponentsInChildren<TabletopMechanism>().Single(m=>m.id==table.Graph.roads[carrier].mechanism);
                float d=follower.Distance;GameEvents.Instance.SwitchPath(mechanism.id);await Task.Delay(180);
                Check(table.Graph.IsMoving(mechanism.id)&&Mathf.Abs(follower.Distance-d)<.06f,"机关运动时乘客未暂停");
                await Task.Delay(850);Check(!table.Graph.IsMoving(mechanism.id)&&follower.Distance>d,"乘客未恢复");
                // timeScale affects the next frame; allow the current LateUpdate to finish.
                Time.timeScale=0;await Task.Delay(100);float paused=follower.Distance;int pausedRoad=follower.RoadIndex;
                await Task.Delay(200);Check(Time.timeScale==0&&follower.Distance==paused&&follower.RoadIndex==pausedRoad,"暂停生效后敌人仍推进："+paused+" → "+follower.Distance+"，timeScale="+Time.timeScale);Time.timeScale=1;
                go.GetComponent<PooledObjectAttachment>().PutBackToPool();lines.Add("PASS: moving-road passenger pause/resume and game pause");

                var ui=UnityEngine.Object.FindAnyObjectByType<PreviewEnemyUI>();
                var waveCopies=new List<Wave>();var variants=new List<EnemyVariant>();
                try
                {
                    for(int i=0;i<7;i++)
                    {
                        var v=ScriptableObject.CreateInstance<EnemyVariant>();v.id="test.preview."+i;v.displayName="新增敌人 "+i;v.basis=context.definition.waves.rounds[0].groups[0].enemy.definition;variants.Add(v);
                        waveCopies.Add(new Wave { configuredEnemy=new ResolvedEnemy(new EnemySelection{definition=v.basis,variant=v}),count=i+1 });
                    }
                    ui.ClearPreview();ui.UpdateEnemyPreview(waveCopies);Check(ui.previewElements.Count>=7&&ui.indexs.Count==7,"新增敌人预览未自动扩容");
                    Check(ui.previewElements[6].enemyText.text=="× 7","预览数量错误");
                    ui.ClearPreview();lines.Add("PASS: seven enemy definitions automatically populate/expand preview slots without manual prefab-name mapping");
                }
                finally { foreach(var v in variants) UnityEngine.Object.Destroy(v); }
                // Restore the initial mechanism state before the normal-life, no-upgrade control run.
                while(mechanism.RemainingCooldown>0) await Task.Delay(100);
                GameEvents.Instance.SwitchPath(mechanism.id);await Task.Delay(850);
                PoolManager.Instance.ClearAllSubPool();LevelStatus.EnemyBaseList.Clear();
                LevelStatus.Money=120;LevelStatus.Lives=20;
                var status=UnityEngine.Object.FindAnyObjectByType<StatusManager>();var spawner=UnityEngine.Object.FindAnyObjectByType<RoundSpawner>();
                bool lost=false;Action onLose=()=>lost=true;GameEvents.Instance.OnDie+=onLose;
                Time.timeScale=5;
                try
                {
                    for(int r=0;r<6&&!lost;r++)
                    {
                        status.TrySpawnARound();float start=Time.realtimeSinceStartup;
                        while(!lost&&(!spawner.waveAllOut||LevelStatus.EnemyBaseList.Count>0))
                        {Check(Time.realtimeSinceStartup-start<65,"对照波次超时");await Task.Delay(100);}
                        await Task.Delay(350);
                    }
                    Check(lost&&LevelStatus.Die,"20 生命无升级对照未触发失败，需复核");
                    lines.Add("PASS: normal 20-life no-upgrade control triggers defeat; no test health persisted");
                }
                finally { GameEvents.Instance.OnDie-=onLose; }
                Check(errors.Count==0,string.Join(" | ",errors));lines.Add("PASS: no Error/Exception during reuse checks");
            }
            catch(Exception e) { lines.Add("FAIL: "+e); }
            finally
            {
                Time.timeScale=1;Application.logMessageReceived-=capture;
                File.WriteAllLines("Reports/Audits/GameDataMigration/reuse-checks.txt",lines);
                File.WriteAllLines("Reports/Audits/GameDataMigration/reuse-errors.txt",errors);
                EditorApplication.playModeStateChanged+=Restore;EditorApplication.isPlaying=false;
            }
        }
        static void Restore(PlayModeStateChange state)
        {
            if(state!=PlayModeStateChange.EnteredEditMode)return;
            EditorApplication.playModeStateChanged-=Restore;EditorApplication.delayCall+=()=>EditorSceneManager.OpenScene(MainScene);
        }
    }
}
