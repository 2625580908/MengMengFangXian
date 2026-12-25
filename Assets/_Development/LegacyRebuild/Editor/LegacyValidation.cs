using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using Newtonsoft.Json.Linq;

namespace CuteDefense.LegacyRebuild.Editor
{
    public static class LegacyValidation
    {
        public static float FitSize(Bounds bounds,Quaternion rotation,float aspect)
        {
            var right=rotation*Vector3.right;var up=rotation*Vector3.up;
            float width=0,height=0;var e=bounds.extents;
            foreach(float x in new[]{-e.x,e.x})foreach(float y in new[]{-e.y,e.y})foreach(float z in new[]{-e.z,e.z})
            {
                var p=new Vector3(x,y,z);width=Mathf.Max(width,Mathf.Abs(Vector3.Dot(p,right)));height=Mathf.Max(height,Mathf.Abs(Vector3.Dot(p,up)));
            }
            return Mathf.Max(2,Mathf.Max(height,width/aspect)*1.13f);
        }
        public static void Capture(LegacyMap map,string file,bool top)
        {
            const int layer=30;var objects=map.GetComponentsInChildren<Transform>(true);var oldLayers=objects.Select(t=>t.gameObject.layer).ToArray();var cam=map.view;
            var oldPosition=cam.transform.position;var oldRotation=cam.transform.rotation;float oldSize=cam.orthographicSize;int oldMask=cam.cullingMask;var oldRect=cam.rect;
            var lights=UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l=>l.gameObject.scene!=map.gameObject.scene).ToArray();var lightMasks=lights.Select(l=>l.cullingMask).ToArray();
            var rt=new RenderTexture(1500,1200,24);var tex=new Texture2D(1500,1200,TextureFormat.RGB24,false);var active=RenderTexture.active;
            try
            {
                foreach(var t in objects)t.gameObject.layer=layer;cam.cullingMask=1<<layer;cam.rect=new Rect(0,0,1,1);foreach(var light in lights)light.cullingMask&=~(1<<layer);
                var center=map.bounds.center;cam.transform.position=center+(top?Vector3.up:new Vector3(1,1.5f,-1.8f).normalized)*map.bounds.size.magnitude*2;cam.transform.LookAt(center,top?Vector3.forward:Vector3.up);
                cam.orthographicSize=top?Mathf.Max(map.bounds.size.x/1.25f,map.bounds.size.z)*.58f:map.bounds.size.magnitude*.48f;
                cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1500,1200),0,0);tex.Apply();File.WriteAllBytes(file,tex.EncodeToPNG());
            }
            finally{cam.targetTexture=null;cam.rect=oldRect;RenderTexture.active=active;rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);for(int i=0;i<objects.Length;i++)objects[i].gameObject.layer=oldLayers[i];for(int i=0;i<lights.Length;i++)lights[i].cullingMask=lightMasks[i];cam.cullingMask=oldMask;cam.transform.SetPositionAndRotation(oldPosition,oldRotation);cam.orthographicSize=oldSize;}
        }
        public static string Run(string path)
        {
            var previous=SceneManager.GetActiveScene();var scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
            try
            {
                var map=scene.GetRootGameObjects().Select(g=>g.GetComponent<LegacyMap>()).First(m=>m);string name=Path.GetFileNameWithoutExtension(map.sourceScene),folder=LegacyBuilder.Docs+"/"+name;
                var states=new List<LegacyStateResult>();var checks=new List<string>();var warnings=new List<string>();
                using(var nav=new LegacyNavigation(map))for(int state=0;state<(1<<map.controls.Length);state++){map.SetMask(state);nav.Build();states.Add(nav.Query(state));}
                map.SetMask(0);checks.Add("Enumerated every independent control combination: "+states.Count);
                int valid=states.Count(s=>s.complete);if(valid==0)warnings.Add("No complete entrance-to-exit route in any stationary configuration");else if(valid<states.Count)warnings.Add((states.Count-valid)+" stationary configurations disconnect the exit; transition scheduling requires separate validation");
                if(map.towers.Length==0)warnings.Add("No active source attack towers");
                if(map.controls.Length>3)warnings.Add("More than three independently operated mechanism controls");
                var linked=map.motions.GroupBy(m=>m.id).Where(g=>g.Count()>1).Select(g=>new{id=g.Key,count=g.Count()}).ToArray();
                if(linked.Length>0)warnings.Add("Multiple mechanisms share source control IDs; source coupling preserved");
                int motionSamples=0,supportMisses=0;
                foreach(var m in map.motions.Where(m=>m.kind!="portal"))
                {
                    var deck=map.surfaces.Where(mf=>mf.transform.IsChildOf(m.body)).ToArray();
                    foreach(float fraction in new[]{0f,.25f,.5f,.75f,1f})
                    {
                        m.body.localPosition=Vector3.Lerp(m.positionA,m.positionB,fraction);m.body.localRotation=Quaternion.Slerp(m.rotationA,m.rotationB,fraction);Physics.SyncTransforms();
                        foreach(var mf in deck)
                        {
                            var collider=mf.GetComponent<MeshCollider>();var v=mf.sharedMesh.vertices;var local=mf.sharedMesh.bounds.center;local.y=0;
                            var p=mf.transform.TransformPoint(local);RaycastHit hit;motionSamples++;
                            if(!collider.Raycast(new Ray(p+mf.transform.up, -mf.transform.up),out hit,2))supportMisses++;
                        }
                    }
                    m.Set(false);
                }
                checks.Add("Moving deck center support samples="+motionSamples+", misses="+supportMisses+" (geometry only; no enemy carry test)");
                if(valid>0)for(int t=0;t<map.towers.Length;t++)if(!states.Where(s=>s.complete).Any(s=>s.towerContact[t]>.05f))warnings.Add("No measured shortest-route contact for "+map.towers[t].source);
                var pathFile="Assets/_Game/Resources/EnemyRoundJson/"+name+".json";int rounds=0,enemies=0;var badWaves=new List<string>();
                var inventory=JObject.Parse(File.ReadAllText(LegacyBuilder.Docs+"/Sources/"+name+".json"));
                var spawner=inventory["components"].FirstOrDefault(c=>(string)c["type"]=="RoundSpawner");
                var serialized=spawner==null?null:JObject.Parse((string)spawner["serialized"])["MonoBehaviour"]?["roundList"]?["rounds"] as JArray;
                var rs=serialized!=null&&serialized.Count>0?serialized:File.Exists(pathFile)?JObject.Parse(File.ReadAllText(pathFile))["rounds"] as JArray:null;
                string waveSource=serialized!=null&&serialized.Count>0?"serialized RoundSpawner":File.Exists(pathFile)?pathFile:null;
                if(rs!=null){rounds=rs.Count;foreach(var w in rs.SelectMany(r=>r["waves"])){enemies+=(int)w["count"];if((float)w["rate"]<=0)badWaves.Add("Nonpositive rate");if((int)w["count"]<=0)badWaves.Add("Nonpositive count");if(!File.Exists("Assets/_Game/Resources/pool/"+(string)w["enemyPrefabName"]+".prefab"))badWaves.Add("Missing enemy prefab "+(string)w["enemyPrefabName"]);}}
                else warnings.Add("No serialized or JSON wave configuration");
                if(spawner==null)warnings.Add("Source has no active RoundSpawner");
                warnings.AddRange(badWaves);
                var schedule=LegacySchedule.Find(map);File.WriteAllText(folder+"/schedule.json",LegacyJson.Write(schedule));
                if(!schedule.reachable)warnings.Add("No route found by sampled single-occupant switching search");
                var legacyStates=new List<LegacyStateResult>();
                using(var nav=new LegacyNavigation(map,true))for(int state=0;state<(1<<map.controls.Length);state++){map.SetMask(state);nav.Build();legacyStates.Add(nav.Query(state));}
                map.SetMask(0);
                File.WriteAllText(folder+"/source-agent-settings.json",LegacyJson.Write(new{radius=.1,climb=.75,height=.8,slope=60,states=legacyStates}));
                var sourceSchedule=legacyStates.Any(s=>s.complete)?new LegacyScheduleResult{reachable=true}:LegacySchedule.Find(map,true);
                File.WriteAllText(folder+"/source-schedule.json",LegacyJson.Write(sourceSchedule));
                if(legacyStates.Any(s=>s.complete)&&valid==0)warnings.Add("Route exists only with legacy climb/slope tolerance; visible seam and vertical step review required");
                Capture(map,folder+"/overview.png",false);Capture(map,folder+"/top.png",true);
                File.WriteAllText(folder+"/validation.json",LegacyJson.Write(new{source=map.sourceScene,scene=path,states,checks,warnings,linkedControls=linked,controls=map.controls,towers=map.towers.Select(t=>new{t.source,t.kind}),waveSource,rounds,enemies,motionSamples,supportMisses,scheduleReachable=schedule.reachable,scheduleChanges=schedule.changes,sourceAgentComplete=legacyStates.Count(s=>s.complete),sourceUnchanged=LegacyBuilder.Hash(map.sourceScene)==(string)JObject.Parse(File.ReadAllText(folder+"/mapping.json"))["sourceSha256"],limits=new[]{"Static Unity NavMesh traversal; all control states enumerated","Coverage is geometric opportunity, not attack simulation; chicken is strip estimate without road travel tracing","Source teleport routes preserve teleport semantics, not walkable ramps","Single-occupant schedule allows waiting and carried deck samples; not crowd or battle certification","No full combat, human or headset certification"}}));
                return name+": complete routes "+valid+"/"+states.Count+", schedule="+schedule.reachable+", source rounds "+rounds+", enemies "+enemies+", warnings "+warnings.Count;
            }
            finally{EditorSceneManager.CloseScene(scene,true);if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);}
        }
    }
}
