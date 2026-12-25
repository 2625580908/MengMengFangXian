using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
namespace CuteDefense.LegacyRebuild.Editor
{
    // Source geometry supplies the layout reference; Level_1_1 is the unit-tile review sample.
    public static partial class SourceLayoutBuilder
    {
        public const string Docs="Reports/Generation/LevelProduction/SourceLayoutRevision";
        const string Kit="Assets/_Development/LevelProduction/LayoutElements/Prefabs/";
        const string Generated="Assets/_Development/LegacyRebuild/SourceVariants";
        static Transform frame,root,roadRoot,mechRoot,towerRoot;static LegacyMap map;static string level;
        static readonly float scale=1.25f/.56f;
        static List<MeshFilter> surfaces;static List<LegacyMotion> motions;static List<LegacyTower> towers;
        static List<object> records,changes;static List<Segment> segments;static List<GameObject> repairModules;static int assetIndex;
        class Segment {public string source;public Vector3 a,b;public float width;public bool moving;public MeshFilter mesh;}
        static string PathOf(Transform t)=>!t?null:t.parent?PathOf(t.parent)+"/"+t.name:t.name;
        static Vector3 P(Vector3 p)=>(frame?frame.InverseTransformPoint(p):p)*scale;
        static object Field(Component c,string n)=>c.GetType().GetField(n)?.GetValue(c);
        static bool Flag(Component c,string n)=>Field(c,n) is bool b&&b;
        static int Id(Component c)=>Field(c,"id") is int i?i:0;
        static Transform Node(string name,Transform parent){var t=new GameObject(name).transform;t.SetParent(parent,false);return t;}
        static bool Under(Transform t,string name){for(;t;t=t.parent)if(t.name==name)return true;return false;}
        static GameObject Module(string category,string key,Transform parent)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Kit+category+"/"+key+".prefab");if(!prefab)throw new Exception(key);
            var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);go.transform.localPosition=Vector3.zero;go.transform.localRotation=Quaternion.identity;go.transform.localScale=Vector3.one;
            foreach(var t in go.GetComponentsInChildren<Transform>(true))if(t.name.StartsWith("Anchor foot")||t.name.StartsWith("Ivory pedestal")||t.GetComponent<TextMesh>())t.gameObject.SetActive(false);
            return go;
        }
        static void Surface(MeshFilter mf){surfaces.Add(mf);var c=mf.GetComponent<MeshCollider>();if(!c)c=mf.gameObject.AddComponent<MeshCollider>();c.sharedMesh=mf.sharedMesh;}
        static Segment ReadDeck(MeshFilter mf,bool moving=false)
        {
            var b=mf.sharedMesh.bounds;var t=mf.transform;var center=P(t.TransformPoint(b.center+Vector3.up*b.extents.y));
            var x=P(t.TransformPoint(b.center+Vector3.right*b.extents.x))-P(t.TransformPoint(b.center-Vector3.right*b.extents.x));
            var z=P(t.TransformPoint(b.center+Vector3.forward*b.extents.z))-P(t.TransformPoint(b.center-Vector3.forward*b.extents.z));
            // A broad tilted source platform may be longer across the slope. Its rise axis
            // must define travel, otherwise it is incorrectly flattened into a shelf.
            bool useX=Mathf.Abs(x.y)>.03f||Mathf.Abs(z.y)<.03f&&x.magnitude>z.magnitude;
            var d=useX?x:z;float w=(useX?z:x).magnitude;
            return new Segment{source=PathOf(t),a=center-d*.5f,b=center+d*.5f,width=w,moving=moving,mesh=mf};
        }
        static bool Deck(MeshFilter mf)=>mf&&mf.sharedMesh&&mf.sharedMesh.name=="Cube"&&mf.gameObject.activeInHierarchy&&!PathOf(mf.transform).Contains("Obstacle")&&!PathOf(mf.transform).Contains("MovePart")&&Mathf.Abs(mf.transform.lossyScale.y)<Mathf.Max(Mathf.Abs(mf.transform.lossyScale.x),Mathf.Abs(mf.transform.lossyScale.z))*.35f;
        public static string Build(string name)
        {
            if(EditorApplication.isPlaying)throw new Exception("Edit mode required");level=name;assetIndex=0;
            string source="Assets/_Game/Scenes/"+name+".unity",target=LegacyBuilder.Output+"/"+name+"_Rebuilt.unity";
            var loaded=SceneManager.GetSceneByPath(target);bool reopen=loaded.isLoaded;if(reopen&&loaded.isDirty)throw new Exception("Unsaved target: "+target);
            Directory.CreateDirectory(Docs+"/"+name);Directory.CreateDirectory(Generated+"/"+name);
            string backup="Backups/SourceLayoutRevision/"+target;Directory.CreateDirectory(Path.GetDirectoryName(backup));if(File.Exists(target)&&!File.Exists(backup))File.Copy(target,backup);
            var old=SceneManager.GetActiveScene();bool oldTarget=old.path==target;Scene hold=default;bool openedHold=false;
            if(reopen){hold=SceneManager.GetSceneByPath("Assets/_Development/LevelProduction/LayoutElements/ElementCatalog.unity");openedHold=!hold.isLoaded;if(openedHold)hold=EditorSceneManager.OpenScene("Assets/_Development/LevelProduction/LayoutElements/ElementCatalog.unity",OpenSceneMode.Additive);SceneManager.SetActiveScene(hold);EditorSceneManager.CloseScene(loaded,true);}
            var s=SceneManager.GetSceneByPath(source);bool opened=!s.isLoaded;if(opened)s=EditorSceneManager.OpenScene(source,OpenSceneMode.Additive);Scene dest=default;
            try
            {
                var ts=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).Where(t=>t.gameObject.activeInHierarchy).ToArray();
                frame=ts.FirstOrDefault(t=>t.name=="TabletopRoot");var cs=ts.SelectMany(t=>t.GetComponents<MonoBehaviour>()).Where(c=>c&&c.enabled).ToArray();
                dest=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(dest);
                root=Node(name+" • Source layout revision",null);roadRoot=Node("01 Source roads",root);mechRoot=Node("02 Catalog mechanism variants",root);towerRoot=Node("03 Source animal towers",root);
                map=root.gameObject.AddComponent<LegacyMap>();map.sourceScene=source;map.sourceScale=frame?frame.lossyScale.x:1;map.units=1;map.geometry=root;map.revision=3;
                surfaces=new List<MeshFilter>();motions=new List<LegacyMotion>();towers=new List<LegacyTower>();records=new List<object>();changes=new List<object>();segments=new List<Segment>();repairModules=new List<GameObject>();
                foreach(var mf in ts.Select(t=>t.GetComponent<MeshFilter>()).Where(Deck))
                {
                    bool fixedRoad=(Under(mf.transform,"Road")||mf.transform.parent&&mf.transform.parent.name=="LevelRouteMesh")&&!mf.name.StartsWith("hiden")&&!mf.name.StartsWith("Start")&&!mf.name.StartsWith("End");
                    if(fixedRoad&&(mf.GetComponent<Renderer>().enabled||mf.name.StartsWith("road"))){var seg=ReadDeck(mf);segments.Add(seg);if(level!="Level_1_1")Road(seg.a,seg.b,seg.width,seg.source);if(!mf.GetComponent<Renderer>().enabled)changes.Add(new{source=seg.source,reason="Named source road is hidden in experimental scene; restore its authored geometry with catalog model"});}
                    else if(fixedRoad)records.Add(new{source=PathOf(mf.transform),kind="excluded-hidden-navigation-proxy",reason="Source Renderer disabled; not a visible road"});
                }
                var movers=cs.Where(c=>new[]{"SwitchPathMovement","DynamicSwitchPathMovement","TabletopMechanism"}.Contains(c.GetType().Name)&&!PathOf(c.transform).Contains("Turrets")&&!PathOf(c.transform).Contains("Obstacle")&&!Flag(c,"isChangeMat")&&!Flag(c,"changeMaterial")).ToArray();
                if(level!="Level_1_1")foreach(var c in movers)Mechanism(c);
                foreach(var t in ts.Where(t=>t.GetComponents<MonoBehaviour>().Any(c=>c&&c.GetType().Name=="SwitchPathTeleport")||t.name.StartsWith("MovableTower")&&t.Find("TeleEnd0")))Portal(t);
                if(level=="Level_8_2")SourceGapLift();
                foreach(var c in cs.Where(c=>new[]{"TurretShoot","TurretThrowStone","TurretLazer","TurrentAOE"}.Contains(c.GetType().Name)))Tower(c);
                map.entry=P(ts.First(t=>t.name=="Start").position);map.finish=P(ts.First(t=>t.name=="End").position);
                map.surfaces=surfaces.ToArray();map.motions=motions.ToArray();map.towers=towers.ToArray();map.controls=motions.Where(m=>m.id>=0).Select(m=>m.id).Distinct().OrderBy(x=>x).ToArray();Bounds();
                if(level=="Level_1_1")RefineLevel11();else Correct();Presentation();map.SetMask(0);EditorSceneManager.SaveScene(dest,target);
                File.WriteAllText(Docs+"/"+name+"/mapping.json",LegacyJson.Write(new{source,target,sourceSha256=LegacyBuilder.Hash(source),scale,revision=map.revision,records,changes,controls=map.controls,entry=map.entry,finish=map.finish,sourceRoads=segments.Where(x=>!x.moving).Select(x=>new{x.source,x.a,x.b,x.width}),sourceMechanismCount=movers.Length,mapTowerCount=towers.Count}));
                return name+": source roads="+segments.Count(x=>!x.moving)+", mechanisms="+motions.Count(x=>x.kind!="beam-endpoint")+", towers="+towers.Count+", changes="+changes.Count;
            }
            finally
            {
                if(dest.IsValid())EditorSceneManager.CloseScene(dest,true);if(opened)EditorSceneManager.CloseScene(s,true);
                if(reopen){var restored=EditorSceneManager.OpenScene(target,OpenSceneMode.Additive);if(oldTarget)SceneManager.SetActiveScene(restored);else if(old.IsValid()&&old.isLoaded)SceneManager.SetActiveScene(old);if(openedHold&&hold.IsValid())EditorSceneManager.CloseScene(hold,true);}
                else if(old.IsValid()&&old.isLoaded)SceneManager.SetActiveScene(old);
            }
        }
        static void Bounds()
        {
            map.bounds=new Bounds(map.entry,Vector3.one*map.units);
            foreach(var r in root.GetComponentsInChildren<Renderer>())map.bounds.Encapsulate(r.bounds);
            foreach(var m in motions)
            {
                m.Set(true);
                foreach(var r in m.body.GetComponentsInChildren<Renderer>())map.bounds.Encapsulate(r.bounds);
                m.Set(false);
                if(m.kind=="portal"){map.bounds.Encapsulate(m.exitA);map.bounds.Encapsulate(m.exitB);}
            }
        }
        static void Presentation()
        {
            Bounds();var camera=Node("Review Camera",root).gameObject.AddComponent<Camera>();map.view=camera;camera.orthographic=true;camera.transform.position=map.bounds.center+new Vector3(1,1.5f,-1.8f).normalized*map.bounds.size.magnitude*2;camera.transform.LookAt(map.bounds.center);camera.orthographicSize=LegacyValidation.FitSize(new Bounds(Vector3.zero,map.bounds.size/map.units),camera.transform.rotation,1.35f)*map.units;camera.nearClipPlane=.02f*map.units;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.86f,.93f,.94f);camera.farClipPlane=2000;camera.rect=new Rect(.19f,0,.81f,1);
            var l=Node("Review daylight",root).gameObject.AddComponent<Light>();l.type=LightType.Directional;l.intensity=.9f;l.transform.rotation=Quaternion.Euler(50,-35,0);map.font=AssetDatabase.LoadAssetAtPath<Font>("Assets/_Game/Art/LegacyImported/UI/站酷仓耳渔阳体-W03.ttf");root.gameObject.AddComponent<LegacyViewer>();
        }
    }
}
