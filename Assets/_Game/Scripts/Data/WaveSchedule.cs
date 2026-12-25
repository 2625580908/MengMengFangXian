using System;
using UnityEngine;
namespace CuteDefense.Data
{
    [Serializable] public struct SpawnGroup
    {
        [InspectorName("中文名称")] public string displayName;
        [InspectorName("敌人定义与可选变体")] public EnemySelection enemy;
        [InspectorName("出生点 ID")] public string spawnPointId;
        [Min(0), InspectorName("出兵数量")] public int count;
        [Min(0), InspectorName("本轮第几秒开始")] public float startAtSeconds;
        [Min(.01f), InspectorName("相邻敌人间隔（秒）")] public float gapSeconds;
    }
    [Serializable] public struct WaveRound
    {
        [InspectorName("波次 ID")] public string id;
        [InspectorName("中文名称")] public string displayName;
        [InspectorName("设计意图")] public string purpose;
        [Min(0), InspectorName("清波奖励金币")] public int clearGold;
        [InspectorName("出兵分组（按开始时间排列）")] public SpawnGroup[] groups;
    }
    [CreateAssetMenu(menuName = "萌萌防线/关卡/波次时间线")]
    public sealed class WaveSchedule : NamedDataAsset
    {
        [InspectorName("各轮出兵")] public WaveRound[] rounds = Array.Empty<WaveRound>();
    }
}
