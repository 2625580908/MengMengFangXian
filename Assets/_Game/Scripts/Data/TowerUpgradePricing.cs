using UnityEngine;

namespace CuteDefense.Data
{
    public sealed class TowerUpgradePricing : ScriptableObject
    {
        public const string ResourcePath = "TowerUpgradePricing";

        [InspectorName("启用统一升级价")] public bool useGlobalPrices;
        [Min(0), InspectorName("升到 2 级（金币）")] public int level2 = 100;
        [Min(0), InspectorName("升到 3 级（金币）")] public int level3 = 150;

        public static TowerUpgradePricing Load() => Resources.Load<TowerUpgradePricing>(ResourcePath);

        public int Resolve(int targetLevel, int localCost)
        {
            if (!useGlobalPrices) return localCost;
            return targetLevel switch
            {
                2 => Mathf.Max(0, level2),
                3 => Mathf.Max(0, level3),
                _ => localCost
            };
        }
    }
}
