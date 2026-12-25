using UnityEngine;
namespace CuteDefense.Data
{
    [CreateAssetMenu(menuName = "萌萌防线/关卡/关卡入口")]
    public sealed class LevelDefinition : NamedDataAsset
    {
        [InspectorName("数据结构版本")] public int schemaVersion = 1;
        [InspectorName("战斗规则")] public CombatRules rules;
        [Min(0), InspectorName("起始金币")] public int startMoney;
        [Min(1), InspectorName("初始生命")] public int startLives;
        [Min(.01f), InspectorName("本关敌人速度倍率")] public float enemySpeedScale = 1;
        [InspectorName("波次时间线")] public WaveSchedule waves;
        [InspectorName("塔位与机关部署")] public LevelDeployment deployment;
        [InspectorName("本关表现组合")] public LevelPresentation presentation;
    }
}
