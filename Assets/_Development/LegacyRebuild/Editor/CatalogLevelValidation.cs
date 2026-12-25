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
    public static class CatalogLevelValidation
    {
        public static string Run(string name)
        {
            var old=SceneManager.GetActiveScene();var s=EditorSceneManager.OpenScene(LegacyBuilder.Output+"/"+name+"_Rebuilt.unity",OpenSceneMode.Additive);
            try
            {
                var map=s.GetRootGameObjects().Select(g=>g.GetComponent<LegacyMap>()).First(x=>x);string folder=CatalogLevelBuilder.Docs+"/"+name;var states=new List<LegacyStateResult>();
                using(var nav=new LegacyNavigation(map))for(int mask=0;mask<(1<<map.controls.Length);mask++){map.SetMask(mask);nav.Build();states.Add(nav.Query(mask));}map.SetMask(0);
                int cylinders=map.GetComponentsInChildren<MeshFilter>(true).Count(m=>m.name=="Outrigger island"&&m.sharedMesh);
                var mechs=map.transform.Find("02 Complete catalog mechanisms").Cast<Transform>().ToArray();
                var checks=mechs.Select(t=>new{instance=t.name,prefab=PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject),unitScale=(t.localScale-Vector3.one).sqrMagnitude<.00001f}).ToArray();
                var valid=states.Where(x=>x.complete).ToArray();var missed=map.towers.Select((t,i)=>new{t,i}).Where(x=>!valid.Any(v=>v.towerContact[x.i]>.05f)).Select(x=>x.t.source).ToArray();
                var endOffsets=states.Select(x=>new{x.mask,x.startSnap,x.endSnap}).ToArray();
                LegacyValidation.Capture(map,folder+"/overview.png",false);LegacyValidation.Capture(map,folder+"/top.png",true);
                var data=new{scene=s.path,revision=map.revision,states,mechanisms=checks,whiteCylinders=cylinders,towersWithoutContact=missed,endOffsets,units=map.units,limits="Geometry and control validation; not full combat balance certification"};File.WriteAllText(folder+"/validation.json",LegacyJson.Write(data));
                return name+": routes="+valid.Length+"/"+states.Count+", untouched full mechanisms="+checks.Count(x=>x.unitScale)+", uncovered towers="+missed.Length+", cylinders="+cylinders;
            }finally{EditorSceneManager.CloseScene(s,true);if(old.IsValid()&&old.isLoaded)SceneManager.SetActiveScene(old);}
        }
    }
}
