using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Newtonsoft.Json.Linq;
namespace CuteDefense.LegacyRebuild.Editor
{
    // Re-author legacy design motifs around complete ElementCatalog prefabs and their ports.
    public static class CatalogLevelBuilder
    {
        public const string Docs="Reports/Generation/LevelProduction/CatalogRevision";
        const string Catalog="Assets/_Development/LevelProduction/LayoutElements/ElementCatalog.unity";
        static readonly Dictionary<string,string[]> Designs=new Dictionary<string,string[]>{
            {"Level_1_1",new[]{"M01","M02"}},{"Level_1_2",new[]{"M01","M03"}},{"Level_1_3",new[]{"M01","M02"}},
            {"Level_2_1",new[]{"M01","M02","M03"}},{"Level_2_2",new[]{"M03","M01","M02"}},
            {"Level_3_1",new[]{"M04","M01","M02"}},{"Level_3_2",new[]{"M01","M04","M03"}},{"Level_3_muyan",new[]{"M03","M04","M02"}},
            {"Level_4",new[]{"M01","M02","M03"}},{"Level_4_1",new[]{"M04","M02","M01","M03"}},{"Level_4_2",new[]{"M04","M03","M01"}},
            {"Level_5_1",new[]{"M01","M03","M02"}},{"Level_5_2",new[]{"M03","M01","M04"}},
            {"Level_6_1",new[]{"M01","M03","M02","M01"}},{"Level_6_Ange",new[]{"M03","M01","M02"}},
            {"Level_7_1",new[]{"M02","M01","M03","M02"}},{"Level_7_2",new[]{"M01","M03","M04","M02"}},
            {"Level_8_1",new[]{"M04","M01","M03","M02"}},{"Level_8_2",new[]{"M03","M04","M01","M02"}},
            {"Level_9",new[]{"M04","M03","M02","M01"}},{"Level_9_1",new[]{"M01","M03","M02","M04"}},{"Level_9_WeidiTryTry",new[]{"M04","M02","M03","M01"}}
        };
        static Dictionary<string,GameObject> assets;
        static Transform root,roads,mechanisms,towers;
        static LegacyMap map;static List<MeshFilter> surfaces;static List<LegacyMotion> motions;static List<LegacyTower> weapons;
        static List<object> inventory;static int serial,stage;static Vector3 origin;static Quaternion orientation;static bool early;
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        static Vector3 W(Vector3 p)=>origin+orientation*p;
        static Transform Node(string name,Transform parent){var t=new GameObject(name).transform;t.SetParent(parent,false);return t;}
        static GameObject Module(string key,Transform parent,Vector3 position,Quaternion rotation,string role)
        {
            if(!assets.ContainsKey(key))throw new Exception("Not present in ElementCatalog: "+key);
            var g=(GameObject)PrefabUtility.InstantiatePrefab(assets[key],parent);g.name=key+" • "+role+" • "+(++serial);
            g.transform.SetPositionAndRotation(position,rotation);g.transform.localScale=Vector3.one;
            foreach(var text in g.GetComponentsInChildren<TextMesh>(true))text.gameObject.SetActive(false);
            foreach(var t in g.GetComponentsInChildren<Transform>(true))if(t.name.StartsWith("Anchor foot")||t.name.StartsWith("Ivory pedestal"))t.gameObject.SetActive(false);
            inventory.Add(new{instance=g.name,key,prefab=AssetDatabase.GetAssetPath(assets[key]),position});return g;
        }
        static void Surface(MeshFilter mf){surfaces.Add(mf);var c=mf.GetComponent<MeshCollider>();if(!c)c=mf.gameObject.AddComponent<MeshCollider>();c.sharedMesh=mf.sharedMesh;}
        static void Road(Vector3 from,Vector3 to,bool seam=false)
        {
            var d=to-from;float run=new Vector2(d.x,d.z).magnitude;if(run<.001f)return;
            if(Mathf.Abs(d.x)>.001f&&Mathf.Abs(d.z)>.001f)throw new Exception("Road must be straight and cardinal");
            bool slope=Mathf.Abs(d.y)>.001f;if(slope&&Mathf.Abs(d.y)/run>.5f+.001f)throw new Exception("Ramp steeper than template convention");
            // Keep decoration proportions: long runs are multiple catalog modules, not one stretched mesh.
            int count=Mathf.CeilToInt(run/4f);for(int i=0;i<count;i++)
            {
                var a=Vector3.Lerp(from,to,i/(float)count);var b=Vector3.Lerp(from,to,(i+1f)/count);float len=run/count;
                if(slope&&a.y>b.y){var tmp=a;a=b;b=tmp;}
                string key=slope?"Ramp_Run4_Rise1":len<=1.01f?"Straight_1":len<=2.01f?"Straight_2":"Straight_4";
                float baseLength=key=="Straight_1"?1:key=="Straight_2"?2:4;var horizontal=b-a;horizontal.y=0;
                var g=Module(key,roads,a,Quaternion.LookRotation(horizontal),seam?"接口接缝":"固定道路");
                g.transform.localScale=V(1,slope?b.y-a.y:1,len/baseLength);Surface(g.transform.Find("Visual_REPLACE_HERE").GetComponent<MeshFilter>());
                var detail=g.transform.Find("Visual_REPLACE_HERE/Readability details");if(detail&&seam)detail.gameObject.SetActive(false);
                else if(detail)foreach(var r in detail.GetComponentsInChildren<Renderer>())if(Mathf.Abs(r.transform.localPosition.x)<.5f&&(!slope||r.transform.localScale.y>.05f))r.enabled=false;
            }
        }
        static void Path(params Vector3[] points)
        {
            var a=(Vector3[])points.Clone();var b=(Vector3[])points.Clone();
            for(int i=1;i<points.Length-1;i++)
            {
                var before=points[i-1]-points[i];var after=points[i+1]-points[i];
                if(Mathf.Abs(before.y)>.001f||Mathf.Abs(after.y)>.001f)continue;
                before.Normalize();after.Normalize();if(Mathf.Abs(Vector3.Dot(before,after))>.01f)continue;
                bool found=false;for(int angle=0;angle<360;angle+=90){var q=Quaternion.Euler(0,angle,0);var x=q*Vector3.back;var y=q*Vector3.right;
                    if((Vector3.Distance(x,before)<.01f&&Vector3.Distance(y,after)<.01f)||(Vector3.Distance(y,before)<.01f&&Vector3.Distance(x,after)<.01f))
                    {var g=Module("Corner90",roads,points[i],q,"水平转角");Surface(g.transform.Find("Visual_REPLACE_HERE").GetComponent<MeshFilter>());found=true;break;}}
                if(!found)throw new Exception("Invalid corner");a[i]=points[i]+after*.625f;b[i]=points[i]+before*.625f;
            }
            for(int i=1;i<points.Length;i++)Road(a[i-1],b[i]);
        }
        static void LocalPath(params Vector3[] points)=>Path(points.Select(W).ToArray());
        static void Landing(Vector3 p){var g=Module("Landing_1p25",roads,W(p),orientation,"同层连接");Surface(g.transform.Find("Visual_REPLACE_HERE").GetComponent<MeshFilter>());}
        static Transform Mechanism(string key,Vector3 surface)
        {
            float height=key=="M04"?2.5075f:1.2575f;
            var g=Module(key,mechanisms,W(surface-Vector3.up*height),orientation,"完整标准机关");var body=g.transform.Find("Rig_DO_NOT_REPLACE/MovingPart");var plan=g.transform.Find("Layout_DO_NOT_REPLACE");
            var a=plan.Find("State_A_Position");var b=plan.Find("State_B_Position");body.localPosition=a.localPosition;body.localRotation=a.localRotation;
            var motion=new LegacyMotion{source=key+" stage "+stage,kind=key=="M04"?"portal":key=="M03"?"translation":key=="M02"?"center-rotation":"end-rotation",id=stage+1,body=body,positionA=a.localPosition,positionB=b.localPosition,rotationA=a.localRotation,rotationB=b.localRotation};
            if(key=="M04")
            {motion.portalEntry=W(surface+V(-.4f,0,0));motion.exitA=W(surface+V(.4f,2.2f,0));motion.exitB=W(surface+V(.4f,-2.2f,0));motion.triggerBounds=new Bounds(motion.portalEntry,V(.3f,.5f,1.1f));}
            motions.Add(motion);
            foreach(var mf in g.GetComponentsInChildren<MeshFilter>(false).Where(m=>m.name.StartsWith("Walk surface")))Surface(mf);
            // Tiny catalog road inserts bridge authored 0.06-unit model seams; no hidden bypass road.
            Action<Vector3,Vector3> seam=(p,q)=>Road(W(surface+p),W(surface+q),true);
            if(key=="M01"){seam(V(-.05f,0,0),V(.05f,0,0));seam(V(3.54f,0,0),V(3.66f,0,0));seam(V(0,0,-3.54f),V(0,0,-3.66f));Landing(surface);}
            if(key=="M02")foreach(float x in new[]{-2.17f,2.17f})seam(V(x-.10f,0,0),V(x+.10f,0,0));
            if(key=="M03")foreach(float x in new[]{-1.5f,1.5f})foreach(float z in new[]{-1.65f,1.65f})seam(V(x,0,z-.08f),V(x,0,z+.08f));
            return g.transform;
        }
        static void Tower(string kind,Vector3 local,Vector3 aim,Vector3? beam=null)
        {
            string key=kind=="chicken"?"Tower_01_xiaoji":kind=="octopus"?"Tower_04_zhangyu":kind=="penguin"?"Tower_03a_QIE_(1)":"Tower_02_eyu";
            var pos=W(local);var direction=orientation*(aim-local);direction.y=0;var g=Module(key,towers,pos,Quaternion.LookRotation(direction.sqrMagnitude>.01f?direction:Vector3.forward),kind);
            var t=new LegacyTower{source="Stage "+stage+" "+kind+" "+weapons.Count,kind=kind,model=g.transform,position=pos,forward=direction.normalized,range=kind=="octopus"?2.8f:4.8f};
            if(beam.HasValue){var end=W(beam.Value);t.beamEnd=end;Module(key,towers,end,Quaternion.LookRotation(-direction),"企鹅配对端点");var line=Node("企鹅火线",root).gameObject.AddComponent<LineRenderer>();line.positionCount=2;line.SetPositions(new[]{pos+Vector3.up*.12f,end+Vector3.up*.12f});line.startWidth=line.endWidth=.035f;line.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Development/LevelProduction/CompactCatalogLayout/Materials/Penguin purple.mat");}
            weapons.Add(t);
        }
        static float Station(string key,int variant)
        {
            if(key=="M01")
            {
                // A direct lane and a longer B lane return to one readable merge.
                var center=V(3,0,0);Mechanism(key,center);float depth=7.6f+(variant%3)*1.25f;
                LocalPath(V(8.1f,0,0),V(13.5f,0,0));Landing(V(14.125f,0,0));LocalPath(V(14.75f,0,0),V(16,0,0));
                LocalPath(V(3,0,-5.1f),V(3,0,-depth),V(14.125f,0,-depth),V(14.125f,0,-.625f));
                Tower("crocodile",V(1.4f,0,1.7f),V(3,0,0));Tower("crocodile",V(9.8f,0,1.7f),V(10,0,0));Tower(early?"crocodile":"octopus",V(5,0,-depth+1.6f),V(5,0,-depth));Tower("crocodile",V(12,0,-depth+1.6f),V(14,0,-depth));
                return 16;
            }
            if(key=="M02")
            {
                Mechanism(key,V(3.7f,0,0));
                if(early)Tower("crocodile",V(3.7f,0,-3),V(3.7f,0,0));
                else Tower("penguin",V(-.5f,0,-1.4f),V(8,0,1.4f),V(8,0,1.4f));
                Tower("crocodile",V(6.5f,0,-2.8f),V(6.5f,0,0));return 7.4f;
            }
            if(key=="M03")
            {
                // Rotate the complete module 90 degrees; local travel remains exactly 3.
                var saved=orientation;var savedOrigin=origin;origin=W(V(5.5f,0,0));orientation=saved*Quaternion.Euler(0,90,0);Mechanism(key,Vector3.zero);origin=savedOrigin;orientation=saved;
                Landing(V(.625f,0,0));LocalPath(V(0,0,0),V(.625f,0,0));
                foreach(float sign in new[]{-1f,1f})
                {LocalPath(V(.625f,0,sign*.625f),V(.625f,0,sign*1.5f),V(2.55f,0,sign*1.5f));LocalPath(V(8.45f,0,sign*1.5f),V(10.375f,0,sign*1.5f),V(10.375f,0,sign*.625f));}
                Landing(V(10.375f,0,0));LocalPath(V(10.375f,0,0),V(11,0,0));
                Tower(early?"crocodile":"octopus",V(5.5f,0,-3.6f),V(5.5f,0,-1.5f));Tower("crocodile",V(5.5f,0,3.6f),V(5.5f,0,1.5f));return 11;
            }
            // M04 single ladder selects the upper or lower floor, preserving its 2.2 movement.
            Mechanism(key,V(2.8f,0,0));LocalPath(V(5.5f,2.2f,0),V(7.5f,2.2f,0));
            Road(W(V(7.5f,2.2f,0)),W(V(16.3f,-2.2f,0)));Landing(V(16.925f,-2.2f,0));LocalPath(V(17.55f,-2.2f,0),V(19,-2.2f,0));
            LocalPath(V(5.5f,-2.2f,0),V(6.4f,-2.2f,0),V(6.4f,-2.2f,-4.5f),V(16.925f,-2.2f,-4.5f),V(16.925f,-2.2f,-.625f));
            // Chicken sits above the upper approach; its egg drops onto the downhill lane.
            Tower("chicken",V(6.6f,3.8f,0),V(10,3.8f,0));Tower("crocodile",V(1,0,1.8f),V(2,0,0));Tower("octopus",V(8,-2.2f,-3),V(8,-2.2f,-4.5f));Tower("crocodile",V(14.5f,-2.2f,-2.8f),V(16,-2.2f,-4.5f));
            return 19;
        }
        public static string Build(string name)
        {
            if(EditorApplication.isPlaying)throw new Exception("Edit mode required");if(!Designs.ContainsKey(name))throw new Exception(name);
            string path=LegacyBuilder.Output+"/"+name+"_Rebuilt.unity";var open=SceneManager.GetSceneByPath(path);if(open.isLoaded)throw new Exception("Close generated scene before rebuilding: "+path);
            var old=SceneManager.GetActiveScene();var catalog=SceneManager.GetSceneByPath(Catalog);bool opened=!catalog.isLoaded;if(opened)catalog=EditorSceneManager.OpenScene(Catalog,OpenSceneMode.Additive);
            Scene scene=default;
            try
            {
                assets=catalog.GetRootGameObjects().Where(PrefabUtility.IsAnyPrefabInstanceRoot).ToDictionary(g=>g.name,g=>AssetDatabase.LoadAssetAtPath<GameObject>(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g)));
                if(File.Exists(path)){string backup="Backups/CatalogRevision_20260924/"+path;Directory.CreateDirectory(System.IO.Path.GetDirectoryName(backup));if(!File.Exists(backup))File.Copy(path,backup);}
                scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(scene);root=Node(name+" • ElementCatalog revised",null);roads=Node("01 Catalog roads",root);mechanisms=Node("02 Complete catalog mechanisms",root);towers=Node("03 Animal towers",root);
                map=root.gameObject.AddComponent<LegacyMap>();map.sourceScene="Assets/_Game/Scenes/"+name+".unity";map.units=1;map.geometry=root;map.revision=2;
                surfaces=new List<MeshFilter>();motions=new List<LegacyMotion>();weapons=new List<LegacyTower>();inventory=new List<object>();serial=0;early=name.StartsWith("Level_1_");int variant=Array.IndexOf(Designs.Keys.ToArray(),name);
                var design=Designs[name];float level=design.Contains("M04")?4.4f:2;Vector3 previous=V(-4,level,0);map.entry=V(-4.625f,level,0);
                var start=Module("Start",roads,map.entry,Quaternion.Euler(0,90,0),"入口刷怪锚点");Surface(start.transform.Find("Visual_REPLACE_HERE").GetComponent<MeshFilter>());
                for(stage=0;stage<design.Length;stage++)
                {
                    bool reverse=stage>=2;origin=stage==0?V(0,level,0):stage==2?V(previous.x+1,level,-15):previous+V(reverse?-3:3,0,0);orientation=Quaternion.Euler(0,reverse?180:0,0);
                    if(!early&&stage>0&&stage!=2&&design[stage-1]!="M04")origin=previous+V(reverse?-4:4,-1,0);
                    if(stage==2){float bend=previous.x+4;Path(previous,V(bend,level,0),V(bend,level,-15),origin);
                        foreach(float z in new[]{-3.5f,-10.5f}){var p=V(bend+1.7f,level,z);var g=Module("Tower_02_eyu",towers,p,Quaternion.Euler(0,270,0),"转场接敌");weapons.Add(new LegacyTower{source="Turn corridor "+z,kind="crocodile",model=g.transform,position=p,forward=Vector3.left,range=4.8f});}}
                    else Road(previous,origin);
                    if(stage>0&&stage!=2){var p=Vector3.Lerp(previous,origin,.5f);var g=Module("Tower_02_eyu",towers,p+V(0,0,1.7f),Quaternion.Euler(0,180,0),"连接段防御");weapons.Add(new LegacyTower{source="Connector "+stage,kind="crocodile",model=g.transform,position=p+V(0,0,1.7f),forward=Vector3.back,range=4.8f});}
                    float length=Station(design[stage],variant);previous=W(V(length,design[stage]=="M04"?-2.2f:0,0));level=previous.y;
                }
                var forward=orientation*Vector3.right;Road(previous,previous+forward*2);map.finish=previous+forward*2.625f;
                var finish=Module("Finish",roads,map.finish,Quaternion.LookRotation(forward),"终点锚点");Surface(finish.transform.Find("Visual_REPLACE_HERE").GetComponent<MeshFilter>());
                map.surfaces=surfaces.ToArray();map.motions=motions.ToArray();map.towers=weapons.ToArray();map.controls=motions.Select(m=>m.id).ToArray();map.bounds=new Bounds(map.entry,Vector3.one);foreach(var r in root.GetComponentsInChildren<Renderer>())map.bounds.Encapsulate(r.bounds);
                var cam=Node("Review Camera",root).gameObject.AddComponent<Camera>();map.view=cam;cam.orthographic=true;cam.orthographicSize=map.bounds.size.magnitude*.48f;cam.transform.position=map.bounds.center+V(.3f,1.65f,-1.2f).normalized*map.bounds.size.magnitude*2;cam.transform.LookAt(map.bounds.center);cam.backgroundColor=new Color(.86f,.93f,.94f);cam.clearFlags=CameraClearFlags.SolidColor;cam.farClipPlane=1000;cam.rect=new Rect(.19f,0,.81f,1);
                var light=Node("Review daylight",root).gameObject.AddComponent<Light>();light.type=LightType.Directional;light.intensity=.9f;light.transform.rotation=Quaternion.Euler(50,-35,0);map.font=AssetDatabase.LoadAssetAtPath<Font>("Assets/_Game/Art/LegacyImported/UI/站酷仓耳渔阳体-W03.ttf");root.gameObject.AddComponent<LegacyViewer>();
                EditorSceneManager.SaveScene(scene,path);Directory.CreateDirectory(Docs+"/"+name);File.WriteAllText(Docs+"/"+name+"/design.json",LegacyJson.Write(new{source=map.sourceScene,scene=path,revision=2,design,modules=inventory,controls=map.controls,entry=map.entry,finish=map.finish,towers=map.towers.Select(t=>new{t.kind,t.position,t.forward,t.beamEnd}),changes=new[]{"Old scene provides motif; invalid anchors, tower positions and movement semantics re-authored","Complete M01-M04 prefabs, unit scale; 1.25 roads; slopes only on straight modules","Removed white cylinders; paired penguins aligned to real route; entrance and exit on real road"}}));
                return name+": "+design.Length+" complete catalog mechanisms; "+surfaces.Count+" real surfaces; "+weapons.Count+" attack groups";
            }
            finally{if(scene.IsValid())EditorSceneManager.CloseScene(scene,true);if(opened)EditorSceneManager.CloseScene(catalog,true);if(old.IsValid()&&old.isLoaded)SceneManager.SetActiveScene(old);}
        }
    }
}
