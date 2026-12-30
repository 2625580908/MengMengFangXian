using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Newtonsoft.Json.Linq;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Explicit authoring of this single demo. No menu, automatic invocation, or shared source-art edits.
public static class Level4StrategySetup
{
    public const string ScenePath = "Assets/_Game/Scenes/PlayableLevels/Level_4.unity";
    public const string SourcePath = "Assets/_Development/Level4StrategySource/Level_4_Original.unity";
    public const string ArtPath = "Assets/_Game/Art/Environment/CH01_Forest/Level4Strategy";
    const string LevelPath = "Assets/_Game/Data/Level4Strategy/Level.asset";
    const string ShortAxle = "Assets/_Game/Art/Environment/CH01_Forest/Chapter1CompactSample/M1_fixed_axle_2_18.asset";
    static string LayoutPath => Path.GetFullPath(Path.Combine(Application.dataPath, "../../SetupEvidence/level4-strategy-redesign-20261104/layout/layout.json"));
    static readonly HashSet<string> usedMeshes = new HashSet<string>();

    [Serializable] public sealed class Layout
    {
        public Board board;
        public Vector3 spawn, goal;
        public Rotor[] rotors;
        public Tower[] towers;
        public Penguin penguins;
        public Occluder[] occluders;
        public Road[] roads;
    }
    [Serializable] public sealed class Board { public float minX, maxX, minZ, maxZ; }
    [Serializable] public sealed class Rotor { public int id; public string instanceId; public Vector3 pivot; public float yaw, turnDegrees; }
    [Serializable] public sealed class Tower { public string slotId; public Vector3 position; public float yaw; }
    [Serializable] public sealed class Penguin { public Vector3 firstEye, secondEye; }
    [Serializable] public sealed class Occluder { public Vector3 center, size; }
    [Serializable] public sealed class Road
    {
        public string name;
        public int[] next;
        public int mechanism = -1, condition = -1, frame = -1;
        public bool alternate;
        public Vector3[] points;
    }
    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("[Level4 strategy] " + message);
    }
    static Layout ReadLayout()
    {
        Check(File.Exists(LayoutPath), "Reviewed layout file missing: " + LayoutPath);
        var json = JObject.Parse(File.ReadAllText(LayoutPath));
        Vector3 V(JToken value) => new Vector3((float)value[0], (float)value[1], (float)value[2]);
        var spec = new Layout {
            board = json["board"].ToObject<Board>(), spawn = V(json["spawn"]), goal = V(json["goal"]),
            rotors = json["rotors"].Select(x => new Rotor { id = (int)x["id"], instanceId = (string)x["instanceId"], pivot = V(x["pivot"]), yaw = (float)x["yaw"], turnDegrees = (float)x["turnDegrees"] }).ToArray(),
            towers = json["towers"].Select(x => new Tower { slotId = (string)x["slotId"], position = V(x["position"]), yaw = (float)x["yaw"] }).ToArray(),
            penguins = new Penguin { firstEye = V(json["penguins"]["firstEye"]), secondEye = V(json["penguins"]["secondEye"]) },
            occluders = json["occluders"] != null
                ? json["occluders"].Select(x => new Occluder { center = V(x["center"]), size = V(x["size"]) }).ToArray()
                : Array.Empty<Occluder>(),
            roads = json["roads"].Select(x => new Road { name = (string)x["name"], next = x["next"].ToObject<int[]>(),
                frame = (int?)x["frame"] ?? -1, mechanism = (int?)x["mechanism"] ?? -1, condition = (int?)x["condition"] ?? -1,
                alternate = (bool?)x["alternate"] ?? false, points = x["points"].Select(V).ToArray() }).ToArray()
        };
        Check(spec != null && spec.board != null && spec.rotors != null && spec.rotors.Length == 2 && spec.towers != null && spec.towers.Length == 5 && spec.roads != null && spec.roads.Length > 0 && spec.penguins != null, "Incomplete layout contract");
        Check(spec.rotors.Select(x => x.id).OrderBy(x => x).SequenceEqual(new[] { 0, 2 }), "Expected preparation2/output0 selectors");
        return spec;
    }
    public static void Build()
    {
        Check(!Application.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode, "Use an idle Editor");
        var layout = ReadLayout();
        Check(AssetDatabase.LoadAssetAtPath<LevelDefinition>(LevelPath) != null,
            "Run Level4StrategyDataSetup.Build first; layout authoring does not overwrite encounter tuning");
        string targetGuid = AssetDatabase.AssetPathToGUID(ScenePath);
        Check(!string.IsNullOrEmpty(targetGuid), "Existing Level4 scene GUID required");
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(SourcePath) == null)
        {
            Folder(Path.GetDirectoryName(SourcePath).Replace('\\', '/'));
            Check(AssetDatabase.CopyAsset(ScenePath, SourcePath), "Could not freeze original source scene");
        }
        Check(AssetDatabase.AssetPathToGUID(SourcePath) != targetGuid, "Frozen scene must have an independent GUID");
        Check(!EditorBuildSettings.scenes.Any(x => x.path == SourcePath), "Source scene must stay out of builds");
        string sourceHash = Hash(SourcePath);
        // Reopen the immutable source and save the working copy to the existing scene asset.
        // No additive scene or unsaved-scene dependency, and reruns always find the original modules.
        var scene = EditorSceneManager.OpenScene(SourcePath, OpenSceneMode.Single);
        Check(EditorSceneManager.SaveScene(scene, ScenePath), "Could not establish Level4 working scene");
        var table = scene.GetRootGameObjects().Single(x => x.name == "TabletopRoot").GetComponent<TabletopLevel>();
        // Opening the frozen scene unloads assets kept only in authoring locals.
        // Load after that transition and immediately retain the config through the real scene component.
        var level = AssetDatabase.LoadAssetAtPath<LevelDefinition>(LevelPath);
        Check(level != null, "Isolated Level4 strategy data could not be reloaded after opening the scene");
        table.GetComponent<LevelContext>().definition = level;
        var ui = new UiSnapshot(scene);
        var oldEnvironment = table.transform.Find("Environment");
        var oldGraph = table.Graph;
        var sourceArt = oldEnvironment.Find("Level4 approved art");
        var architecture = sourceArt.Find("Architecture");
        var sourceMechanism = sourceArt.Find("Three original mechanisms/Mechanism 2");
        Check(sourceMechanism != null && sourceMechanism.GetComponent<TabletopMechanism>().rotate, "Authoritative rotating prototype missing");
        var sourceDeck = sourceMechanism.Find("Coral bridge").GetComponent<MeshFilter>().sharedMesh;
        Check(Mathf.Abs(sourceDeck.bounds.size.x - .62f) < .0001f && Mathf.Abs(sourceDeck.bounds.size.z - 2.1236916f) < .0001f, "Source mechanism form changed");
        var ivory = architecture.GetComponentsInChildren<MeshRenderer>(true).First(x => x.name == "Ivory perimeter").sharedMaterial;
        var water = architecture.Find("Water").GetComponent<MeshRenderer>().sharedMaterial;
        var slots = table.GetComponentsInChildren<TowerSlotBinding>(true).ToDictionary(x => x.slotId);
        Check(slots.Count == 5 && layout.towers.All(x => slots.ContainsKey(x.slotId)), "Five original tower assemblies required");
        var spawn = table.GetComponentsInChildren<SpawnPointBinding>(true).Single(x => x.spawnPointId == "spawn.entry");
        var handle = table.manipulation != null ? table.manipulation.handle : null;
        foreach (var survivor in new Component[] { spawn, handle }.Where(x => x != null))
            if (survivor.transform.IsChildOf(oldEnvironment)) survivor.transform.SetParent(table.transform, true);
        foreach (var master in scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<ButtonMaster>(true)))
            foreach (var particle in master.victoryParticle.Where(x => x != null))
                if (particle.transform.IsChildOf(oldEnvironment)) particle.transform.SetParent(table.transform, true);

        usedMeshes.Clear();
        var environment = Child(table.transform, "Strategy replacement staging");
        var frame = Child(environment, "Forest reaction court");
        var towerRoot = Child(frame, "Animal towers");
        foreach (var pair in slots)
        {
            Unpack(pair.Value.gameObject);
            foreach (var link in pair.Value.GetComponentsInChildren<TabletopTowerPlacementLink>(true)) link.enabled = false;
            pair.Value.transform.SetParent(towerRoot, true);
        }
        var rotors = layout.rotors.ToDictionary(x => x.id, x => MakeRotor(frame, sourceMechanism, architecture, x, sourceDeck, ivory));
        var graph = frame.gameObject.AddComponent<TabletopRouteGraph>();
        graph.chapterOneRules = false; graph.compactChoiceSample = false;
        graph.roads = layout.roads.Select(r => new TabletopRouteGraph.Road {
            name = r.name, next = r.next ?? Array.Empty<int>(), mechanism = r.mechanism,
            condition = r.condition, alternate = r.alternate, lane = 0,
            points = r.points.Select(p => new TabletopRouteGraph.Point { frame = r.frame < 0 ? frame : rotors[r.frame].transform, local = p }).ToArray()
        }).ToArray();
        foreach (var tower in layout.towers)
            if (tower.slotId != "slot.penguins") MoveTower(slots[tower.slotId], frame, tower.position, tower.yaw);
        MovePenguins(slots["slot.penguins"], frame, layout.penguins);
        foreach (var tower in slots.Values) RefreshTarget(tower);
        var foundation = MakeArchitecture(frame, graph, layout, ivory, water);
        MakeSightWalls(frame, layout.occluders, ivory);
        MakePavilion(architecture.Find("ForestCourt_EntryGateTower"), frame, layout.spawn, "Blue source gate");
        MakePavilion(architecture.Find("ForestCourt_ExitGateTower"), frame, layout.goal, "Red goal gate");
        MakePlanting(sourceArt, frame, layout.board, ivory);
        Object.DestroyImmediate(oldEnvironment.gameObject);
        if (oldGraph != null && oldGraph != graph) Object.DestroyImmediate(oldGraph);
        environment.name = "Environment";
        table.Graph = graph;
        spawn.transform.SetParent(frame, true); spawn.transform.position = frame.TransformPoint(layout.spawn); spawn.roadIndex = 0;
        Check(level != null, "Scene authoring lost the strategy data reference");
        table.GetComponent<LevelContext>().definition = level;
        if (table.GetComponent<Level4ComboFeedback>() == null) table.gameObject.AddComponent<Level4ComboFeedback>();
        var spawners = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<RoundSpawner>(true)).ToArray();
        Check(spawners.Length == 1, "Exactly one spawner required");
        spawners[0].startPoint = spawn.transform;
        var serialized = new SerializedObject(spawners[0]); serialized.FindProperty("usesConfiguredData").boolValue = true; serialized.ApplyModifiedPropertiesWithoutUndo();
        table.bottom = -.24f;
        table.contentCenterHeight = layout.towers.Average(x => x.position.y) * table.transform.lossyScale.x * .5f;
        table.depthMetres = (layout.board.maxZ - layout.board.minZ) * table.transform.lossyScale.x;
        if (handle != null)
        {
            handle.transform.SetParent(table.transform, true);
            handle.transform.position = frame.TransformPoint(new Vector3((layout.board.minX + layout.board.maxX) * .5f, -.16f, (layout.board.minZ + layout.board.maxZ) * .5f));
            handle.surface = foundation;
            var box = handle.GetComponent<BoxCollider>();
            var points = Corners(foundation.GetComponent<MeshFilter>().sharedMesh.bounds).Select(p => handle.transform.InverseTransformPoint(foundation.transform.TransformPoint(p))).ToArray();
            var bounds = new Bounds(points[0], Vector3.zero); foreach (var point in points.Skip(1)) bounds.Encapsulate(point);
            box.center = bounds.center; box.size = bounds.size;
        }
        ui.AssertUnchanged();
        ValidateScene(table, layout, sourceDeck);
        Check(Hash(SourcePath) == sourceHash, "Frozen source scene was modified");
        Check(EditorSceneManager.SaveScene(scene, ScenePath), "Save Level4 strategy scene failed");
        Check(AssetDatabase.AssetPathToGUID(ScenePath) == targetGuid, "Level4 scene GUID changed");
        AssetDatabase.SaveAssets();
        Debug.Log("LEVEL4_STRATEGY_SCENE_BUILT roads=" + graph.roads.Length + " towers=5 rotors=2; original UI/source mesh/style preserved; actual Play comparison still required");
    }

    static TabletopMechanism MakeRotor(Transform frame, Transform source, Transform architecture, Rotor spec, Mesh sourceDeck, Material ivory)
    {
        var pivot = Child(frame, "Selector " + spec.id); pivot.localPosition = spec.pivot; pivot.localRotation = Quaternion.Euler(0, spec.yaw, 0);
        var assembly = Object.Instantiate(source.gameObject, pivot, false).transform; Unpack(assembly.gameObject);
        assembly.name = "Original moving assembly"; assembly.localPosition = Vector3.zero; assembly.localRotation = Quaternion.Euler(0, 180, 0); assembly.localScale = Vector3.one;
        foreach (var x in assembly.GetComponentsInChildren<MechanismBinding>(true)) Object.DestroyImmediate(x);
        foreach (var x in assembly.GetComponentsInChildren<TabletopMechanism>(true)) Object.DestroyImmediate(x);
        foreach (var x in assembly.GetComponentsInChildren<SwitchPathTrigger>(true)) Object.DestroyImmediate(x);
        foreach (var x in assembly.GetComponentsInChildren<TabletopHitProxy>(true)) Object.DestroyImmediate(x);
        foreach (var x in assembly.GetComponentsInChildren<TabletopTarget>(true)) Object.DestroyImmediate(x);
        foreach (var x in assembly.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(x);
        var aim = assembly.Find("Mechanism aim"); if (aim != null) Object.DestroyImmediate(aim.gameObject);
        var mechanism = pivot.gameObject.AddComponent<TabletopMechanism>(); mechanism.id = spec.id; mechanism.rotate = true;
        mechanism.chapterOneKind = ChapterOneMechanismKind.Legacy; mechanism.animationSeconds = .65f; mechanism.cooldownSeconds = 0;
        mechanism.alternatePosition = spec.pivot; mechanism.alternateRotation = Quaternion.Euler(0, spec.yaw + spec.turnDegrees, 0);
        mechanism.sound = "Locked_Down_Gears_02";
        var binding = pivot.gameObject.AddComponent<MechanismBinding>(); binding.instanceId = spec.instanceId; binding.displayName = spec.id == 2 ? "水火选路" : "重击与传导选路";
        pivot.gameObject.AddComponent<SwitchPathTrigger>().id = spec.id;
        var target = pivot.gameObject.AddComponent<TabletopTarget>(); target.id = spec.id;
        target.renderers = assembly.GetComponentsInChildren<MeshRenderer>(true).Where(x => x.enabled && x.gameObject.activeInHierarchy).Cast<Renderer>().ToArray();
        target.outlineMeshes = target.renderers.Select(x => x.GetComponent<MeshFilter>().sharedMesh).ToArray();
        var deck = assembly.Find("Coral bridge"); deck.gameObject.layer = LayerMask.NameToLayer("Lu");
        deck.gameObject.AddComponent<MeshCollider>().sharedMesh = sourceDeck; deck.gameObject.AddComponent<TabletopHitProxy>().target = target; target.aimAnchor = deck;
        var ring = Object.Instantiate(architecture.Find("PivotGearRing").gameObject, frame, false).transform; Unpack(ring.gameObject);
        ring.name = "Fixed original gear " + spec.id; ring.localPosition = spec.pivot + Vector3.down * .075f;
        var axle = Object.Instantiate(architecture.Find("Narrow pivot axle").gameObject, frame, false).transform; Unpack(axle.gameObject);
        axle.name = "Fixed short axle " + spec.id; axle.localPosition = spec.pivot - Vector3.up * 2.4f; axle.localRotation = Quaternion.identity; axle.localScale = Vector3.one;
        var shortMesh = AssetDatabase.LoadAssetAtPath<Mesh>(ShortAxle); Check(shortMesh != null, "Previously authorized 2.18LU axle mesh missing");
        axle.GetComponent<MeshFilter>().sharedMesh = shortMesh;
        foreach (var collider in ring.GetComponentsInChildren<Collider>(true).Concat(axle.GetComponentsInChildren<Collider>(true))) Object.DestroyImmediate(collider);
        float support = spec.pivot.y - 2.4f;
        if (support > .1f) Box(frame, "Axle support " + spec.id, new Vector3(spec.pivot.x, support * .5f, spec.pivot.z), new Vector3(.48f, support, .48f), ivory);
        return mechanism;
    }
    static void MoveTower(TowerSlotBinding tower, Transform frame, Vector3 position, float yaw)
    {
        Vector3 prior = frame.InverseTransformPoint(tower.transform.position);
        var forward = frame.InverseTransformDirection(tower.transform.forward); forward.y = 0;
        float previousYaw = Vector3.SignedAngle(Vector3.forward, forward, Vector3.up);
        tower.transform.rotation = Quaternion.AngleAxis(yaw - previousYaw, frame.up) * tower.transform.rotation;
        tower.transform.position = frame.TransformPoint(position);
        foreach (var link in tower.GetComponentsInChildren<TabletopTowerPlacementLink>(true)) AdaptColumn(link, frame, position.y - prior.y, tower.slotId);
    }
    static void AdaptColumn(TabletopTowerPlacementLink link, Transform frame, float rise, string id)
    {
        Check(link.art != null && link.tower == link.transform.parent, "Original tower/station link missing: " + id);
        if (Mathf.Abs(rise) > .00001f)
        {
            Vector3 up = frame.TransformVector(Vector3.up * rise); link.transform.position -= up;
            foreach (Transform child in link.transform)
            {
                if (child.name == "Foot") continue;
                if (child.name == "Slender shaft")
                {
                    var filter = child.GetComponent<MeshFilter>(); var copy = Object.Instantiate(filter.sharedMesh);
                    var v = copy.vertices; var local = v.Select(p => frame.InverseTransformPoint(child.TransformPoint(p))).ToArray();
                    float bottom = local.Min(p => p.y), top = local.Max(p => p.y);
                    Check(top + rise > bottom + .15f, "Tower shaft would invert: " + id);
                    for (int i = 0; i < v.Length; i++) { var point = local[i]; point.y += rise * Mathf.Clamp01((point.y - bottom) / (top - bottom)); v[i] = child.InverseTransformPoint(frame.TransformPoint(point)); }
                    copy.vertices = v; copy.RecalculateBounds(); copy.RecalculateNormals(); filter.sharedMesh = SaveMesh(id + "_" + link.name + "_shaft", copy);
                }
                else child.position += up;
            }
        }
        Cache(link);
    }
    static void MovePenguins(TowerSlotBinding tower, Transform frame, Penguin spec)
    {
        var laser = tower.GetComponent<TurretLazer>(); var eyes = laser.LazerVFX.GetComponent<TabletopPenguinEyeBeam>();
        Check(eyes != null, "Original paired-eye renderer missing");
        var first = eyes.firstPenguin.GetComponentInParent<TabletopTowerPlacementLink>();
        var second = eyes.secondPenguin.GetComponentInParent<TabletopTowerPlacementLink>();
        Vector3 originalFirst = frame.InverseTransformPoint(eyes.FirstEyeCenter), originalSecond = frame.InverseTransformPoint(eyes.SecondEyeCenter);
        Vector3 oldAxis = originalSecond - originalFirst, newAxis = spec.secondEye - spec.firstEye;
        Check(Mathf.Abs(newAxis.y) < .001f && newAxis.magnitude > .5f, "Eye axis must be level and nonzero");
        var turn = Quaternion.FromToRotation(frame.TransformDirection(oldAxis), frame.TransformDirection(newAxis));
        tower.transform.rotation = turn * tower.transform.rotation;
        Vector3 desiredCenter = frame.TransformPoint((spec.firstEye + spec.secondEye) * .5f);
        tower.transform.position += desiredCenter - (eyes.FirstEyeCenter + eyes.SecondEyeCenter) * .5f;
        float rise = spec.firstEye.y - originalFirst.y;
        AdaptColumn(first, frame, rise, tower.slotId + "_first"); AdaptColumn(second, frame, rise, tower.slotId + "_second");
        first.transform.position += frame.TransformPoint(spec.firstEye) - eyes.FirstEyeCenter;
        second.transform.position += frame.TransformPoint(spec.secondEye) - eyes.SecondEyeCenter;
        // Recenter the logical tower while every model/animation child retains its complete world pose.
        var children = tower.transform.Cast<Transform>().ToArray(); var positions = children.Select(x => x.position).ToArray();
        tower.transform.position = desiredCenter;
        for (int i = 0; i < children.Length; i++) children[i].position = positions[i];
        laser.beacon_0 = Anchor(tower.transform, "Strategy beam first eye", eyes.FirstEyeCenter);
        laser.beacon_1 = Anchor(tower.transform, "Strategy beam second eye", eyes.SecondEyeCenter);
        Cache(first); Cache(second);
    }
    static void Cache(TabletopTowerPlacementLink link)
    {
        link.stationLocalPosition = link.transform.localPosition; link.artLocalPosition = link.art.localPosition; link.enabled = true;
    }
    static void RefreshTarget(TowerSlotBinding tower)
    {
        var target = tower.GetComponent<TabletopTarget>(); Check(target != null, "Original selection target missing");
        var links = tower.GetComponentsInChildren<TabletopTowerPlacementLink>(true);
        target.renderers = links.SelectMany(x => x.art.GetComponentsInChildren<Renderer>(true)).Where(x => x.enabled && x.gameObject.activeInHierarchy).ToArray();
        target.outlineMeshes = target.renderers.Select(x => x is SkinnedMeshRenderer skin ? skin.sharedMesh : x.GetComponent<MeshFilter>()?.sharedMesh).ToArray();
        foreach (var proxy in tower.GetComponentsInChildren<TabletopHitProxy>(true))
            if (!links.Any(x => proxy.transform == x.art || proxy.transform.IsChildOf(x.art))) { var collider = proxy.GetComponent<Collider>(); if (collider != null) collider.enabled = false; Object.DestroyImmediate(proxy); }
        foreach (var link in links)
        {
            var art = link.art; var proxy = art.GetComponent<TabletopHitProxy>();
            if (proxy == null) proxy = art.gameObject.AddComponent<TabletopHitProxy>(); proxy.target = target;
            var box = art.GetComponent<BoxCollider>(); if (box == null) box = art.gameObject.AddComponent<BoxCollider>(); box.isTrigger = true;
            var views = art.GetComponentsInChildren<Renderer>(true).Where(x => x.enabled && x.gameObject.activeInHierarchy).ToArray();
            var bounds = new Bounds(art.InverseTransformPoint(views[0].bounds.center), Vector3.zero);
            foreach (var view in views) foreach (var point in Corners(view.bounds)) bounds.Encapsulate(art.InverseTransformPoint(point));
            box.center = bounds.center; box.size = bounds.size; box.enabled = true;
        }
        target.aimAnchor = links[0].art;
    }

    static MeshRenderer MakeArchitecture(Transform frame, TabletopRouteGraph graph, Layout spec, Material ivory, Material water)
    {
        var board = spec.board; float width = board.maxX - board.minX, depth = board.maxZ - board.minZ;
        Vector3 center = new Vector3((board.minX + board.maxX) * .5f, 0, (board.minZ + board.maxZ) * .5f);
        var foundation = Box(frame, "Square stone tray", center + Vector3.down * .19f, new Vector3(width, .28f, depth), ivory);
        Box(frame, "Teal water", center + Vector3.up * .015f, new Vector3(width - .36f, .03f, depth - .36f), water, false);
        Box(frame, "Tray north rim", new Vector3(center.x, -.015f, board.minZ + .09f), new Vector3(width, .14f, .18f), ivory);
        Box(frame, "Tray south rim", new Vector3(center.x, -.015f, board.maxZ - .09f), new Vector3(width, .14f, .18f), ivory);
        Box(frame, "Tray west rim", new Vector3(board.minX + .09f, -.015f, center.z), new Vector3(.18f, .14f, depth), ivory);
        Box(frame, "Tray east rim", new Vector3(board.maxX - .09f, -.015f, center.z), new Vector3(.18f, .14f, depth), ivory);
        var roads = Child(frame, "Ivory roads and arcades");
        var spans = new HashSet<string>(); var supports = new HashSet<string>();
        for (int roadIndex = 0; roadIndex < graph.roads.Length; roadIndex++)
        {
            if (spec.roads[roadIndex].frame >= 0) continue;
            var points = spec.roads[roadIndex].points;
            for (int i = 1; i < points.Length; i++)
            {
                Vector3 a = points[i - 1], b = points[i];
                string key = PointKey(a) + ">" + PointKey(b), reversed = PointKey(b) + ">" + PointKey(a);
                if (spans.Contains(key) || spans.Contains(reversed)) continue;
                spans.Add(key);
                Span(roads, "Road " + roadIndex + " span " + i, a, b, .76f, ivory);
                float horizontal = new Vector2(b.x - a.x, b.z - a.z).magnitude;
                if (horizontal > 1.1f)
                {
                    int arches = Mathf.Max(1, Mathf.RoundToInt(horizontal / 1.8f));
                    for (int n = 0; n < arches; n++)
                    {
                        var left = Vector3.Lerp(a, b, n / (float)arches); var right = Vector3.Lerp(a, b, (n + 1f) / arches);
                        Arch(roads, "Arcade " + roadIndex + "_" + i + "_" + n, left, right, ivory);
                    }
                }
            }
            for (int i = 0; i < points.Length; i++)
            {
                var point = points[i];
                // The first docking point is only .31LU beyond the real deck end.
                // A full corner platform there would overlap the unchanged coral prototype.
                if (i == 0 && graph.roads[roadIndex].condition >= 0) continue;
                if (i > 0 && i < points.Length - 1 && Mathf.Abs(points[i - 1].y - point.y) < .0001f && Mathf.Abs(points[i + 1].y - point.y) < .0001f)
                    Box(roads, "Corner " + roadIndex + "_" + i, point - Vector3.up * .08f, new Vector3(.76f, .16f, .76f), ivory);
                if (supports.Add(PointKey(point)))
                {
                    float height = Mathf.Max(.1f, point.y - .17f);
                    Box(roads, "Pier " + roadIndex + "_" + i, new Vector3(point.x, height * .5f, point.z), new Vector3(.30f, height, .30f), ivory);
                    Box(roads, "Pier foot " + roadIndex + "_" + i, new Vector3(point.x, .08f, point.z), new Vector3(.48f, .16f, .48f), ivory);
                }
            }
        }
        foreach (var rotor in spec.rotors)
        {
            // The little fixed head fills only the source circular inlet, keeping the bridge's own width/form.
            Disc(roads, "Fixed selector head " + rotor.id, rotor.pivot, .36f, .16f, ivory);
            foreach (float yaw in new[] { rotor.yaw, rotor.yaw + rotor.turnDegrees })
            {
                var rotation = Quaternion.Euler(0, yaw, 0);
                Span(roads, "Fixed receiving lip " + rotor.id + "_" + yaw,
                    rotor.pivot + rotation * new Vector3(0, -.067f, 2.49f),
                    rotor.pivot + rotation * new Vector3(0, -.067f, 2.8f), .62f, ivory);
            }
        }
        return foundation;
    }
    static void MakePavilion(Transform source, Transform frame, Vector3 point, string title)
    {
        var pavilion = source.Find("05 Pavilion"); Check(pavilion != null, "Source pavilion missing: " + title);
        var clone = Object.Instantiate(pavilion.gameObject, frame, false).transform; Unpack(clone.gameObject); clone.name = title;
        var threshold = pavilion.Find("Threshold").GetComponent<Renderer>();
        var corners = Corners(threshold.bounds).Select(pavilion.InverseTransformPoint).ToArray();
        var anchor = new Vector3((corners.Min(x => x.x) + corners.Max(x => x.x)) * .5f, corners.Max(x => x.y), (corners.Min(x => x.z) + corners.Max(x => x.z)) * .5f);
        clone.localRotation = Quaternion.identity; clone.localScale = Vector3.one; clone.localPosition = point - anchor;
        foreach (var collider in clone.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
        var material = source.Find("04 Landing").GetComponentsInChildren<MeshRenderer>(true).First().sharedMaterial;
        float height = Mathf.Max(.2f, point.y - .18f);
        Box(frame, title + " pier", new Vector3(point.x, height * .5f, point.z), new Vector3(.58f, height, .58f), material);
        Box(frame, title + " foot", new Vector3(point.x, .10f, point.z), new Vector3(.88f, .20f, .88f), material);
        Box(frame, title + " capital", point - Vector3.up * .09f, new Vector3(1.15f, .18f, 1.15f), material);
    }
    static void MakeSightWalls(Transform frame, Occluder[] walls, Material ivory)
    {
        int ground = LayerMask.NameToLayer("Ground"); Check(ground >= 0, "Existing Ground layer missing");
        for (int i = 0; i < walls.Length; i++)
        {
            var wall = walls[i];
            Check(wall.size.x > 0 && wall.size.y > 0 && wall.size.z > 0, "Occluder dimensions must be positive");
            var renderer = Box(frame, "Ivory sight wall " + i, wall.center, wall.size, ivory, false);
            renderer.gameObject.layer = ground;
            var box = renderer.gameObject.AddComponent<BoxCollider>(); box.center = wall.center; box.size = wall.size;
            // Two slender supports keep the elevated stone panel grounded without widening its blocking area.
            float height = wall.center.y - wall.size.y * .5f;
            if (height <= .1f) continue;
            bool alongZ = wall.size.z > wall.size.x;
            float thickness = Mathf.Min(wall.size.x, wall.size.z);
            float span = Mathf.Max(wall.size.x, wall.size.z);
            foreach (float sign in new[] { -1f, 1f })
            {
                var point = wall.center + (alongZ ? Vector3.forward : Vector3.right) * (sign * Mathf.Max(0, span * .5f - thickness * .5f));
                point.y = height * .5f;
                Box(frame, "Sight wall support " + i + "_" + sign, point, new Vector3(thickness, height, thickness), ivory, false);
            }
        }
    }
    static void MakePlanting(Transform sourceArt, Transform frame, Board board, Material ivory)
    {
        var templates = sourceArt.Find("Planting").Cast<Transform>().Where(x => x.name.StartsWith("ForestTree")).ToArray();
        if (templates.Length == 0) return;
        var locations = new[] { new Vector3(board.minX + 1.1f, .1f, board.minZ + 1.4f), new Vector3(board.maxX - 1.2f, .1f, board.minZ + 1.5f), new Vector3(board.maxX - 1.2f, .1f, board.maxZ - 1.3f) };
        for (int i = 0; i < locations.Length; i++)
        {
            var tree = Object.Instantiate(templates[i % templates.Length].gameObject, frame, false).transform; Unpack(tree.gameObject); tree.name = "Forest planting " + i;
            tree.localPosition = locations[i];
            Box(frame, "Planting island " + i, locations[i] - Vector3.up * .04f, new Vector3(1.25f, .12f, 1.25f), ivory);
        }
    }
    static void Arch(Transform parent, string title, Vector3 a, Vector3 b, Material material)
    {
        float length = new Vector2(b.x - a.x, b.z - a.z).magnitude;
        if (length < 1.1f) return;
        float top = Mathf.Min(a.y, b.y) - .16f, height = Mathf.Min(1.65f, top - .16f);
        if (height < .5f) return;
        var geometry = new Geometry(); float pier = Mathf.Min(.20f, length * .16f), radius = (length - 2 * pier) * .5f;
        float spring = Mathf.Max(.08f, height - radius * .75f - .12f);
        geometry.Box(new Vector3(-length * .5f + pier * .5f, height * .5f, 0), new Vector3(pier, height, .62f));
        geometry.Box(new Vector3(length * .5f - pier * .5f, height * .5f, 0), new Vector3(pier, height, .62f));
        for (int i = 0; i < 16; i++)
        {
            float t1 = Mathf.PI - i * Mathf.PI / 16, t2 = Mathf.PI - (i + 1) * Mathf.PI / 16;
            Vector3 left = new Vector3(Mathf.Cos(t1) * radius, spring + Mathf.Sin(t1) * (height - spring - .12f), -.31f);
            Vector3 right = new Vector3(Mathf.Cos(t2) * radius, spring + Mathf.Sin(t2) * (height - spring - .12f), -.31f);
            geometry.Prism(new[] { left, right, new Vector3(right.x, height, -.31f), new Vector3(left.x, height, -.31f) }, Vector3.forward * .62f);
        }
        var transform = MeshObject(parent, title, geometry.Mesh(), material, false).transform;
        transform.localPosition = new Vector3((a.x + b.x) * .5f, top - height, (a.z + b.z) * .5f);
        transform.localRotation = Mathf.Abs(a.x - b.x) > .001f ? Quaternion.identity : Quaternion.Euler(0, 90, 0);
    }
    static MeshRenderer Box(Transform parent, string name, Vector3 center, Vector3 size, Material material, bool collision = true)
    {
        var geometry = new Geometry(); geometry.Box(center, size); return MeshObject(parent, name, geometry.Mesh(), material, collision);
    }
    static void Span(Transform parent, string title, Vector3 a, Vector3 b, float width, Material material)
    {
        Vector3 side = (Mathf.Abs(a.x - b.x) < .0001f ? Vector3.right : Vector3.forward) * width * .5f;
        var geometry = new Geometry(); geometry.Prism(new[] { a - side, a + side, b + side, b - side }, Vector3.down * .16f);
        MeshObject(parent, title, geometry.Mesh(), material, true);
    }
    static void Disc(Transform parent, string title, Vector3 center, float radius, float thickness, Material material)
    {
        var top = new Vector3[24];
        for (int i = 0; i < top.Length; i++) { float angle = i * Mathf.PI * 2 / top.Length; top[i] = center + new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius); }
        var geometry = new Geometry(); geometry.Prism(top, Vector3.down * thickness); MeshObject(parent, title, geometry.Mesh(), material, true);
    }
    sealed class Geometry
    {
        readonly List<Vector3> vertices = new List<Vector3>(); readonly List<int> triangles = new List<int>();
        void Triangle(Vector3 a, Vector3 b, Vector3 c) { int i = vertices.Count; vertices.Add(a); vertices.Add(b); vertices.Add(c); triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2); }
        public void Prism(Vector3[] front, Vector3 extrusion)
        {
            Vector3 normal = Vector3.Cross(front[1] - front[0], front[2] - front[0]);
            bool reverse = Vector3.Dot(normal, extrusion) > 0;
            void Face(Vector3 a, Vector3 b, Vector3 c) { if (reverse) Triangle(a, c, b); else Triangle(a, b, c); }
            for (int i = 1; i < front.Length - 1; i++) { Face(front[0], front[i], front[i + 1]); Face(front[0] + extrusion, front[i + 1] + extrusion, front[i] + extrusion); }
            for (int i = 0; i < front.Length; i++) { int next = (i + 1) % front.Length; Face(front[i], front[i] + extrusion, front[next] + extrusion); Face(front[i], front[next] + extrusion, front[next]); }
        }
        public void Box(Vector3 center, Vector3 size)
        {
            Vector3 h = size * .5f;
            Prism(new[] { center + new Vector3(-h.x, h.y, -h.z), center + new Vector3(-h.x, h.y, h.z), center + new Vector3(h.x, h.y, h.z), center + new Vector3(h.x, h.y, -h.z) }, Vector3.down * size.y);
        }
        public Mesh Mesh() { var mesh = new Mesh(); mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh; }
    }
    static MeshRenderer MeshObject(Transform parent, string name, Mesh mesh, Material material, bool collision)
    {
        var child = Child(parent, name); var filter = child.gameObject.AddComponent<MeshFilter>(); filter.sharedMesh = SaveMesh(name, mesh);
        var renderer = child.gameObject.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (collision) child.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
        return renderer;
    }
    static Mesh SaveMesh(string name, Mesh mesh)
    {
        Folder(ArtPath); string path = ArtPath + "/" + new string(name.Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_').ToArray()) + ".asset";
        usedMeshes.Add(path); mesh.name = name;
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
        EditorUtility.CopySerialized(mesh, existing); Object.DestroyImmediate(mesh); EditorUtility.SetDirty(existing); AssetDatabase.SaveAssetIfDirty(existing); return existing;
    }
    static Transform Child(Transform parent, string name) { var t = new GameObject(name).transform; t.SetParent(parent, false); return t; }
    static Transform Anchor(Transform parent, string name, Vector3 world) { var t = Child(parent, name); t.position = world; return t; }
    static void Unpack(GameObject go)
    {
        if (PrefabUtility.IsPartOfPrefabInstance(go)) PrefabUtility.UnpackPrefabInstance(PrefabUtility.GetOutermostPrefabInstanceRoot(go), PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
    }
    static void Folder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return; int slash = path.LastIndexOf('/'); Folder(path.Substring(0, slash)); AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }
    static string Hash(string path) => BitConverter.ToString(SHA256.Create().ComputeHash(File.ReadAllBytes(Path.Combine(Application.dataPath, "..", path)))).Replace("-", "");
    static string PointKey(Vector3 p) => p.x.ToString("F3") + "," + p.y.ToString("F3") + "," + p.z.ToString("F3");
    static IEnumerable<Vector3> Corners(Bounds bounds)
    {
        for (int i = 0; i < 8; i++) yield return bounds.center + Vector3.Scale(bounds.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
    }
    sealed class UiSnapshot
    {
        readonly RectTransform[] rects; readonly string[] poses;
        public UiSnapshot(Scene scene)
        {
            rects = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<Canvas>(true)).SelectMany(x => x.GetComponentsInChildren<RectTransform>(true)).Distinct().ToArray();
            poses = rects.Select(x => EditorJsonUtility.ToJson(x)).ToArray();
        }
        public void AssertUnchanged()
        {
            for (int i = 0; i < rects.Length; i++) Check(rects[i] != null && EditorJsonUtility.ToJson(rects[i]) == poses[i], "Original UI layout changed");
        }
    }
    public static void Validate()
    {
        Check(!Application.isPlaying, "Use Edit Mode for saved scene validation");
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var table = Object.FindFirstObjectByType<TabletopLevel>();
        var source = AssetDatabase.LoadAllAssetsAtPath("Assets/_Game/Art/Environment/CH01_Forest/Level4ForestCourt/Meshes/Level4_JointDetails.asset").OfType<Mesh>().Single(x => Mathf.Abs(x.bounds.size.x - .62f) < .0001f && Mathf.Abs(x.bounds.size.z - 2.1236916f) < .0001f);
        ValidateScene(table, ReadLayout(), source);
    }
    static void ValidateScene(TabletopLevel table, Layout spec, Mesh sourceDeck)
    {
        Check(table != null && table.Graph != null && table.GetComponent<Level4DemoProfile>() != null, "Level4 runtime services missing");
        var expected = AssetDatabase.LoadAssetAtPath<LevelDefinition>(LevelPath);
        Check(expected != null && table.GetComponent<LevelContext>().definition != null, "Strategy asset or scene data reference is missing");
        Check(table.gameObject.scene.name == "Level_4" && table.GetComponent<LevelContext>().definition == expected, "Wrong scene name or isolated config");
        GameDataValidation.Validate(table.GetComponent<LevelContext>().definition, table.GetComponent<LevelContext>());
        var graph = table.Graph; var mechanisms = table.GetComponentsInChildren<TabletopMechanism>(true);
        Check(table.GetComponentsInChildren<TabletopRouteGraph>(true).Length == 1, "An orphaned original graph remains");
        Check(!graph.chapterOneRules && !graph.compactChoiceSample && graph.roads.Length == spec.roads.Length, "Wrong traversal profile");
        Check(mechanisms.Length == 2 && mechanisms.All(x => x.rotate && x.chapterOneKind == ChapterOneMechanismKind.Legacy && x.transform.localScale == Vector3.one), "Expected two unchanged-shape selectors");
        foreach (var mechanism in mechanisms)
        {
            var assembly = mechanism.transform.Find("Original moving assembly"); var deck = assembly.Find("Coral bridge").GetComponent<MeshFilter>();
            Check(assembly.localScale == Vector3.one && deck.sharedMesh == sourceDeck, "Original mechanism mesh or scale changed");
        }
        float scale = table.transform.lossyScale.x;
        var initial = mechanisms.ToDictionary(x => x.id, x => x.transform.localRotation);
        for (int state = 0; state < 4; state++)
        {
            foreach (var rotor in spec.rotors)
            {
                bool other = (state & (rotor.id == 2 ? 1 : 2)) != 0;
                var mechanism = mechanisms.Single(x => x.id == rotor.id);
                mechanism.transform.localRotation = Quaternion.Euler(0, rotor.yaw + (other ? rotor.turnDegrees : 0), 0);
                graph.Complete(rotor.id, other);
            }
            foreach (var road in graph.roads)
            {
                Check(road.points.Length >= 2 && !road.portal && road.bypass < 0, "Route geometry/shortcut invalid: " + road.name);
                for (int i = 1; i < road.points.Length; i++)
                {
                    Vector3 delta = table.transform.InverseTransformPoint(road.points[i].World) - table.transform.InverseTransformPoint(road.points[i - 1].World);
                    Check(Mathf.Abs(delta.x) < .001f || Mathf.Abs(delta.z) < .001f, "Nonorthogonal road: " + road.name);
                }
            }
            for (int i = 0; i < graph.roads.Length; i++)
            {
                if (!graph.Available(i)) continue;
                var road = graph.roads[i]; var available = road.next.Where(graph.Available).ToArray();
                Check(road.next.Length == 0 || available.Length > 0, "Unavailable outlet: " + road.name);
                foreach (int next in available)
                    Check(Vector3.Distance(road.points.Last().World, graph.roads[next].points[0].World) / scale < .03f, "Disconnected docking: " + road.name + " -> " + graph.roads[next].name);
            }
            Check(!float.IsInfinity(graph.DistanceToEnd(0)), "Spawn cannot reach the goal in state " + state);
        }
        foreach (var mechanism in mechanisms) { mechanism.transform.localRotation = initial[mechanism.id]; graph.Complete(mechanism.id, false); }
        var eyes = table.GetComponentInChildren<TabletopPenguinEyeBeam>(true);
        Check(Vector3.Distance(table.transform.InverseTransformPoint(eyes.FirstEyeCenter), spec.penguins.firstEye) < .002f && Vector3.Distance(table.transform.InverseTransformPoint(eyes.SecondEyeCenter), spec.penguins.secondEye) < .002f, "Model eyes and damage axis differ");
        Check(table.GetComponentsInChildren<TowerSlotBinding>(true).Length == 5 && table.GetComponentInChildren<TabletopHandle>(true) != null, "Tower roster/grab handle missing");
        Check(!EditorBuildSettings.scenes.Any(x => x.path == SourcePath), "Frozen source leaked into builds");
        Debug.Log("LEVEL4_STRATEGY_SCENE_VALIDATED states=4; original deck, graph continuity, orthogonal roads, isolated data, five towers and real paired eyes");
    }
}
