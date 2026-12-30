// Explicit 1-1 visual sample only. No MenuItem, automatic execution, or SDK changes.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using CuteDefense.Chapter1;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using Object = UnityEngine.Object;

namespace CuteDefense.EditorChapter1
{
    public static class Chapter1SampleBuilder
    {
        const string Source = "Assets/_Game/Scenes/PlayableLevels/Level_4.unity";
        const string Target = "Assets/_Game/Scenes/PlayableLevels/Chapter1_1.unity";
        const string Data = "Assets/_Game/Data/Chapter1Sample";
        static readonly int[] West = { 0,1,3,4,5,8,9 };
        internal static readonly Color Ink = new Color(.20f,.14f,.29f), Ivory = new Color(.96f,.92f,.82f), Gold = new Color(.86f,.70f,.35f), Purple = new Color(.31f,.23f,.43f);
        static Font Font => AssetDatabase.LoadAssetAtPath<Font>("Assets/_Game/Art/LegacyImported/UI/站酷仓耳渔阳体-W03.ttf");

        public static void BuildSampleOne()
        {
            RequireEditMode();
            var protectedFiles = ProtectedFiles().ToDictionary(x => x,Hash);
            string targetGuid = AssetDatabase.AssetPathToGUID(Target);
            Check(!string.IsNullOrEmpty(targetGuid),"既有1-1场景/GUID缺失，停止以免另建入口");
            var scene = EditorSceneManager.OpenScene(Source,OpenSceneMode.Single);
            var table = scene.GetRootGameObjects().Single(x => x.name == "TabletopRoot").GetComponent<TabletopLevel>();
            var renderers = table.GetComponentsInChildren<MeshRenderer>(true).Where(x => x.GetComponentInParent<Canvas>() == null).Select(x => new OriginalView(x)).ToArray();
            var placementLinks = table.GetComponentsInChildren<TabletopTowerPlacementLink>(true);
            var context = table.GetComponent<LevelContext>();
            var originalPresentation = context.definition.presentation;
            var bindings = table.GetComponentsInChildren<TowerSlotBinding>(true);
            var exit = bindings.Single(x => x.slotId == "slot.exit");
            foreach (var binding in bindings.Where(x => x != exit)) RetireTower(binding);
            foreach (var binding in table.GetComponentsInChildren<MechanismBinding>(true)) Object.DestroyImmediate(binding);
            foreach (var mechanism in table.GetComponentsInChildren<TabletopMechanism>(true))
            {
                RetireWorldTarget(mechanism.gameObject);
                Object.DestroyImmediate(mechanism);
            }
            foreach (var trigger in table.GetComponentsInChildren<SwitchPathTrigger>(true)) Object.DestroyImmediate(trigger);
            ClearLegacyUI(scene,table);
            FixWestRoute(table);
            context.definition = SampleDefinition(originalPresentation);
            exit.displayName = "出口鳄鱼 · 本关可操作";
            exit.GetComponent<TurretLevel>().currentLevel = 1;
            ConfigureSpawner(table,West[0]);
            CreateUI(table,exit);
            GameDataValidation.Validate(context.definition,context);
            foreach (var original in renderers) original.AssertPreserved();
            Check(placementLinks.All(x => x != null && x.tower != null && x.art != null && x.transform.parent == x.tower),"原PlacementLink层级/引用丢失");
            EditorSceneManager.MarkSceneDirty(scene);
            Check(EditorSceneManager.SaveScene(scene,Target),"样板保存失败");
            Check(AssetDatabase.AssetPathToGUID(Target) == targetGuid,"1-1 GUID被改变");
            foreach (var file in protectedFiles) Check(Hash(file.Key) == file.Value,"保护文件发生变化：" + file.Key);
            Debug.Log("[MVP-SCENE-02] BuildSampleOne saved existing Chapter1_1 GUID; complete Level4 visual hierarchy retained; only slot.exit attacks; fixed west route; original Level4/other chapters/START/packages unchanged. Play/visual acceptance not claimed.");
        }
        internal static void ClearLegacyUI(Scene scene, TabletopLevel table)
        {
            foreach (var ui in table.GetComponentsInChildren<DemoWorldUI>(true))
            {
                ui.gameObject.SetActive(false);
                Object.DestroyImmediate(ui);
            }
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var ui in root.GetComponentsInChildren<TurretUpgrade>(true)) Object.DestroyImmediate(ui);
                foreach (var ui in root.GetComponentsInChildren<ButtonMaster>(true)) Object.DestroyImmediate(ui);
            }
        }
        internal static void ConfigureSpawner(TabletopLevel table, int roadIndex)
        {
            var scene = table.gameObject.scene;
            var spawners = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<RoundSpawner>(true)).ToArray();
            Check(spawners.Length == 1,"原场景出兵器数量不是1");
            var spawn = table.GetComponentsInChildren<SpawnPointBinding>(true).Single(x => x.spawnPointId == "spawn.entry");
            spawn.roadIndex = roadIndex;
            Check(Vector3.Distance(spawn.transform.position,table.Graph.roads[roadIndex].points[0].World) < .00001f,"原出生锚点未对齐固定路线");
            spawners[0].startPoint = spawn.transform;
            var serialized = new SerializedObject(spawners[0]);
            serialized.FindProperty("usesConfiguredData").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
        static void RetireTower(TowerSlotBinding binding)
        {
            var root = binding.gameObject;
            RetireWorldTarget(root);
            Object.DestroyImmediate(binding);
            foreach (var component in root.GetComponentsInChildren<TurretShoot>(true)) Object.DestroyImmediate(component);
            foreach (var component in root.GetComponentsInChildren<TurretThrowStone>(true)) Object.DestroyImmediate(component);
            foreach (var component in root.GetComponentsInChildren<TurretLazer>(true)) Object.DestroyImmediate(component);
            foreach (var component in root.GetComponentsInChildren<TurrentAOE>(true)) Object.DestroyImmediate(component);
            foreach (var component in root.GetComponentsInChildren<TurretLevel>(true)) Object.DestroyImmediate(component);
        }
        static void RetireWorldTarget(GameObject root)
        {
            // Targets remain because the visual followers reference them; colliders cannot receive world clicks.
            foreach (var collider in root.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (var proxy in root.GetComponentsInChildren<TabletopHitProxy>(true)) Object.DestroyImmediate(proxy);
            foreach (var target in root.GetComponentsInChildren<TabletopTarget>(true)) target.enabled = false;
        }
        static void FixWestRoute(TabletopLevel table)
        {
            var graph = table.Graph;
            Check(graph != null && graph.roads.Length == 17,"原Level4的17段路线缺失");
            // Freeze point frames in the existing art root; no mesh, pivot, point position or high/low junction moves.
            foreach (var road in graph.roads)
            {
                road.points = road.points.Select(x => new TabletopRouteGraph.Point { frame = graph.transform, local = graph.transform.InverseTransformPoint(x.World) }).ToArray();
                road.next = Array.Empty<int>(); road.mechanism = road.condition = road.condition2 = road.reverseMechanism = road.bypass = -1;
                road.alternate = road.alternate2 = road.portal = false; road.lane = 0;
            }
            for (int i = 0; i + 1 < West.Length; i++) graph.roads[West[i]].next = new[] { West[i + 1] };
            graph.chapterOneRules = true;
            float length = 0;
            for (int i = 0; i < West.Length; i++)
            {
                var road = graph.roads[West[i]];
                for (int j = 1; j < road.points.Length; j++) length += Vector3.Distance(road.points[j - 1].local,road.points[j].local);
                if (i + 1 < West.Length)
                    Check(Vector3.Distance(road.points.Last().World,graph.roads[West[i + 1]].points[0].World) < .00001f,"西路线接驳存在间隙：" + West[i] + "→" + West[i + 1]);
            }
            Check(length > 28 && length < 30,"固定西路线实长异常：" + length);
            Debug.Log($"[MVP-SCENE-02] west route 0→1→3→4→5→8→9, real 3D length={length:0.000}LU; road3 remains the original zero-length connector; all junction gaps<.00001m.");
        }
        static LevelDefinition SampleDefinition(LevelPresentation presentation)
        {
            if (!AssetDatabase.IsValidFolder(Data)) AssetDatabase.CreateFolder("Assets/_Game/Data","Chapter1Sample");
            var deployment = OwnAsset<LevelDeployment>("Deployment", "chapter1.sample.deployment", "1-1样板 · 原出口鳄鱼");
            var crocodile = AssetDatabase.LoadAssetAtPath<DirectTowerDefinition>("Assets/_Game/Data/Chapter1/Tower_Crocodile.asset");
            Check(crocodile != null,"第一章鳄鱼定义缺失");
            deployment.towers = new[] { new TowerAssignment { slotId = "slot.exit", displayName = "出口鳄鱼", initialNodeId = "level_1", tower = new TowerSelection { definition = crocodile } } };
            deployment.mechanisms = Array.Empty<MechanismAssignment>();
            var level = OwnAsset<LevelDefinition>("Level", "chapter1.sample.level1", "1-1 · Level4原场景样板");
            level.rules = AssetDatabase.LoadAssetAtPath<CombatRules>("Assets/_Game/Data/Chapter1/Rules.asset");
            level.waves = AssetDatabase.LoadAssetAtPath<WaveSchedule>("Assets/_Game/Data/Chapter1/Waves_1.asset");
            Check(level.rules != null && level.waves != null,"第一章规则/1-1波次缺失");
            level.presentation = presentation; level.deployment = deployment; level.startMoney = 120; level.startLives = 8; level.enemySpeedScale = 1;
            EditorUtility.SetDirty(deployment); EditorUtility.SetDirty(level);
            AssetDatabase.SaveAssetIfDirty(deployment); AssetDatabase.SaveAssetIfDirty(level);
            return level;
        }
        static T OwnAsset<T>(string name, string id, string title) where T : NamedDataAsset
        {
            string path = Data + "/" + name + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) { asset = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(asset,path); }
            asset.id = id; asset.displayName = title; asset.description = "仅1-1原Level4视觉样板；不代表其余四关布局或SDK验收。";
            return asset;
        }
        static void CreateUI(TabletopLevel table, TowerSlotBinding tower)
        {
            var root = new GameObject("Chapter1 sample UI"); root.transform.SetParent(table.transform,false);
            var ui = root.AddComponent<Chapter1UI>(); ui.levelIndex = 1;
            var views = table.GetComponentsInChildren<MeshRenderer>(true).Where(x => x.GetComponentInParent<Canvas>() == null && x.enabled && x.gameObject.activeInHierarchy).ToArray();
            var points = views.SelectMany(x => Corners(x.bounds)).Select(table.transform.InverseTransformPoint).ToArray();
            var yaw = Quaternion.Euler(0,table.referenceYaw,0);
            Vector3 right = yaw * Vector3.right, forward = yaw * Vector3.forward;
            Vector3 center = new Vector3((points.Min(x => x.x) + points.Max(x => x.x)) * .5f,0,(points.Min(x => x.z) + points.Max(x => x.z)) * .5f);
            float front = points.Min(x => Vector3.Dot(x - center,forward)), edge = points.Max(x => Vector3.Dot(x - center,right));
            var facingFront = yaw * Quaternion.Euler(40,0,0);
            var status = CreateCanvas(root.transform,"Status strip",new Vector2(680,220),center + forward * (front - 2) + Vector3.up * 2,facingFront,Ivory);
            var rect = status.transform;
            ui.title = Label(rect,"Title","森林遗迹 · 1-1样板",0,82,630,40,25,Ink);
            ui.status = Label(rect,"Status","准备 · 120金币 · 8生命",0,15,630,76,18,Ink);
            ui.startWave = Button(rect,"开始下一波",-220,-65,210,44);
            ui.pause = Button(rect,"暂停",-50,-65,110,44);
            ui.restart = Button(rect,"重开本关",90,-65,140,44);
            ui.back = Button(rect,"返回选关",245,-65,140,44);
            ui.result = Label(rect,"Result","",0,145,650,60,21,Ink);

            Vector3 towerLocal = table.transform.InverseTransformPoint(tower.transform.position);
            float towerSide = Vector3.Dot(towerLocal - center,right);
            var upgrade = CreateCanvas(root.transform,"Exit crocodile card",new Vector2(400,220),center + right * towerSide + forward * (front - 2) + Vector3.up * (towerLocal.y + 1.6f),facingFront,Purple);
            ui.towerLabels = new[] { Label(upgrade.transform,"Tower",tower.displayName,0,45,376,118,17,Color.white) };
            ui.towers = new[] { tower };
            ui.upgrades = new[] { Button(upgrade.transform,"升级",-95,-70,174,48) };
            ui.refunds = new[] { Button(upgrade.transform,"退一级",95,-70,174,48) };

            var auxiliary = CreateCanvas(root.transform,"Teaching and preview",new Vector2(580,180),center + right * (edge + 4) + Vector3.up * 3,yaw * Quaternion.Euler(15,35,0),Ivory);
            Label(auxiliary.transform,"Sample boundary","固定西路 · 桥不操作 · 仅出口鳄鱼可操作",0,68,550,32,17,Ink);
            ui.tutorial = Label(auxiliary.transform,"Tutorial",Chapter1UI.Lesson(1),-140,-12,270,125,15,Ink);
            ui.preview = Label(auxiliary.transform,"Preview","下一波",145,-12,260,125,15,Ink);
            ui.mechanisms = Label(status.transform,"Unused mechanism status","",0,0,0,0,18,Ink); ui.mechanisms.gameObject.SetActive(false);
            var gate = new GameObject("后续关卡确认前禁用",typeof(RectTransform)); gate.transform.SetParent(status.transform,false);
            ui.next = Button(gate.transform,"后续关卡待确认",0,0,300,50); ui.next.interactable = false; gate.SetActive(false);
            ui.levels = Array.Empty<Button>(); ui.operations = Array.Empty<Button>(); ui.mechanismBindings = Array.Empty<TabletopMechanism>();
            var worldUI = root.AddComponent<DemoWorldUI>(); worldUI.panels = new[] { status,upgrade,auxiliary }; worldUI.modalPanels = Array.Empty<Canvas>();
            foreach (var panel in new[] { status,upgrade }) CheckPanelOutside(panel,table,center,forward,front,false);
            CheckPanelOutside(auxiliary,table,center,right,edge,true);
        }
        internal static Canvas CreateCanvas(Transform parent, string name, Vector2 size, Vector3 position, Quaternion rotation, Color face)
        {
            var go = new GameObject(name,typeof(RectTransform),typeof(Canvas),typeof(CanvasGroup),typeof(GraphicRaycaster),typeof(TrackedDeviceGraphicRaycaster));
            go.transform.SetParent(parent,false);
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)go.transform; rect.sizeDelta = size; rect.localScale = Vector3.one * .0125f;
            rect.localPosition = position; rect.localRotation = rotation;
            Panel(rect,"Gold border",Gold,Vector2.zero,size);
            Panel(rect,"Face",face,Vector2.zero,size - new Vector2(10,10));
            return canvas;
        }
        internal static void CheckPanelOutside(Canvas panel, TabletopLevel table, Vector3 center, Vector3 axis, float edge, bool greater)
        {
            var corners = new Vector3[4]; ((RectTransform)panel.transform).GetWorldCorners(corners);
            var distances = corners.Select(x => Vector3.Dot(table.transform.InverseTransformPoint(x) - center,axis)).ToArray();
            Check(greater ? distances.Min() > edge + .25f : distances.Max() < edge - .25f,"样板小面板覆盖原模型轮廓：" + panel.name);
        }
        static void Panel(Transform parent, string name, Color color, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name,typeof(RectTransform),typeof(Image)); go.transform.SetParent(parent,false);
            var rect = (RectTransform)go.transform; rect.anchoredPosition = position; rect.sizeDelta = size;
            var image = go.GetComponent<Image>(); image.color = color; image.raycastTarget = false;
        }
        internal static Text Label(Transform parent, string name, string text, float x, float y, float width, float height, int size, Color color)
        {
            var go = new GameObject(name,typeof(RectTransform),typeof(Text)); go.transform.SetParent(parent,false);
            var rect = (RectTransform)go.transform; rect.anchoredPosition = new Vector2(x,y); rect.sizeDelta = new Vector2(width,height);
            var label = go.GetComponent<Text>(); label.font = Font; label.fontSize = size; label.text = text; label.color = color;
            label.alignment = TextAnchor.MiddleLeft; label.horizontalOverflow = HorizontalWrapMode.Wrap; label.raycastTarget = false;
            return label;
        }
        internal static Button Button(Transform parent, string title, float x, float y, float width, float height)
        {
            var go = new GameObject(title,typeof(RectTransform),typeof(Image),typeof(Button)); go.transform.SetParent(parent,false);
            var rect = (RectTransform)go.transform; rect.anchoredPosition = new Vector2(x,y); rect.sizeDelta = new Vector2(width,height);
            go.GetComponent<Image>().color = Gold;
            var button = go.GetComponent<Button>(); var colors = button.colors; colors.highlightedColor = Ivory; colors.disabledColor = new Color(.45f,.4f,.5f); button.colors = colors;
            Label(go.transform,"Label",title,0,0,width - 8,height,22,Ink).alignment = TextAnchor.MiddleCenter;
            return button;
        }
        internal static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++) yield return b.center + Vector3.Scale(b.extents,new Vector3((i & 1) == 0 ? -1 : 1,(i & 2) == 0 ? -1 : 1,(i & 4) == 0 ? -1 : 1));
        }
        internal static void RequireEditMode()
        {
            Check(!EditorApplication.isPlayingOrWillChangePlaymode,"只允许保存场景后的编辑态运行");
            for (int i = 0; i < SceneManager.sceneCount; i++) Check(!SceneManager.GetSceneAt(i).isDirty,"存在未保存场景，停止以保留现有工作");
        }
        static IEnumerable<string> ProtectedFiles()
        {
            yield return Source; yield return Source + ".meta";
            yield return "Assets/_Game/Scenes/START.unity"; yield return "Assets/_Game/Scenes/START.unity.meta";
            for (int i = 2; i <= 5; i++) { yield return "Assets/_Game/Scenes/PlayableLevels/Chapter1_" + i + ".unity"; yield return "Assets/_Game/Scenes/PlayableLevels/Chapter1_" + i + ".unity.meta"; }
            yield return "Packages/manifest.json"; yield return "Packages/packages-lock.json";
        }
        static string Hash(string path) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))); }
        static void Check(bool value, string message) { if (!value) throw new InvalidOperationException("[MVP-SCENE-02] " + message); }
        internal sealed class OriginalView
        {
            readonly MeshRenderer renderer;
            readonly string path;
            readonly Matrix4x4 matrix;
            readonly Mesh mesh;
            readonly Material[] materials;
            readonly bool active, enabled;
            public OriginalView(MeshRenderer renderer)
            {
                this.renderer = renderer; path = PathOf(renderer.transform); matrix = renderer.localToWorldMatrix;
                mesh = renderer.GetComponent<MeshFilter>()?.sharedMesh; materials = renderer.sharedMaterials;
                active = renderer.gameObject.activeInHierarchy; enabled = renderer.enabled;
            }
            public void AssertPreserved()
            {
                Check(renderer != null && PathOf(renderer.transform) == path && renderer.GetComponent<MeshFilter>()?.sharedMesh == mesh && renderer.sharedMaterials.SequenceEqual(materials) && renderer.gameObject.activeInHierarchy == active && renderer.enabled == enabled,"原Renderer/材质/层级/显隐变化：" + path);
                for (int i = 0; i < 16; i++) Check(Mathf.Abs(renderer.localToWorldMatrix[i] - matrix[i]) < .000001f,"原模型位置/比例变化：" + path);
            }
            static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
        }
    }
}
