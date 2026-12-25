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
    public static class LegacyRefinement
    {
        static string PathOf(Transform t)=>!t?null:t.parent?PathOf(t.parent)+"/"+t.name:t.name;
        static object Field(Component c,string n)=>c.GetType().GetField(n)?.GetValue(c);
        static Transform Node(string name,Transform parent,Vector3 p){var t=new GameObject(name).transform;t.SetParent(parent);t.position=p;return t;}
        public static string Run(string path)
        {
            var previous=SceneManager.GetActiveScene();var scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);Scene source=default;
            try
            {
                var m=scene.GetRootGameObjects().Select(g=>g.GetComponent<LegacyMap>()).First(x=>x);if(m.revision>=1)return path+" already refined";
                source=EditorSceneManager.OpenScene(m.sourceScene,OpenSceneMode.Additive);SceneManager.SetActiveScene(scene);
                var ts=source.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();var frame=ts.FirstOrDefault(t=>t.name=="TabletopRoot");
                Func<Vector3,Vector3> point=p=>(frame?frame.InverseTransformPoint(p):p)*m.units;
                var list=m.motions.ToList();
                foreach(var motion in list.Where(x=>x.kind=="portal"))
                {
                    var st=ts.First(t=>PathOf(t)==motion.source);var c=st.GetComponent<BoxCollider>();
                    if(c){var b=new Bounds(point(st.TransformPoint(c.center)),Vector3.zero);foreach(float x in new[]{-1f,1f})foreach(float y in new[]{-1f,1f})foreach(float z in new[]{-1f,1f})b.Encapsulate(point(st.TransformPoint(c.center+Vector3.Scale(c.size*.5f,new Vector3(x,y,z)))));motion.triggerBounds=b;motion.portalEntry=b.center;}
                    // The legacy trigger may span several floors; display its actual extent.
                    var rig=motion.body.parent.parent;rig.position=motion.portalEntry-Vector3.up*2.5075f;
                }
                foreach(var tower in m.towers.Where(t=>t.kind=="penguin"))
                {
                    var st=ts.First(t=>PathOf(t)==tower.source);var c=st.GetComponents<MonoBehaviour>().First(x=>x&&x.GetType().Name=="TurretLazer");
                    var a=Field(c,"beacon_0") as Transform;var b=Field(c,"beacon_1") as Transform;if(!a||!b)continue;
                    tower.position=point(a.position);tower.beamEnd=point(b.position);tower.beamStartAnchor=Node("Beam start",m.transform,tower.position);tower.beamEndAnchor=Node("Beam end",m.transform,tower.beamEnd);
                    tower.model.position=tower.position-Vector3.up*.3f*m.units;
                    var model=m.transform.Find("03 Animal towers/Penguin endpoint • "+st.name);if(model){model.position=tower.beamEnd-Vector3.up*.3f*m.units;model.SetParent(tower.beamEndAnchor,true);}
                    var move=b.GetComponents<MonoBehaviour>().FirstOrDefault(x=>x&&new[]{"SwitchPathMovement","TabletopMechanism","DynamicSwitchPathMovement"}.Contains(x.GetType().Name));
                    if(move){var alt=Field(move,"altTrans") is Vector3 v?v:Field(move,"alternatePosition") is Vector3 ap?ap:b.localPosition;
                        list.Add(new LegacyMotion{source=PathOf(b),id=(int)Field(move,"id"),kind="beam-endpoint",body=tower.beamEndAnchor,positionA=tower.beamEnd,positionB=point(b.parent.TransformPoint(alt)),rotationA=Quaternion.identity,rotationB=Quaternion.identity});}
                    var line=Node("Penguin beam",m.transform,Vector3.zero).gameObject.AddComponent<LineRenderer>();line.positionCount=2;line.SetPositions(new[]{tower.position,tower.beamEnd});line.startWidth=line.endWidth=.05f*m.units;
                    line.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Development/LegacyRebuild/Materials/Mechanism orange.mat");
                    var follow=line.gameObject.AddComponent<LegacyBeamView>();follow.start=tower.beamStartAnchor;follow.end=tower.beamEndAnchor;
                }
                m.motions=list.ToArray();m.controls=list.Select(x=>x.id).Distinct().OrderBy(x=>x).ToArray();
                foreach(var mf in m.surfaces)
                {
                    var detail=mf.transform.Find("Readability details");if(detail)foreach(var r in detail.GetComponentsInChildren<Renderer>())if(Mathf.Abs(r.transform.localPosition.x)<.5f)r.enabled=false;
                }
                // Add recognizable catalog bearing/cap art without scaling the original pivot or deck.
                foreach(var motion in list.Where(x=>x.kind.Contains("rotation")))
                {
                    string key=motion.kind=="center-rotation"?"M02":"M01";var kit=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Development/LevelProduction/LayoutElements/Prefabs/Mechanisms/"+key+".prefab");
                    foreach(var part in kit.GetComponentsInChildren<MeshFilter>(true).Where(x=>x.name.StartsWith("Flush pivot cap")||x.name.StartsWith("Gold bearing ring")))
                    {var g=UnityEngine.Object.Instantiate(part.gameObject,motion.body);g.name=key+" • "+part.name;g.transform.localPosition=new Vector3(0,-.12f,0);g.transform.localRotation=part.transform.rotation;g.transform.localScale=Vector3.one*.65f;foreach(var col in g.GetComponentsInChildren<Collider>())UnityEngine.Object.DestroyImmediate(col);}
                }
                m.revision=1;EditorSceneManager.SaveScene(scene,path);
                File.WriteAllText(LegacyBuilder.Docs+"/"+Path.GetFileNameWithoutExtension(m.sourceScene)+"/refinement.json",LegacyJson.Write(new{revision=1,controls=m.controls,portals=list.Where(x=>x.kind=="portal").Select(x=>new{x.source,x.portalEntry,x.triggerBounds,x.exitA,x.exitB}),beamEndpoints=list.Count(x=>x.kind=="beam-endpoint"),notes=new[]{"Portal entry uses actual source trigger volume, not GameObject origin","Beam source anchors and coupled endpoint movement preserved","Ambiguous stretched road arrows hidden; source geometry retained","Catalog bearing art added at original rotation pivots"}}));
                return Path.GetFileName(path)+": refined, controls="+m.controls.Length;
            }finally{if(source.IsValid())EditorSceneManager.CloseScene(source,true);EditorSceneManager.CloseScene(scene,true);if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);}
        }
    }
}
