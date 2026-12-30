// Explicit original-Level4 chapter authoring. No menu or automatic execution.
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
using Object = UnityEngine.Object;

namespace CuteDefense.EditorChapter1
{
    public static class Chapter1RebuiltContentBuilder
    {
        const string Source = "Assets/_Game/Scenes/PlayableLevels/Level_4.unity";
        const string Data = "Assets/_Game/Data/Chapter1Rebuilt";
        const string Existing = "Assets/_Game/Data/Chapter1/";
        static string ScenePath(int level) => "Assets/_Game/Scenes/PlayableLevels/Chapter1_" + level + ".unity";

        public static void BuildRemaining()
        {
            Chapter1SampleBuilder.RequireEditMode();
            var protectedFiles = BaselineFiles().Concat(new[] { ScenePath(1),ScenePath(1) + ".meta" }).Distinct().ToDictionary(x => x,Hash);
            for (int level = 2; level <= 5; level++)
            {
                string path = ScenePath(level), guid = AssetDatabase.AssetPathToGUID(path);
                Check(!string.IsNullOrEmpty(guid),"既有场景/GUID缺失：" + path);
                var scene = EditorSceneManager.OpenScene(Source,OpenSceneMode.Single);
                var table = scene.GetRootGameObjects().Single(x => x.name == "TabletopRoot").GetComponent<TabletopLevel>();
                var context = table.GetComponent<LevelContext>();
                var presentation = context.definition.presentation;
                var core = CaptureCore(table,level);
                var transforms = table.GetComponentsInChildren<Transform>(true).Where(x => x.GetComponentInParent<Canvas>(true) == null)
                    .Select(x => new LocalPose(x,table.transform)).ToArray();
                Chapter1SampleBuilder.ClearLegacyUI(scene,table);
                var mechanisms = Chapter1OriginalRouteBuilder.Configure(table,level);
                var towers = Chapter1OriginalTowerBuilder.Configure(table,level);
                context.definition = CreateDefinition(level,towers,mechanisms,presentation);
                Chapter1SampleBuilder.ConfigureSpawner(table,0);
                CreateUI(table,level,towers,mechanisms);
                GameDataValidation.Validate(context.definition,context);
                ValidateContent(table,level,towers,mechanisms);
                foreach (var original in core) original.AssertPreserved();
                var changed = transforms.Where(x => x.Changed(table.transform)).Select(x => x.path).ToArray();
                Debug.Log("[MVP-SCENE-05] 1-" + level + " local pose changes (M1/M5/route clearance/tower teaching adaptations): " + string.Join("; ",changed));
                EditorSceneManager.MarkSceneDirty(scene);
                Check(EditorSceneManager.SaveScene(scene,path),"保存失败：" + path);
                Check(AssetDatabase.AssetPathToGUID(path) == guid,"场景GUID改变：" + path);
                foreach (var file in protectedFiles) Check(Hash(file.Key) == file.Value,"保护文件改变：" + file.Key);
                Debug.Log("[MVP-SCENE-05] saved " + path + "; slots=" + string.Join(",",towers.Select(x => x.slotId)) + "; mechanisms=" + string.Join(",",mechanisms.Select(x => x.chapterOneKind)) + "; core architecture/planting preserved. Runtime not validated.");
            }
            Debug.Log("[MVP-SCENE-05] BuildRemaining complete. 1-1 unchanged; run EnableSampleProgression separately after reviewing generated chapters. No START/SDK/package/build-settings edits.");
        }
        public static void EnableSampleProgression()
        {
            Chapter1SampleBuilder.RequireEditMode();
            for (int level = 2; level <= 5; level++) Check(File.Exists(ScenePath(level)) && AssetDatabase.LoadAssetAtPath<LevelDefinition>(Data + "/Level_" + level + ".asset") != null,"请先生成其余四关：" + level);
            var protectedFiles = BaselineFiles().Concat(Enumerable.Range(2,4).SelectMany(i => new[] { ScenePath(i),ScenePath(i) + ".meta" })).Distinct().ToDictionary(x => x,Hash);
            string guid = AssetDatabase.AssetPathToGUID(ScenePath(1));
            var scene = EditorSceneManager.OpenScene(ScenePath(1),OpenSceneMode.Single);
            var table = scene.GetRootGameObjects().Single(x => x.name == "TabletopRoot").GetComponent<TabletopLevel>();
            var modelViews = table.GetComponentsInChildren<MeshRenderer>(true).Where(x => x.GetComponentInParent<Canvas>(true) == null)
                .Select(x => new Chapter1SampleBuilder.OriginalView(x)).ToArray();
            string graphBefore = EditorJsonUtility.ToJson(table.Graph), definitionBefore = EditorJsonUtility.ToJson(table.GetComponent<LevelContext>().definition);
            var ui = table.GetComponentInChildren<Chapter1UI>(true);
            Check(ui != null && ui.levelIndex == 1 && ui.next != null,"样板章节UI/next缺失");
            var gate = ui.next.transform.parent as RectTransform;
            Check(gate != null && gate.GetComponentInParent<Canvas>(true) != null,"样板next门槛不在Canvas中");
            gate.gameObject.SetActive(true); gate.anchoredPosition = new Vector2(0,-135);
            ui.next.interactable = true;
            var nextRect = (RectTransform)ui.next.transform; nextRect.anchoredPosition = Vector2.zero; nextRect.sizeDelta = new Vector2(260,48);
            ui.next.GetComponentInChildren<Text>(true).text = "下一关";
            ui.next.gameObject.SetActive(false); // Shared Chapter1UI reveals it only after Won.
            foreach (var view in modelViews) view.AssertPreserved();
            Check(EditorJsonUtility.ToJson(table.Graph) == graphBefore && EditorJsonUtility.ToJson(table.GetComponent<LevelContext>().definition) == definitionBefore,"接续补丁改变样板路线/数值");
            EditorSceneManager.MarkSceneDirty(scene); Check(EditorSceneManager.SaveScene(scene),"1-1 next补丁保存失败");
            Check(AssetDatabase.AssetPathToGUID(ScenePath(1)) == guid,"1-1 GUID改变");
            foreach (var file in protectedFiles) Check(Hash(file.Key) == file.Value,"接续补丁越界：" + file.Key);
            Debug.Log("[MVP-SCENE-05] EnableSampleProgression saved only 1-1 next gate; models, fixed west route and values preserved. Remaining chapters/START/SDK untouched.");
        }
        static LevelDefinition CreateDefinition(int level, TowerSlotBinding[] towers, TabletopMechanism[] mechanisms, LevelPresentation presentation)
        {
            if (!AssetDatabase.IsValidFolder(Data)) AssetDatabase.CreateFolder("Assets/_Game/Data","Chapter1Rebuilt");
            var deployment = OwnAsset<LevelDeployment>("Deployment_" + level,"chapter1.rebuilt.deployment." + level,"1-" + level + " · 原场景部署");
            deployment.towers = towers.Select(x => new TowerAssignment { slotId = x.slotId, displayName = x.displayName, initialNodeId = "level_1", tower = TowerFor(x.slotId) }).ToArray();
            deployment.mechanisms = mechanisms.Select(x => new MechanismAssignment {
                instanceId = x.GetComponent<MechanismBinding>().instanceId, displayName = x.GetComponent<MechanismBinding>().displayName,
                definition = AssetDatabase.LoadAssetAtPath<MechanismDefinition>(Existing + (x.chapterOneKind == ChapterOneMechanismKind.M1 ? "Mechanism_M1.asset" : "Mechanism_M5.asset"))
            }).ToArray();
            var definition = OwnAsset<LevelDefinition>("Level_" + level,"chapter1.rebuilt.level." + level,"1-" + level + " · 森林遗迹");
            definition.rules = AssetDatabase.LoadAssetAtPath<CombatRules>(Existing + "Rules.asset");
            definition.waves = AssetDatabase.LoadAssetAtPath<WaveSchedule>(Existing + "Waves_" + level + ".asset");
            definition.presentation = presentation; definition.deployment = deployment;
            definition.startMoney = 120; definition.startLives = 8; definition.enemySpeedScale = 1;
            Check(definition.rules != null && definition.waves != null && presentation != null,"规则/波次/原表现配置缺失");
            EditorUtility.SetDirty(deployment); EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssetIfDirty(deployment); AssetDatabase.SaveAssetIfDirty(definition);
            return definition;
        }
        static TowerSelection TowerFor(string slot)
        {
            string key;
            switch (slot.Split('.').Last())
            {
                case "crocodile": key = "Crocodile"; break;
                case "octopus": key = "Octopus"; break;
                case "penguin": key = "Penguin"; break;
                case "rabbit": key = "Rabbit"; break;
                default: throw new InvalidOperationException("未知本章塔位：" + slot);
            }
            var definition = AssetDatabase.LoadAssetAtPath<TowerDefinition>(Existing + "Tower_" + key + ".asset");
            Check(definition != null,"塔定义缺失：" + key);
            return new TowerSelection { definition = definition };
        }
        static T OwnAsset<T>(string name, string id, string title) where T : NamedDataAsset
        {
            string path = Data + "/" + name + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) { asset = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(asset,path); }
            asset.id = id; asset.displayName = title; asset.description = "原Level4水庭派生；仅局部教学/机关/攻击适配。数值引用既有第一章测试起点，待实际运行验收。";
            return asset;
        }
        static void ValidateContent(TabletopLevel table, int level, TowerSlotBinding[] towers, TabletopMechanism[] mechanisms)
        {
            string[][] slots = {
                new[] { "A.octopus","B.crocodile" },
                new[] { "A.octopus","B.penguin","B.crocodile" },
                new[] { "A.octopus","A.penguin","B.crocodile","B.rabbit" },
                new[] { "A.octopus","A.crocodile","B.penguin","B.rabbit" }
            };
            Check(towers.Select(x => x.slotId).OrderBy(x => x).SequenceEqual(slots[level - 2].OrderBy(x => x)),"本关预置塔不符合策划：" + level);
            Check(table.GetComponentsInChildren<TowerSlotBinding>(true).Length == towers.Length,"场景残留未配置塔位");
            Check(mechanisms.Length == (level == 3 ? 2 : 1) && mechanisms.Count(x => x.chapterOneKind == ChapterOneMechanismKind.M1 && x.id == 2) == 1,"本关M1/M5集合错误");
            Check(mechanisms.Count(x => x.chapterOneKind == ChapterOneMechanismKind.M5 && x.id == 5) == (level == 3 ? 1 : 0),"只有1-3可放M5");
            Check(table.Graph.chapterOneRules && table.transform.localScale == Vector3.one * .064f,"原桌面比例或章节道路模式改变");
            foreach (var follower in table.GetComponentsInChildren<TabletopTowerArtFollower>(true))
                Check(follower.target != null && follower.sourceVisual != null && follower.sourceMotion != null,"动物跟随引用丢失：" + follower.name);
            var ui = table.GetComponentInChildren<Chapter1UI>(true);
            Check(ui != null && ui.levelIndex == level && ui.towers.SequenceEqual(towers) && ui.mechanismBindings.SequenceEqual(mechanisms),"章节UI绑定不一致");
            Check(ui.next.interactable && ui.next.transform.parent.gameObject.activeInHierarchy,"章节next仍被样板门槛阻断");
        }
        static Chapter1SampleBuilder.OriginalView[] CaptureCore(TabletopLevel table, int level)
        {
            var art = table.transform.Find("Environment/Level4 approved art"); Check(art != null,"原水庭美术根缺失");
            var architecture = art.Find("Architecture"); var planting = art.Find("Planting");
            Check(architecture != null && planting != null,"原建筑/植物缺失");
            string[] names = { "Foundation","Water","Ivory perimeter","ForestCourt_EntryGateTower","ForestCourt_ExitGateTower" };
            var roots = architecture.Cast<Transform>().Where(x => names.Contains(x.name)).Concat(new[] { planting }).ToArray();
            Check(names.All(n => roots.Any(x => x.name == n)),"核心底板/水体/边框/门楼缺失");
            return roots.SelectMany(x => x.GetComponentsInChildren<MeshRenderer>(true))
                .Where(x => level != 5 || !Chapter1OriginalRouteBuilder.IsBossEntryClearancePart(x))
                .Select(x => new Chapter1SampleBuilder.OriginalView(x)).ToArray();
        }
        static void CreateUI(TabletopLevel table, int level, TowerSlotBinding[] towers, TabletopMechanism[] mechanisms)
        {
            var root = new GameObject("Chapter1 rebuilt UI"); root.transform.SetParent(table.transform,false);
            var ui = root.AddComponent<Chapter1UI>(); ui.levelIndex = level;
            var points = table.GetComponentsInChildren<MeshRenderer>(true).Where(x => x.GetComponentInParent<Canvas>(true) == null && x.enabled && x.gameObject.activeInHierarchy)
                .SelectMany(x => Chapter1SampleBuilder.Corners(x.bounds)).Select(table.transform.InverseTransformPoint).ToArray();
            var yaw = Quaternion.Euler(0,table.referenceYaw,0); Vector3 right = yaw * Vector3.right, forward = yaw * Vector3.forward;
            var center = new Vector3((points.Min(x => x.x) + points.Max(x => x.x)) * .5f,0,(points.Min(x => x.z) + points.Max(x => x.z)) * .5f);
            float front = points.Min(x => Vector3.Dot(x - center,forward)), edge = points.Max(x => Vector3.Dot(x - center,right));
            var facing = yaw * Quaternion.Euler(40,0,0);
            var status = Chapter1SampleBuilder.CreateCanvas(root.transform,"Status strip",new Vector2(680,220),center + forward * (front - 2) + Vector3.up * 2,facing,Chapter1SampleBuilder.Ivory);
            ui.title = Chapter1SampleBuilder.Label(status.transform,"Title","森林遗迹 · 1-" + level,0,82,630,40,25,Chapter1SampleBuilder.Ink);
            ui.status = Chapter1SampleBuilder.Label(status.transform,"Status","准备 · 120金币 · 8生命",0,15,630,76,18,Chapter1SampleBuilder.Ink);
            ui.startWave = Chapter1SampleBuilder.Button(status.transform,"开始下一波",-220,-65,210,44);
            ui.pause = Chapter1SampleBuilder.Button(status.transform,"暂停",-50,-65,110,44);
            ui.restart = Chapter1SampleBuilder.Button(status.transform,"重开本关",90,-65,140,44);
            ui.back = Chapter1SampleBuilder.Button(status.transform,"返回选关",245,-65,140,44);
            ui.result = Chapter1SampleBuilder.Label(status.transform,"Result","",0,145,650,60,21,Chapter1SampleBuilder.Ink);
            ui.next = Chapter1SampleBuilder.Button(status.transform,"下一关",0,-135,260,48); ui.next.gameObject.SetActive(false);
            var panels = new List<Canvas> { status };
            ui.towers = towers; ui.towerLabels = new Text[towers.Length]; ui.upgrades = new Button[towers.Length]; ui.refunds = new Button[towers.Length];
            for (int i = 0; i < towers.Length; i++)
            {
                float side = (i % 2 == 0 ? -1 : 1) * 2.8f, height = 5.1f + i / 2 * 3.2f;
                var card = Chapter1SampleBuilder.CreateCanvas(root.transform,"Tower " + towers[i].slotId,new Vector2(400,220),center + right * side + forward * (front - 2) + Vector3.up * height,facing,Chapter1SampleBuilder.Purple);
                ui.towerLabels[i] = Chapter1SampleBuilder.Label(card.transform,"Tower",towers[i].displayName,0,45,376,118,17,Color.white);
                ui.upgrades[i] = Chapter1SampleBuilder.Button(card.transform,"升级",-95,-70,174,48);
                ui.refunds[i] = Chapter1SampleBuilder.Button(card.transform,"退一级",95,-70,174,48);
                panels.Add(card);
            }
            var auxiliary = Chapter1SampleBuilder.CreateCanvas(root.transform,"Teaching waves and mechanisms",new Vector2(680,470),center + right * (edge + 5.5f) + Vector3.up * 4,yaw * Quaternion.Euler(15,35,0),Chapter1SampleBuilder.Ivory);
            ui.tutorial = Chapter1SampleBuilder.Label(auxiliary.transform,"Tutorial",Chapter1UI.Lesson(level),-170,135,310,155,16,Chapter1SampleBuilder.Ink);
            ui.preview = Chapter1SampleBuilder.Label(auxiliary.transform,"Preview","下一波",170,135,310,155,16,Chapter1SampleBuilder.Ink);
            ui.mechanisms = Chapter1SampleBuilder.Label(auxiliary.transform,"Mechanisms","机关状态",0,-45,640,170,16,Chapter1SampleBuilder.Ink);
            ui.mechanismBindings = mechanisms; ui.operations = new Button[mechanisms.Length];
            for (int i = 0; i < mechanisms.Length; i++)
                ui.operations[i] = Chapter1SampleBuilder.Button(auxiliary.transform,mechanisms[i].chapterOneKind == ChapterOneMechanismKind.M1 ? "M1 切换A/B" : "M5 提前放行",mechanisms.Length == 1 ? 0 : (i == 0 ? -160 : 160),-190,300,48);
            ui.levels = Array.Empty<Button>();
            foreach (var panel in panels) Chapter1SampleBuilder.CheckPanelOutside(panel,table,center,forward,front,false);
            Chapter1SampleBuilder.CheckPanelOutside(auxiliary,table,center,right,edge,true);
            panels.Add(auxiliary);
            var worldUI = root.AddComponent<DemoWorldUI>(); worldUI.panels = panels.ToArray(); worldUI.modalPanels = Array.Empty<Canvas>();
        }
        static IEnumerable<string> BaselineFiles()
        {
            yield return Source; yield return Source + ".meta";
            yield return "Assets/_Game/Scenes/START.unity"; yield return "Assets/_Game/Scenes/START.unity.meta";
            yield return "Packages/manifest.json"; yield return "Packages/packages-lock.json";
            foreach (var file in Directory.EnumerateFiles("ProjectSettings","*",SearchOption.AllDirectories)) yield return file;
            foreach (var file in Directory.EnumerateFiles(Existing,"*",SearchOption.AllDirectories)) yield return file;
            foreach (string asset in AssetDatabase.GetDependencies(Source,true))
                if ((asset.StartsWith("Assets/_Game/Art/",StringComparison.Ordinal) || asset.StartsWith("Assets/_Game/Data/",StringComparison.Ordinal)) && File.Exists(asset)) { yield return asset; if (File.Exists(asset + ".meta")) yield return asset + ".meta"; }
        }
        static string Hash(string path) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))); }
        static void Check(bool value, string message) { if (!value) throw new InvalidOperationException("[MVP-SCENE-05] " + message); }
        sealed class LocalPose
        {
            readonly Transform transform; readonly Matrix4x4 relative;
            public readonly string path;
            public LocalPose(Transform transform, Transform table) { this.transform = transform; path = PathOf(transform); relative = table.worldToLocalMatrix * transform.localToWorldMatrix; }
            public bool Changed(Transform table)
            {
                if (transform == null) return true;
                var current = table.worldToLocalMatrix * transform.localToWorldMatrix;
                for (int i = 0; i < 16; i++) if (Mathf.Abs(current[i] - relative[i]) > .00001f) return true;
                return false;
            }
            static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;
        }
    }
}
