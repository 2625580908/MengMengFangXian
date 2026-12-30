using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CuteDefense.EditorChapter1
{
    // Explicit module checks, not scene generation or Play Mode/device acceptance.
    public static class Chapter1OriginalRouteChecks
    {
        const string Source = "Assets/_Game/Scenes/PlayableLevels/Level_4.unity";
        static int checks;
        static readonly List<EnemyPathFollower> enemies = new List<EnemyPathFollower>();
        static TabletopLevel table;
        static void Check(bool ok,string message) { if (!ok) throw new InvalidOperationException("[MVP-SCENE-03] " + message); checks++; }
        static EnemyPathFollower Enemy(int road,float radius=.2f,int units=1)
        {
            var go = new GameObject("Original route fixture enemy"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,table.gameObject.scene);
            go.transform.SetParent(table.transform,false);
            var enemy = go.AddComponent<EnemyBase>(); enemy.speed = 1; enemy.bodyRadius = radius; enemy.capacityUnits = units; enemy.RestoreValues();
            var follower = go.AddComponent<EnemyPathFollower>(); follower.ResetPath(); follower.TeleportTo(road); follower.speed = 1; enemies.Add(follower); return follower;
        }
        static void Remove(EnemyPathFollower follower)
        {
            if (follower == null) return;
            typeof(EnemyPathFollower).GetMethod("OnDisable",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(follower,null);
            Object.DestroyImmediate(follower.gameObject);
        }
        static void Clear() { foreach (var enemy in enemies) Remove(enemy); enemies.Clear(); }
        public static void Run()
        {
            Check(!Application.isPlaying,"Run explicitly in edit mode"); checks = 0;
            var previous = TabletopLevel.Instance;
            var singleton = typeof(TabletopLevel).GetProperty("Instance",BindingFlags.Static|BindingFlags.Public);
            try
            {
                for (int level = 2; level <= 5; level++)
                {
                    var scene = EditorSceneManager.OpenPreviewScene(Source);
                    try
                    {
                        table = scene.GetRootGameObjects().Single(x => x.name == "TabletopRoot").GetComponent<TabletopLevel>();
                        singleton.SetValue(null,table);
                        var gateBefore = table.GetComponentsInChildren<Renderer>(true).Where(Chapter1OriginalRouteBuilder.IsBossEntryClearancePart)
                            .Select(r => new { renderer=r, position=table.Graph.transform.InverseTransformPoint(r.transform.position), mesh=r.GetComponent<MeshFilter>().sharedMesh, materials=r.sharedMaterials }).ToArray();
                        var mechanisms = Chapter1OriginalRouteBuilder.Configure(table,level);
                        Check(gateBefore.Length==2,"Exact blue gate renderer identities found");
                        foreach(var part in gateBefore)
                        {
                            Vector3 expected = part.position + (level==5 ? Chapter1OriginalRouteBuilder.BossEntryClearanceDelta : Vector3.zero);
                            Check(Vector3.Distance(table.Graph.transform.InverseTransformPoint(part.renderer.transform.position),expected)<.00001f &&
                                part.renderer.GetComponent<MeshFilter>().sharedMesh==part.mesh && part.renderer.sharedMaterials.SequenceEqual(part.materials),
                                "Only approved L5 blue pier/capital translation; original mesh and material references preserved");
                        }
                        foreach (var mechanism in mechanisms) mechanism.InitializeChapterOne(table.Graph);
                        Chapter1OriginalRouteBuilder.ValidateConnections(table,false);
                        Chapter1OriginalRouteBuilder.ValidateConnections(table,true);
                        Check(mechanisms[0].id == 2 && mechanisms.Length == (level == 3 ? 2 : 1),"Only current M1/M5 controls remain");
                        Check(table.Graph.roads[Chapter1OriginalRouteBuilder.SharedLanding].next.SequenceEqual(new[] { Chapter1OriginalRouteBuilder.LowerRamp }),"One canonical shared landing/lower route");
                        Check(table.transform.localScale == Vector3.one*.064f,"Original scale preserved");
                        Check(table.Graph.roads[Chapter1OriginalRouteBuilder.LowerRamp].points.First().local.y > table.Graph.roads[Chapter1OriginalRouteBuilder.LowerRamp].points.Last().local.y,"Original lower slope remains descending");
                        SweepBypass(mechanisms[0],level == 5 ? .65f : .3f,level == 5 ? .99f : .44f);
                        if (level == 2) CheckM1(mechanisms[0]);
                        if (level == 3) CheckM5(mechanisms.Single(x => x.id == 5));
                        if (level == 5)
                        {
                            CheckWideSurface(Chapter1OriginalRouteBuilder.Bridge,"L5_rotating_bridge");
                            Check(mechanisms[0].TryActivate(100),"Empty boss bridge starts real turn"); mechanisms[0].TickChapterOne(100.6f);
                            CheckWideSurface(Chapter1OriginalRouteBuilder.Bridge,"L5_rotating_bridge");
                            foreach (int road in new[] {2,3,4,5,6,7,8,9,11}) CheckWideSurface(road,"L5_road_"+road);
                            CheckWideSurface(Chapter1OriginalRouteBuilder.Inlet,"L5_fixed_inlet");
                            int retired = table.GetComponentsInChildren<MeshRenderer>(true).Count(r => !r.enabled && (r.name == "Brass rail" || r.name == "Brass flush edge"));
                            Check(retired > 0,"Narrow original inner rail renderers actually retired");
                            var intrusions = Chapter1OriginalRouteBuilder.FindObstacleIntrusions(table,level);
                            SaveObstacleReport(table,level,intrusions,true);
                            Check(!intrusions.Any(x=>x.Contains("/ForestCourt_EntryGateTower/")),"Both original M1 poses and fixed inlet clear the adjusted blue gate");
                            Debug.Log("[MVP-SCENE-03] module obstacle report saved. Post-tower full clearance still requires ValidateCurrentBossClearance.");
                        }
                    }
                    finally { Clear(); EditorSceneManager.ClosePreviewScene(scene); table = null; singleton.SetValue(null,previous); }
                }
                Debug.Log("[MVP-SCENE-03] original route module PASS " + checks + " assertions; boss obstacle clearance and Play Mode still require independent acceptance.");
            }
            finally { singleton.SetValue(null,previous); }
        }
        // Uses the saved original-layout chapter graphs; never calls a builder or saves scenes/assets.
        public static void RunMergeChecks()
        {
            Check(!Application.isPlaying,"Run merge regression in edit mode"); checks=0;
            var previous=TabletopLevel.Instance;
            var singleton=typeof(TabletopLevel).GetProperty("Instance",BindingFlags.Static|BindingFlags.Public);
            try
            {
                foreach(int level in new[]{2,3})
                {
                    var scene=EditorSceneManager.OpenPreviewScene("Assets/_Game/Scenes/PlayableLevels/Chapter1_"+level+".unity");
                    try
                    {
                        table=scene.GetRootGameObjects().Single(x=>x.name=="TabletopRoot").GetComponent<TabletopLevel>();
                        singleton.SetValue(null,table);
                        foreach(var mechanism in table.GetComponentsInChildren<TabletopMechanism>(true)) mechanism.InitializeChapterOne(table.Graph);
                        Check(table.Graph.roads[2].next.Contains(3) && table.Graph.roads[10].next.Contains(3),"Actual saved west merge topology");
                        if(level==2)
                        {
                            ReproduceSweepOnlyJam(1,1); ReproduceSweepOnlyJam(1,1.4f);
                            CheckMerge(2,10,3,1,1,.02f,false);
                            CheckMerge(2,10,3,1,1,.02f,true);
                            CheckMerge(2,10,3,1,1.4f,.02f,false);
                            CheckMerge(2,10,3,1.4f,.7f,.07f,true);
                            CheckMerge(6,11,7,1,.7f,.03f,false);
                            CheckMergeCleanup(false); CheckMergeCleanup(true);
                        }
                        else CheckMerge(13,15,14,1,1.4f,.02f,false);
                    }
                    finally { Clear(); EditorSceneManager.ClosePreviewScene(scene); table=null; singleton.SetValue(null,previous); }
                }
                Debug.Log("[MVP-SCENE-03] saved-graph merge regression PASS "+checks+" assertions: sweep-only reproduction, same/different speeds, reversed update order, all shared merges and lifecycle cleanup. Full Play still required.");
            }
            finally { singleton.SetValue(null,previous); }
        }
        static void SetDistance(EnemyPathFollower enemy,float distance)
        {
            typeof(EnemyPathFollower).GetField("<Distance>k__BackingField",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(enemy,distance);
            enemy.transform.position=table.Graph.Sample(enemy.RoadIndex,distance);
        }
        static EnemyPathFollower Stage(int road,float speed)
        {
            EnemyPathFollower enemy;
            if(road==Chapter1OriginalRouteBuilder.M5Holding)
            {
                var gate=table.GetComponentsInChildren<TabletopMechanism>(true).Single(m=>m.id==5);
                typeof(TabletopMechanism).GetMethod("OnDisable",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(gate,null);
                enemy=Enemy(Chapter1OriginalRouteBuilder.East,.18f);
                enemy.Advance(100,0); Check(enemy.RoadIndex==road,"Stage actual M5 admission before merge test");
                Check(gate.TryActivate(.2f),"Stage M5 release for physical merge regression");
            }
            else enemy=Enemy(road,.18f);
            enemy.speed=speed; SetDistance(enemy,table.Graph.Length(road)-speed); return enemy;
        }
        static float Gap(EnemyPathFollower a,EnemyPathFollower b)=>Vector3.Distance(table.Graph.Sample(a.RoadIndex,a.Distance),table.Graph.Sample(b.RoadIndex,b.Distance))/TabletopLevel.UnitScale;
        static string TrafficSnapshot(EnemyPathFollower enemy)
        {
            if(enemy==null) return "destroyed";
            return "road="+enemy.RoadIndex+" distance="+enemy.Distance.ToString("F6")+" remaining="+(table.Graph.Length(enemy.RoadIndex)-enemy.Distance).ToString("F6")+
                " waiting="+enemy.Waiting+" paused="+enemy.Paused+" controlled="+enemy.GetComponent<EnemyBase>().IsCrowdControlled+
                " surface="+enemy.SurfaceLocalPosition.ToString("F6")+" world="+enemy.transform.position.ToString("F6");
        }
        static void ReproduceSweepOnlyJam(float speedA,float speedB)
        {
            var a=Stage(2,speedA); var b=Stage(10,speedB);
            var sweep=typeof(TabletopRouteGraph).GetMethod("SweepAdvance",BindingFlags.NonPublic|BindingFlags.Instance);
            for(int i=0;i<200;i++)
            {
                foreach(var enemy in new[]{a,b})
                {
                    float moved=(float)sweep.Invoke(table.Graph,new object[]{enemy,enemy.speed*.02f});
                    SetDistance(enemy,enemy.Distance+moved);
                }
            }
            Check(table.Graph.Length(2)-a.Distance>.05f && table.Graph.Length(10)-b.Distance>.05f && Mathf.Abs(Gap(a,b)-.41f)<.0001f,
                "Actual road2/10 sweep-only reproduction: two front bodies jam before WestJoin");
            Debug.Log("[MVP-SCENE-03] reproduced pre-arbitration merge jam: speeds "+speedA+"/"+speedB+" remaining "+(table.Graph.Length(2)-a.Distance)+"/"+(table.Graph.Length(10)-b.Distance));
            Clear();
        }
        static void CheckMerge(int roadA,int roadB,int shared,float speedA,float speedB,float step,bool reversed)
        {
            var a=Stage(roadA,speedA); var b=Stage(roadB,speedB);
            float preview=a.RemainingDistance+b.RemainingDistance;
            Check(!float.IsNaN(preview) && table.Graph.JunctionOwnerCount==0,"Route previews allocate no junction pass");
            bool clearA=false,clearB=false; float minimum=Gap(a,b);
            for(int frame=0;frame<600 && (!clearA || !clearB);frame++)
            {
                foreach(var enemy in reversed?new[]{b,a}:new[]{a,b})
                {
                    enemy.Advance(step,200+frame*step); minimum=Mathf.Min(minimum,Gap(a,b));
                    if(enemy.RoadIndex==shared && enemy.Distance>=1) enemy.Paused=true;
                }
                clearA|=a.RoadIndex==shared && a.Distance>=.41001f;
                clearB|=b.RoadIndex==shared && b.Distance>=.41001f;
            }
            string state="\nA: "+TrafficSnapshot(a)+"\nB: "+TrafficSnapshot(b)+"\npasses: "+table.Graph.DescribeJunctions();
            Check(minimum>=.40999f,"Every intermediate merge step keeps radius sum plus .05LU"+state);
            Check(clearA && clearB && table.Graph.JunctionOwnerCount==0,"Both front bodies clear shared merge without deadlock or stale ownership: "+roadA+"/"+roadB+"→"+shared+state);
            Debug.Log("[MVP-SCENE-03] merge PASS "+roadA+"/"+roadB+"→"+shared+" speeds="+speedA+"/"+speedB+" step="+step+" reversed="+reversed+" minGap="+minimum.ToString("F6"));
            Clear();
        }
        static void CheckMergeCleanup(bool disable)
        {
            var a=Stage(2,1); var b=Stage(10,1); a.Advance(.7f,300); b.Advance(.7f,300);
            Check(table.Graph.JunctionOwnerCount==1,"One committed front owns the conflict zone");
            if(disable) Remove(a);
            else { a.GetComponent<EnemyBase>().isdead=true; a.Advance(0,301); }
            Check(table.Graph.JunctionOwnerCount==0,"Death/disable releases junction ownership immediately");
            b.Advance(1,302); Check(b.RoadIndex==3,"Waiting front proceeds after owner cleanup"); Clear();
        }
        static void CheckM1(TabletopMechanism m1)
        {
            var a = Enemy(0); a.Advance(1,0);
            Check(a.RoadIndex == Chapter1OriginalRouteBuilder.Inlet && m1.ReservedUnits == 1 && m1.OccupiedUnits == 0,"Only committed fixed-throat traversal reserves M1");
            Check(!m1.TryActivate(.1f) && m1.LastOperationRejection == MechanismRejection.Occupied,"Reservation prevents bridge turn without consuming cooldown");
            a.Advance(2,.2f); Check(a.RoadIndex == 1 && m1.ReservedUnits == 0 && m1.OccupiedUnits == 1,"Actual bridge entry converts reservation once");
            a.Advance(3,.3f); Check(a.RoadIndex == 2 && m1.OccupiedUnits == 1,"West exit keeps geometric rear clearance");
            a.Advance(.6f,.9f); Check(m1.OccupiedUnits == 0,"Rear clears real bridge width"); Clear();
            var pivot = m1.transform.position;
            var inletEnd = table.Graph.roads[Chapter1OriginalRouteBuilder.Inlet].points.Last().World;
            Check(m1.TryActivate(1),"Empty M1 begins actual turn"); m1.TickChapterOne(1.3f);
            Check(Vector3.Distance(m1.transform.position,pivot)<.000001f && Vector3.Distance(table.Graph.roads[12].points.Last().World,inletEnd)<.000001f,"Pivot and fixed inlet stay still during turn");
            a = Enemy(0); a.Advance(1,1.3f); Check(a.RoadIndex == 10 && m1.ReservedUnits == 0,"Moving arrivals commit visible A bypass without reservation"); Clear();
            m1.TickChapterOne(1.6f);
            Check(Vector3.Distance(table.Graph.roads[1].points.Last().World,table.Graph.roads[4].points[0].World)<.00001f,"Real 90-degree bridge reaches original B docking");
            a = Enemy(0); a.Advance(1,2); Check(a.RoadIndex == 10,"Cooldown arrival bypasses"); Clear();
            a = Enemy(0); a.Advance(1,6); Check(m1.ReservedUnits == 1,"Ready inlet reserves");
            a.GetComponent<EnemyBase>().isdead = true; a.Advance(0,6.1f); Check(m1.ReservedUnits == 0,"Death frees inlet reservation"); Clear();
            a = Enemy(0); a.Advance(1,6.2f); Remove(a); Check(m1.ReservedUnits == 0,"Disable callback frees inlet reservation"); Clear();
            a = Enemy(0,.65f,6); a.Advance(1,7); a.Advance(2,7.1f);
            var b = Enemy(0); b.Advance(3,7.2f); Check(m1.OccupiedUnits == 6 && b.RoadIndex == 10,"Six-unit boss occupies bridge and next arrival bypasses"); Clear();
        }
        static void CheckM5(TabletopMechanism m5)
        {
            var group = new List<EnemyPathFollower>();
            for (int i = 0; i < 4; i++)
            {
                var a = Enemy(Chapter1OriginalRouteBuilder.East); a.Advance(100,i*.3f); a.Advance(2,i*.3f+.05f); group.Add(a);
            }
            Check(m5.OccupiedUnits == 4 && Mathf.Abs(m5.HoldDeadline-2)<.0001f,"Four real holding entrants retain first absolute deadline");
            for (int i=1;i<4;i++) Check(Vector3.Distance(group[i-1].transform.position,group[i].transform.position)/TabletopLevel.UnitScale>=.44999f,"Real holding queue keeps body gaps");
            var overflow = Enemy(Chapter1OriginalRouteBuilder.East); overflow.Advance(100,1.1f);
            Check(overflow.RoadIndex == Chapter1OriginalRouteBuilder.M5Bypass && m5.OccupiedUnits == 4,"Full gate arrival uses actual outer bypass");
            Check(m5.TryActivate(1.2f),"Manual early release accepted");
            float cooldownStart = -1;
            for (int frame=0;frame<100 && cooldownStart<0;frame++)
            {
                float now=1.2f+frame*.05f;
                foreach(var enemy in group) enemy.Advance(.05f,now);
                if(m5.OccupiedUnits==0) cooldownStart=now;
            }
            Check(cooldownStart>=0 && Mathf.Abs(m5.ChapterState.CooldownUntil-cooldownStart-8)<.0001f,"Real queue drains before eight-second cooldown starts"); Clear();
        }
        static void SweepBypass(TabletopMechanism m1,float radius,float halfEnvelope)
        {
            var graph=table.Graph; Quaternion original=m1.transform.localRotation; float minimum=float.PositiveInfinity;
            try
            {
                for(int angle=0;angle<=90;angle+=3)
                {
                    m1.transform.localRotation=original*Quaternion.AngleAxis(-angle,Vector3.up);
                    var bypass=graph.roads[10].points; var bridge=graph.roads[1].points;
                    for(int segment=1;segment<bypass.Length;segment++)
                    {
                        int count=Mathf.CeilToInt(Vector3.Distance(bypass[segment-1].World,bypass[segment].World)/(TabletopLevel.UnitScale*.05f));
                        for(int sample=0;sample<=count;sample++)
                        {
                            var p=Vector3.Lerp(bypass[segment-1].World,bypass[segment].World,(float)sample/count);
                            for(int j=1;j<bridge.Length;j++)
                            {
                                var a=bridge[j-1].World; var d=bridge[j].World-a;
                                float t=d.sqrMagnitude>0?Mathf.Clamp01(Vector3.Dot(p-a,d)/d.sqrMagnitude):0;
                                minimum=Mathf.Min(minimum,Vector3.Distance(p,a+d*t)/TabletopLevel.UnitScale);
                            }
                        }
                    }
                }
                Check(minimum>=radius+halfEnvelope+.05f,"Visible bypass clears entire moving bridge envelope, including body radius");
            }
            finally { m1.transform.localRotation=original; }
        }
        static void CheckWideSurface(int road,string meshName)
        {
            var filter=table.GetComponentsInChildren<MeshFilter>(true).Single(x=>x.name==meshName);
            var collider=filter.gameObject.AddComponent<MeshCollider>(); collider.sharedMesh=filter.sharedMesh;
            try
            {
                Physics.SyncTransforms(); var points=table.Graph.roads[road].points;
                for(int i=1;i<points.Length;i++)
                {
                    var a=points[i-1].World; var b=points[i].World; var side=Vector3.Cross(table.transform.up,b-a).normalized;
                    if(side.sqrMagnitude==0) continue;
                    foreach(float sign in new[]{-1f,1f})
                    {
                        var edge=(a+b)*.5f+side*(.699f*TabletopLevel.UnitScale*sign);
                        Check(collider.Raycast(new Ray(edge+table.transform.up*TabletopLevel.UnitScale,-table.transform.up),out var hit,TabletopLevel.UnitScale*2),"Actual 1.4LU mesh shoulder supports both outer edges on road "+road);
                    }
                }
            }
            finally { Object.DestroyImmediate(collider); }
        }
        [Serializable] sealed class ObstacleReport
        {
            public string scene, scope;
            public int level;
            public float bodyRadius, requiredDistance, hoverHeight=.3f, sampleStep=.05f;
            public bool bothM1Poses=true, conservativeBounds=true;
            public Vector3 blueGateDeltaArt;
            public string[] gateParts, retiredInnerRails, intrusions;
        }
        public static string[] WriteObstacleReport(TabletopLevel current,int level)
        {
            var intrusions=Chapter1OriginalRouteBuilder.FindObstacleIntrusions(current,level);
            SaveObstacleReport(current,level,intrusions,false); return intrusions;
        }
        static void SaveObstacleReport(TabletopLevel current,int level,string[] intrusions,bool moduleFixture)
        {
            var radius=level==5?.65f:level==3?.22f:.3f;
            var report=new ObstacleReport {
                scene=current.gameObject.scene.path, level=level, bodyRadius=radius, requiredDistance=radius+.05f,
                scope=moduleFixture ? "Original-layout module fixture before chapter tower placement; not final scene clearance" : "Generated layout after caller tower placement; visible pillar/crown/seat/tree bounds; hits require geometric review",
                blueGateDeltaArt=level==5?Chapter1OriginalRouteBuilder.BossEntryClearanceDelta:Vector3.zero,
                gateParts=current.GetComponentsInChildren<Renderer>(true).Where(Chapter1OriginalRouteBuilder.IsBossEntryClearancePart).Select(r=> {
                    AssetDatabaseIdentity(r,out string identity);
                    return PathOf(r.transform)+" :: "+identity+" :: art="+current.Graph.transform.InverseTransformPoint(r.transform.position).ToString("F6");
                }).ToArray(),
                retiredInnerRails=current.GetComponentsInChildren<MeshRenderer>(true).Where(r=>!r.enabled && (r.name=="Brass rail" || r.name=="Brass flush edge")).Select(r=>PathOf(r.transform)).ToArray(),
                intrusions=intrusions
            };
            string directory=Path.GetFullPath(Path.Combine(Application.dataPath,"../../SetupEvidence/chapter1-remaining-scenes-20261022"));
            Directory.CreateDirectory(directory);
            string path=Path.Combine(directory,(moduleFixture?"original-route-module-obstacles-L":"original-route-obstacles-L")+level+".json");
            File.WriteAllText(path,JsonUtility.ToJson(report,true));
            Debug.Log("[MVP-SCENE-03] obstacle report "+path+" :: "+intrusions.Length+" candidate intrusions");
        }
        static void AssetDatabaseIdentity(Renderer renderer,out string identity)
        {
            var mesh=renderer.GetComponent<MeshFilter>().sharedMesh;
            UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh,out string guid,out long id); identity=guid+"/"+id;
        }
        static string PathOf(Transform t)=>t.parent==null?t.name:PathOf(t.parent)+"/"+t.name;
        public static void ValidateCurrentBossClearance()
        {
            var current=Object.FindAnyObjectByType<TabletopLevel>();
            Check(current!=null,"Open generated original-layout 1-5 after route/tower configuration");
            var intrusions=WriteObstacleReport(current,5);
            Check(intrusions.Length==0,"Boss geometry intrusions remain:\n"+string.Join("\n",intrusions));
        }
    }
}
