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
    public static class CatalogRuntimeValidation
    {
        static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
        public static string Run(string name)
        {
            var old=SceneManager.GetActiveScene();var s=EditorSceneManager.OpenScene(LegacyBuilder.Output+"/"+name+"_Rebuilt.unity",OpenSceneMode.Additive);
            try
            {
                var map=s.GetRootGameObjects().Select(g=>g.GetComponent<LegacyMap>()).First(x=>x);var v=map.GetComponent<LegacyViewer>();v.Initialize();int toggles=0;var carried=new List<object>();
                foreach(int id in map.controls)
                {
                    int index=Array.IndexOf(map.controls,id);v.SetControl(id);v.SetControl(id);v.Advance(.5f);Check(v.Moving,"Missing intermediate motion");v.Advance(.5f);Check(v.Mask==(1<<index),"Duplicate click changed state");
                    v.SetControl(id);Check(!v.Moving,"Cooldown bypass");v.Advance(2.1f);v.SetControl(id);v.Advance(1);Check(v.Mask==0,"Roundtrip mask mismatch");v.Advance(2.1f);toggles+=2;
                    foreach(var m in map.motions)Check(Vector3.Distance(m.body.localPosition,m.positionA)<.001f&&Quaternion.Angle(m.body.localRotation,m.rotationA)<.01f,"Roundtrip transform mismatch");
                }
                Check(v.Route.complete,"Default strict route incomplete");v.RunProbe();FinishTrip(v);
                foreach(var m in map.motions.Where(x=>x.kind!="portal"&&x.kind!="beam-endpoint"))
                {
                    v.SetSourceSettings(false);v.RunProbe();bool found=false;Vector3 local=Vector3.zero;
                    for(int step=0;step<10000&&v.ProbeRunning;step++)
                    {
                        v.Advance(.02f);local=m.body.InverseTransformPoint(v.ProbePosition);
                        var target=m.body.parent.TransformPoint(m.positionB+m.rotationB*Vector3.Scale(local,m.body.localScale));
                        if(v.IsStandingOn(m,v.ProbePosition)&&Vector3.Distance(target,v.ProbePosition)>.5f){found=true;break;}
                    }
                    Check(found,"No moving-deck contact: "+m.source);
                    Check(!v.IsStandingOn(m,v.ProbePosition+Vector3.up*2),"Deck test accepts point above deck");
                    v.SetControl(m.id);v.Advance(.5f);float halfError=Vector3.Distance(v.ProbePosition,m.body.TransformPoint(local));Check(halfError<.001f,"Probe lost at half motion: "+m.source);
                    v.Advance(.5f);float endError=Vector3.Distance(v.ProbePosition,m.body.TransformPoint(local));Check(endError<.001f,"Probe lost at end: "+m.source);Check(v.Route.complete,"Carried probe cannot finish: "+m.source);
                    FinishTrip(v);carried.Add(new{m.source,m.kind,halfError,endError,complete=true});
                    v.Advance(3.1f);v.SetControl(m.id);v.Advance(1);v.Advance(3.1f);Check(v.Mask==0,"Failed to restore default");
                }
                foreach(var m in map.motions.Where(x=>x.kind=="portal"))
                {
                    v.SetSourceSettings(false);v.SetControl(m.id);v.Advance(1);Check(v.Route.complete,"Lower ladder route incomplete");v.RunProbe();FinishTrip(v);v.Advance(3.1f);v.SetControl(m.id);v.Advance(1);v.Advance(3.1f);
                }
                File.WriteAllText(CatalogLevelBuilder.Docs+"/"+name+"/runtime-validation.json",LegacyJson.Write(new{scene=s.path,strictSettings=true,roundtripToggles=toggles,duplicateClickRejected=true,cooldownEnforced=true,carried,completedTrips=v.CompletedTrips,ladderMode="Directed navigation link; not a combat climbing controller",execution="Unity Editor geometry and viewer Advance engine, deterministic simulation"}));
                return name+": toggles="+toggles+", carried="+carried.Count+", completed trips="+v.CompletedTrips;
            }
            finally{EditorSceneManager.CloseScene(s,true);if(old.IsValid()&&old.isLoaded)SceneManager.SetActiveScene(old);}
        }
        public static string Pedestals()
        {
            var old=SceneManager.GetActiveScene();var checks=new List<object>();var violations=new List<string>();int instances=0;
            try
            {
                foreach(string path in AssetDatabase.FindAssets("t:Scene",new[]{"Assets"}).Select(AssetDatabase.GUIDToAssetPath))
                {
                    var s=SceneManager.GetSceneByPath(path);bool opened=!s.isLoaded;if(opened)s=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
                    try
                    {
                        var anchors=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).Where(t=>t.name=="Outrigger island").ToArray();instances+=anchors.Length;
                        int visible=anchors.Count(t=>t.GetComponentsInChildren<MeshFilter>(true).Any(m=>m.sharedMesh));int colliders=anchors.Count(t=>t.GetComponent<Collider>());
                        checks.Add(new{scene=path,anchors=anchors.Length,whiteCylinderMeshes=visible,remainingColliders=colliders,loadedUnsavedState=s.isDirty});
                        if(visible>0||colliders>0)violations.Add(path);
                    }finally{if(opened)EditorSceneManager.CloseScene(s,true);}
                }
            }finally{if(old.IsValid()&&old.isLoaded)SceneManager.SetActiveScene(old);}
            File.WriteAllText(CatalogLevelBuilder.Docs+"/pedestal-audit.json",LegacyJson.Write(new{scenes=checks.Count,instances,violations,checks}));
            return "Project scenes="+checks.Count+", tower anchors="+instances+", pedestal violations="+violations.Count;
        }
        static void FinishTrip(LegacyViewer v)
        {
            int before=v.CompletedTrips;
            for(int i=0;i<20000&&v.ProbeRunning;i++)v.Advance(.02f);
            Check(v.CompletedTrips==before+1,"Probe did not finish");
        }
    }
}
