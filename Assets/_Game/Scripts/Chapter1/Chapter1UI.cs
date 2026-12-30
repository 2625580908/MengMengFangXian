using System.Collections.Generic;
using System.Text;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEngine;
using UnityEngine.UI;

namespace CuteDefense.Chapter1
{
    // Scene-authored uGUI uses the existing XRI tracked-device raycaster for both input modes.
    public sealed class Chapter1UI : MonoBehaviour
    {
        public bool mainMenu;
        [Range(1, 5)] public int levelIndex = 1;
        public Text title, status, preview, tutorial, mechanisms, result;
        public Button startWave, pause, restart, next, back;
        public Button[] levels, upgrades, refunds, operations;
        public Text[] towerLabels;
        public TowerSlotBinding[] towers;
        public TabletopMechanism[] mechanismBindings;
        [SerializeField] GameObject[] battleOnlyPanels;
        [SerializeField] GameObject settlementPanel;
        [SerializeField] Text settlementSummary;
        [SerializeField] Button settlementRestart, settlementBack;
        [SerializeField] GameObject victoryPanel, defeatPanel;
        [SerializeField] Button victoryRetry, victoryBack, defeatRestart, defeatBack;
        [SerializeField] GameObject battleHud, battleSettings, legacyStatusStrip;
        [SerializeField] Button resumeButton;
        [SerializeField] TurretUpgrade towerUpgrade;
        public TurretUpgrade TowerUpgrade => towerUpgrade;
        bool settled;
        TMPro.TMP_Text waveButtonLabel;
        readonly Dictionary<TMPro.TMP_FontAsset, TMPro.TMP_FontAsset> hudFonts = new();
        bool CompactSample => !mainMenu && CompactSampleLesson.Current != null;
        bool HasNextLevel => !CompactSample && levelIndex < Chapter1Progress.ReleasedLevelCount;
        public TowerSlotBinding SelectedTower { get; private set; }
        public TabletopMechanism SelectedMechanism { get; private set; }
        void Awake()
        {
            if (battleHud == null) return;
            // TMP otherwise writes newly used numbers into the shared project atlas in Editor Play.
            foreach (var label in battleHud.GetComponentsInChildren<TMPro.TMP_Text>(true))
            {
                var original = label.font;
                if (original == null || original.sourceFontFile == null ||
                    original.atlasPopulationMode == TMPro.AtlasPopulationMode.Static) continue;
                if (!hudFonts.TryGetValue(original, out var runtimeFont))
                {
                    runtimeFont = TMPro.TMP_FontAsset.CreateFontAsset(original.sourceFontFile, 64, 8,
                        UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 512, 512,
                        TMPro.AtlasPopulationMode.Dynamic, true);
                    runtimeFont.hideFlags = HideFlags.HideAndDontSave;
                    hudFonts.Add(original, runtimeFont);
                }
                label.font = runtimeFont;
                label.fontSharedMaterial = runtimeFont.material;
            }
        }
        void OnDestroy()
        {
            foreach (var font in hudFonts.Values)
            {
                Destroy(font.material);
                foreach (var atlas in font.atlasTextures) Destroy(atlas);
                Destroy(font);
            }
        }
        void OnEnable() { VRPointerInput.WorldClicked += SelectFromWorldHit; }
        void OnDisable() { VRPointerInput.WorldClicked -= SelectFromWorldHit; }
        public void SelectFromWorldHit(RaycastHit hit)
        {
            if (mainMenu || hit.collider == null || (towerUpgrade != null && Application.isPlaying &&
                (settled || Time.timeScale <= 0 || !LevelStatus.CanUpgrade))) return;
            var target = hit.collider.GetComponentInParent<TabletopHitProxy>()?.target;
            var tower = target != null ? target.GetComponentInParent<TowerSlotBinding>() : hit.collider.GetComponentInParent<TowerSlotBinding>();
            if ((!CompactSample || towerUpgrade != null) && tower != null && towers != null && System.Array.IndexOf(towers,tower) >= 0)
            { SelectTower(tower); return; }
            var mechanism = target != null ? target.GetComponentInParent<TabletopMechanism>() : hit.collider.GetComponentInParent<TabletopMechanism>();
            if (mechanism != null && mechanismBindings != null && System.Array.IndexOf(mechanismBindings,mechanism) >= 0)
                SelectMechanism(mechanism);
            else if (towerUpgrade != null)
            {
                SelectedTower = null;
                towerUpgrade.CloseUpgradeMenu();
            }
            // SwitchPathTrigger owns physical WorldClicked activation; selecting here must not activate it a second time.
        }
        void SelectMechanism(TabletopMechanism mechanism)
        {
            SelectedMechanism = mechanism; SelectedTower = null;
            if (towerUpgrade != null) towerUpgrade.CloseUpgradeMenu();
            for (int i = 0; i < towers.Length; i++) RefreshTowerLabel(i);
        }
        void OperateMechanism(int index)
        {
            var manager = StatusManager.Current;
            if (settled || manager == null || Time.timeScale <= 0 || manager.Phase == LevelPhase.Won || manager.Phase == LevelPhase.Lost) return;
            var mechanism = mechanismBindings[index];
            if (!CompactSample && levelIndex == 1 && mechanism.chapterOneKind == ChapterOneMechanismKind.M1) return;
            SelectMechanism(mechanism);
            mechanism.Activate(mechanism.id);
        }
        void SelectTower(TowerSlotBinding tower)
        {
            SelectedTower = tower; SelectedMechanism = null;
            if (towerUpgrade != null) towerUpgrade.SelectTower(tower);
            else for (int i = 0; i < towers.Length; i++) RefreshTowerLabel(i);
        }
        void RefreshTowerLabel(int index)
        {
            if (CompactSample || towerUpgrade != null) return;
            var tower = towers[index]; var config = tower.Preview();
            if (config == null) return;
            int level = tower.PreviewLevel();
            bool selected = tower == SelectedTower;
            towerLabels[index].color = selected ? new Color(.5f,1,.8f) : Color.white;
            string range = config.Kind == AttackKind.Beam ? $"光束 · 每{config.CheckingInterval:0.#}s一跳" : $"射程{config.Range:0.#}LU";
            string cost = level < config.Count ? config.Stage(level + 1).node.cost + "金" + (LevelStatus.Money < config.Stage(level + 1).node.cost ? "（金币不足）" : "") : "已满级";
            towerLabels[index].text = (selected ? "已选中 · " : "") + tower.displayName + " Lv" + level + " · " + Effect(config.Special) + " · " + range +
                $"\n升级{cost} · 退一级返{tower.Refund}金 · " + (LevelStatus.CanRefund ? "可退款" : "战中/结算不可退款");
        }
        static readonly string[] Lessons = {
            "观察鳄鱼Lv1两发与Lv2一发击杀火兵的区别。每关Lv1起步，花100金升Lv2、再花150金升Lv3；战中可升级，准备期可全额退款。",
            "火群走A路章鱼的首爆与0.5秒余爆，单兵可走B路鳄鱼。空桥才能切M1；动作、占满或冷却时来敌走固定A旁路。提前安排下一组来敌。",
            "火群走A章鱼，风敌走B企鹅与鳄鱼。水冰共存可冻结，企鹅每轮8跳、连续4跳后聚焦，升级下次脉冲生效。点击暂存闸可提前放行，超容或正在放行时来敌走旁路。",
            "火兵、风群走A路水冰；水兵走B路，半血后会加速。前段削血再接电耳兔，命中前≤50%才触发电弹×2，水电可传导。投入要匹配实际路线。",
            "风首领体量6、漏8生命、免状态减速，冻结和眩晕减半。可投A路鳄鱼＋章鱼，或B路企鹅＋电耳兔；投入必须匹配实际路线。本关没有M5。"
        };
        public static string Lesson(int index) => Lessons[Mathf.Clamp(index - 1, 0, 4)];
        void Start()
        {
            Time.timeScale = 1;
            if (mainMenu)
            {
                int completed = Chapter1Progress.Completed;
                for (int i = 0; i < levels.Length; i++)
                {
                    int level = i + 1;
                    levels[i].onClick.AddListener(() => Chapter1Progress.Load(level));
                    levels[i].interactable = level <= Chapter1Progress.LevelCount;
                }
                status.text = completed > 0 ? $"森林遗迹 · 最高通关 2-{completed}" : "森林遗迹 · 第二章全部开放";
                return;
            }
            title.text = "森林遗迹 · 2-" + levelIndex;
            tutorial.text = CompactSample ? CompactSampleLesson.Current.Tutorial : Lesson(levelIndex);
            startWave.onClick.AddListener(StartWaveOrSwitchBridge);
            if (battleHud != null)
            {
                pause.onClick.AddListener(() => SetBattlePaused(true));
                waveButtonLabel = startWave.GetComponentInChildren<TMPro.TMP_Text>(true);
                WaveActionCaption.Configure(startWave, waveButtonLabel);
                if (TabletopLevel.Instance?.ChapterBoardControls == true)
                {
                    var hint = new GameObject("Board controls hint", typeof(RectTransform));
                    hint.layer = startWave.gameObject.layer;
                    var rect = (RectTransform)hint.transform;
                    rect.SetParent(startWave.transform, false);
                    rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0);
                    rect.pivot = new Vector2(.5f, 1);
                    rect.anchoredPosition = new Vector2(0, -8);
                    rect.sizeDelta = new Vector2(480, 40);
                    var label = hint.AddComponent<TMPro.TextMeshProUGUI>();
                    label.font = waveButtonLabel.font;
                    label.fontSize = 25;
                    label.alignment = TMPro.TextAlignmentOptions.Center;
                    label.raycastTarget = false;
                    label.text = "捏住底板拖动 · 双手分合缩放";
                }
            }
            else
                pause.onClick.AddListener(() => { if (!settled) Time.timeScale = Time.timeScale == 0 ? 1 : 0; });
            restart.onClick.AddListener(Chapter1Progress.Restart);
            back.onClick.AddListener(Chapter1Progress.Menu);
            if (settlementPanel != null)
            {
                settlementRestart.onClick.AddListener(Chapter1Progress.Restart);
                settlementBack.onClick.AddListener(Chapter1Progress.Menu);
            }
            if (victoryPanel != null)
            {
                ChapterSelectMenu.AddVictoryChoice(victoryPanel,victoryRetry,victoryBack);
                victoryRetry.onClick.AddListener(Chapter1Progress.Restart);
                victoryBack.onClick.AddListener(Chapter1Progress.Menu);
            }
            if (defeatPanel != null)
            {
                ChapterSelectMenu.AddVictoryChoice(defeatPanel, defeatRestart, defeatBack);
                defeatRestart.onClick.AddListener(Chapter1Progress.Restart);
                defeatBack.onClick.AddListener(Chapter1Progress.Menu);
            }
            next.onClick.AddListener(LoadNext);
            for (int i = 0; towerUpgrade == null && !CompactSample && i < towers.Length; i++)
            {
                int index = i;
                upgrades[i].onClick.AddListener(() => { SelectTower(towers[index]); towers[index].TryUpgrade(); });
                refunds[i].onClick.AddListener(() => { SelectTower(towers[index]); towers[index].TryDowngrade(); });
            }
            for (int i = 0; i < operations.Length; i++)
            {
                int index = i;
                operations[i].onClick.AddListener(() => OperateMechanism(index));
            }
        }
        void LoadNext()
        {
            if (HasNextLevel && StatusManager.Current?.Phase == LevelPhase.Won) Chapter1Progress.Load(levelIndex + 1);
        }
        void StartWaveOrSwitchBridge()
        {
            var manager = StatusManager.Current;
            if (Time.timeScale <= 0 || manager == null || manager.Phase != LevelPhase.Preparing) return;
            var lesson = CompactSampleLesson.Current;
            if (lesson != null && !lesson.CanStartRound)
            {
                if (lesson.CanSwitchDuringPreparation) lesson.mechanism.Activate(lesson.mechanism.id);
                return;
            }
            manager.TrySpawnARound();
        }
        public void OpenBattleSettings()
        {
            if (settled) return;
            SetBattlePaused(true);
            battleSettings.SetActive(true);
        }
        public void ResumeBattle()
        {
            if (settled) return;
            battleSettings.SetActive(false);
            SetBattlePaused(false);
        }
        public void RestartFromSettings()
        {
            ResumeBattle();
            Chapter1Progress.Restart();
        }
        public void ReturnFromSettings()
        {
            ResumeBattle();
            Chapter1Progress.Menu();
        }
        public void QuitFromSettings() => Application.Quit();
        void SetBattlePaused(bool paused)
        {
            if (settled) return;
            Time.timeScale = paused ? 0 : 1;
            if (paused && towerUpgrade != null) towerUpgrade.CloseUpgradeMenu();
            pause.gameObject.SetActive(!paused);
            resumeButton.gameObject.SetActive(paused);
            GameEvents.Instance?.MenuDisplay(paused);
        }
        void Update()
        {
            if (mainMenu || StatusManager.Current == null || LevelContext.Current == null) return;
            var manager = StatusManager.Current;
            if (CompactSample) tutorial.text = CompactSampleLesson.Current.Tutorial;
            bool finished = manager.Phase == LevelPhase.Won || manager.Phase == LevelPhase.Lost;
            if (finished && !settled)
            {
                settled = true;
                bool won = manager.Phase == LevelPhase.Won;
                if (towerUpgrade != null) towerUpgrade.CloseUpgradeMenu();
                if (won && !CompactSample) Chapter1Progress.Complete(levelIndex);
                GameObject resultPanel = won ? victoryPanel : defeatPanel;
                if (settlementPanel != null)
                {
                    foreach (var panel in battleOnlyPanels) panel.SetActive(false);
                    if (resultPanel == null)
                    {
                        result.text = won ? "胜利" : "基地失守";
                        settlementSummary.text = won ? $"已完成全部 {LevelStatus.TotalRound} 波 · 剩余生命 {LevelStatus.Lives}" : "可以再试一次，或返回选关";
                        resultPanel = settlementPanel;
                    }
                }
                if (resultPanel != null)
                {
                    resultPanel.SetActive(true);
                    TabletopLevel.Instance?.PlaceSettlement(resultPanel);
                }
                // Some scenes keep the result canvases under the HUD. Their modal CanvasGroups hide the battle UI.
                if (battleHud != null && (resultPanel == null || !resultPanel.transform.IsChildOf(battleHud.transform)))
                    battleHud.SetActive(false);
                if (legacyStatusStrip != null) legacyStatusStrip.SetActive(resultPanel == null);
                Time.timeScale = 0;
            }
            string phase = manager.Phase == LevelPhase.Preparing ? "准备" : manager.Phase == LevelPhase.Combat ? "战斗" : manager.Phase == LevelPhase.Won ? "胜利" : "失败";
            status.text = $"{phase} · 第{LevelStatus.Round}/{LevelStatus.TotalRound}波 · 金币 {LevelStatus.Money} · 生命 {LevelStatus.Lives}/{LevelContext.Current.Config.StartLives}" +
                (manager.Phase == LevelPhase.Preparing && Time.timeScale > 0 ? (manager.CanStartRound ? " · 可手动开波" : CompactSample ? " · 先选教学档位并等待桥恢复" : " · 等待出兵器就绪") : "") +
                (Time.timeScale == 0 && !finished ? " · 已暂停" : "") +
                (finished ? (manager.Phase == LevelPhase.Won && HasNextLevel ? " · 可下一关/重开/返回" : " · 可重开或返回") : CompactSample && towerUpgrade == null ? " · 塔固定，仅操作机关" : LevelStatus.CanRefund ? " · 可升级/全额退款" : " · 可升级/不可退款");
            var lesson = CompactSampleLesson.Current;
            bool needsBridge = manager.Phase == LevelPhase.Preparing && lesson != null && !lesson.CanStartRound;
            startWave.interactable = Time.timeScale > 0 &&
                (manager.CanStartRound || (waveButtonLabel != null && needsBridge && lesson.CanSwitchDuringPreparation));
            pause.interactable = !finished;
            if (waveButtonLabel != null)
            {
                WaveActionCaption.Set(waveButtonLabel, LevelStatus.Round, needsBridge ? lesson.PreparationHint : null);
            }
            else if (!finished) pause.GetComponentInChildren<Text>().text = Time.timeScale == 0 ? "继续" : "暂停";
            next.gameObject.SetActive(HasNextLevel && manager.Phase == LevelPhase.Won);
            if (settlementPanel == null)
                result.text = !finished ? "" : manager.Phase == LevelPhase.Lost ? "基地失守 · 重开本关或返回选关" : CompactSample ? "样板完成，可重开/返回" : HasNextLevel ? "本关胜利 · 可前往下一关" : "本关胜利 · 可返回选关";
            var waves = LevelContext.Current.definition.waves.rounds;
            var text = new StringBuilder();
            if (LevelStatus.Round < waves.Length)
            {
                text.Append("下一波 " + (LevelStatus.Round + 1) + "：");
                int previewGroup = 0;
                foreach (var group in waves[LevelStatus.Round].groups)
                {
                    var stats = group.enemy.Resolve();
                    string trait = stats.isBoss ? $" · 首领体量{stats.capacityUnits}/漏{stats.leakDamage}" : stats.element == CombatElement.Water ? " · 半血加速" : stats.element == CombatElement.Wind ? " · 免状态减速" : "";
                    string timing = CompactSample && LevelStatus.Round == 2 && previewGroup++ == 1 ? "A组尾清+8秒" : $"{group.startAtSeconds:0.#}s";
                    text.Append($"\n{timing} {group.enemy.Name} ×{group.count} · 间隔{group.gapSeconds:0.##}s · {ElementName(stats.element)}{trait}");
                }
            }
            else text.Append(finished ? "全部波次结束" : "最后一波 · 清空场上敌人才能胜利");
            preview.text = text.ToString();
            for (int i = 0; towerUpgrade == null && !CompactSample && i < towers.Length; i++)
            {
                var tower = towers[i];
                if (tower.Config == null) continue;
                RefreshTowerLabel(i);
                upgrades[i].interactable = LevelStatus.CanUpgrade && tower.Level < tower.MaxLevel && LevelStatus.Money >= tower.UpgradeCost;
                refunds[i].interactable = LevelStatus.CanRefund && tower.Level > 1;
            }
            text.Clear();
            bool showMechanismTimers = TabletopLevel.Instance?.ImmediateChapterMechanisms != true;
            for (int i = 0; i < mechanismBindings.Length; i++)
            {
                var mechanism = mechanismBindings[i];
                if (!CompactSample && levelIndex == 1 && mechanism.chapterOneKind == ChapterOneMechanismKind.M1)
                {
                    text.Append("M1 · 本关固定A路（不可切换）\n");
                    operations[i].interactable = false;
                    continue;
                }
                string action = finished ? "结算中不可操作" : Time.timeScale <= 0 ? "已暂停，恢复后操作" : mechanism.IsMoving ? (CompactSample ? "转动中，来敌在W等待" : "切换中，来敌走旁路") : mechanism.RemainingCooldown > 0 ? (CompactSample ? "恢复中，来敌在W等待" : "冷却中，来敌走旁路") : mechanism.chapterOneKind == ChapterOneMechanismKind.M1 ? (mechanism.OccupiedUnits + mechanism.ReservedUnits > 0 ? "有人或通道已预留，不可切" : "空桥可切换") : mechanism.IsReleasing ? "按队列放行，后来者直通" : mechanism.OccupiedUnits > 0 ? "可提前放行" : "等待来敌";
                string occupancy = mechanism.chapterOneKind == ChapterOneMechanismKind.M1 ? $"入口预留{mechanism.ReservedUnits} · 桥面{mechanism.OccupiedUnits} · 总{mechanism.ReservedUnits + mechanism.OccupiedUnits}/{mechanism.Capacity}" : $"闸内{mechanism.OccupiedUnits}/{mechanism.Capacity}";
                text.Append((mechanism == SelectedMechanism ? "已选中 · " : "") + $"{mechanism.chapterOneKind} · {occupancy} · " +
                    (mechanism.chapterOneKind == ChapterOneMechanismKind.M1 ? (mechanism.Alternate ? "B路" : "A路") :
                        showMechanismTimers ? $"截止剩余{mechanism.RemainingHold:0.0}s" : "暂存闸") +
                    (showMechanismTimers ? $" · 冷却{mechanism.RemainingCooldown:0.0}s" : "") +
                    $"\n{action} · 操作：{Rejection(mechanism.LastOperationRejection)} · 入场：{Rejection(mechanism.LastEntryRejection)}" + (mechanism.ExitBlocked ? " · 出口阻塞" : "") + "\n");
                operations[i].interactable = !finished && Time.timeScale > 0 && (CompactSample || !(levelIndex == 1 && mechanism.chapterOneKind == ChapterOneMechanismKind.M1));
            }
            mechanisms.text = text.ToString();
        }
        public static string ElementName(CombatElement value)
        {
            switch (value) { case CombatElement.Fire: return "火"; case CombatElement.Water: return "水"; case CombatElement.Ice: return "冰"; case CombatElement.Wind: return "风"; case CombatElement.Electric: return "电"; default: return "无属性"; }
        }
        static string Effect(Chapter1TowerSpecial value)
        {
            switch (value) { case Chapter1TowerSpecial.Crocodile: return "水 · 单体/重击"; case Chapter1TowerSpecial.Octopus: return "水 · 全体/0.5s余爆"; case Chapter1TowerSpecial.Penguin: return "冰 · 群体/聚焦"; case Chapter1TowerSpecial.ElectricRabbit: return "电 · 半血追击×2"; default: return ""; }
        }
        static string Rejection(MechanismRejection value)
        {
            switch (value) { case MechanismRejection.None: return "允许"; case MechanismRejection.Occupied: return "有人或通道已预留"; case MechanismRejection.Moving: return "切换中"; case MechanismRejection.Cooldown: return "冷却中"; case MechanismRejection.Capacity: return "容量不足"; case MechanismRejection.Releasing: return "正在放行"; case MechanismRejection.Empty: return "闸内无人"; case MechanismRejection.Inactive: return "暂停或结算中不可操作"; default: return value.ToString(); }
        }
    }
}
