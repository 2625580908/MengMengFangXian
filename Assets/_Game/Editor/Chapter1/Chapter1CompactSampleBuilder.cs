// Explicit 1-1 only; no menu, automatic invocation or SDK changes.
using System;
using System.Collections.Generic;
using System.Linq;
using CuteDefense.Chapter1;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace CuteDefense.EditorChapter1
{
    public static class Chapter1CompactSampleBuilder
    {
        const string Source="Assets/_Game/Scenes/PlayableLevels/Level_4.unity", Target="Assets/_Game/Scenes/PlayableLevels/Chapter1_1.unity";
        const string Data="Assets/_Game/Data/Chapter1CompactSample", Art="Assets/_Game/Art/Environment/CH01_Forest/Chapter1CompactSample";
        const string Existing="Assets/_Game/Data/Chapter1/";
        static readonly Vector3 S=new Vector3(0,2.4f,-2.2f), W=new Vector3(0,2.4f,-1.2f), I=new Vector3(0,2.4f,-.7f),
            J=new Vector3(0,2.4f,0), U=new Vector3(3.8f,2.4f,3.8f), G=new Vector3(3.8f,2.4f,4.6f);
        static int surfaceId;
        public static void Build()
        {
            Chapter1SampleBuilder.RequireEditMode(); surfaceId=0;
            string guid=AssetDatabase.AssetPathToGUID(Target); Check(!string.IsNullOrEmpty(guid),"Existing 1-1 GUID required");
            var scene=EditorSceneManager.OpenScene(Target,OpenSceneMode.Single);
            var table=scene.GetRootGameObjects().Single(x=>x.name=="TabletopRoot").GetComponent<TabletopLevel>();
            var ui=table.GetComponentInChildren<Chapter1UI>(true); Check(ui!=null,"Existing 1-1 UI required");
            var before=new UiSnapshot(ui);
            var oldEnvironment=table.transform.Find("Environment"); var oldGraph=table.Graph;
            // Previous sample retired components while retaining complete legacy models/stations.
            var oldTurrets=table.transform.Find("Gameplay/Turrets");
            var oldObjects=table.GetComponentsInChildren<TurretLevel>(true).Select(x=>x.gameObject)
                .Concat(table.GetComponentsInChildren<TabletopMechanism>(true).Select(x=>x.gameObject))
                .Concat(table.GetComponentsInChildren<SpawnPointBinding>(true).Select(x=>x.gameObject)).Distinct().ToArray();
            var sourceScene=EditorSceneManager.OpenScene(Source,OpenSceneMode.Additive);
            var sourceTable=sourceScene.GetRootGameObjects().Single(x=>x.name=="TabletopRoot").GetComponent<TabletopLevel>();
            var sourceArt=sourceTable.transform.Find("Environment/Level4 approved art");
            Check(sourceArt!=null,"Approved Level4 art missing"); var architecture=sourceArt.Find("Architecture");
            var environment=Child(table.transform,"Compact replacement staging"); var frame=Child(environment,"Compact short court");
            var ivory=architecture.Find("Ivory perimeter").GetComponent<MeshRenderer>().sharedMaterial;
            var water=architecture.Find("Water").GetComponent<MeshRenderer>().sharedMaterial;
            var original=sourceArt.Find("Three original mechanisms/Mechanism 2");
            Check(original!=null && original.GetComponent<TabletopMechanism>().rotate,"True rotating original M2 required");
            var body=original.Find("Coral bridge").GetComponent<MeshFilter>().sharedMesh;
            Check(Mathf.Abs(body.bounds.size.x-.62f)<.0001f && Mathf.Abs(body.bounds.size.z-2.1236916f)<.0001f,"Original bridge metrics differ");
            var mechanism=Mechanism(frame,original,architecture);
            var towerRoot=Child(frame,"Fixed towers"); var bindings=sourceTable.GetComponentsInChildren<TowerSlotBinding>(true);
            var towers=new[]{
                Tower(bindings.Single(x=>x.slotId=="slot.octopus"),sourceTable.transform,towerRoot,"A.octopus","章鱼 · 固定A群攻",new Vector3(-1.8f,2.4f,3.3f),"Octopus"),
                Tower(bindings.Single(x=>x.slotId=="slot.middle"),sourceTable.transform,towerRoot,"B.crocodile","鳄鱼 · 固定B单体",new Vector3(4.05f,2.4f,-1.8f),"Crocodile")};
            var graph=frame.gameObject.AddComponent<TabletopRouteGraph>(); graph.chapterOneRules=true; graph.compactChoiceSample=true;
            Roads(graph,body); Architecture(frame,architecture,ivory,water,graph);
            Gate(architecture.Find("ForestCourt_EntryGateTower"),frame,S,"S Blue source gate");
            Gate(architecture.Find("ForestCourt_ExitGateTower"),frame,G,"G Red sole goal");
            EditorSceneManager.CloseScene(sourceScene,true); // Close read-only source without saving.
            foreach(var old in oldObjects) if(old!=null) Object.DestroyImmediate(old);
            if(oldTurrets!=null) Object.DestroyImmediate(oldTurrets.gameObject);
            if(oldGraph!=null) Object.DestroyImmediate(oldGraph);
            if(oldEnvironment!=null) Object.DestroyImmediate(oldEnvironment.gameObject);
            environment.name="Environment"; table.Graph=graph;
            var spawn=Child(frame,"S Source anchor").gameObject.AddComponent<SpawnPointBinding>();
            spawn.spawnPointId="spawn.entry"; spawn.displayName="蓝门入口"; spawn.roadIndex=0; spawn.transform.localPosition=S;
            Child(frame,"W Waiting before commitment").localPosition=W;
            Child(frame,"I Reservation becomes occupation").localPosition=I; Child(frame,"U Short merge").localPosition=U;
            table.GetComponent<LevelContext>().definition=Definition(towers);
            var lesson=table.GetComponent<CompactSampleLesson>(); if(lesson==null) lesson=table.gameObject.AddComponent<CompactSampleLesson>();
            lesson.graph=graph; lesson.mechanism=mechanism;
            Chapter1SampleBuilder.ConfigureSpawner(table,0); BindUi(ui,towers,mechanism);
            table.bottom=-.24f; table.contentCenterHeight=1.2f*.064f; table.depthMetres=8.7f*.064f;
            if(table.manipulation!=null && table.manipulation.handle!=null)
            {
                var handle=table.manipulation.handle;
                handle.transform.position=table.transform.TransformPoint(new Vector3(1.05f,-.18f,1.35f));
                var foundation=frame.Find("Foundation").GetComponent<MeshFilter>();
                var localCorners=Chapter1SampleBuilder.Corners(foundation.sharedMesh.bounds)
                    .Select(p=>handle.transform.InverseTransformPoint(foundation.transform.TransformPoint(p))).ToArray();
                var bounds=new Bounds(localCorners[0],Vector3.zero);
                foreach(var p in localCorners.Skip(1)) bounds.Encapsulate(p);
                var hit=handle.GetComponent<BoxCollider>();
                Check(hit!=null,"Existing tabletop grab collider missing");
                hit.center=bounds.center; hit.size=bounds.size;
                handle.surface=foundation.GetComponent<Renderer>();
                Check(localCorners.All(p=>Mathf.Abs(p.x-bounds.center.x)<=bounds.extents.x+.00001f &&
                    Mathf.Abs(p.y-bounds.center.y)<=bounds.extents.y+.00001f && Mathf.Abs(p.z-bounds.center.z)<=bounds.extents.z+.00001f),
                    "Compact grab collider does not enclose foundation");
            }
            before.AssertUnchanged(); Validate(table,mechanism,body);
            GameDataValidation.Validate(table.GetComponent<LevelContext>().definition,table.GetComponent<LevelContext>());
            EditorSceneManager.MarkSceneDirty(scene); Check(EditorSceneManager.SaveScene(scene,Target),"Save 1-1 failed");
            Check(AssetDatabase.AssetPathToGUID(Target)==guid,"1-1 GUID changed");
            Debug.Log("[Compact1-1] saved existing 1-1: original M2 deck, fixed O/C, ten roads/no bypass, capacity3, B initial; existing UI layout preserved. Play verification required.");
        }
        static TabletopMechanism Mechanism(Transform frame,Transform source,Transform architecture)
        {
            var pivot=Child(frame,"M1"); pivot.localPosition=J;
            var assembly=Object.Instantiate(source.gameObject,pivot,false).transform; Unpack(assembly.gameObject);
            assembly.name="Original moving assembly"; assembly.localPosition=Vector3.zero;
            assembly.localRotation=Quaternion.Euler(0,180,0); assembly.localScale=Vector3.one;
            foreach(var x in assembly.GetComponentsInChildren<TabletopHitProxy>(true)) Object.DestroyImmediate(x);
            foreach(var x in assembly.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(x);
            foreach(var x in assembly.GetComponentsInChildren<TabletopTarget>(true)) Object.DestroyImmediate(x);
            foreach(var x in assembly.GetComponentsInChildren<SwitchPathTrigger>(true)) Object.DestroyImmediate(x);
            // RequireComponent: remove dependent bindings before their required mechanism.
            foreach(var x in assembly.GetComponentsInChildren<MechanismBinding>(true)) Object.DestroyImmediate(x);
            foreach(var x in assembly.GetComponentsInChildren<TabletopMechanism>(true)) Object.DestroyImmediate(x);
            var aim=assembly.Find("Mechanism aim"); if(aim!=null) Object.DestroyImmediate(aim.gameObject);
            var m=pivot.gameObject.AddComponent<TabletopMechanism>(); m.id=2; m.chapterOneKind=ChapterOneMechanismKind.M1; m.rotate=true;
            m.initialAlternate=true; m.sampleCapacity=3; m.endpointTurnDegrees=90; m.animationSeconds=.6f; m.cooldownSeconds=4; m.exitClearance=.36f;
            var binding=pivot.gameObject.AddComponent<MechanismBinding>(); binding.instanceId="m1"; binding.displayName="M1 北A / 东B";
            pivot.gameObject.AddComponent<SwitchPathTrigger>().id=2;
            var target=pivot.gameObject.AddComponent<TabletopTarget>(); target.id=2;
            target.renderers=assembly.GetComponentsInChildren<MeshRenderer>(true).Cast<Renderer>().ToArray();
            target.outlineMeshes=target.renderers.Select(x=>x.GetComponent<MeshFilter>().sharedMesh).ToArray();
            var body=assembly.Find("Coral bridge"); body.gameObject.layer=LayerMask.NameToLayer("Lu");
            body.gameObject.AddComponent<MeshCollider>().sharedMesh=body.GetComponent<MeshFilter>().sharedMesh;
            body.gameObject.AddComponent<TabletopHitProxy>().target=target; target.aimAnchor=body;
            var fixedRoot=Child(frame,"Fixed pivot");
            var ring=Object.Instantiate(architecture.Find("PivotGearRing").gameObject,fixedRoot,false).transform;
            ring.name="PivotGearRing"; ring.localPosition=J+new Vector3(0,-.075f,0); // Keep original authored .62, mesh and end seat.
            var axle=Object.Instantiate(architecture.Find("Narrow pivot axle").gameObject,fixedRoot,false).transform;
            axle.name="Narrow pivot axle"; axle.localPosition=Vector3.zero; axle.localRotation=Quaternion.identity; axle.localScale=Vector3.one;
            var filter=axle.GetComponent<MeshFilter>(); var copy=Object.Instantiate(filter.sharedMesh); var v=copy.vertices;
            float bottom=copy.bounds.min.y, height=copy.bounds.size.y;
            for(int i=0;i<v.Length;i++) v[i]=new Vector3(v[i].x-.784f,(v[i].y-bottom)/height*2.18f,v[i].z+1.46f);
            copy.vertices=v; copy.RecalculateBounds(); copy.RecalculateNormals(); filter.sharedMesh=SaveMesh("M1_fixed_axle_2_18",copy);
            foreach(var c in fixedRoot.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            return m;
        }
        static TowerSlotBinding Tower(TowerSlotBinding source,Transform sourceTable,Transform parent,string id,string title,Vector3 position,string kind)
        {
            var clone=Object.Instantiate(source.gameObject,parent,false); Unpack(clone); clone.name=id; var t=clone.transform;
            t.localPosition=sourceTable.InverseTransformPoint(source.transform.position); t.localRotation=Quaternion.Inverse(sourceTable.rotation)*source.transform.rotation;
            t.localScale=Divide(source.transform.lossyScale,sourceTable.lossyScale);
            var links=clone.GetComponentsInChildren<TabletopTowerPlacementLink>(true); foreach(var link in links) link.enabled=false;
            float deltaY=position.y-t.localPosition.y; t.localPosition=position;
            foreach(var link in links)
            {
                link.transform.position-=parent.TransformVector(Vector3.up*deltaY);
                foreach(Transform child in link.transform)
                {
                    if(child.name=="Foot") continue;
                    if(child.name=="Slender shaft")
                    {
                        var filter=child.GetComponent<MeshFilter>(); var mesh=Object.Instantiate(filter.sharedMesh); var v=mesh.vertices;
                        var local=v.Select(p=>parent.InverseTransformPoint(child.TransformPoint(p))).ToArray(); float lo=local.Min(p=>p.y), hi=local.Max(p=>p.y);
                        for(int i=0;i<v.Length;i++){var p=local[i];p.y+=deltaY*Mathf.Clamp01((p.y-lo)/(hi-lo));v[i]=child.InverseTransformPoint(parent.TransformPoint(p));}
                        mesh.vertices=v;mesh.RecalculateBounds();mesh.RecalculateNormals();filter.sharedMesh=SaveMesh(id.Replace('.','_')+"_shaft",mesh);
                    }
                    else child.position+=parent.TransformVector(Vector3.up*deltaY);
                }
                link.stationLocalPosition=link.transform.localPosition; link.artLocalPosition=link.art.localPosition; link.enabled=true;
            }
            var binding=clone.GetComponent<TowerSlotBinding>();binding.slotId=id;binding.displayName=title;
            clone.GetComponent<TurretLevel>().currentLevel=1;
            new ResolvedTower(new TowerSelection{definition=AssetDatabase.LoadAssetAtPath<TowerDefinition>(Existing+"Tower_"+kind+".asset")}).Apply(clone.GetComponent<TurretLevel>());
            foreach(var proxy in clone.GetComponentsInChildren<TabletopHitProxy>(true)) Object.DestroyImmediate(proxy);
            foreach(var target in clone.GetComponentsInChildren<TabletopTarget>(true)) target.enabled=false;
            return binding;
        }
        static void Roads(TabletopRouteGraph graph,Mesh body)
        {
            TabletopRouteGraph.Road R(string name,int[] next,params Vector3[] points)=>new TabletopRouteGraph.Road{
                name=name,next=next,lane=0,points=points.Select(p=>new TabletopRouteGraph.Point{frame=graph.transform,local=p}).ToArray()};
            graph.roads=new[]{
                R("0 Source to W",new[]{1,2},S,W),R("1 A fixed reservation throat",new[]{3},W,I),R("2 B fixed reservation throat",new[]{4},W,I),
                R("3 A M1 occupation",new[]{5},BridgePoints(body,false)),R("4 B M1 occupation",new[]{6},BridgePoints(body,true)),
                R("5 A fixed landing and rise",new[]{7},new Vector3(0,2.333f,2.8f),new Vector3(0,2.4f,3.4f),new Vector3(0,2.4f,3.8f)),
                R("6 B fixed landing and rise",new[]{8},new Vector3(2.8f,2.333f,0),new Vector3(3.4f,2.4f,0),new Vector3(3.8f,2.4f,0)),
                R("7 A return to U",new[]{9},new Vector3(0,2.4f,3.8f),U),R("8 B return to U",new[]{9},new Vector3(3.8f,2.4f,0),U),R("9 Sole common goal",Array.Empty<int>(),U,G)};
            foreach(int i in new[]{1,2,3,4}){graph.roads[i].condition=2;graph.roads[i].alternate=i==2||i==4;}
            graph.roads[1].admissionMechanism=graph.roads[2].admissionMechanism=2;graph.roads[3].mechanism=graph.roads[4].mechanism=2;
        }
        static Vector3[] BridgePoints(Mesh mesh,bool east)
        {
            var points=new List<Vector3>{I,J};
            var distances=new SortedSet<float>(mesh.vertices.Select(v=>-v.z).Where(z=>z>=.48f&&z<=2.49f));distances.Add(.48f);distances.Add(2.49f);
            foreach(float z in distances){float y=2.4f+SurfaceY(mesh,0,-z);points.Add(east?new Vector3(z,y,0):new Vector3(0,y,z));}
            points.Add(east?new Vector3(2.8f,2.333f,0):new Vector3(0,2.333f,2.8f));return points.ToArray();
        }
        static float SurfaceY(Mesh mesh,float x,float z)
        {
            float top=float.NegativeInfinity;var v=mesh.vertices;var triangles=mesh.triangles;
            for(int i=0;i<triangles.Length;i+=3)
            {
                var a=v[triangles[i]];var b=v[triangles[i+1]];var c=v[triangles[i+2]];
                float den=(b.z-c.z)*(a.x-c.x)+(c.x-b.x)*(a.z-c.z);if(Mathf.Abs(den)<.0000001f)continue;
                float u=((b.z-c.z)*(x-c.x)+(c.x-b.x)*(z-c.z))/den, w=((c.z-a.z)*(x-c.x)+(a.x-c.x)*(z-c.z))/den, t=1-u-w;
                if(u>=-.0001f&&w>=-.0001f&&t>=-.0001f)top=Mathf.Max(top,u*a.y+w*b.y+t*c.y);
            }
            Check(!float.IsNegativeInfinity(top),"Missing original top at "+z);return top;
        }
        static void Architecture(Transform frame,Transform source,Material ivory,Material water,TabletopRouteGraph graph)
        {
            var roads=Child(frame,"Fixed roads");Slab(roads,"Source waiting road",S,I,1,ivory);
            var head=new List<Vector3>{new Vector3(-.5f,2.4f,-.7f),new Vector3(.5f,2.4f,-.7f)};float angle=Mathf.Acos(.31f/.48f);
            for(int i=0;i<=40;i++){float a=Mathf.Lerp(-angle,Mathf.PI+angle,i/40f);head.Add(new Vector3(.48f*Mathf.Cos(a),2.4f,.48f*Mathf.Sin(a)));}
            Surface(roads,"Fixed circular inlet head",head.ToArray(),.22f,ivory);
            Slab(roads,"A landing",new Vector3(0,2.333f,2.49f),new Vector3(0,2.333f,2.8f),1,ivory);
            Slab(roads,"B landing",new Vector3(2.49f,2.333f,0),new Vector3(2.8f,2.333f,0),1,ivory);
            foreach(int i in new[]{5,6,7,8,9})for(int n=1;n<graph.roads[i].points.Length;n++)
                Slab(roads,(i==5?"A return rise":i==6?"B return rise":"Road "+i)+"_"+n,graph.roads[i].points[n-1].local,graph.roads[i].points[n].local,1,ivory);
            foreach(var p in new[]{new Vector3(0,2.4f,3.8f),new Vector3(3.8f,2.4f,0),U,S,G})
                Surface(roads,"Horizontal corner platform",new[]{p+new Vector3(-.5f,0,-.5f),p+new Vector3(.5f,0,-.5f),p+new Vector3(.5f,0,.5f),p+new Vector3(-.5f,0,.5f)},.22f,ivory);
            Surface(frame,"Foundation",new[]{new Vector3(-2.9f,-.12f,-3),new Vector3(5,-.12f,-3),new Vector3(5,-.12f,5.7f),new Vector3(-2.9f,-.12f,5.7f)},.12f,ivory);
            Surface(frame,"Water",new[]{new Vector3(-2.8f,-.04f,-2.9f),new Vector3(4.9f,-.04f,-2.9f),new Vector3(4.9f,-.04f,5.6f),new Vector3(-2.8f,-.04f,5.6f)},.02f,water,false);
            var arcade=source.Find("Refined shared arcades");
            var arch=arcade.GetComponentsInChildren<MeshFilter>(true).First(x=>x.name.Contains("closed slope vault"));
            FitArchitecture(arch,frame,"A return arch",new Bounds(new Vector3(1.9f,1.61f,3.8f),new Vector3(2,1.12f,.66f)));
            FitArchitecture(arch,frame,"B return arch",new Bounds(new Vector3(3.8f,1.61f,1.9f),new Vector3(.66f,1.12f,2)));
            var pier=arcade.GetComponentsInChildren<MeshFilter>(true).First(x=>x.name=="Shared pier");
            foreach(var p in new[]{new Vector2(0,-2.2f),new Vector2(0,-1.2f),new Vector2(0,3.6f),new Vector2(3.6f,0),new Vector2(.9f,3.8f),new Vector2(2.9f,3.8f),new Vector2(3.8f,.9f),new Vector2(3.8f,2.9f),new Vector2(3.8f,4.6f)})
                FitArchitecture(pier,frame,"Original court pier",new Bounds(new Vector3(p.x,1.09f,p.y),new Vector3(.34f,2.18f,.34f)));
        }
        static void Gate(Transform source,Transform frame,Vector3 position,string name)
        {
            var pavilion=source.Find("05 Pavilion");var clone=Object.Instantiate(pavilion.gameObject,frame,false).transform;Unpack(clone.gameObject);clone.name=name;
            var threshold=pavilion.Find("Threshold").GetComponent<Renderer>();
            var p=Chapter1SampleBuilder.Corners(threshold.bounds).Select(pavilion.InverseTransformPoint).ToArray();
            var anchor=new Vector3((p.Min(v=>v.x)+p.Max(v=>v.x))*.5f,p.Max(v=>v.y),(p.Min(v=>v.z)+p.Max(v=>v.z))*.5f);
            clone.localRotation=Quaternion.identity;clone.localScale=Vector3.one;clone.localPosition=position-anchor;
            foreach(var collider in clone.GetComponentsInChildren<Collider>(true))Object.DestroyImmediate(collider);
        }
        static void FitArchitecture(MeshFilter source,Transform frame,string name,Bounds destination)
        {
            // Architectural fitting only. Mechanism meshes never enter this helper.
            var t=Child(frame,name);var mesh=source.sharedMesh;var size=mesh.bounds.size;
            bool turn=(size.x>size.z)!=(destination.size.x>destination.size.z);
            t.localRotation=turn?Quaternion.Euler(0,90,0):Quaternion.identity;
            t.localScale=Divide(turn?new Vector3(destination.size.z,destination.size.y,destination.size.x):destination.size,size);
            t.localPosition=destination.center-t.localRotation*Vector3.Scale(mesh.bounds.center,t.localScale);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;t.gameObject.AddComponent<MeshRenderer>().sharedMaterials=source.GetComponent<MeshRenderer>().sharedMaterials;
        }
        static LevelDefinition Definition(TowerSlotBinding[] towers)
        {
            var waves=Own<WaveSchedule>("Waves","compact.waves","1-1 短拱庭教学");
            SpawnGroup Group(int count,int enemy,float gap)=>new SpawnGroup{displayName=enemy==1?"紧火群":"稀疏火兵",enemy=new EnemySelection{definition=AssetDatabase.LoadAssetAtPath<EnemyDefinition>(Existing+"Enemy_"+enemy+".asset")},spawnPointId="spawn.entry",count=count,gapSeconds=gap,startAtSeconds=0};
            waves.rounds=new[]{
                new WaveRound{id="compact.a",displayName="先切A · 6火群",purpose="亲手A后开波，观察章鱼群攻",groups=new[]{Group(6,1,.35f)}},
                new WaveRound{id="compact.b",displayName="再切B · 2常规火兵",purpose="亲手B后开波，观察鳄鱼单体",groups=new[]{Group(2,0,3.5f)}},
                new WaveRound{id="compact.switch",displayName="战中A转B",purpose="先A紧群；真实尾清后8秒有限操作窗，后组照常出发",groups=new[]{Group(6,1,.35f),Group(2,0,3.5f)}}};
            var deployment=Own<LevelDeployment>("Deployment","compact.deployment","固定两塔与M1");
            deployment.towers=towers.Select((t,i)=>new TowerAssignment{slotId=t.slotId,displayName=t.displayName,initialNodeId="level_1",tower=new TowerSelection{definition=AssetDatabase.LoadAssetAtPath<TowerDefinition>(Existing+"Tower_"+(i==0?"Octopus":"Crocodile")+".asset")}}).ToArray();
            deployment.mechanisms=new[]{new MechanismAssignment{instanceId="m1",displayName="M1 北A / 东B",definition=AssetDatabase.LoadAssetAtPath<MechanismDefinition>(Existing+"Mechanism_M1.asset")}};
            var level=Own<LevelDefinition>("Level","compact.level1","1-1 · 短拱庭二选一");
            level.rules=AssetDatabase.LoadAssetAtPath<CombatRules>(Existing+"Rules.asset");level.waves=waves;level.deployment=deployment;
            level.presentation=AssetDatabase.LoadAssetAtPath<LevelPresentation>(Existing+"Presentation.asset");level.startMoney=120;level.startLives=8;level.enemySpeedScale=1;
            foreach(var asset in new Object[]{waves,deployment,level}){EditorUtility.SetDirty(asset);AssetDatabase.SaveAssetIfDirty(asset);}return level;
        }
        static void BindUi(Chapter1UI ui,TowerSlotBinding[] towers,TabletopMechanism m)
        {
            Check(ui.upgrades.Length>0||ui.operations.Length>0,"Existing operation card required");var button=ui.upgrades.Length>0?ui.upgrades[0]:ui.operations[0];button.GetComponentInChildren<Text>(true).text="切换A/B";
            foreach(var refund in ui.refunds)refund.interactable=false;
            if(ui.towerLabels.Length>0)ui.mechanisms=ui.towerLabels[0];ui.mechanisms.text="M1 · 北A / 东B";ui.towers=towers;ui.towerLabels=Array.Empty<Text>();ui.upgrades=ui.refunds=Array.Empty<Button>();
            ui.operations=new[]{button};ui.mechanismBindings=new[]{m};ui.title.text="森林遗迹 · 1-1";ui.tutorial.text="塔固定；观察来敌，亲手选择M1。";
            foreach(var text in ui.GetComponentsInChildren<Text>(true))if(text.name=="Sample boundary")text.text="北A章鱼 / 东B鳄鱼 · 只操作M1";
        }
        static void Validate(TabletopLevel table,TabletopMechanism m,Mesh body)
        {
            Check(table.transform.localScale==Vector3.one*.064f,"Tabletop scale changed");
            Check(m.transform.localScale==Vector3.one&&m.transform.Find("Original moving assembly").localScale==Vector3.one,"Mechanism scale forbidden");
            Check(m.transform.Find("Original moving assembly/Coral bridge").GetComponent<MeshFilter>().sharedMesh==body,"Original body replaced");
            Check(table.Graph.roads.Length==10&&table.Graph.roads.All(r=>r.bypass<0&&!r.portal&&r.lane==0),"Two-choice/no-bypass graph violated");
            foreach(var road in table.Graph.roads)foreach(int next in road.next)Check(Vector3.Distance(road.points.Last().World,table.Graph.roads[next].points[0].World)<.00001f,"Disconnected: "+road.name);
            var mechanisms=table.GetComponentsInChildren<TabletopMechanism>(true);
            Check(mechanisms.Length==1 && mechanisms[0]==m && m.GetComponent<MechanismBinding>()!=null,
                "Expected only bound pivot M1; actual: "+string.Join("; ",mechanisms.Select(x=>x.transform.parent.name+"/"+x.name+" id="+x.id+" bound="+(x.GetComponent<MechanismBinding>()!=null))));
            var towers=table.GetComponentsInChildren<TowerSlotBinding>(true);
            Check(towers.Length==2,"Exactly two towers required");
            var shots=table.GetComponentsInChildren<TurretShoot>(true);
            Check(shots.Length==2 && shots.All(x=>towers.Contains(x.GetComponent<TowerSlotBinding>())),"Only the two court towers may attack");
            Check(table.transform.Find("Gameplay/Turrets")==null && table.GetComponentsInChildren<TurretLazer>(true).Length==0 &&
                table.GetComponentsInChildren<TurretThrowStone>(true).Length==0 && table.GetComponentsInChildren<TurrentAOE>(true).Length==0,
                "Legacy actor group or extra attack scripts remain");
            Check(m.sampleCapacity==3&&m.initialAlternate&&m.endpointTurnDegrees==90,"Mechanism setup differs");
        }
        sealed class UiSnapshot
        {
            readonly RectTransform[] rects;readonly string[] poses;readonly Text[] texts;readonly Font[] fonts;readonly int[] sizes;readonly Color[] colors;readonly Graphic[] graphics;readonly Color[] graphicColors;
            public UiSnapshot(Chapter1UI ui){rects=ui.GetComponentsInChildren<RectTransform>(true);poses=rects.Select(x=>EditorJsonUtility.ToJson(x)).ToArray();texts=ui.GetComponentsInChildren<Text>(true);fonts=texts.Select(x=>x.font).ToArray();sizes=texts.Select(x=>x.fontSize).ToArray();colors=texts.Select(x=>x.color).ToArray();graphics=ui.GetComponentsInChildren<Graphic>(true);graphicColors=graphics.Select(x=>x.color).ToArray();}
            public void AssertUnchanged(){for(int i=0;i<rects.Length;i++)Check(rects[i]!=null&&EditorJsonUtility.ToJson(rects[i])==poses[i],"UI RectTransform changed");for(int i=0;i<texts.Length;i++)Check(texts[i].font==fonts[i]&&texts[i].fontSize==sizes[i]&&texts[i].color==colors[i],"UI font/style changed");for(int i=0;i<graphics.Length;i++)Check(graphics[i].color==graphicColors[i],"UI color changed");}
        }
        static Transform Child(Transform parent,string name){var t=new GameObject(name).transform;t.SetParent(parent,false);return t;}
        static void Unpack(GameObject go){if(PrefabUtility.IsPartOfPrefabInstance(go))PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(go),PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);}
        static Vector3 Divide(Vector3 a,Vector3 b)=>new Vector3(a.x/b.x,a.y/b.y,a.z/b.z);
        static void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
        static void Folder(string p){if(AssetDatabase.IsValidFolder(p))return;int i=p.LastIndexOf('/');Folder(p.Substring(0,i));AssetDatabase.CreateFolder(p.Substring(0,i),p.Substring(i+1));}
        static T Own<T>(string name,string id,string title) where T:NamedDataAsset{Folder(Data);string p=Data+"/"+name+".asset";var a=AssetDatabase.LoadAssetAtPath<T>(p);if(a==null){a=ScriptableObject.CreateInstance<T>();AssetDatabase.CreateAsset(a,p);}a.id=id;a.displayName=title;a.description="Only compact 1-1; combat parameters unchanged.";return a;}
        static Mesh SaveMesh(string name,Mesh mesh){Folder(Art);string p=Art+"/"+name+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(p);if(old==null){mesh.name=name;AssetDatabase.CreateAsset(mesh,p);return mesh;}EditorUtility.CopySerialized(mesh,old);Object.DestroyImmediate(mesh);EditorUtility.SetDirty(old);AssetDatabase.SaveAssetIfDirty(old);return old;}
        static void Slab(Transform parent,string name,Vector3 a,Vector3 b,float width,Material material){Vector3 side=(Mathf.Abs(a.x-b.x)<.0001f?Vector3.right:Vector3.forward)*width*.5f;Surface(parent,name,new[]{a-side,a+side,b+side,b-side},.22f,material);}
        static void Surface(Transform parent,string name,Vector3[] top,float thickness,Material material,bool collision=true)
        {
            var v=new List<Vector3>();var tri=new List<int>();
            void Triangle(Vector3 a,Vector3 b,Vector3 c){int i=v.Count;v.Add(a);v.Add(b);v.Add(c);tri.Add(i);tri.Add(i+1);tri.Add(i+2);}
            bool reverse=Vector3.Cross(top[1]-top[0],top[2]-top[0]).y<0;
            for(int i=1;i+1<top.Length;i++){if(reverse)Triangle(top[0],top[i+1],top[i]);else Triangle(top[0],top[i],top[i+1]);}
            for(int i=0;i<top.Length;i++){int j=(i+1)%top.Length;Vector3 a=top[i],b=top[j],c=b-Vector3.up*thickness,d=a-Vector3.up*thickness;if(reverse){Triangle(a,b,c);Triangle(a,c,d);}else{Triangle(a,c,b);Triangle(a,d,c);}}
            var mesh=new Mesh();mesh.SetVertices(v);mesh.SetTriangles(tri,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            var t=Child(parent,name);t.gameObject.AddComponent<MeshFilter>().sharedMesh=SaveMesh("Surface_"+(surfaceId++)+"_"+name.Replace(' ','_'),mesh);t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
            if(collision)t.gameObject.AddComponent<MeshCollider>().sharedMesh=t.GetComponent<MeshFilter>().sharedMesh;
        }
    }
}
