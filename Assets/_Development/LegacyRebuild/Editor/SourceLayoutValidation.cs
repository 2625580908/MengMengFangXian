using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
namespace CuteDefense.LegacyRebuild.Editor
{
    public static class SourceLayoutValidation
    {
        public static string Gaps(string name)
        {
            var s=EditorSceneManager.OpenScene(LegacyBuilder.Output+"/"+name+"_Rebuilt.unity",OpenSceneMode.Additive);
            try
            {
                var map=s.GetRootGameObjects().Select(g=>g.GetComponent<LegacyMap>()).First(x=>x);var rows=new List<object>();
                using(var nav=new LegacyNavigation(map))for(int mask=0;mask<(1<<map.controls.Length);mask++)
                {
                    map.SetMask(mask);nav.Build();var q=nav.Query(mask);if(q.complete||q.path.Length==0)continue;var end=q.path.Last();
                    var candidates=map.surfaces.Select(m=>{var b=m.GetComponent<Renderer>().bounds;var center=new Vector3(b.center.x,b.max.y,b.center.z);var pt=b.ClosestPoint(end);return new{m,center,pt};}).Where(x=>nav.TryClosest(x.center,.4f,out var p)&&!nav.Connected(end,p,out _)).OrderBy(x=>Vector3.Distance(end,x.pt)).Take(3).Select(x=>new{name=x.m.transform.parent.name,point=x.pt,center=x.center,distance=Vector3.Distance(end,x.pt)}).ToArray();rows.Add(new{mask,end,candidates});
                }
                var json=LegacyJson.Write(rows);File.WriteAllText(SourceLayoutBuilder.Docs+"/"+name+"/gaps.json",json);return name+": saved gaps";
            }finally{EditorSceneManager.CloseScene(s,true);}
        }
        public static string Run(string name)
        {
            string path=LegacyBuilder.Output+"/"+name+"_Rebuilt.unity";var old=SceneManager.GetActiveScene();var s=SceneManager.GetSceneByPath(path);bool opened=!s.isLoaded;if(opened)s=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
            try
            {
                var map=s.GetRootGameObjects().Select(g=>g.GetComponent<LegacyMap>()).First(x=>x);var states=new List<LegacyStateResult>();
                using(var nav=new LegacyNavigation(map))for(int mask=0;mask<(1<<map.controls.Length);mask++){map.SetMask(mask);nav.Build();states.Add(nav.Query(mask));}
                map.SetMask(0);string folder=SourceLayoutBuilder.Docs+"/"+name;
                LegacyScheduleResult schedule=states.Any(q=>q.complete)?new LegacyScheduleResult{reachable=true,initialMask=states.First(q=>q.complete).mask}:map.controls.Length<=5?LegacySchedule.Find(map):new LegacyScheduleResult{reachable=false,limitation="No static route; exhaustive switching search deferred for large source control graph"};
                File.WriteAllText(folder+"/schedule.json",LegacyJson.Write(schedule));map.SetMask(0);
                LegacyValidation.Capture(map,folder+"/overview.png",false);LegacyValidation.Capture(map,folder+"/top.png",true);
                CaptureSource(map,folder);
                var missed=map.towers.Select((t,i)=>new{t,i}).Where(x=>!states.Where(q=>q.complete).Any(q=>q.towerContact[x.i]>.05f)).Select(x=>x.t.source).ToArray();
                File.WriteAllText(folder+"/validation.json",LegacyJson.Write(new{scene=path,revision=map.revision,controls=map.controls,states,whiteCylinders=map.GetComponentsInChildren<MeshFilter>(true).Count(m=>m.name=="Outrigger island"&&m.sharedMesh),towersWithoutContact=missed,towerPlacements=map.towers.Select(t=>new{t.source,t.kind,t.position,t.beamEnd}),activeSeams=map.GetComponentsInChildren<Transform>().Count(t=>t.name.StartsWith("接缝修正")),motions=map.motions.Select(m=>new{m.source,m.kind,m.id,m.positionA,m.positionB}),sourceUnchanged=LegacyBuilder.Hash(map.sourceScene)}));
                return name+": routes="+states.Count(x=>x.complete)+"/"+states.Count+", schedule="+schedule.reachable+", missed towers="+missed.Length;
            }finally{if(opened)EditorSceneManager.CloseScene(s,true);if(old.IsValid()&&old.isLoaded)SceneManager.SetActiveScene(old);}
        }
        static void CaptureSource(LegacyMap map,string folder)
        {
            var s=SceneManager.GetSceneByPath(map.sourceScene);bool opened=!s.isLoaded;if(opened)s=EditorSceneManager.OpenScene(map.sourceScene,OpenSceneMode.Additive);
            var root=new GameObject("Source visual comparison");SceneManager.MoveGameObjectToScene(root,map.gameObject.scene);var ghost=root.AddComponent<LegacyMap>();
            try
            {
                var all=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();var frame=all.FirstOrDefault(t=>t.name=="TabletopRoot");float scale=1.25f/.56f;
                foreach(var f in all.Select(t=>t.GetComponent<MeshFilter>()).Where(m=>m&&m.sharedMesh&&m.gameObject.activeInHierarchy&&m.GetComponent<MeshRenderer>()&&m.GetComponent<MeshRenderer>().enabled))
                {
                    string path=f.transform.name;for(var p=f.transform.parent;p;p=p.parent)path=p.name+"/"+path;
                    if(!path.Contains("Environment")&&!path.Contains("Turrets")&&!path.Contains("TurretBase"))continue;
                    var g=new GameObject(f.name);g.transform.SetParent(root.transform);var mesh=UnityEngine.Object.Instantiate(f.sharedMesh);mesh.vertices=mesh.vertices.Select(v=>map.revision>=5?f.transform.TransformPoint(v):(frame?frame.InverseTransformPoint(f.transform.TransformPoint(v)):f.transform.TransformPoint(v))*scale).ToArray();mesh.RecalculateBounds();mesh.RecalculateNormals();g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterials=f.GetComponent<MeshRenderer>().sharedMaterials;
                }
                ghost.bounds=map.bounds;var cg=new GameObject("Comparison camera");cg.transform.SetParent(root.transform);ghost.view=cg.AddComponent<Camera>();ghost.view.CopyFrom(map.view);
                LegacyValidation.Capture(ghost,folder+"/source.png",false);LegacyValidation.Capture(ghost,folder+"/source-top.png",true);
            }
            finally{foreach(var f in root.GetComponentsInChildren<MeshFilter>())UnityEngine.Object.DestroyImmediate(f.sharedMesh);UnityEngine.Object.DestroyImmediate(root);if(opened)EditorSceneManager.CloseScene(s,true);}
        }
        public static string Runtime(string name)
        {
            string path=LegacyBuilder.Output+"/"+name+"_Rebuilt.unity";var old=SceneManager.GetActiveScene();var s=SceneManager.GetSceneByPath(path);bool opened=!s.isLoaded;if(opened)s=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
            GameObject testRoot=null;
            try
            {
                var sourceMap=s.GetRootGameObjects().Select(g=>g.GetComponent<LegacyMap>()).First(x=>x);testRoot=UnityEngine.Object.Instantiate(sourceMap.gameObject);testRoot.name="Temporary runtime validation";SceneManager.MoveGameObjectToScene(testRoot,s);
                var map=testRoot.GetComponent<LegacyMap>();map.SetMask(0);var v=map.GetComponent<LegacyViewer>();v.Initialize();int toggles=0,deckSamples=0;var failures=new List<string>();
                foreach(int id in map.controls)
                {
                    int bit=Array.IndexOf(map.controls,id);v.SetControl(id);v.SetControl(id);v.Advance(.5f);Physics.SyncTransforms();if(!v.Moving)failures.Add("Missing motion "+id);
                    foreach(var m in map.motions.Where(m=>m.id==id&&m.kind!="portal"&&m.kind!="beam-endpoint"))foreach(var mf in map.surfaces.Where(f=>f.transform.IsChildOf(m.body)))
                    {var b=mf.GetComponent<Renderer>().bounds;var c=mf.GetComponent<MeshCollider>();if(c.Raycast(new Ray(new Vector3(b.center.x,b.max.y+1,b.center.z),Vector3.down),out var hit,b.size.y+2)){if(!v.IsStandingOn(m,hit.point+Vector3.up*.2f))failures.Add("Deck detection "+m.source);deckSamples++;}else failures.Add("No mid-motion deck sample "+m.source);}
                    v.Advance(.5f);if(v.Mask!=(1<<bit))failures.Add("Duplicate click "+id);v.SetControl(id);if(v.Moving)failures.Add("Cooldown "+id);v.Advance(2.1f);v.SetControl(id);v.Advance(1);v.Advance(2.1f);toggles+=2;
                    foreach(var m in map.motions)if(Vector3.Distance(m.body.localPosition,m.positionA)>.001f||Quaternion.Angle(m.body.localRotation,m.rotationA)>.01f)failures.Add("Roundtrip "+m.source);
                }
                int witness=-1;using(var nav=new LegacyNavigation(map))for(int mask=0;mask<(1<<map.controls.Length);mask++){map.SetMask(mask);nav.Build();if(nav.Query(mask).complete){witness=mask;break;}}map.SetMask(0);
                if(witness>=0)
                {
                    for(int bit=0;bit<map.controls.Length;bit++)if((witness&(1<<bit))!=0){v.SetControl(map.controls[bit]);v.Advance(1);v.Advance(3.1f);}
                    v.RunProbe();for(int i=0;i<60000&&v.ProbeRunning;i++)v.Advance(.02f);if(v.CompletedTrips!=1)failures.Add("Probe failed to finish");
                }
                else failures.Add("No complete route: entrance-to-exit traversal not passed");
                map.SetMask(0);File.WriteAllText(SourceLayoutBuilder.Docs+"/"+name+"/runtime.json",LegacyJson.Write(new{roundtripToggles=toggles,deckSamples,witnessMask=witness,trips=v.CompletedTrips,failures,mode="Editor deterministic viewer simulation; no crowd combat"}));return name+": toggles="+toggles+", deck checks="+deckSamples+", trips="+v.CompletedTrips+", failures="+failures.Count;
            }finally{if(testRoot)UnityEngine.Object.DestroyImmediate(testRoot);if(opened)EditorSceneManager.CloseScene(s,true);if(old.IsValid()&&old.isLoaded)SceneManager.SetActiveScene(old);}
        }
    }
}
