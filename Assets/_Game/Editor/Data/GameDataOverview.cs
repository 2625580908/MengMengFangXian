using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CuteDefense.EditorData
{
    public sealed class GameDataOverview : EditorWindow
    {
        internal const string PlayableScenes = "Assets/_Game/Scenes/PlayableLevels/";
        [SerializeField] LevelDefinition level;
        [SerializeField] int tab;
        Vector2 scroll;
        LevelDefinition[] catalog, allLevels;
        string status;
        MessageType statusType;

        [MenuItem("萌萌防线/数据/关卡配置编辑器")]
        static void OpenCurrent()
        {
            var context = Object.FindAnyObjectByType<LevelContext>(FindObjectsInactive.Include);
            Open(context != null ? context.definition : null);
        }

        public static void Open(LevelDefinition definition)
        {
            var window = GetWindow<GameDataOverview>("关卡配置编辑器");
            if (definition != null) window.level = definition;
            window.Show();
        }

        void OnEnable()
        {
            minSize = new Vector2(510, 380);
            EditorApplication.projectChanged += Invalidate;
            EditorBuildSettings.sceneListChanged += Invalidate;
            Undo.undoRedoPerformed += Repaint;
        }

        void OnDisable()
        {
            EditorApplication.projectChanged -= Invalidate;
            EditorBuildSettings.sceneListChanged -= Invalidate;
            Undo.undoRedoPerformed -= Repaint;
        }

        void Invalidate() { catalog = null; Repaint(); }

        internal static LevelDefinition[] FindPlayableLevels() => EditorBuildSettings.scenes
            .Where(s => s.enabled && s.path.StartsWith(PlayableScenes, StringComparison.Ordinal))
            .SelectMany(s => AssetDatabase.GetDependencies(s.path, false))
            .Distinct()
            .Select(path => AssetDatabase.LoadAssetAtPath<LevelDefinition>(path))
            .Where(item => item != null).ToArray();

        void OnGUI()
        {
            if (catalog == null || catalog.Any(item => item == null) || allLevels.Any(item => item == null))
            {
                catalog = FindPlayableLevels();
                allLevels = AssetDatabase.FindAssets("t:LevelDefinition")
                    .Select(guid => AssetDatabase.LoadAssetAtPath<LevelDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                    .Where(item => item != null).ToArray();
            }

            EditorGUILayout.LabelField("关卡配置编辑器", EditorStyles.largeLabel);
            if (level == null) level = catalog.FirstOrDefault();
            var levels = level != null && !catalog.Contains(level) ? catalog.Append(level).ToArray() : catalog;
            if (levels.Length > 0)
            {
                int index = Array.IndexOf(levels, level);
                int selected = EditorGUILayout.Popup("在用关卡", Mathf.Max(0, index),
                    levels.Select(item => string.IsNullOrEmpty(item.displayName) ? item.name : item.displayName).ToArray());
                if (selected != index) { level = levels[selected]; ResetView(); }
            }
            else EditorGUILayout.HelpBox("构建列表的 PlayableLevels 目录中没有找到已绑定的关卡配置。也可从关卡入口资产打开本窗口。", MessageType.Info);

            if (level != null)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(AssetDatabase.GetAssetPath(level), EditorStyles.miniLabel);
                    if (GUILayout.Button("定位", GUILayout.Width(52))) EditorGUIUtility.PingObject(level);
                    if (GUILayout.Button("校验本关", GUILayout.Width(75))) Validate();
                }
            }
            if (status != null) EditorGUILayout.HelpBox(status, statusType);
            int next = GUILayout.Toolbar(tab, new[] { "关卡设置", "怪物与波次", "防御宠物", "全局升级金币" });
            if (next != tab) { tab = next; ResetView(); }
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                EditorGUILayout.HelpBox("运行中仅供查看；重新进入关卡后应用配置。", MessageType.Info);
            using (var view = new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll = view.scrollPosition;
                using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                {
                    if (tab == 3) DrawPricing();
                    else if (level != null)
                    {
                        if (tab == 0) DrawFields(level, "startMoney", "startLives", "enemySpeedScale");
                        if (tab == 1) DrawEnemies();
                        if (tab == 2) DrawTowers();
                    }
                }
            }
        }

        void ResetView() { scroll = Vector2.zero; status = null; }

        void Validate()
        {
            try
            {
                GameDataValidation.Validate(level);
                status = "本关数据校验通过。进入 Play 时还会校验场景绑定。";
                statusType = MessageType.Info;
            }
            catch (Exception e) { Report(e); }
        }

        void Report(Exception e) { status = e.Message; statusType = MessageType.Error; }

        static void DrawFields(Object target, params string[] fields)
        {
            using var data = new SerializedObject(target);
            foreach (string field in fields)
                if (data.FindProperty(field) is { } property) EditorGUILayout.PropertyField(property, true);
            if (data.ApplyModifiedProperties()) AssetDatabase.SaveAssetIfDirty(target);
        }

        void DrawPricing()
        {
            var pricing = TowerUpgradePricing.Load();
            if (pricing == null)
            {
                EditorGUILayout.HelpBox("全局升级价资产缺失；当前沿用各宠物的价格。", MessageType.Warning);
                return;
            }
            EditorGUILayout.HelpBox("开启后，所有使用关卡配置的场景统一采用这里的 2、3 级价格。关闭即恢复各宠物的本地价格；金币可设为 0。", MessageType.Info);
            DrawFields(pricing, "useGlobalPrices", "level2", "level3");
        }

        void DrawEnemies()
        {
            var schedule = level.waves;
            if (schedule == null) { EditorGUILayout.HelpBox("缺少波次资产。", MessageType.Error); return; }
            EditorGUILayout.LabelField("出怪时间线", EditorStyles.boldLabel);
            if (OtherLevelsUse(schedule))
            {
                EditorGUILayout.HelpBox("这份波次也被其他关卡引用。先创建本关波次副本，再修改波次或怪物。", MessageType.Warning);
                if (GUILayout.Button("创建本关波次副本"))
                    Execute(() =>
                    {
                        Undo.RecordObject(level, "更换本关波次");
                        level.waves = LevelLocalTuning.Copy(level, schedule, "Waves");
                        Save(level);
                    });
                return;
            }
            DrawFields(schedule, "rounds");

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("怪物属性", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("本关内使用同一配置的出怪分组一起更新。共享配置可预览；创建本关副本后才能在这里改属性。", MessageType.Info);
            var selections = (schedule.rounds ?? Array.Empty<WaveRound>())
                .SelectMany(r => r.groups ?? Array.Empty<SpawnGroup>())
                .Select(g => g.enemy).Where(e => e.definition != null).Distinct().ToArray();
            foreach (var enemy in selections)
            {
                using var box = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
                EditorGUILayout.LabelField(enemy.Name, EditorStyles.boldLabel);
                if (enemy.variant != null && enemy.variant.basis != enemy.definition)
                {
                    EditorGUILayout.HelpBox("数值变体与基础怪物不匹配，请修正波次中的引用。", MessageType.Error);
                    continue;
                }
                var stats = enemy.Resolve();
                EditorGUILayout.LabelField($"生命 {stats.health:g} · 速度 {stats.speed * level.enemySpeedScale:g}（含本关倍率） · 护甲 {stats.armorRatio:P0} · 击杀 {stats.killGold} 金");
                bool editable = enemy.variant == null && IsLocal(enemy.definition);
                if (editable) DrawFields(enemy.definition, "stats");
                else if (GUILayout.Button("创建本关怪物副本"))
                    Execute(() => LevelLocalTuning.CopyEnemy(level, enemy));
            }
        }

        void DrawTowers()
        {
            var deployment = level.deployment;
            if (deployment == null) { EditorGUILayout.HelpBox("缺少塔位部署资产。", MessageType.Error); return; }
            if (OtherLevelsUse(deployment))
            {
                EditorGUILayout.HelpBox("这份塔位部署也被其他关卡引用。先创建本关部署副本，再修改宠物。", MessageType.Warning);
                if (GUILayout.Button("创建本关部署副本"))
                    Execute(() =>
                    {
                        Undo.RecordObject(level, "更换本关部署");
                        level.deployment = LevelLocalTuning.Copy(level, deployment, "Deployment");
                        Save(level);
                    });
                return;
            }
            var pricing = TowerUpgradePricing.Load();
            EditorGUILayout.HelpBox(pricing != null && pricing.useGlobalPrices
                ? "统一升级价已启用，列表显示生效价格；本地价格会保留。"
                : "列表显示本关实际使用的升级价格。创建塔位副本可单独修改该塔位的攻击属性与每级数值。", MessageType.Info);
            var towers = deployment.towers ?? Array.Empty<TowerAssignment>();
            for (int i = 0; i < towers.Length; i++)
            {
                var item = towers[i];
                using var box = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
                EditorGUILayout.LabelField($"{item.displayName} · {item.slotId}", EditorStyles.boldLabel);
                if (item.tower.definition == null) { EditorGUILayout.LabelField("缺少防御宠物定义"); continue; }
                ResolvedTower tower;
                try { tower = new ResolvedTower(item.tower, pricing); }
                catch (Exception e) { EditorGUILayout.HelpBox(e.Message, MessageType.Error); continue; }
                for (int n = 1; n <= tower.Count; n++)
                {
                    var s = tower.Stage(n);
                    string attack = tower.Kind == AttackKind.Beam ? $"灼烧 {s.burnDamage} · 持续 {s.burnDuration:g} 秒" : $"间隔 {s.cooldown:g} 秒";
                    EditorGUILayout.LabelField($"{n} 级 · 伤害 {s.damage:g} · {attack}" + (n > 1 ? $" · {s.node.cost} 金" : ""));
                }
                bool editable = item.tower.variant == null && IsLocal(item.tower.definition) &&
                    towers.Count(t => t.tower.definition == item.tower.definition) == 1;
                if (editable)
                    DrawTowerFields(item.tower.definition, pricing);
                else if (GUILayout.Button("创建本关塔位副本"))
                    Execute(() => LevelLocalTuning.CopyTower(level, i));
            }
        }

        static void DrawTowerFields(TowerDefinition definition, TowerUpgradePricing pricing)
        {
            DrawFields(definition, "element", "range", "verticalRange", "detectionRadius",
                "checkingInterval", "burnTriggerSeconds", "attackSeconds", "dizzySeconds");
            using var data = new SerializedObject(definition);
            var levels = data.FindProperty("levels");
            for (int i = 0; i < levels.arraySize; i++)
            {
                var stage = levels.GetArrayElementAtIndex(i);
                stage.isExpanded = EditorGUILayout.Foldout(stage.isExpanded, $"{i + 1} 级攻击数值", true);
                if (!stage.isExpanded) continue;
                using var indent = new EditorGUI.IndentLevelScope();
                foreach (string field in new[] { "damage", "directDamage", "cooldown", "radius", "maxTargets", "rollingSpeed", "burnDamage", "burnDuration" })
                    if (stage.FindPropertyRelative(field) is { } property) EditorGUILayout.PropertyField(property);
                if (i == 0) continue;
                bool overridden = (i == 1 || i == 2) && pricing != null && pricing.useGlobalPrices;
                var cost = stage.FindPropertyRelative("node").FindPropertyRelative("cost");
                EditorGUILayout.PropertyField(cost, new GUIContent(overridden ? "本地升级金币（统一价关闭后使用）" : "本地升级金币"));
            }
            if (data.ApplyModifiedProperties()) AssetDatabase.SaveAssetIfDirty(definition);
        }

        bool IsLocal(Object asset) =>
            AssetDatabase.GetAssetPath(asset).StartsWith(LevelLocalTuning.Folder(level) + "/", StringComparison.Ordinal) &&
            !OtherLevelsUse(asset);

        bool OtherLevelsUse(Object asset)
        {
            foreach (var other in allLevels)
            {
                if (other == null || other == level) continue;
                if (other.waves == asset || other.deployment == asset) return true;
                if (asset is TowerDefinition tower && other.deployment != null &&
                    other.deployment.towers?.Any(t => t.tower.definition == tower || t.tower.variant?.basis == tower) == true) return true;
                if (asset is EnemyDefinition enemy && other.waves != null &&
                    other.waves.rounds?.Any(r => r.groups?.Any(g => g.enemy.definition == enemy || g.enemy.variant?.basis == enemy) == true) == true) return true;
            }
            return false;
        }

        void Execute(Action action)
        {
            try { action(); status = null; }
            catch (Exception e) { Report(e); }
        }

        internal static void Save(Object asset)
        {
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssetIfDirty(asset);
        }
    }

    internal static class LevelLocalTuning
    {
        internal static string Folder(LevelDefinition level)
        {
            string key = Regex.Replace(level.id ?? "", @"[^a-zA-Z0-9._-]", "_");
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(level));
            if (string.IsNullOrEmpty(guid)) throw new InvalidOperationException("请先保存关卡配置资产。");
            return "Assets/_Game/Data/Levels/Playable/" + key.Trim('.') + "_" + guid;
        }

        internal static T Copy<T>(LevelDefinition level, T source, string name, Action<T> initialize = null) where T : NamedDataAsset
        {
            string folder = Folder(level);
            EnsureFolder(folder);
            var copy = Object.Instantiate(source);
            copy.id = $"{level.id}.local.{Guid.NewGuid():N}";
            copy.name = Regex.Replace(name ?? "Config", @"[^a-zA-Z0-9._-]", "_").Trim('.');
            if (string.IsNullOrEmpty(copy.name)) copy.name = "Config";
            initialize?.Invoke(copy);
            AssetDatabase.CreateAsset(copy, AssetDatabase.GenerateUniqueAssetPath($"{folder}/{copy.name}.asset"));
            // Undo restores the reference; the saved copy remains available in the project.
            return copy;
        }

        static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder);
            EnsureFolder(parent);
            if (string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent, Path.GetFileName(folder))))
                throw new IOException("无法创建本关配置目录：" + folder);
        }

        internal static void CopyEnemy(LevelDefinition level, EnemySelection original)
        {
            var stats = original.Resolve();
            var copy = Copy(level, original.definition, original.Id, asset =>
            {
                asset.displayName = original.Name;
                asset.stats = stats;
            });
            var waves = level.waves;
            Undo.RecordObject(waves, "更换本关怪物配置");
            foreach (var round in waves.rounds)
                for (int i = 0; i < round.groups.Length; i++)
                    if (round.groups[i].enemy.definition == original.definition && round.groups[i].enemy.variant == original.variant)
                        round.groups[i].enemy = new EnemySelection { definition = copy };
            GameDataOverview.Save(waves);
        }

        internal static void CopyTower(LevelDefinition level, int index)
        {
            var deployment = level.deployment;
            var item = deployment.towers[index];
            var original = new ResolvedTower(item.tower);
            var copy = Copy(level, item.tower.definition, item.slotId, asset =>
            {
                asset.displayName = original.Name;
                for (int i = 0; i < original.Count; i++)
                {
                    var s = original.Stage(i + 1);
                    switch (asset)
                    {
                        case DirectTowerDefinition d:
                            d.levels[i].node = s.node; d.levels[i].damage = s.damage; d.levels[i].cooldown = s.cooldown; break;
                        case SplashTowerDefinition d:
                            d.levels[i].node = s.node; d.levels[i].damage = s.damage; d.levels[i].cooldown = s.cooldown; break;
                        case RollingTowerDefinition d:
                            d.levels[i].node = s.node; d.levels[i].damage = Mathf.RoundToInt(s.damage); d.levels[i].cooldown = s.cooldown; break;
                        case BeamTowerDefinition d:
                            d.levels[i].node = s.node; d.levels[i].directDamage = s.damage; break;
                    }
                }
            });
            Undo.RecordObject(deployment, "更换本关塔位配置");
            deployment.towers[index].tower = new TowerSelection { definition = copy };
            GameDataOverview.Save(deployment);
        }
    }
}
