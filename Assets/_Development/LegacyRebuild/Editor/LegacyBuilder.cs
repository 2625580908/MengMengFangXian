using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using Newtonsoft.Json;

namespace CuteDefense.LegacyRebuild.Editor
{
    public static class LegacyBuilder
    {
        public const string Output="Assets/_Development/LegacyRebuild/Scenes",Docs="Reports/Generation/LevelProduction/LegacyRebuild";
        const string Kit="Assets/_Development/LevelProduction/LayoutElements/Prefabs/";
        static Transform sourceFrame,root,roads,mechanisms,towerRoot;static float factor;
        static LegacyMap map;static List<MeshFilter> surfaces;static List<LegacyMotion> motions;static List<LegacyTower> towers;
        static List<object> mappings;static List<string> issues;static float maximumError;
        static string PathOf(Transform t)=>!t?null:t.parent?PathOf(t.parent)+"/"+t.name:t.name;
        static Vector3 P(Vector3 p)=>(sourceFrame?sourceFrame.InverseTransformPoint(p):p)*factor;
        static Vector3 D(Vector3 d)=>sourceFrame?sourceFrame.InverseTransformDirection(d):d;
        static object Field(Component c,string n)=>c.GetType().GetField(n)?.GetValue(c);
        static bool Bool(Component c,string n)=>Field(c,n) is bool b&&b;
        static int Id(Component c)=>Field(c,"id") is int i?i:0;
        static Transform Node(string name,Transform parent,Vector3 position){var t=new GameObject(name).transform;t.SetParent(parent,false);t.position=position;return t;}
        static bool ParentName(Transform t,string name){for(var p=t;p;p=p.parent)if(p.name==name)return true;return false;}
        static Material Mat(string name,Color color)
        {
            string path="Assets/_Development/LegacyRebuild/Materials/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);if(!mat){mat=new Material(Shader.Find("Universal Render Pipeline/Unlit"));mat.color=color;AssetDatabase.CreateAsset(mat,path);}return mat;
        }
        static GameObject Module(string path,Transform parent)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Kit+path+".prefab");if(!prefab)throw new Exception("Missing catalog module "+path);
            var g=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);
            foreach(var text in g.GetComponentsInChildren<TextMesh>(true))text.gameObject.SetActive(false);
            return g;
        }
        // Preserve the source top plane and pitch; standard road meshes adapt to each footprint.
        static GameObject Road(MeshFilter original,Transform parent,bool moving=false)
        {
            var bounds=original.sharedMesh.bounds;var t=original.transform;
            var x=D(t.TransformVector(Vector3.right*bounds.size.x))*factor/(sourceFrame?sourceFrame.lossyScale.x:1);
            var z=D(t.TransformVector(Vector3.forward*bounds.size.z))*factor/(sourceFrame?sourceFrame.lossyScale.x:1);
            bool alongX=x.magnitude>z.magnitude;
            Vector3 center=P(t.TransformPoint(bounds.center+Vector3.up*bounds.extents.y));
            var direction=alongX?x:z;var width=alongX?z:x;
            float len=direction.magnitude,w=width.magnitude;
            if(len<.02f||w<.02f)throw new Exception("Degenerate road "+PathOf(t));
            string kind=len<=1?"Straight_1":len<=2?"Straight_2":"Straight_4";float baseLen=kind=="Straight_1"?1:kind=="Straight_2"?2:4;
            var g=Module("Roads/"+kind,parent);g.name=(moving?"Deck • ":"Road • ")+t.name;
            g.transform.SetPositionAndRotation(center-direction*.5f,Quaternion.LookRotation(direction,D(t.up)));
            g.transform.localScale=new Vector3(w/1.25f,1,len/baseLen);
            var mf=g.transform.Find("Visual_REPLACE_HERE").GetComponent<MeshFilter>();surfaces.Add(mf);
            var col=mf.gameObject.AddComponent<MeshCollider>();col.sharedMesh=mf.sharedMesh;
            if(moving)mf.GetComponent<MeshRenderer>().sharedMaterials=new[]{Mat("Mechanism orange",new Color(1,.57f,.18f)),Mat("Mechanism dark",new Color(.52f,.27f,.09f))};
            var a=g.transform.Find("Layout_DO_NOT_REPLACE/Port_A").position;var b=g.transform.Find("Layout_DO_NOT_REPLACE/Port_B").position;
            maximumError=Mathf.Max(maximumError,Vector3.Distance(a,center-direction*.5f),Vector3.Distance(b,center+direction*.5f));
            mappings.Add(new{source=PathOf(t),module="Roads/"+kind,moving,width=w,length=len,center,from=a,to=b,slope=Vector3.Angle(Vector3.ProjectOnPlane(direction,Vector3.up),direction)});return g;
        }
        static bool Deck(MeshFilter mf)
        {
            if(!mf.gameObject.activeInHierarchy||mf.sharedMesh.name!="Cube")return false;
            if(PathOf(mf.transform).Contains("Obstacle")||PathOf(mf.transform).Contains("MovePart"))return false;
            var s=mf.transform.lossyScale;return Mathf.Abs(s.y)<Mathf.Max(Mathf.Abs(s.x),Mathf.Abs(s.z))*.35f;
        }
        static void Motion(Component source)
        {
            var st=source.transform;bool rotate=Bool(source,"isRotate")||Bool(source,"rotate");
            Vector3 initial=P(st.position);Quaternion initialRotation=sourceFrame?Quaternion.Inverse(sourceFrame.rotation)*st.rotation:st.rotation;
            var pivot=Node("Control "+Id(source)+" • "+st.name,mechanisms,initial);pivot.rotation=initialRotation;
            Vector3 alternate=Field(source,"altTrans") is Vector3 p?p:Field(source,"alternatePosition") is Vector3 ap?ap:st.localPosition;
            Quaternion alternateRotation=initialRotation;Vector3 alternatePosition=initial;
            if(rotate)
            {
                if(source.GetType().Name=="TabletopMechanism"&&Field(source,"alternateRotation") is Quaternion q)alternateRotation=(sourceFrame?Quaternion.Inverse(sourceFrame.rotation):Quaternion.identity)*(st.parent?st.parent.rotation:Quaternion.identity)*q;
                else alternateRotation=(sourceFrame?Quaternion.Inverse(sourceFrame.rotation):Quaternion.identity)*Quaternion.Euler(alternate);
            }
            else alternatePosition=P(st.parent?st.parent.TransformPoint(alternate):alternate);
            var candidates=st.GetComponentsInChildren<MeshFilter>(false).Where(Deck).OrderByDescending(m=>Vector3.Scale(m.sharedMesh.bounds.size,m.transform.lossyScale).sqrMagnitude).ToArray();
            if(candidates.Length==0)issues.Add("No rectangular deck in "+PathOf(st));
            foreach(var mf in candidates)Road(mf,pivot,true);
            var angle=Quaternion.Angle(initialRotation,alternateRotation);
            string kind=rotate?(angle>135?"center-rotation":"end-rotation"):Mathf.Abs(alternatePosition.y-initial.y)>.5f*factor?"vertical-translation":"translation";
            motions.Add(new LegacyMotion{source=PathOf(st),kind=kind,id=Id(source),body=pivot,positionA=initial,positionB=alternatePosition,rotationA=initialRotation,rotationB=alternateRotation});
            if(Vector3.Distance(initial,alternatePosition)<.001f&&angle<.01f)issues.Add("Zero travel control "+Id(source)+": "+PathOf(st));
            mappings.Add(new{source=PathOf(st),mechanism=kind,id=Id(source),initial,alternate=alternatePosition,angle,deckCount=candidates.Length,specification="Legacy travel and pivot; catalog deck components, independent specification"});
        }
        static void Portal(Transform st,int id,Transform exit0,Transform exit1)
        {
            if(!exit0||!exit1){issues.Add("Missing portal destination: "+PathOf(st));return;}
            var deck=st.GetComponentsInChildren<MeshFilter>().FirstOrDefault(Deck);
            var trigger=st.GetComponent<BoxCollider>();
            var entry=trigger?P(st.TransformPoint(trigger.center)):deck?P(deck.transform.TransformPoint(deck.sharedMesh.bounds.center+Vector3.up*deck.sharedMesh.bounds.extents.y)):P(st.position);
            if(deck)Road(deck,roads);
            var a=P(exit0.position);var b=P(exit1.position);
            var rig=Module("Mechanisms/M04",mechanisms);rig.name="Transfer ladder • "+id;
            var fixedVisual=rig.transform.Find("Visual_REPLACE_HERE");if(fixedVisual)fixedVisual.gameObject.SetActive(false);
            foreach(var t in rig.GetComponentsInChildren<Transform>(true))if(t.name.StartsWith("Anchor foot")||t.name.StartsWith("Ivory pedestal"))t.gameObject.SetActive(false);
            rig.transform.position=entry-Vector3.up*2.5075f;
            var body=rig.transform.Find("Rig_DO_NOT_REPLACE/MovingPart");
            var posA=body.localPosition;var posB=posA+Vector3.up*(b.y-a.y);
            var tb=trigger?new Bounds(P(trigger.bounds.center),D(trigger.bounds.size)*factor/(sourceFrame?sourceFrame.lossyScale.x:1)):default;
            motions.Add(new LegacyMotion{source=PathOf(st),kind="portal",id=id,body=body,positionA=posA,positionB=posB,rotationA=body.localRotation,rotationB=body.localRotation,portalEntry=entry,triggerBounds=tb,exitA=a,exitB=b});
            mappings.Add(new{source=PathOf(st),module="Mechanisms/M04",id,entry,exitA=a,exitB=b,specification="Legacy teleport destinations retained; ladder is transfer visualization, not walkable slope"});
        }
        static void Tower(Component component)
        {
            var t=component.transform;string type=component.GetType().Name;
            string kind=type=="TurretLazer"?"penguin":type=="TurretThrowStone"?"chicken":t.name.IndexOf("AOE",StringComparison.OrdinalIgnoreCase)>=0||type=="TurrentAOE"?"octopus":"crocodile";
            string key=kind=="penguin"?"Tower_03a_QIE_(1)":kind=="chicken"?"Tower_01_xiaoji":kind=="octopus"?"Tower_04_zhangyu":"Tower_02_eyu";
            var animal=t.GetComponentsInChildren<MeshFilter>().FirstOrDefault(m=>m.name.Contains(kind=="chicken"?"xiaoji":kind=="octopus"?"zhangyu":kind=="penguin"?"QIE":"eyu"));
            Vector3 position=P(t.position);Vector3 forward=D(animal?animal.transform.forward:t.forward);Vector3 end=position;
            if(kind=="penguin")
            {
                var a=Field(component,"beacon_0") as Transform;var b=Field(component,"beacon_1") as Transform;
                if(a&&b){position=P(a.position);end=P(b.position);}
                else issues.Add("Missing beam endpoint models: "+PathOf(t));
                var extra=Module("Facilities/"+key,towerRoot);extra.name="Penguin endpoint • "+t.name;extra.transform.position=end-Vector3.up*.3f*factor;extra.transform.rotation=Quaternion.LookRotation(position==end?Vector3.forward:position-end);
            }
            var go=Module("Facilities/"+key,towerRoot);go.name=kind+" • "+t.name;go.transform.position=position-Vector3.up*.3f*factor;
            go.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(forward,Vector3.up));
            towers.Add(new LegacyTower{source=PathOf(t),kind=kind,model=go.transform,position=position,forward=forward,beamEnd=end,range=(Field(component,"range") is float r?r:3)*factor});
            mappings.Add(new{source=PathOf(t),module="Facilities/"+key,kind,position,forward,beamEnd=end});
        }
        public static string Build(string source)
        {
            if(EditorApplication.isPlaying)throw new Exception("Build from Edit Mode");
            string name=Path.GetFileNameWithoutExtension(source),target=Output+"/"+name+"_Rebuilt.unity";
            if(File.Exists(target))throw new Exception("Target exists; refusing to overwrite: "+target);
            Directory.CreateDirectory(Output);Directory.CreateDirectory("Assets/_Development/LegacyRebuild/Materials");Directory.CreateDirectory(Docs+"/"+name);
            var previous=SceneManager.GetActiveScene();var s=EditorSceneManager.OpenScene(source,OpenSceneMode.Additive);Scene dest=default;
            try
            {
                var ts=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).Where(t=>t.gameObject.activeInHierarchy).ToArray();
                sourceFrame=ts.FirstOrDefault(t=>t.name=="TabletopRoot");factor=1.25f/.56f;
                var components=ts.SelectMany(t=>t.GetComponents<MonoBehaviour>()).Where(b=>b&&b.enabled).ToArray();
                dest=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(dest);
                root=Node(name+" • Template reconstruction",null,Vector3.zero);roads=Node("01 Roads",root,Vector3.zero);mechanisms=Node("02 Mechanisms",root,Vector3.zero);towerRoot=Node("03 Animal towers",root,Vector3.zero);
                map=root.gameObject.AddComponent<LegacyMap>();map.sourceScene=source;map.geometry=root;map.units=factor;map.sourceScale=sourceFrame?sourceFrame.lossyScale.x:1;
                surfaces=new List<MeshFilter>();motions=new List<LegacyMotion>();towers=new List<LegacyTower>();mappings=new List<object>();issues=new List<string>();maximumError=0;
                var start=ts.FirstOrDefault(t=>t.name=="Start");var finish=ts.FirstOrDefault(t=>t.name=="End");
                if(!start||!finish)throw new Exception("Missing Start/End anchor");map.entry=P(start.position);map.finish=P(finish.position);
                foreach(var mf in ts.Select(t=>t.GetComponent<MeshFilter>()).Where(m=>m&&m.sharedMesh&&m.sharedMesh.name=="Cube"))
                {
                    bool fixedRoad=(ParentName(mf.transform,"Road")||mf.transform.parent&&mf.transform.parent.name=="LevelRouteMesh")&&!mf.name.StartsWith("hiden")&&!mf.name.StartsWith("Start")&&!mf.name.StartsWith("End");
                    if(fixedRoad)Road(mf,roads);
                }
                var movers=components.Where(c=>new[]{"SwitchPathMovement","DynamicSwitchPathMovement","TabletopMechanism"}.Contains(c.GetType().Name)&&!PathOf(c.transform).Contains("Turrets")&&!PathOf(c.transform).Contains("Obstacle")&&!Bool(c,"isChangeMat")&&!Bool(c,"changeMaterial")).ToArray();
                foreach(var c in movers)Motion(c);
                foreach(var t in ts.Where(t=>t.GetComponents<MonoBehaviour>().Any(c=>c&&c.GetType().Name=="SwitchPathTeleport")||t.name.StartsWith("MovableTower")&&t.Find("TeleEnd0")))
                {
                    var c=t.GetComponents<MonoBehaviour>().FirstOrDefault(b=>b&&b.GetType().Name=="SwitchPathTeleport");
                    var change=t.GetComponentsInChildren<MonoBehaviour>().FirstOrDefault(b=>b&&(Bool(b,"changeMaterial")||Bool(b,"isChangeMat")));
                    Portal(t,c?Id(c):change?Id(change):102,t.Find("TeleEnd0"),t.Find("TeleEnd1"));
                }
                foreach(var c in components.Where(c=>new[]{"TurretShoot","TurretThrowStone","TurretLazer","TurrentAOE"}.Contains(c.GetType().Name)))Tower(c);
                foreach(var pair in new[]{Tuple.Create("Start",map.entry),Tuple.Create("Finish",map.finish)})
                {
                    // Source Start/End are spawn/exit beacons, often above the road, not road surfaces.
                    var g=Module("Roads/"+pair.Item1,roads);g.name=pair.Item1;g.transform.position=pair.Item2;
                }
                map.motions=motions.ToArray();map.towers=towers.ToArray();map.surfaces=surfaces.ToArray();map.controls=motions.Select(m=>m.id).Distinct().OrderBy(x=>x).ToArray();
                using(var nav=new LegacyNavigation(map)){map.bounds=new Bounds(map.entry,Vector3.one);foreach(var mf in surfaces)map.bounds.Encapsulate(mf.GetComponent<Renderer>().bounds);nav.Build();var route=nav.Query(0);
                    if(route.startFound){roads.Find("Start").position=nav.Closest(map.entry);map.entry=roads.Find("Start").position;}
                    if(route.endFound){roads.Find("Finish").position=nav.Closest(map.finish);map.finish=roads.Find("Finish").position;}
                    mappings.Add(new{anchorProjection="Spawn/exit beacons projected onto real source road; decorative gates excluded from navigation",startOffset=route.startSnap,endOffset=route.endSnap});}
                map.bounds=new Bounds(map.entry,Vector3.one);foreach(var mf in surfaces)map.bounds.Encapsulate(mf.GetComponent<Renderer>().bounds);foreach(var m in motions){map.bounds.Encapsulate(m.positionB);if(m.kind=="portal"){map.bounds.Encapsulate(m.exitA);map.bounds.Encapsulate(m.exitB);}}
                var camera=Node("Review Camera",root,Vector3.zero).gameObject.AddComponent<Camera>();map.view=camera;camera.orthographic=true;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.87f,.93f,.94f);camera.farClipPlane=1000;camera.nearClipPlane=.05f;
                camera.transform.position=map.bounds.center+new Vector3(1,1.4f,-1.8f).normalized*map.bounds.size.magnitude*1.5f;camera.transform.LookAt(map.bounds.center);camera.orthographicSize=map.bounds.size.magnitude*.55f;
                map.font=AssetDatabase.LoadAssetAtPath<Font>("Assets/_Game/Art/LegacyImported/UI/站酷仓耳渔阳体-W03.ttf");root.gameObject.AddComponent<LegacyViewer>();
                if(!EditorSceneManager.SaveScene(dest,target))throw new Exception("Save failed");
                File.WriteAllText(Docs+"/"+name+"/mapping.json",LegacyJson.Write(new{source,target,factor,maximumEndpointError=maximumError,controls=map.controls,mappings,issues,sourceSha256=Hash(source)}));
                return name+": "+surfaces.Count+" surfaces, "+motions.Count+" mechanisms / "+map.controls.Length+" controls, "+towers.Count+" weapons; endpoint error "+maximumError;
            }
            finally{if(dest.IsValid())EditorSceneManager.CloseScene(dest,true);EditorSceneManager.CloseScene(s,true);if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);}
        }
        public static string Hash(string path){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();}
        public static string RepairAnchors(string path)
        {
            var previous=SceneManager.GetActiveScene();var scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
            try
            {
                var m=scene.GetRootGameObjects().Select(g=>g.GetComponent<LegacyMap>()).First(x=>x);
                m.surfaces=m.surfaces.Where(f=>f.transform.parent.name!="Start"&&f.transform.parent.name!="Finish").ToArray();
                using(var nav=new LegacyNavigation(m)){nav.Build();m.entry=nav.Closest(m.entry);m.finish=nav.Closest(m.finish);}
                foreach(var p in new[]{Tuple.Create("Start",m.entry),Tuple.Create("Finish",m.finish)})
                {var t=m.transform.Find("01 Roads/"+p.Item1);t.position=p.Item2;foreach(var c in t.GetComponentsInChildren<Collider>())UnityEngine.Object.DestroyImmediate(c);}
                var source=EditorSceneManager.OpenScene(m.sourceScene,OpenSceneMode.Additive);
                try{var ts=source.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();sourceFrame=ts.FirstOrDefault(t=>t.name=="TabletopRoot");factor=m.units;
                    foreach(var tower in m.towers.Where(t=>t.kind=="penguin")){var t=ts.FirstOrDefault(x=>PathOf(x)==tower.source);var c=t.GetComponents<MonoBehaviour>().First(x=>x&&x.GetType().Name=="TurretLazer");var a=Field(c,"beacon_0") as Transform;var b=Field(c,"beacon_1") as Transform;if(a&&b){tower.position=P(a.position);tower.beamEnd=P(b.position);}}
                }finally{EditorSceneManager.CloseScene(source,true);}
                EditorSceneManager.SaveScene(scene,path);return "Repaired beacon projection and beam endpoints: "+path;
            }finally{EditorSceneManager.CloseScene(scene,true);if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);}
        }
    }
}
