using UnityEngine;

namespace CuteDefense.Data
{
    [CreateAssetMenu(menuName = "萌萌防线/数据/敌人数值变体")]
    public sealed class EnemyVariant : NamedDataAsset
    {
        [InspectorName("基础敌人（不可引用另一变体）")] public EnemyDefinition basis;
        [InspectorName("生命值")] public OptionalFloat health;
        [InspectorName("移动速度")] public OptionalFloat speed;
        [InspectorName("护甲比例")] public OptionalFloat armorRatio;
        [InspectorName("击杀金币")] public OptionalInt killGold;
        [InspectorName("漏怪扣除生命")] public OptionalInt leakDamage;
        [InspectorName("体型倍率")] public OptionalFloat sizeMultiplier;
        [InspectorName("离路面高度")] public OptionalFloat hoverHeight;
        public OptionalFloat bodyRadius;
        public OptionalInt capacityUnits;
        public OptionalInt floorId;
        public EnemyStats Resolve()
        {
            var s = basis.stats;
            s.health = health.Resolve(s.health); s.speed = speed.Resolve(s.speed);
            s.armorRatio = armorRatio.Resolve(s.armorRatio); s.killGold = killGold.Resolve(s.killGold);
            s.leakDamage = leakDamage.Resolve(s.leakDamage); s.sizeMultiplier = sizeMultiplier.Resolve(s.sizeMultiplier);
            s.hoverHeight = hoverHeight.Resolve(s.hoverHeight);
            s.bodyRadius=bodyRadius.Resolve(s.bodyRadius); s.capacityUnits=capacityUnits.Resolve(s.capacityUnits);
            s.floorId=floorId.Resolve(s.floorId);
            return s;
        }
    }
}
