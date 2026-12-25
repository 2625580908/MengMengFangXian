using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEngine;
namespace CuteDefense.EditorData
{
    public static class GameDataMigrationChecks
    {
        static void Check(bool ok,string message) { if(!ok) throw new Exception(message); }
        static void Equal(float a,float b,string message) => Check(Mathf.Abs(a-b)<.00001f,message+"："+a+" != "+b);
        public static void Baseline()
        {
            var old=AssetDatabase.LoadAssetAtPath<Level4BalanceProfile>("Assets/_Game/Resources/Level4Balance.asset")
                ??AssetDatabase.LoadAssetAtPath<Level4BalanceProfile>("Assets/_Development/LegacyData/Level4/Level4Balance.asset");
            var level=AssetDatabase.LoadAssetAtPath<LevelDefinition>(Level4DataMigration.LevelPath);
            var context=UnityEngine.Object.FindAnyObjectByType<LevelContext>();
            GameDataValidation.Validate(level,context);
            Check(level.startMoney==old.startMoney&&level.startLives==old.startLives,"初始经济变化");
            Equal(level.enemySpeedScale,old.enemySpeedScale,"速度倍率");
            var selections=level.waves.rounds.SelectMany(r=>r.groups).Select(g=>g.enemy).GroupBy(e=>e.Id).Select(g=>g.First()).ToArray();
            foreach(var selection in selections)
            {
                var s=selection.Resolve(); var o=old.EnemyFor(selection.definition.visual.prefab.name);
                Equal(s.health,o.health,"生命"); Equal(s.speed,o.speed,"速度"); Equal(s.armorRatio*100,o.armorPercent,"护甲");
                Equal(s.sizeMultiplier,o.sizeMultiplier,"体型"); Equal(s.hoverHeight,o.hoverHeight,"高度");
                Check(s.killGold==o.killGold&&s.leakDamage==o.leakDamage,"奖励/漏怪伤害");
            }
            Check(level.waves.rounds.Length==old.rounds.Length,"轮数");
            for(int r=0;r<old.rounds.Length;r++)
            {
                var a=level.waves.rounds[r];var b=old.rounds[r]; Check(a.clearGold==b.clearGold&&a.groups.Length==b.groups.Length,"波次结构");
                for(int g=0;g<b.groups.Length;g++)
                {
                    var x=a.groups[g]; var y=b.groups[g]; Check(x.enemy.definition.visual.prefab.name==Level4BalanceProfile.PrefabName(y.enemy)&&x.count==y.count,"出兵类型/数量");
                    Equal(x.startAtSeconds,y.startAtSeconds,"组开始时刻");Equal(x.gapSeconds,y.gapSeconds,"出兵间隔");
                }
            }
            foreach(var assignment in level.deployment.towers)
            {
                var t=new ResolvedTower(assignment.tower);
                for(int i=0;i<3;i++)
                {
                    var s=t.Stage(i+1); int cost=0;
                    if(t.Kind==AttackKind.Direct) { var d=assignment.slotId=="slot.exit"?old.exitCrocodile:old.middleCrocodile; Equal(t.Range,d.range,"鳄鱼范围");Equal(t.VerticalRange,d.verticalRange,"垂直范围");Equal(s.damage,d.levels[i].damage,"鳄鱼伤害");Equal(s.cooldown,d.levels[i].cooldown,"间隔");cost=i==0?0:i==1?d.level2Cost:d.level3Cost; }
                    if(t.Kind==AttackKind.Splash) { var d=old.octopus;Equal(t.Range,d.range,"章鱼范围");Equal(t.VerticalRange,d.verticalRange,"垂直范围");Equal(s.damage,d.levels[i].damage,"章鱼伤害");Equal(s.cooldown,d.levels[i].cooldown,"间隔");Equal(s.radius,d.levels[i].radius,"半径");Equal(s.maxTargets,d.levels[i].maxTargets,"目标数");cost=i==0?0:i==1?d.level2Cost:d.level3Cost; }
                    if(t.Kind==AttackKind.Rolling) { var d=old.chicken;Equal(s.damage,d.levels[i].damage,"小鸡伤害");Equal(s.cooldown,d.levels[i].cooldown,"间隔");Equal(s.rollingSpeed,d.levels[i].rollingSpeed,"滚速");Equal(s.maxTargets,d.levels[i].maxTargets,"目标数");cost=i==0?0:i==1?d.level2Cost:d.level3Cost; }
                    if(t.Kind==AttackKind.Beam) { var d=old.penguins;Equal(t.Range,d.detectionRadius,"光束半径");Equal(t.CheckingInterval,d.checkingInterval,"检测");Equal(t.BurnTriggerSeconds,d.burnTriggerSeconds,"灼烧触发");Equal(t.AttackSeconds,d.attackSeconds,"攻击周期");Equal(t.DizzySeconds,d.dizzySeconds,"眩晕");Equal(s.damage,d.levels[i].directDamage,"直伤");Equal(s.burnDamage,d.levels[i].burnDamage,"灼烧");Equal(s.burnDuration,d.levels[i].burnDuration,"持续时间");cost=i==0?0:i==1?d.level2Cost:d.level3Cost; }
                    Equal(s.node.cost,cost,"升级成本");
                }
            }
            foreach(var m in context.GetComponentsInChildren<MechanismBinding>(true))
            {
                var a=level.deployment.mechanisms.Single(x=>x.instanceId==m.instanceId).definition;
                var b=old.mechanisms.Single(x=>x.id==m.GetComponent<TabletopMechanism>().id);
                Equal(a.animationSeconds,b.animationSeconds,"动作时间");Equal(a.cooldownSeconds,b.cooldownSeconds,"冷却");
            }
            foreach(var fx in level.presentation.effects) Equal(fx.sizeMultiplier,old.EffectScale(fx.prefab.name),"效果缩放");
            Check(level.deployment.towers[0].tower.definition==level.deployment.towers[1].tower.definition,"两座鳄鱼未共享定义");
            var renamed=context.GetComponentInChildren<TowerSlotBinding>();string name=renamed.name;
            try { renamed.name="中文显示名称变化测试"; Check(renamed.Preview()!=null,"重命名破坏配置"); }
            finally { renamed.name=name; }
            NegativeChecks(level);
            Directory.CreateDirectory("Reports/Audits/GameDataMigration");
            File.WriteAllText("Reports/Audits/GameDataMigration/baseline-check.txt","PASS: enemy stats, all tower tiers/costs, six rounds/timing/rewards, mechanisms, effects, Chinese names and rename-independent binding. Negative validation cases passed.");
            Debug.Log("分类数据与旧基线全部等价；非法配置校验通过。");
        }
        static void NegativeChecks(LevelDefinition level)
        {
            var bad=UnityEngine.Object.Instantiate(level);
            try
            {
                bad.startLives=0; Reject(()=>GameDataValidation.Validate(bad),"零生命");
                bad.startLives=level.startLives; bad.enemySpeedScale=float.NaN; Reject(()=>GameDataValidation.Validate(bad),"NaN");
                bad.enemySpeedScale=level.enemySpeedScale;
                var copy=UnityEngine.Object.Instantiate(level.waves); bad.waves=copy;
                try { var round=copy.rounds[0]; var groups=(SpawnGroup[])round.groups.Clone(); groups[0].gapSeconds=0; round.groups=groups; copy.rounds[0]=round; Reject(()=>GameDataValidation.Validate(bad),"零出兵间隔"); }
                finally { UnityEngine.Object.DestroyImmediate(copy); }
            }
            finally { UnityEngine.Object.DestroyImmediate(bad); }
        }
        static void Reject(Action action,string title)
        {
            bool rejected=false; try { action(); } catch(InvalidOperationException) { rejected=true; }
            Check(rejected,"未拒绝非法配置："+title);
        }
    }
}
