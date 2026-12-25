using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
namespace CuteDefense.LegacyRebuild.Editor
{
    public static class LegacyDiagnostics
    {
        public static string Run(string path)
        {
            var old=SceneManager.GetActiveScene();var s=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
            try
            {
                var map=s.GetRootGameObjects().Select(g=>g.GetComponent<LegacyMap>()).First(x=>x);var folder=LegacyBuilder.Docs+"/"+Path.GetFileNameWithoutExtension(map.sourceScene);
                var anchors=new List<object>();
                foreach(var pair in new[]{Tuple.Create("entry",map.entry),Tuple.Create("finish",map.finish)})
                {
                    var near=map.surfaces.Select(mf=>{var b=mf.sharedMesh.bounds;var q=mf.transform.InverseTransformPoint(pair.Item2);q=new Vector3(Mathf.Clamp(q.x,b.min.x,b.max.x),0,Mathf.Clamp(q.z,b.min.z,b.max.z));return new{surface=mf.transform.parent.name,point=mf.transform.TransformPoint(q)};}).OrderBy(x=>Vector3.Distance(x.point,pair.Item2)).First();
                    anchors.Add(new{anchor=pair.Item1,position=pair.Item2,near.surface,near.point,distance=Vector3.Distance(near.point,pair.Item2)/map.units,offset=(near.point-pair.Item2)/map.units});
                }
                var blocked=new List<object>();using(var nav=new LegacyNavigation(map,true))for(int mask=0;mask<(1<<map.controls.Length);mask++)
                {
                    map.SetMask(mask);nav.Build();var q=nav.Query(mask);if(q.complete||q.path.Length==0)continue;var end=q.path.Last();
                    var candidates=map.surfaces.Select(mf=>{var b=mf.sharedMesh.bounds;var center=mf.transform.TransformPoint(new Vector3(b.center.x,0,b.center.z));bool ok=nav.TryClosest(center,.3f*map.units,out var p);return new{mf,p,ok};}).Where(x=>x.ok&&!nav.Connected(end,x.p,out _)).Select(x=>{var b=x.mf.sharedMesh.bounds;var local=x.mf.transform.InverseTransformPoint(end);local=new Vector3(Mathf.Clamp(local.x,b.min.x,b.max.x),0,Mathf.Clamp(local.z,b.min.z,b.max.z));return new{surface=x.mf.transform.parent.name,point=x.mf.transform.TransformPoint(local)};}).OrderBy(x=>Vector3.Distance(end,x.point)).Take(1).ToArray();
                    blocked.Add(new{mask,routeEnd=end,nearestDisconnectedSurface=candidates});
                }map.SetMask(0);
                File.WriteAllText(folder+"/diagnostics.json",LegacyJson.Write(new{anchors,blocked,zeroTravel=map.motions.Where(m=>m.kind!="portal"&&Vector3.Distance(m.positionA,m.positionB)<.001f&&Quaternion.Angle(m.rotationA,m.rotationB)<.01f).Select(m=>new{m.source,m.id}),limits="Nearest disconnected surface is a diagnosis candidate, not automatic permission to bridge or reroute"}));
                return Path.GetFileName(path)+": diagnostics saved";
            }finally{EditorSceneManager.CloseScene(s,true);if(old.IsValid()&&old.isLoaded)SceneManager.SetActiveScene(old);}
        }
        public static string Presentation(string path)
        {
            var old=SceneManager.GetActiveScene();var s=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
            try
            {
                var map=s.GetRootGameObjects().Select(g=>g.GetComponent<LegacyMap>()).First(x=>x);
                foreach(var r in map.GetComponentsInChildren<Renderer>())map.bounds.Encapsulate(r.bounds);
                if(!map.transform.Find("Review daylight")){var g=new GameObject("Review daylight");g.transform.SetParent(map.transform,false);g.transform.rotation=Quaternion.Euler(50,-35,0);var light=g.AddComponent<Light>();light.type=LightType.Directional;light.intensity=.9f;}
                // Reserve the viewer panel, keeping the map in the remaining viewport.
                map.view.rect=new Rect(.19f,0,.81f,1);
                EditorSceneManager.SaveScene(s,path);return Path.GetFileName(path)+": review lighting ready";
            }finally{EditorSceneManager.CloseScene(s,true);if(old.IsValid()&&old.isLoaded)SceneManager.SetActiveScene(old);}
        }
        public static string Smoke(string path)
        {
            var old=SceneManager.GetActiveScene();var s=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
            try
            {
                var map=s.GetRootGameObjects().Select(g=>g.GetComponent<LegacyMap>()).First(x=>x);var viewer=map.GetComponent<LegacyViewer>();viewer.Initialize();int toggles=0;
                foreach(int id in map.controls)
                {
                    int index=Array.IndexOf(map.controls,id);viewer.SetControl(id);viewer.SetControl(id);viewer.Advance(.5f);if(!viewer.Moving)throw new Exception("No intermediate motion");viewer.Advance(.5f);if(viewer.Mask!=(1<<index))throw new Exception("Double-click changed mask");
                    viewer.SetControl(id);if(viewer.Moving)throw new Exception("Cooldown bypass");viewer.Advance(2.1f);viewer.SetControl(id);viewer.Advance(1);if(viewer.Mask!=0)throw new Exception("Roundtrip mismatch");viewer.Advance(2.1f);toggles+=2;
                }
                viewer.SetSourceSettings(true);bool complete=viewer.Route.complete;if(complete){viewer.RunProbe();for(int i=0;i<20000;i++)viewer.Advance(.02f);if(viewer.CompletedTrips!=1)throw new Exception("Probe did not finish");}
                string report="Viewer engine smoke: toggles="+toggles+", duplicate click rejected, cooldown enforced, transforms roundtrip, default source-settings complete="+complete+", trips="+viewer.CompletedTrips;
                File.WriteAllText(LegacyBuilder.Docs+"/"+Path.GetFileNameWithoutExtension(map.sourceScene)+"/viewer-smoke.txt",report);return Path.GetFileName(path)+": "+report;
            }finally{EditorSceneManager.CloseScene(s,true);if(old.IsValid()&&old.isLoaded)SceneManager.SetActiveScene(old);}
        }
    }
}
