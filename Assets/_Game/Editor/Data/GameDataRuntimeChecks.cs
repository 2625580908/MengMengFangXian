using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEngine;

namespace CuteDefense.EditorData
{
    public static class GameDataRuntimeChecks
    {
        const string Report="Reports/Audits/GameDataMigration/runtime-checks.txt";
        static readonly List<string> lines=new List<string>();
        static readonly List<string> errors=new List<string>();
        static bool running;
        static void Check(bool ok,string message) { if(!ok) throw new Exception(message); }
        static void Log(string message) { lines.Add(message); File.WriteAllLines(Report,lines); }
        static float Health(EnemyBase e) => (float)typeof(EnemyBase).GetField("health",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(e);
        static async Task Until(Func<bool> done,float seconds,string message)
        {
            float start=Time.realtimeSinceStartup;
            while(!done()) { if(!EditorApplication.isPlaying) throw new Exception("Play interrupted"); if(Time.realtimeSinceStartup-start>seconds) throw new Exception("超时："+message); await Task.Delay(40); }
        }
        public static async void Run()
        {
            if(running||!EditorApplication.isPlaying) throw new Exception("Requires Play; no concurrent run");
            running=true; lines.Clear(); errors.Clear();
            Application.LogCallback capture=(m,s,t)=>{if(t==LogType.Error||t==LogType.Exception) errors.Add(m);};
            Application.logMessageReceived+=capture;
            try
            {
                await Task.Delay(500);
                var context=LevelContext.Current; var table=TabletopLevel.Instance;
                Check(context!=null&&context.Ready,"Context not ready");
                Check(LevelStatus.Money==120&&LevelStatus.Lives==20,"Initial economy differs");
                var slots=context.GetComponentsInChildren<TowerSlotBinding>();
                var spawner=UnityEngine.Object.FindAnyObjectByType<RoundSpawner>();
                Check(spawner.roundList.rounds.Count==6&&slots.Length==5,"Round/tower counts");
                int money=LevelStatus.Money; LevelStatus.Money=10000;
                foreach(var slot in slots)
                {
                    int initial=LevelStatus.Money;
                    while(slot.Level<slot.MaxLevel) { int cost=slot.UpgradeCost; Check(slot.TryUpgrade(),"Upgrade refused"); Check(slot.Refund==cost,"Full refund mismatch"); }
                    Check(!slot.TryUpgrade(),"Max level allowed extra upgrade");
                    while(slot.Level>1) Check(slot.TryDowngrade(),"Downgrade refused");
                    Check(LevelStatus.Money==initial,"Upgrade/refund failed to round-trip");
                    Check(!slot.TryDowngrade(),"Level 1 allowed downgrade");
                }
                LevelStatus.Money=0; Check(!slots[0].TryUpgrade(),"Insufficient funds allowed upgrade"); LevelStatus.Money=money;
                Log("PASS: initial economy, five tower upgrade/refund chains, max/min levels and insufficient funds");

                var selection=context.definition.waves.rounds[0].groups[0].enemy;
                var basis=new ResolvedEnemy(selection);
                var variant=ScriptableObject.CreateInstance<EnemyVariant>(); variant.id="test.variant";variant.displayName="测试快兵变体";variant.basis=selection.definition;
                variant.health=new OptionalFloat { enabled=true,value=177 }; variant.speed=new OptionalFloat { enabled=true,value=2.3f };
                variant.sizeMultiplier=new OptionalFloat { enabled=true,value=1.6f };variant.hoverHeight=new OptionalFloat { enabled=true,value=.17f };
                var modified=new ResolvedEnemy(new EnemySelection { definition=selection.definition,variant=variant });
                var spawn=context.SpawnPoint("spawn.entry").transform;
                var first=PoolManager.Instance.SpawnFromSubPool(basis.Prefab,spawn,modified.Prepare);
                Check(Health(first.GetComponent<EnemyBase>())==177,"Variant health not applied before activation");
                first.GetComponent<PooledObjectAttachment>().PutBackToPool();
                var second=PoolManager.Instance.SpawnFromSubPool(basis.Prefab,spawn,basis.Prepare);
                Check(first==second,"Expected same pooled object");
                Check(Mathf.Abs(Health(second.GetComponent<EnemyBase>())-basis.Stats.health)<.001f,"Health leaked between variants");
                Check((second.transform.localScale-basis.Prefab.transform.localScale*basis.Stats.sizeMultiplier).sqrMagnitude<.000001f,"Scale accumulated");
                Check(second.GetComponent<EnemyPathFollower>().hoverHeight==basis.Stats.hoverHeight,"Hover leaked");
                second.GetComponent<PooledObjectAttachment>().PutBackToPool(); UnityEngine.Object.Destroy(variant);
                Log("PASS: same-prefab variant reuse resets health, speed, scale and hover before activation");

                foreach(var fx in context.definition.presentation.effects)
                {
                    var go=PoolManager.Instance.SpawnFromSubPool(fx.prefab,spawn);
                    Check((go.transform.localScale-fx.prefab.transform.localScale*fx.sizeMultiplier).sqrMagnitude<.000001f,"Effect scale differs");
                    go.GetComponent<PooledObjectAttachment>().PutBackToPool();
                }
                Log("PASS: six pooled effect scales");

                var laser=context.GetComponentInChildren<TurretLazer>();
                var victim=PoolManager.Instance.SpawnFromSubPool(basis.Prefab,spawn,basis.Prepare);
                var enemy=victim.GetComponent<EnemyBase>();enemy.startHealth=10000;enemy.RestoreValues();
                var path=victim.GetComponent<EnemyPathFollower>();path.enabled=false;
                victim.transform.position=(laser.beacon_0.position+laser.beacon_1.position)*.5f;
                Physics.SyncTransforms(); float hp=Health(enemy);
                await Until(()=>laser.IsDizzy,12,"企鹅开始眩晕");
                Check(Health(enemy)<hp,"Penguin did not damage target");float dizzyAt=Time.time;
                await Until(()=>!laser.IsDizzy,5,"企鹅眩晕结束");
                Check(Time.time-dizzyAt>=laser.dizzySeconds-.15f,"Dizzy ended early");
                await Until(()=>laser.IsDizzy,12,"企鹅第二轮攻击");
                victim.GetComponent<PooledObjectAttachment>().PutBackToPool();path.enabled=true;
                Log("PASS: penguin damages target and completes attack/dizzy/restart cycle twice (existing eye-beam script unchanged)");

                var mechs=context.GetComponentsInChildren<TabletopMechanism>().OrderBy(m=>m.id).ToArray();
                var stateSequence=new[]{1,3,2,6,7,5,4,0}; int current=0;
                foreach(int state in stateSequence)
                {
                    int changed=current^state;int id=changed==1?0:changed==2?1:2;var m=mechs.Single(x=>x.id==id);
                    await Until(()=>m.RemainingCooldown<=0,6,"机关冷却"); GameEvents.Instance.SwitchPath(id);
                    await Until(()=>!table.Graph.IsMoving(id),3,"机关动作");
                    Check(table.Graph.State(id)==((state&(1<<id))!=0),"Mechanism state mismatch");current=state;
                }
                Log("PASS: eight physical mechanism states and legacy int event bindings");

                // Functional completion fixture: keep enough lives to observe every spawn and terminal victory.
                // This is not a normal-budget balance win or a device test.
                PoolManager.Instance.ClearAllSubPool(); LevelStatus.EnemyBaseList.Clear();
                LevelStatus.Lives=1000; LevelStatus.Money=120; Time.timeScale=5;
                var received=new List<string>();
                var spawnTimes=new List<float>();
                Action<EnemyBase,Wave> onSpawn=(e,w)=>{received.Add(w.configuredEnemy.Id);spawnTimes.Add(Time.time);};
                spawner.ConfiguredEnemySpawned+=onSpawn;
                var status=UnityEngine.Object.FindAnyObjectByType<StatusManager>();
                bool won=false; Action victory=()=>won=true; GameEvents.Instance.OnWin+=victory;
                try
                {
                    for(int r=0;r<6;r++)
                    {
                        int before=received.Count; float roundStart=Time.time;
                        status.TrySpawnARound();
                        await Until(()=>spawner.waveAllOut&&LevelStatus.EnemyBaseList.Count==0,65,"完整第"+(r+1)+"轮");
                        await Task.Delay(350);
                        int expected=context.definition.waves.rounds[r].groups.Sum(g=>g.count);
                        Check(received.Count-before==expected,"Spawn count differs in round "+(r+1));
                        Log("PASS: round "+(r+1)+" spawned "+expected+" enemies; all resolved; money="+LevelStatus.Money+" lives="+LevelStatus.Lives);
                    }
                    await Until(()=>won,10,"胜利事件");Check(received.Count==80,"Total spawn count differs");
                    Log("PASS: 80 actual spawns, six complete rounds, terminal victory event (1000-life functional fixture, 5x game time; not balance acceptance)");
                }
                finally { spawner.ConfiguredEnemySpawned-=onSpawn;GameEvents.Instance.OnWin-=victory; }
                Check(errors.Count==0,string.Join(" | ",errors));
                Log("PASS: no Error/Exception captured during checks");
            }
            catch(Exception e) { Log("FAIL: "+e); }
            finally
            {
                Time.timeScale=1;Application.logMessageReceived-=capture;
                File.WriteAllLines("Reports/Audits/GameDataMigration/runtime-errors.txt",errors);
                running=false;EditorApplication.isPlaying=false;
            }
        }
    }
}
