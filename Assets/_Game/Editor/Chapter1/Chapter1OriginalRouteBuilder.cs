using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CuteDefense.EditorChapter1
{
    // Explicit authoring helper. Caller owns scene saving, deployment/UI and serialized Unity execution.
    public static class Chapter1OriginalRouteBuilder
    {
        public const int Entry = 0, Bridge = 1, WestDock = 2, West = 3, EastDock = 4, East = 5,
            WestRamp = 6, SharedLanding = 7, LowerRamp = 8, Exit = 9, M1Bypass = 10, EastLanding = 11,
            Inlet = 12, M5Holding = 13, EastAfterHolding = 14, M5Bypass = 15;
        const string Geometry = "Assets/_Game/Data/Chapter1Rebuilt/RouteGeometry";
        static readonly Vector3 Pivot = new Vector3(.784f,6.165f,-1.46f);
        static readonly Vector3 Fork = new Vector3(.784f,6.165f,.35f);
        static readonly Vector3 WestJoin = new Vector3(-1.9f,6.098f,-4.26f);
        public static Vector3 BossEntryClearanceDelta => new Vector3(-.25f,0,0);
        public static bool IsBossEntryClearancePart(Renderer renderer)
        {
            if (renderer == null) return false;
            string path = PathOf(renderer.transform);
            const string parent = "TabletopRoot/Environment/Level4 approved art/Architecture/ForestCourt_EntryGateTower/05 Pavilion/";
            if (path != parent+"Pier" && path != parent+"Capital") return false;
            var mesh = renderer.GetComponent<MeshFilter>()?.sharedMesh;
            if (mesh == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh,out string guid,out long localId)) return false;
            return guid == "257fea9492e5649558b9a162d28d66af" &&
                ((path == parent+"Pier" && localId == 4478210234746007805L) ||
                 (path == parent+"Capital" && localId == 8310608422643188047L));
        }
        static void ClearBossEntryPier(Transform art)
        {
            var parts = art.GetComponentsInChildren<Renderer>(true).Where(IsBossEntryClearancePart).ToArray();
            Require(parts.Length == 2,"Expected exactly the approved right blue pier and capital");
            foreach (var part in parts)
            {
                var before = art.InverseTransformPoint(part.transform.position);
                var rotation = part.transform.localRotation; var scale = part.transform.localScale;
                var mesh = part.GetComponent<MeshFilter>().sharedMesh; var materials = part.sharedMaterials;
                part.transform.position += art.TransformVector(BossEntryClearanceDelta);
                Require(Vector3.Distance(art.InverseTransformPoint(part.transform.position)-before,BossEntryClearanceDelta)<.00001f &&
                    part.transform.localRotation == rotation && part.transform.localScale == scale &&
                    part.GetComponent<MeshFilter>().sharedMesh == mesh && part.sharedMaterials.SequenceEqual(materials) && part.enabled && part.gameObject.activeInHierarchy,
                    "Blue gate adjustment exceeded approved delta or changed appearance/reference: "+PathOf(part.transform));
                Debug.Log("[MVP-SCENE-03] L5 approved blue-gate art-local delta (-0.25,0,0): "+PathOf(part.transform)+" mesh="+AssetDatabase.GetAssetPath(mesh));
            }
        }

        public static TabletopMechanism[] Configure(TabletopLevel table, int level)
        {
            if (Application.isPlaying || level < 2 || level > 5) throw new InvalidOperationException("Configure requires edit mode and level 2..5");
            var graph = table.Graph;
            Require(graph != null && graph.roads.Length == 17,"Call once on a newly opened complete Level_4");
            var art = graph.transform;
            var old = graph.roads.Select(r => r.points.Select(p => art.InverseTransformPoint(p.World)).ToArray()).ToArray();
            var all = table.GetComponentsInChildren<TabletopMechanism>(true);
            var m1 = all.Single(m => m.id == 2);
            Require(Vector3.Distance(art.InverseTransformPoint(m1.transform.position),Pivot) < .0001f,"Original inlet pivot changed");
            var bridgePoints = graph.roads[0].points.Skip(1).Select(p => new TabletopRouteGraph.Point { frame = m1.transform, local = m1.transform.InverseTransformPoint(p.World) }).ToArray();
            var deck = m1.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == "Coral bridge").sharedMaterial;
            var ivory = art.GetComponentsInChildren<MeshRenderer>(true).First(r => r.name == "Ivory perimeter").sharedMaterial;
            foreach (var trigger in table.GetComponentsInChildren<SwitchPathTrigger>(true)) Object.DestroyImmediate(trigger);
            foreach (var binding in table.GetComponentsInChildren<MechanismBinding>(true)) Object.DestroyImmediate(binding);
            foreach (var mechanism in all)
            {
                foreach (var collider in mechanism.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                foreach (var proxy in mechanism.GetComponentsInChildren<TabletopHitProxy>(true)) Object.DestroyImmediate(proxy);
                foreach (var target in mechanism.GetComponentsInChildren<TabletopTarget>(true)) target.enabled = false;
                if (mechanism != m1) Object.DestroyImmediate(mechanism);
            }
            m1.chapterOneKind = ChapterOneMechanismKind.M1; m1.rotate = true; m1.changeMaterial = false;
            m1.endpointTurnDegrees = -90; m1.animationSeconds = .6f; m1.cooldownSeconds = 4;
            m1.exitClearance = (level == 5 ? .7f : .31f) + .05f;
            Bind(m1,"m1","M1 入口端点旋转桥");
            var additions = Child(art,"Chapter1 original route additions · 1-" + level);
            float width = level == 5 ? 1.4f : .76f;
            var spawn = table.GetComponentsInChildren<SpawnPointBinding>(true).Single(x => x.spawnPointId == "spawn.entry");
            // Move only the birth anchor upstream; the fork remains outside the swept bridge and blue gate piers.
            var start = new Vector3(.784f,6.165f,1.1f);
            spawn.transform.position = art.TransformPoint(start); spawn.roadIndex = Entry;
            TabletopRouteGraph.Road R(string name,int[] next,params Vector3[] points) => new TabletopRouteGraph.Road {
                name = name, next = next, lane = 0,
                points = points.Select(p => new TabletopRouteGraph.Point { frame = art, local = p }).ToArray()
            };
            var west = new[] { WestJoin }.Concat(old[1].Skip(2)).ToArray();
            var westDock = new[] { old[1][0],old[1][1],WestJoin };
            var eastBeforeGate = old[2].Skip(1).Take(5).ToArray();
            var eastPath = old[2].Skip(1).ToArray();
            Vector3[] bossInset = null;
            if (level == 5)
            {
                float Y(float x) => Mathf.Lerp(4.841f,3.574f,(4.49f-x)/(4.49f-1.202f));
                bossInset = new[] { old[2][5],new Vector3(4.8f,4.841f,5.1f),new Vector3(4.49f,4.841f,5.1f),
                    new Vector3(3.8f,Y(3.8f),5.1f),new Vector3(2.7f,Y(2.7f),5.25f),old[2][9] };
                eastPath = old[2].Skip(1).Take(5).Concat(bossInset.Skip(1).Take(bossInset.Length-2)).Concat(old[2].Skip(9)).ToArray();
            }
            var gateEnd = new Vector3(4.8f,4.841f,4.4f);
            var roads = new List<TabletopRouteGraph.Road> {
                R("Entry / fixed fork",new[] { Inlet },start,Fork),
                new TabletopRouteGraph.Road { name = "M1 / original rotating bridge", points = bridgePoints, mechanism = 2, next = new[] { WestDock,EastDock }, lane = 0 },
                R("A / fixed west docking",new[] { West },westDock),
                R("A / original west upper",new[] { WestRamp },west),
                R("B / fixed east docking",new[] { East },old[2].Take(2).ToArray()),
                R("B / original east upper",new[] { level == 3 ? M5Holding : EastLanding },level == 3 ? eastBeforeGate : eastPath),
                R("A / fixed original middle slope",new[] { SharedLanding },old[4]),
                R("Shared / middle landing",new[] { LowerRamp },old[5]),
                R("Shared / fixed original lower slope",new[] { Exit },old[8]),
                R("Shared / original exit reception before gate",Array.Empty<int>(),TrimTail(old[9],1f)),
                R("A / fixed M1 bypass",new[] { West },Fork,new Vector3(-1.9f,6.165f,.35f),WestJoin),
                R("B / approach to shared landing",new[] { SharedLanding },old[7][0],old[5][0]),
                R("Entry / reserved fixed inlet",new[] { Bridge },Fork,old[0][0],Pivot)
            };
            roads[Entry].bypass = M1Bypass; roads[Inlet].admissionMechanism = 2;
            roads[WestDock].condition = roads[EastDock].condition = 2; roads[EastDock].alternate = true;
            var result = new List<TabletopMechanism> { m1 };
            if (level == 3)
            {
                roads[East].bypass = M5Bypass;
                roads.Add(R("B / M5 holding 2LU",new[] { EastAfterHolding },eastBeforeGate.Last(),gateEnd)); roads[M5Holding].mechanism = 5;
                roads.Add(R("B / original east after holding",new[] { EastLanding },new[] { gateEnd }.Concat(old[2].Skip(6)).ToArray()));
                roads.Add(R("B / fixed M5 bypass",new[] { EastAfterHolding },eastBeforeGate.Last(),new Vector3(6.9f,4.841f,2.4f),new Vector3(6.9f,4.841f,4.4f),gateEnd));
                var gate = Child(art,"M5 finite holding gate"); gate.localPosition = eastBeforeGate.Last();
                var m5 = gate.gameObject.AddComponent<TabletopMechanism>(); m5.id = 5; m5.chapterOneKind = ChapterOneMechanismKind.M5;
                m5.animationSeconds = .1f; m5.cooldownSeconds = 8; Bind(m5,"m5","M5 有限暂存闸"); result.Add(m5);
                var posts = new GeometryMesh();
                posts.Box(new Vector3(-.55f,.65f,2),new Vector3(.16f,1.3f,.2f));
                posts.Box(new Vector3(.55f,.65f,2),new Vector3(.16f,1.3f,.2f));
                posts.Box(new Vector3(0,1.3f,2),new Vector3(1.3f,.14f,.2f));
                posts.Box(new Vector3(0,-.07f,2),new Vector3(1.2f,.12f,.22f));
                SaveGeometry(gate,"L3_M5_gate",posts,deck,ivory);
                Slabs(additions,"L3_M5_bypass",roads[M5Bypass].points.Select(p => p.local).ToArray(),.76f,ivory,ivory,true);
                Target(m5,new Vector3(0,1.3f,2)); // Click the visible gate crossbar, clear of the nearby penguin.
            }
            graph.roads = roads.ToArray(); graph.chapterOneRules = true;
            Slabs(additions,"L" + level + "_fixed_entry",new[] { start,Fork,old[0][0] },width,ivory,ivory,false);
            Slabs(additions,"L" + level + "_M1_bypass",roads[M1Bypass].points.Select(p => p.local).ToArray(),width,ivory,ivory,true);
            if (level == 5)
            {
                Slabs(additions,"L5_east_return_clearance_inset",bossInset,1.4f,ivory,ivory,false);
                foreach (int index in new[] { WestDock,West,EastDock,East,WestRamp,SharedLanding,LowerRamp,Exit,EastLanding })
                    Shoulders(additions,"L5_road_" + index,roads[index].points.Select(p => p.local).ToArray(),1.4f,index == WestRamp || index == LowerRamp ? deck : ivory,ivory);
                Shoulders(additions,"L5_fixed_inlet",roads[Inlet].points.Select(p => p.local).ToArray(),1.4f,ivory,ivory);
                Shoulders(m1.transform,"L5_rotating_bridge",bridgePoints.Select(p => p.local).ToArray(),1.4f,deck,ivory);
                RetireInnerRails(art,graph,additions);
                ClearBossEntryPier(art);
            }
            Target(m1,new Vector3(0,.55f,-1.4f));
            ValidateConnections(table,false);
            Debug.Log("[MVP-SCENE-03] configured original high/low routes for 1-" + level + "; A=west, B=east, shared=7/8/9. Original middle/lower meshes remain fixed. New surfaces preserve 3D heights. Scene save and boss obstacle acceptance belong to caller.");
            return result.ToArray();
        }

        // Receive the enemy before the decorative gate/tree; retain all original visible exit geometry.
        static Vector3[] TrimTail(Vector3[] points,float distance)
        {
            var result = points.ToList();
            while (result.Count > 1 && distance > 0)
            {
                int last = result.Count-1; float length = Vector3.Distance(result[last-1],result[last]);
                if (distance < length) { result[last] = Vector3.MoveTowards(result[last],result[last-1],distance); break; }
                distance -= length; result.RemoveAt(last);
            }
            Require(result.Count > 1,"Exit reception trim removed the route"); return result.ToArray();
        }

        static void Bind(TabletopMechanism m,string id,string title)
        {
            var binding = m.gameObject.AddComponent<MechanismBinding>(); binding.instanceId = id; binding.displayName = title;
            m.gameObject.AddComponent<SwitchPathTrigger>().id = m.id;
        }
        static void Target(TabletopMechanism m,Vector3 aim)
        {
            var target = m.GetComponent<TabletopTarget>(); if (target == null) target = m.gameObject.AddComponent<TabletopTarget>();
            target.enabled = true; target.id = m.id; target.outlineMeshes = Array.Empty<Mesh>();
            target.renderers = m.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled && !r.name.StartsWith("Hover ")).Cast<Renderer>().ToArray();
            var hit = Child(m.transform,"Original-route click target"); hit.localPosition = aim; hit.gameObject.layer = LayerMask.NameToLayer("Lu");
            var box = hit.gameObject.AddComponent<BoxCollider>(); box.size = new Vector3(.85f,1,.85f);
            hit.gameObject.AddComponent<TabletopHitProxy>().target = target; target.aimAnchor = hit;
        }
        static Transform Child(Transform parent,string name)
        {
            var go = new GameObject(name); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,parent.gameObject.scene);
            go.transform.SetParent(parent,false); return go.transform;
        }
        static void Slabs(Transform frame,string name,Vector3[] path,float width,Material deck,Material ivory,bool supports)
        {
            var mesh = new GeometryMesh();
            for (int i = 1; i < path.Length; i++) mesh.Span(path[i-1],path[i],width,.16f);
            foreach (var p in path) mesh.Box(p - Vector3.up * .10f,new Vector3(width,.16f,width));
            if (supports)
                foreach (var p in path)
                {
                    float height = p.y - .4f;
                    if (height <= 0) continue;
                    mesh.Box(new Vector3(p.x,.2f + height * .5f,p.z),new Vector3(.25f,height,.25f));
                    mesh.Box(new Vector3(p.x,.22f,p.z),new Vector3(.45f,.12f,.45f));
                }
            SaveGeometry(frame,name,mesh,deck,ivory);
        }
        static void Shoulders(Transform frame,string name,Vector3[] path,float width,Material deck,Material ivory)
        {
            var mesh = new GeometryMesh(); float strip = (width - .62f) * .5f, offset = .31f + strip * .5f;
            for (int i = 1; i < path.Length; i++)
            {
                var side = Vector3.Cross(Vector3.up,path[i] - path[i-1]).normalized;
                if (side.sqrMagnitude == 0) continue;
                foreach (float sign in new[] { -1f,1f })
                    mesh.Span(path[i-1] + side * (offset * sign),path[i] + side * (offset * sign),strip,.16f);
            }
            foreach (var point in path) mesh.Box(point - Vector3.up * .10f,new Vector3(width,.16f,width));
            SaveGeometry(frame,name,mesh,deck,ivory);
        }
        static void RetireInnerRails(Transform art,TabletopRouteGraph graph,Transform additions)
        {
            foreach (var renderer in art.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.transform.IsChildOf(additions) || (renderer.name != "Brass rail" && renderer.name != "Brass flush edge")) continue;
                var bounds = renderer.bounds; Vector3 center = art.InverseTransformPoint(bounds.center);
                float top = art.InverseTransformPoint(new Vector3(bounds.center.x,bounds.max.y,bounds.center.z)).y;
                bool narrow = graph.roads.Any(road => road.points.Zip(road.points.Skip(1),(a,b) => new[] { a.World,b.World }).Any(pair => {
                    Vector3 a = art.InverseTransformPoint(pair[0]), b = art.InverseTransformPoint(pair[1]);
                    float t = (b-a).sqrMagnitude > 0 ? Mathf.Clamp01(Vector3.Dot(center-a,b-a)/(b-a).sqrMagnitude) : 0;
                    var p = Vector3.Lerp(a,b,t); var d = center-p; d.y = 0;
                    return d.sqrMagnitude < .75f*.75f && top >= p.y-.04f && center.y < p.y+.7f;
                }));
                if (!narrow) continue;
                renderer.enabled = false;
                foreach (var collider in renderer.GetComponents<Collider>()) collider.enabled = false;
                Debug.Log("[MVP-SCENE-03] retired narrow inner rail renderer only: " + PathOf(renderer.transform));
            }
        }
        static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\','/'); Folder(parent);
            AssetDatabase.CreateFolder(parent,Path.GetFileName(path));
        }
        static void SaveGeometry(Transform frame,string name,GeometryMesh geometry,Material deck,Material ivory)
        {
            Folder(Geometry);
            var mesh = geometry.Build(name); string path = Geometry + "/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null) AssetDatabase.CreateAsset(mesh,path);
            else { EditorUtility.CopySerialized(mesh,existing); Object.DestroyImmediate(mesh); mesh = existing; EditorUtility.SetDirty(mesh); }
            AssetDatabase.SaveAssetIfDirty(mesh);
            var go = Child(frame,name).gameObject; go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = new[] { deck,ivory };
        }
        static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
        static void Require(bool ok,string message) { if (!ok) throw new InvalidOperationException("[MVP-SCENE-03] " + message); }
        public static void ValidateConnections(TabletopLevel table,bool alternate)
        {
            var graph = table.Graph; var pivot = table.GetComponentsInChildren<TabletopMechanism>(true).Single(m => m.id == 2);
            Quaternion old = pivot.transform.localRotation;
            pivot.transform.localRotation = old * Quaternion.AngleAxis(alternate ? -90 : 0,Vector3.up);
            graph.Complete(2,alternate);
            try
            {
                for (int i = 0; i < graph.roads.Length; i++)
                {
                    var road = graph.roads[i];
                    if (!graph.Available(i)) continue;
                    foreach (int next in road.next.Concat(road.bypass >= 0 ? new[] { road.bypass } : Array.Empty<int>()))
                    {
                        if (!graph.Available(next)) continue;
                        Require(Vector3.Distance(road.points.Last().World,graph.roads[next].points[0].World) < .00001f,"Disconnected endpoints: " + i + "→" + next);
                    }
                }
            }
            finally { pivot.transform.localRotation = old; graph.Complete(2,false); }
        }
        // Call after TowerBuilder.Configure. Bounds are conservative; report hits for geometric review rather than hiding scenery.
        public static string[] FindObstacleIntrusions(TabletopLevel table,int level)
        {
            Require(!Application.isPlaying,"Inspect obstacle geometry in edit mode");
            float radius = level == 5 ? .65f : level == 3 ? .22f : .3f, scale = table.transform.lossyScale.x;
            var obstacles = table.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled && r.gameObject.activeInHierarchy &&
                (r.name == "Slender shaft" || r.name == "Capital" || r.name == "Seat" || r.name == "Pier" || r.name.StartsWith("ForestTree"))).ToArray();
            var rotor = table.GetComponentsInChildren<TabletopMechanism>(true).Single(x => x.id == 2);
            var current = rotor.transform.localRotation;
            var rest = current * Quaternion.AngleAxis(rotor.Alternate ? -rotor.endpointTurnDegrees : 0,Vector3.up);
            var hits = new Dictionary<string,float>();
            try
            {
                for (int pose=0;pose<2;pose++)
                {
                    rotor.transform.localRotation = rest * Quaternion.AngleAxis(pose==0 ? 0 : rotor.endpointTurnDegrees,Vector3.up);
                    for (int road = 0; road < table.Graph.roads.Length; road++)
                    {
                        var points = table.Graph.roads[road].points;
                        for (int i = 1; i < points.Length; i++)
                        {
                            var from = points[i-1].World; var to = points[i].World;
                            int steps = Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(from,to)/(.05f*scale)));
                            for (int step = 0; step <= steps; step++)
                            {
                                var surface = Vector3.Lerp(from,to,(float)step/steps); var center = surface + table.transform.up * (scale*.3f);
                                foreach (var obstacle in obstacles)
                                {
                                    if (obstacle.bounds.max.y <= surface.y + .02f*scale) continue;
                                    float gap = Vector3.Distance(center,obstacle.bounds.ClosestPoint(center))/scale;
                                    if (gap >= radius+.05f) continue;
                                    var mesh = obstacle.GetComponent<MeshFilter>()?.sharedMesh;
                                    long localId=0; string guid="";
                                    if(mesh!=null) AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh,out guid,out localId);
                                    string key = (pose==0 ? "A" : "B")+" road "+road+" :: "+PathOf(obstacle.transform)+" :: mesh="+guid+"/"+localId;
                                    if(!hits.TryGetValue(key,out float old) || gap<old) hits[key]=gap;
                                }
                            }
                        }
                    }
                }
            }
            finally { rotor.transform.localRotation=current; }
            return hits.OrderBy(x=>x.Key).Select(x=>x.Key+" :: minGapLU="+x.Value.ToString("F4",System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        }
        sealed class GeometryMesh
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<int> top = new List<int>(), sides = new List<int>();
            public void Box(Vector3 center,Vector3 size) => Span(center + new Vector3(0,size.y*.5f,-size.z*.5f),center + new Vector3(0,size.y*.5f,size.z*.5f),size.x,size.y);
            public void Span(Vector3 a,Vector3 b,float width,float depth)
            {
                if ((b-a).sqrMagnitude < .0000001f) return;
                var side = Vector3.Cross(Vector3.up,b-a).normalized * (width*.5f);
                int n = vertices.Count;
                vertices.AddRange(new[] { a-side,a+side,b+side,b-side,a-side-Vector3.up*depth,a+side-Vector3.up*depth,b+side-Vector3.up*depth,b-side-Vector3.up*depth });
                foreach (int i in new[] {0,2,1,0,3,2}) top.Add(n+i);
                foreach (int i in new[] {4,5,6,4,6,7,0,1,5,0,5,4,1,2,6,1,6,5,2,3,7,2,7,6,3,0,4,3,4,7}) sides.Add(n+i);
            }
            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name }; mesh.SetVertices(vertices); mesh.subMeshCount = 2;
                mesh.SetTriangles(top,0); mesh.SetTriangles(sides,1); mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
            }
        }
    }
}
