using UnityEngine;

// The compact 1-1 alone opts in. Reuse the existing phase manager, spawner and UI.
[DefaultExecutionOrder(-4000)]
public sealed class CompactSampleLesson : MonoBehaviour
{
    public TabletopRouteGraph graph;
    public TabletopMechanism mechanism;
    [SerializeField] bool allowTowerUpgrades;
    public bool AllowTowerUpgrades => allowTowerUpgrades;
    const float FinalSwitchSeconds = 8f;
    float finalSwitchDeadline = -1f;
    public bool FinalGroupReleased { get; private set; }
    public float FinalSwitchDeadline => finalSwitchDeadline;
    public bool WaitingForFinalSwitch => finalSwitchDeadline >= 0 && !FinalGroupReleased;
    public float FinalSwitchRemaining => WaitingForFinalSwitch ? Mathf.Max(0, finalSwitchDeadline - Time.time) : 0;
    public static CompactSampleLesson Current
    {
        get
        {
            var level = TabletopLevel.Instance;
            return level != null && level.Graph != null && level.Graph.compactChoiceSample
                ? level.GetComponent<CompactSampleLesson>() : null;
        }
    }
    void Awake()
    {
        if (graph == null) graph = GetComponent<TabletopLevel>().Graph;
        if (!graph.compactChoiceSample) return;
        if (mechanism == null)
            foreach (var candidate in GetComponentsInChildren<TabletopMechanism>(true))
                if (candidate.chapterOneKind == ChapterOneMechanismKind.M1) { mechanism = candidate; break; }
        mechanism.InitializeChapterOne(graph);
    }
    public bool CanStartRound => mechanism != null && mechanism.SuccessfulOperations > 0 &&
        mechanism.Alternate == (LevelStatus.Round == 1) && !mechanism.IsMoving && mechanism.RemainingCooldown <= 0 &&
        mechanism.OccupiedUnits + mechanism.ReservedUnits == 0;
    public bool CanSwitchDuringPreparation => mechanism != null && !mechanism.IsMoving &&
        mechanism.RemainingCooldown <= 0 && mechanism.OccupiedUnits + mechanism.ReservedUnits == 0;
    public string PreparationHint => !CanSwitchDuringPreparation
        ? "等待转桥就绪" : LevelStatus.Round == 1 ? "切到 B 路" : "切到 A 路";

    public bool CanReleaseGroup(int roundIndex, int groupIndex, bool earlierGroupsOut, float now)
    {
        if (roundIndex != 2 || groupIndex != 1 || FinalGroupReleased) return true;
        if (finalSwitchDeadline < 0)
        {
            if (!earlierGroupsOut || graph.UncommittedEntrantCount > 0 || mechanism.OccupiedUnits + mechanism.ReservedUnits > 0) return false;
            finalSwitchDeadline = now + FinalSwitchSeconds;
            Debug.Log("[Compact1-1] A组真实尾清，B组将在8秒后放出；不等待正确档位");
        }
        if (now < finalSwitchDeadline) return false;
        FinalGroupReleased = true;
        Debug.Log("[Compact1-1] 有限操作窗结束，B组按当前选择出发");
        return true;
    }
    public string Tutorial
    {
        get
        {
            string fixedTowers = "塔固定：北A章鱼群攻，东B鳄鱼单体。" +
                (AllowTowerUpgrades ? "点击动物塔可升级；机关操作仍在 M1。\n" : "仅操作M1。\n");
            var manager = StatusManager.Current;
            if (manager == null || manager.Phase == LevelPhase.Preparing)
            {
                string lesson = LevelStatus.Round == 0 ? "第一段：初始B。观察6火群（35HP，间隔0.35秒），亲手切A，桥恢复后点击开波。" :
                    LevelStatus.Round == 1 ? "第二段：2火兵（100HP，间隔3.5秒）。亲手切B，恢复后开波，观察单体火力。" :
                    "第三段：先6火群，再2火兵。亲手切A后开波；A组真实尾清后有8秒切B，时间到仍会出兵。";
                return fixedTowers + lesson;
            }
            if (manager.Phase == LevelPhase.Won) return fixedTowers + "本关完成；可重开验证另一种选路的结果。";
            if (manager.Phase == LevelPhase.Lost) return fixedTowers + "基地失守。重开后观察来敌与桥上尾清，再选择路线。";
            if (LevelStatus.Round == 3)
                return fixedTowers + (FinalGroupReleased ? "后组已出发，按玩家选择通行；观察真实防守结果。" :
                    WaitingForFinalSwitch ? $"A组已尾清：剩余{FinalSwitchRemaining:0.0}秒切B并恢复。时间到后组照常放出。" :
                    "先让有限A组通过；有人/预留/尾清时不能旋转。尾清后会开始8秒操作窗。");
            return fixedTowers + "观察所选路线与固定火力。稳定同档可继续接纳；转动/恢复/满桥时在W等，入口满则源门候发。";
        }
    }
}
