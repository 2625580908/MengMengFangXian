using System;
using System.Collections.Generic;
using System.Linq;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CuteDefense.EditorChapter1
{
    // Explicit authoring helper for copies of the original water court. Never saves scenes or changes shared art.
    public static class Chapter1OriginalTowerBuilder
    {
        const string Data = "Assets/_Game/Data/Chapter1/";
        const string Geometry = "Assets/_Game/Data/Chapter1Rebuilt/TowerGeometry";
        public static TowerSlotBinding[] Configure(TabletopLevel table, int level)
        {
            Require(!Application.isPlaying && level>=2 && level<=5,"Configure requires edit mode and level 2..5");
            var frame=table.transform.Find("Environment/Level4 approved art");
            Require(frame!=null && table.Graph!=null,"Original art/route graph missing");
            var original=table.GetComponentsInChildren<TowerSlotBinding>(true).ToDictionary(x=>x.slotId);
            Require(new[]{"slot.octopus","slot.middle","slot.exit","slot.penguins","slot.chicken"}.All(original.ContainsKey),"Requires original Level4 tower assemblies");
            foreach(var binding in original.Values)
                if(PrefabUtility.IsPartOfPrefabInstance(binding))
                    PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(binding),PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            var result=new List<TowerSlotBinding>();
            void Direct(string oldId,string id,string kind,Vector3 position)
            {
                var binding=original[oldId];
                PlaceAssembly(binding,frame,position,level,id);
                Activate(binding,id,kind);
                result.Add(binding);
            }
            void Penguins(string id)
            {
                var binding=original["slot.penguins"];
                ConfigurePenguins(table,frame,binding,level,id);
                Activate(binding,id,"Penguin"); result.Add(binding);
            }
            Direct("slot.octopus","A.octopus","Octopus",new Vector3(-3f,4.83f,-2.86f));
            if(level==4) Penguins("A.penguin");
            if(level==3) Penguins("B.penguin");
            if(level==5)
            {
                Direct("slot.exit","A.crocodile","Crocodile",new Vector3(-3,6.1f,-5.8f));
                Penguins("B.penguin");
            }
            else Direct("slot.middle","B.crocodile","Crocodile",new Vector3(6.15f,5.5f,.5f));
            if(level>=4)
            {
                var rabbit=original["slot.chicken"];
                ReplaceChicken(rabbit,original["slot.middle"].GetComponent<TurretShoot>());
                PlaceAssembly(rabbit,frame,new Vector3(6.15f,4.84f,4.2f),level,"B.rabbit");
                Activate(rabbit,"B.rabbit","Rabbit"); result.Add(rabbit);
            }
            foreach(var unused in original.Values.Where(x=>!result.Contains(x))) Retire(unused);
            Validate(table,level);
            return result.ToArray();
        }
        static void Activate(TowerSlotBinding binding,string id,string kind)
        {
            binding.slotId=id; binding.displayName=id[0]+"路 · "+(kind=="Octopus"?"章鱼":kind=="Crocodile"?"鳄鱼":kind=="Penguin"?"双企鹅":"电耳兔");
            binding.GetComponent<TurretLevel>().currentLevel=1;
            var definition=AssetDatabase.LoadAssetAtPath<TowerDefinition>(Data+"Tower_"+kind+".asset");
            Require(definition!=null,"Missing chapter tower definition: "+kind);
            new ResolvedTower(new TowerSelection { definition=definition }).Apply(binding.GetComponent<TurretLevel>());
            RefreshTarget(binding);
            foreach(var link in binding.GetComponentsInChildren<TabletopTowerPlacementLink>(true)) CacheLink(link);
        }
        static void Retire(TowerSlotBinding binding)
        {
            var root=binding.gameObject;
            foreach(var collider in root.GetComponentsInChildren<Collider>(true)) collider.enabled=false;
            foreach(var proxy in root.GetComponentsInChildren<TabletopHitProxy>(true)) Object.DestroyImmediate(proxy);
            foreach(var target in root.GetComponentsInChildren<TabletopTarget>(true)) target.enabled=false;
            Object.DestroyImmediate(binding);
            foreach(var attack in root.GetComponentsInChildren<TurretShoot>(true)) Object.DestroyImmediate(attack);
            foreach(var attack in root.GetComponentsInChildren<TurretLazer>(true)) Object.DestroyImmediate(attack);
            foreach(var attack in root.GetComponentsInChildren<TurretThrowStone>(true)) Object.DestroyImmediate(attack);
            foreach(var attack in root.GetComponentsInChildren<TurrentAOE>(true)) Object.DestroyImmediate(attack);
            foreach(var tower in root.GetComponentsInChildren<TurretLevel>(true)) Object.DestroyImmediate(tower);
        }
        static void PlaceAssembly(TowerSlotBinding binding,Transform frame,Vector3 position,int level,string id)
        {
            var delta=position-frame.InverseTransformPoint(binding.transform.position);
            binding.transform.position+=frame.TransformVector(delta);
            foreach(var station in binding.GetComponentsInChildren<TabletopTowerPlacementLink>(true))
                AdaptColumn(station,frame,delta.y,level,id);
        }
        static void AdaptColumn(TabletopTowerPlacementLink link,Transform frame,float heightChange,int level,string id)
        {
            Require(link.art!=null && link.tower==link.transform.parent,"Original PlacementLink relationship missing");
            if(Mathf.Abs(heightChange)<.00001f) { CacheLink(link); return; }
            Vector3 up=frame.TransformVector(Vector3.up*heightChange);
            // Keep the original foot on its ground plane; only adapt the shaft's length and top elevation.
            link.transform.position-=up;
            foreach(Transform child in link.transform)
            {
                if(child.name=="Foot") continue;
                if(child.name=="Slender shaft")
                {
                    var filter=child.GetComponent<MeshFilter>();
                    Require(filter!=null && filter.sharedMesh!=null,"Original shaft mesh missing");
                    var copy=Object.Instantiate(filter.sharedMesh); copy.name="Chapter1 "+id+" "+link.name+" shaft";
                    var vertices=copy.vertices;
                    var inFrame=vertices.Select(v=>frame.InverseTransformPoint(child.TransformPoint(v))).ToArray();
                    float bottom=inFrame.Min(v=>v.y), top=inFrame.Max(v=>v.y);
                    for(int i=0;i<vertices.Length;i++)
                    {
                        var local=inFrame[i];
                        local.y+=heightChange*Mathf.Clamp01((local.y-bottom)/Mathf.Max(.01f,top-bottom));
                        vertices[i]=child.InverseTransformPoint(frame.TransformPoint(local));
                    }
                    copy.vertices=vertices; copy.RecalculateBounds(); copy.RecalculateNormals();
                    EnsureFolder(Geometry);
                    string path=Geometry+"/L"+level+"_"+id.Replace('.','_')+"_"+link.name.Replace(' ','_')+".asset";
                    var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if(existing==null) { AssetDatabase.CreateAsset(copy,path); filter.sharedMesh=copy; }
                    else { EditorUtility.CopySerialized(copy,existing); Object.DestroyImmediate(copy); filter.sharedMesh=existing; }
                    AssetDatabase.SaveAssetIfDirty(filter.sharedMesh);
                }
                else child.position+=up;
            }
            CacheLink(link);
        }
        static void ConfigurePenguins(TabletopLevel table,Transform frame,TowerSlotBinding binding,int level,string id)
        {
            var laser=binding.GetComponent<TurretLazer>();
            var eyes=laser.LazerVFX.GetComponent<TabletopPenguinEyeBeam>();
            Require(eyes!=null,"Original paired penguin beam missing");
            var first=eyes.firstPenguin.GetComponentInParent<TabletopTowerPlacementLink>();
            var second=eyes.secondPenguin.GetComponentInParent<TabletopTowerPlacementLink>();
            Vector3 firstPosition=id.StartsWith("A.")?new Vector3(-4.9f,6.1786f,-5.3f):new Vector3(5.8f,4.92f,3.07f);
            // L3 mesh clearance: move the complete pair away from the M5 bypass corner.
            if(level==3 && id=="B.penguin") firstPosition+=Vector3.forward*.15f;
            Vector3 direction=(id.StartsWith("A.")?new Vector3(3.83f,0,2):new Vector3(-2,0,3.83f)).normalized;
            Vector3 previous=frame.InverseTransformPoint(first.art.position);
            var delta=firstPosition-previous;
            binding.transform.position+=frame.TransformVector(delta);
            AdaptColumn(first,frame,delta.y,level,id); AdaptColumn(second,frame,delta.y,level,id);
            Vector3 desiredSecond=frame.TransformPoint(firstPosition+direction*4.32f);
            second.transform.position+=desiredSecond-second.art.position;
            var turn=Quaternion.FromToRotation(frame.right,frame.TransformDirection(direction));
            first.art.rotation=turn*first.art.rotation; second.art.rotation=turn*second.art.rotation;
            // Derive the final distance from the real eye offsets/scales, not from a visual approximation.
            Vector3 axis=(eyes.SecondEyeCenter-eyes.FirstEyeCenter).normalized;
            float scale=table.transform.lossyScale.x;
            second.transform.position+=axis*(4f*scale-Vector3.Distance(eyes.FirstEyeCenter,eyes.SecondEyeCenter));
            // Put the logical/selectable tower at the pair center while keeping every child at its world pose.
            var children=binding.transform.Cast<Transform>().ToArray();
            var positions=children.Select(x=>x.position).ToArray();
            binding.transform.position=(eyes.FirstEyeCenter+eyes.SecondEyeCenter)*.5f;
            for(int i=0;i<children.Length;i++) children[i].position=positions[i];
            laser.beacon_0=Anchor(binding.transform,"Chapter1 beam first eye",eyes.FirstEyeCenter);
            laser.beacon_1=Anchor(binding.transform,"Chapter1 beam second eye",eyes.SecondEyeCenter);
            eyes.waveWidthInLevelUnits=.36f;
            var target=binding.GetComponent<TabletopTarget>();
            var proxies=binding.GetComponentsInChildren<TabletopHitProxy>(true);
            Require(proxies.Length>0,"Original penguin click proxy missing");
            // Original penguin proxies live on the visible animal meshes (Default layer,
            // trigger boxes). Moving a proxy Transform would move the animal and its eyes.
            foreach(var proxy in proxies)
            {
                if(proxy.transform.IsChildOf(first.art) || proxy.transform.IsChildOf(second.art)) continue;
                var collider=proxy.GetComponent<Collider>(); if(collider!=null) collider.enabled=false;
                Object.DestroyImmediate(proxy); // Retire the old broad box at the former pair center.
            }
            Require(first.art.GetComponent<TabletopHitProxy>()!=null && second.art.GetComponent<TabletopHitProxy>()!=null,
                "Original penguin animal proxies missing");
            target.aimAnchor=first.art;
            foreach(var link in binding.GetComponentsInChildren<TabletopTowerPlacementLink>(true)) CacheLink(link);
            Require(Mathf.Abs(Vector3.Distance(laser.beacon_0.position,laser.beacon_1.position)/scale-4)<.002f,"Visible/logic beam must be 4 LU");
        }
        static Transform Anchor(Transform parent,string name,Vector3 position)
        {
            var child=new GameObject(name).transform; child.SetParent(parent,false); child.position=position; return child;
        }
        static void ReplaceChicken(TowerSlotBinding binding,TurretShoot template)
        {
            var station=binding.GetComponentInChildren<TabletopTowerPlacementLink>(true);
            Require(station!=null && station.art!=null && template!=null,"Chicken station or direct-attack template missing");
            var old=station.art; var oldViews=old.GetComponentsInChildren<Renderer>(true);
            var oldBounds=oldViews[0].bounds; foreach(var view in oldViews.Skip(1)) oldBounds.Encapsulate(view.bounds);
            var model=AssetDatabase.LoadAssetAtPath<GameObject>(Data+"RabbitTower.fbx");
            var material=AssetDatabase.LoadAssetAtPath<Material>(Data+"Rabbit.mat");
            Require(model!=null && material!=null,"Existing rabbit delivery missing");
            var rabbit=(GameObject)PrefabUtility.InstantiatePrefab(model,station.transform);
            rabbit.name="Electric rabbit · existing delivered model";
            rabbit.transform.SetPositionAndRotation(old.position,old.rotation);
            var views=rabbit.GetComponentsInChildren<Renderer>(true);
            foreach(var view in views) view.sharedMaterials=view.sharedMaterials.Select(x=>material).ToArray();
            var bounds=views[0].bounds; foreach(var view in views.Skip(1)) bounds.Encapsulate(view.bounds);
            // Only the replacement rabbit is fitted to the original chicken's animal envelope.
            rabbit.transform.localScale*=oldBounds.size.y/Mathf.Max(.000001f,bounds.size.y);
            bounds=views[0].bounds; foreach(var view in views.Skip(1)) bounds.Encapsulate(view.bounds);
            rabbit.transform.position+=oldBounds.center-bounds.center;
            station.art=rabbit.transform; Object.DestroyImmediate(old.gameObject); CacheLink(station);
            foreach(var attack in binding.GetComponentsInChildren<TurretThrowStone>(true)) Object.DestroyImmediate(attack);
            var shoot=binding.gameObject.AddComponent<TurretShoot>();
            EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(template),shoot);
            shoot.myAnim=null;
            var range=binding.GetComponent<SphereCollider>();
            if(range==null) range=binding.gameObject.AddComponent<SphereCollider>();
            range.enabled=true; range.isTrigger=true;
            shoot.partToRotate=Anchor(binding.transform,"Rabbit aim",binding.transform.position);
            shoot.firePoint=Anchor(shoot.partToRotate,"Rabbit projectile origin",rabbit.transform.position+binding.transform.up*oldBounds.size.y*.45f);
        }
        static void RefreshTarget(TowerSlotBinding binding)
        {
            var target=binding.GetComponent<TabletopTarget>();
            Require(target!=null,"Original tower target missing"); target.enabled=true;
            target.renderers=binding.GetComponentsInChildren<Renderer>(true).Where(x=>x.enabled && x.gameObject.activeInHierarchy && (x is MeshRenderer || x is SkinnedMeshRenderer)).ToArray();
            target.outlineMeshes=target.renderers.Select(x=>x is SkinnedMeshRenderer skin?skin.sharedMesh:x.GetComponent<MeshFilter>()?.sharedMesh).ToArray();
            var proxies=binding.GetComponentsInChildren<TabletopHitProxy>(true);
            if(proxies.Length==0)
            {
                var art=binding.GetComponentInChildren<TabletopTowerPlacementLink>(true).art;
                var anchor=Anchor(binding.transform,"Chapter1 animal click target",art.position);
                int layer=LayerMask.NameToLayer("Turret"); Require(layer>=0,"Turret layer missing"); anchor.gameObject.layer=layer;
                anchor.gameObject.AddComponent<BoxCollider>().size=new Vector3(.9f,1,.9f);
                var proxy=anchor.gameObject.AddComponent<TabletopHitProxy>(); proxy.target=target;
                target.aimAnchor=anchor; proxies=new[]{proxy};
            }
            foreach(var proxy in proxies)
            {
                proxy.target=target;
                var collider=proxy.GetComponent<Collider>(); if(collider!=null) collider.enabled=true;
            }
        }
        static void CacheLink(TabletopTowerPlacementLink link)
        {
            link.stationLocalPosition=link.transform.localPosition; link.artLocalPosition=link.art.localPosition;
        }
        static void EnsureFolder(string path)
        {
            if(AssetDatabase.IsValidFolder(path)) return;
            int split=path.LastIndexOf('/'); EnsureFolder(path.Substring(0,split)); AssetDatabase.CreateFolder(path.Substring(0,split),path.Substring(split+1));
        }
        public static void Validate(TabletopLevel table,int level)
        {
            var bindings=table.GetComponentsInChildren<TowerSlotBinding>(true);
            string[] expected=level==2?new[]{"A.octopus","B.crocodile"}:level==3?new[]{"A.octopus","B.penguin","B.crocodile"}:
                level==4?new[]{"A.octopus","A.penguin","B.crocodile","B.rabbit"}:new[]{"A.octopus","A.crocodile","B.penguin","B.rabbit"};
            Require(bindings.Select(x=>x.slotId).OrderBy(x=>x).SequenceEqual(expected.OrderBy(x=>x)),"Semantic tower slots differ");
            foreach(var link in table.GetComponentsInChildren<TabletopTowerPlacementLink>(true))
                Require(link.tower!=null && link.art!=null && link.tower==link.transform.parent && (link.transform.localPosition-link.stationLocalPosition).sqrMagnitude<1e-8f &&
                    (link.art.localPosition-link.artLocalPosition).sqrMagnitude<1e-8f,"PlacementLink reference/baseline differs");
            var frame=table.transform.Find("Environment/Level4 approved art");
            var hovers=AssetDatabase.FindAssets("t:EnemyDefinition",new[]{Data.TrimEnd('/')})
                .Select(x=>AssetDatabase.LoadAssetAtPath<EnemyDefinition>(AssetDatabase.GUIDToAssetPath(x)).stats.hoverHeight).Distinct().ToArray();
            Require(hovers.Length>0,"Chapter enemy hover inputs missing");
            Physics.SyncTransforms();
            foreach(var binding in bindings)
            {
                bool routeA=binding.slotId.StartsWith("A."); float own=0, other=0, shared=0;
                var laser=binding.GetComponent<TurretLazer>(); var shoot=binding.GetComponent<TurretShoot>();
                if(laser!=null)
                {
                    var eyes=laser.LazerVFX.GetComponent<TabletopPenguinEyeBeam>();
                    Require(Vector3.Distance(eyes.FirstEyeCenter,laser.beacon_0.position)<.00001f && Vector3.Distance(eyes.SecondEyeCenter,laser.beacon_1.position)<.00001f,"Eye VFX and logical anchors differ");
                }
                if(shoot!=null)
                {
                    Require(shoot.GetComponent<SphereCollider>()!=null && shoot.firePoint!=null && shoot.partToRotate!=null,"Direct tower range/fire point missing");
                    var animal=binding.GetComponentInChildren<TabletopTowerPlacementLink>(true).art;
                    Require(Vector3.Distance(shoot.firePoint.position,animal.position)/table.transform.lossyScale.x<1.6f,"Projectile origin left at another station");
                }
                var proxies=binding.GetComponentsInChildren<TabletopHitProxy>(true);
                Require(proxies.Length>0,"Active tower has no click proxy: "+binding.slotId);
                foreach(var proxy in proxies)
                {
                    var collider=proxy.GetComponent<Collider>();
                    Require(collider!=null && collider.enabled && collider.gameObject.activeInHierarchy && proxy.target!=null &&
                        proxy.target.GetComponentInParent<TowerSlotBinding>()==binding,"Tower click collider/active state/target binding missing");
                    var ray=new Ray(collider.bounds.center+table.transform.up*table.transform.lossyScale.x*2,-table.transform.up);
                    // Match VRPointerInput/LegacyTabletopPointer: default raycast layers and
                    // Collide include the authored trigger proxies, including penguins on Default.
                    var hits=Physics.RaycastAll(ray,TabletopAim.MaxDistance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Collide);
                    bool hitProxy=hits.Any(hit=>hit.collider==collider &&
                        hit.collider.GetComponent<TabletopHitProxy>()?.target?.GetComponentInParent<TowerSlotBinding>()==binding);
                    var resolved=TabletopAim.Resolve(ray,table);
                    Require(hitProxy && resolved.target==proxy.target,"Actual selection ray misses tower: "+binding.slotId+
                        " proxy="+proxy.name+" layer="+LayerMask.LayerToName(collider.gameObject.layer)+
                        " trigger="+collider.isTrigger+" active="+collider.gameObject.activeInHierarchy+
                        " center="+collider.bounds.center+" resolved="+(resolved.target!=null?resolved.target.name:"none"));
                }
                foreach(var road in ReachableRoads(table))
                for(int segment=1;segment<road.points.Length;segment++)
                {
                    Vector3 from=road.points[segment-1].World,to=road.points[segment].World;
                    float length=Vector3.Distance(from,to)/table.transform.lossyScale.x;
                    int count=Mathf.CeilToInt(length/.025f);
                    for(int i=0;i<count;i++)
                    {
                        var world=Vector3.Lerp(from,to,(i+.5f)/count); var point=table.transform.InverseTransformPoint(world);
                        bool hits;
                        if(laser!=null) hits=Chapter1Combat.BeamContains(point,table.transform.InverseTransformPoint(laser.beacon_0.position),table.transform.InverseTransformPoint(laser.beacon_1.position),.6f);
                        else
                        {
                            var d=point-table.transform.InverseTransformPoint(shoot.transform.position);
                            hits=hovers.Any(hover=>(d.x*d.x+d.z*d.z)/(shoot.range*shoot.range)+(d.y+hover)*(d.y+hover)/(shoot.verticalRange*shoot.verticalRange)<=1);
                        }
                        if(!hits) continue;
                        var location=frame.InverseTransformPoint(world);
                        bool west=location.x< -1.3f && location.z<2.001f;
                        bool east=location.x>.85f && location.z> -1.51f;
                        float step=length/count;
                        if(routeA?west:east) own+=step;
                        if(routeA?east:west) other+=step;
                        if(location.x<=.9f && location.z>2.01f) shared+=step;
                    }
                }
                Require(own>.2f && other<.001f && shared<.001f,"Exclusive pre-merge coverage failed: "+binding.slotId+" own="+own+" other="+other+" shared="+shared);
                Debug.Log("[MVP-SCENE-04] "+binding.slotId+" coverage own="+own.ToString("F2")+" LU; other/shared=0; runtime damage and balance require Play validation");
            }
            foreach(var risk in StationClearanceRisks(table,level)) Debug.LogWarning("[MVP-SCENE-04] STATION CLEARANCE: "+risk);
        }
        static IEnumerable<TabletopRouteGraph.Road> ReachableRoads(TabletopLevel table)
        {
            var graph=table.Graph;
            var spawn=table.GetComponentsInChildren<SpawnPointBinding>(true).Single(x=>x.spawnPointId=="spawn.entry");
            var todo=new Queue<int>(); var visited=new HashSet<int>(); todo.Enqueue(spawn.roadIndex);
            while(todo.Count>0)
            {
                int index=todo.Dequeue(); if(!visited.Add(index)) continue;
                var road=graph.roads[index]; yield return road;
                foreach(int next in road.next) todo.Enqueue(next);
                if(road.bypass>=0) todo.Enqueue(road.bypass);
            }
        }
        public static string[] StationClearanceRisks(TabletopLevel table,int level)
        {
            var enemies=AssetDatabase.FindAssets("t:EnemyDefinition",new[]{Data.TrimEnd('/')})
                .Select(x=>AssetDatabase.LoadAssetAtPath<EnemyDefinition>(AssetDatabase.GUIDToAssetPath(x)).stats)
                .Where(x=>level==5 || !x.isBoss).ToArray();
            float radius=enemies.Max(x=>x.bodyRadius);
            float height=radius*2+enemies.Max(x=>x.hoverHeight);
            var risks=new HashSet<string>();
            foreach(var station in table.GetComponentsInChildren<TabletopTowerPlacementLink>(true))
            foreach(var renderer in station.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(!renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.transform.IsChildOf(station.art)) continue;
                var box=renderer.bounds; var local=new Bounds(table.transform.InverseTransformPoint(box.center),Vector3.zero);
                for(int c=0;c<8;c++) local.Encapsulate(table.transform.InverseTransformPoint(box.center+Vector3.Scale(box.extents,
                    new Vector3((c&1)==0?-1:1,(c&2)==0?-1:1,(c&4)==0?-1:1))));
                foreach(var road in ReachableRoads(table))
                for(int segment=1;segment<road.points.Length;segment++)
                {
                    var from=road.points[segment-1].World; var to=road.points[segment].World;
                    int count=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(from,to)/table.transform.lossyScale.x/.05f));
                    for(int i=0;i<=count;i++)
                    {
                        var point=table.transform.InverseTransformPoint(Vector3.Lerp(from,to,i/(float)count));
                        if(local.max.y<point.y || local.min.y>point.y+height) continue;
                        float dx=Mathf.Max(local.min.x-point.x,0,point.x-local.max.x);
                        float dz=Mathf.Max(local.min.z-point.z,0,point.z-local.max.z);
                        if(dx*dx+dz*dz<(radius+.05f)*(radius+.05f))
                        {
                            risks.Add(station.name+" / "+renderer.name+" intersects "+road.name+" body envelope r="+radius.ToString("F2")+"LU (conservative mesh bounds; verify actual geometry)");
                            break;
                        }
                    }
                }
            }
            return risks.OrderBy(x=>x).ToArray();
        }
        public static void CheckAllSaved()
        {
            Require(!Application.isPlaying,"Geometry checks require edit mode");
            for(int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++) Require(!UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty,"Unsaved scene");
            for(int level=2;level<=5;level++)
            {
                var scene=EditorSceneManager.OpenScene("Assets/_Game/Scenes/PlayableLevels/Chapter1_"+level+".unity",OpenSceneMode.Single);
                var table=scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<TabletopLevel>(true)).Single();
                Validate(table,level);
            }
        }
        static void Require(bool ok,string message) { if(!ok) throw new InvalidOperationException("[MVP-SCENE-04] "+message); }
    }
}
