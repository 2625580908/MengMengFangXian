using System;
using System.Collections.Generic;
using CuteDefense.Runtime;
using UnityEngine;
namespace CuteDefense.Data
{
    public static class GameDataValidation
    {
        static void Check(bool ok,string message) { if(!ok) throw new InvalidOperationException(message); }
        static void Number(float n,string field,float min=0,float max=float.MaxValue) => Check(!float.IsNaN(n)&&!float.IsInfinity(n)&&n>=min&&n<=max,field+" 数值无效");
        static void Label(string s,string field) => Check(!string.IsNullOrWhiteSpace(s),field+" 不能为空");
        public static void Validate(LevelDefinition level,LevelContext context=null)
        {
            var ids=new Dictionary<string,NamedDataAsset>();
            void Asset(NamedDataAsset asset)
            {
                Check(asset!=null,"缺少数据资产引用"); Label(asset.id,"稳定 ID"); Label(asset.displayName,asset.id+" 中文名称");
                if(ids.TryGetValue(asset.id,out var old)) Check(old==asset,"重复数据 ID："+asset.id);
                else ids.Add(asset.id,asset);
            }
            Asset(level); Check(level.schemaVersion==1,"不支持的数据结构版本"); Asset(level.rules);
            Check(level.rules.rulesVersion==CombatRules.SupportedVersion,"不支持的战斗规则版本"); Number(level.rules.refundRatio,"退款比例",0,1);
            Check(level.startMoney>=0&&level.startLives>0,"初始金币/生命无效"); Number(level.enemySpeedScale,"关卡速度倍率",.001f);
            Asset(level.waves); Asset(level.deployment); Asset(level.presentation);
            Check(level.waves.rounds!=null&&level.waves.rounds.Length>0,"波次不能为空");
            Check(level.deployment.towers!=null&&level.deployment.mechanisms!=null&&level.presentation.effects!=null,"部署/表现列表不能为空");
            var waveIds=new HashSet<string>(); var spawns=new HashSet<string>();
            foreach(var round in level.waves.rounds)
            {
                Label(round.id,"波次 ID"); Label(round.displayName,"波次中文名称"); Check(waveIds.Add(round.id),"重复波次 ID");
                Check(round.clearGold>=0&&round.groups!=null&&round.groups.Length>0,"波次奖励/分组无效");
                float previous=-1;
                foreach(var group in round.groups)
                {
                    Label(group.displayName,"编队中文名称"); Label(group.spawnPointId,"出生点 ID"); spawns.Add(group.spawnPointId);
                    Check(group.count>=0,"敌人数量不能为负"); Number(group.startAtSeconds,"编队开始秒数"); Number(group.gapSeconds,"出兵间隔",.01f);
                    Check(group.startAtSeconds>=previous,"编队必须按开始时间排列"); previous=group.startAtSeconds;
                    Asset(group.enemy.definition); if(group.enemy.variant!=null) Asset(group.enemy.variant);
                    Asset(group.enemy.definition.visual); var view=group.enemy.definition.visual;
                    Check(view.prefab!=null&&view.prefab.GetComponent<EnemyBase>()!=null,"敌人 prefab 缺少 EnemyBase");
                    Check(view.icon!=null,"敌人缺少预览图标："+group.enemy.Name);
                    var s=group.enemy.Resolve(); Number(s.health,"敌人生命",.01f); Number(s.speed,"敌人速度",.01f);
                    Number(s.armorRatio,"护甲比例",0,1); Number(s.sizeMultiplier,"体型倍率",.01f); Number(s.hoverHeight,"离路面高度",-100);
                    Check(s.killGold>=0&&s.leakDamage>=0,"敌人奖励/漏怪伤害无效");
                }
            }
            var slots=new Dictionary<string,ResolvedTower>();
            foreach(var item in level.deployment.towers)
            {
                Label(item.slotId,"塔位 ID"); Label(item.displayName,"塔位中文名称"); Asset(item.tower.definition);
                if(item.tower.variant!=null)
                {
                    Asset(item.tower.variant); Check(item.tower.variant.nodes!=null,"变体覆盖不能为空");
                    var overrideIds=new HashSet<string>();
                    foreach(var node in item.tower.variant.nodes)
                    {
                        Check(overrideIds.Add(node.nodeId),"重复的变体升级覆盖"); Label(node.displayName,"变体节点中文用途");
                        Check(!(item.tower.definition.Kind==AttackKind.Beam&&node.cooldown.enabled),"光束塔不使用攻击间隔覆盖");
                    }
                }
                var tower=new ResolvedTower(item.tower); Check(!slots.ContainsKey(item.slotId),"重复塔位 ID"); slots.Add(item.slotId,tower);
                Check(tower.Count>0&&tower.LevelOf(item.initialNodeId)>0,"起始升级节点不存在");
                var nodes=new HashSet<string>();
                for(int n=1;n<=tower.Count;n++)
                {
                    var s=tower.Stage(n); Label(s.node.id,"升级节点 ID"); Label(s.node.displayName,"升级节点中文名称");
                    Check(nodes.Add(s.node.id),"重复升级节点"); Check(s.node.cost>=0&&s.damage>=0,"升级费用/伤害无效");
                    Check(n==1?string.IsNullOrEmpty(s.node.parentId):s.node.parentId==tower.Stage(n-1).node.id,"当前只支持有序线性升级，分支行为尚未接入");
                    if(tower.Kind!=AttackKind.Beam) Number(s.cooldown,"攻击间隔",.01f);
                    if(tower.Kind==AttackKind.Splash) { Number(s.radius,"爆炸半径",.01f); Check(s.maxTargets>0,"爆炸目标数必须为正"); }
                    if(tower.Kind==AttackKind.Rolling) { Number(s.rollingSpeed,"滚石速度",.01f); Check(s.maxTargets>0,"滚石目标数必须为正"); }
                    if(tower.Kind==AttackKind.Beam) { Check(s.burnDamage>=0,"灼烧伤害无效"); Number(s.burnDuration,"灼烧时长",.01f); }
                }
                if(tower.Kind!=AttackKind.Rolling) Number(tower.Range,"检测范围",.01f);
                if(tower.Kind==AttackKind.Direct||tower.Kind==AttackKind.Splash) Number(tower.VerticalRange,"垂直范围",.01f);
                if(tower.Kind==AttackKind.Beam) { Number(tower.CheckingInterval,"检测间隔",.01f); Number(tower.BurnTriggerSeconds,"灼烧触发"); Number(tower.AttackSeconds,"攻击时长",.01f); Number(tower.DizzySeconds,"眩晕时长",.01f); }
            }
            var mechs=new Dictionary<string,MechanismDefinition>();
            foreach(var item in level.deployment.mechanisms)
            {
                Label(item.instanceId,"机关实例 ID"); Label(item.displayName,"机关中文名称"); Asset(item.definition);
                Check(!mechs.ContainsKey(item.instanceId),"重复机关实例 ID"); mechs.Add(item.instanceId,item.definition);
                Number(item.definition.animationSeconds,"机关动作时长",.01f); Number(item.definition.cooldownSeconds,"机关冷却");
            }
            var effectPrefabs=new HashSet<GameObject>();
            foreach(var effect in level.presentation.effects)
            {
                Asset(effect); Check(effect.prefab!=null&&effectPrefabs.Add(effect.prefab),"效果 prefab 缺失或重复配置"); Number(effect.sizeMultiplier,"效果尺寸",.01f);
            }
            if(context==null) return;
            var table=context.GetComponent<TabletopLevel>(); Check(table.Graph!=null&&table.poolRoot!=null,"路线图/池根节点缺失");
            var bound=new HashSet<string>();
            foreach(var b in context.GetComponentsInChildren<TowerSlotBinding>(true))
            {
                Check(bound.Add(b.slotId)&&slots.ContainsKey(b.slotId),"塔位未配置或绑定重复："+b.slotId);
                var kind=slots[b.slotId].Kind;
                Check((kind==AttackKind.Direct||kind==AttackKind.Splash)?b.GetComponent<TurretShoot>()!=null:
                    kind==AttackKind.Rolling?b.GetComponent<TurretThrowStone>()!=null:b.GetComponent<TurretLazer>()!=null,"炮塔行为组件不匹配："+b.slotId);
            }
            Check(bound.Count==slots.Count,"配置中的塔位未全部绑定场景");
            foreach(var tower in context.GetComponentsInChildren<TurretLevel>(true)) Check(tower.GetComponent<TowerSlotBinding>()!=null,"炮塔缺少稳定塔位绑定");
            bound.Clear(); var legacyIds=new HashSet<int>();
            foreach(var b in context.GetComponentsInChildren<MechanismBinding>(true))
            {
                Check(bound.Add(b.instanceId)&&mechs.ContainsKey(b.instanceId),"机关未配置或绑定重复");
                var component=b.GetComponent<TabletopMechanism>(); Check(legacyIds.Add(component.id),"旧机关事件 ID 重复");
                Check(!component.changeMaterial&&component.rotate==(mechs[b.instanceId].kind==MechanismKind.Rotor),"机关运动类型不匹配");
            }
            Check(bound.Count==mechs.Count,"配置中的机关未全部绑定场景");
            foreach(var m in context.GetComponentsInChildren<TabletopMechanism>(true)) Check(m.GetComponent<MechanismBinding>()!=null,"机关缺少稳定实例绑定");
            bound.Clear();
            int spawnerCount=0;
            foreach(var root in context.gameObject.scene.GetRootGameObjects()) spawnerCount+=root.GetComponentsInChildren<RoundSpawner>(true).Length;
            Check(spawnerCount==1,"当前配置场景需要且只支持一个出兵器，多出生点请使用分组出生点 ID");
            foreach(var b in context.GetComponentsInChildren<SpawnPointBinding>(true))
            {
                Label(b.spawnPointId,"出生点 ID"); Check(bound.Add(b.spawnPointId),"出生点 ID 重复");
                Check(b.roadIndex>=0&&b.roadIndex<table.Graph.roads.Length,"出生路线索引无效");
            }
            foreach(var id in spawns) Check(bound.Contains(id),"出生点未绑定："+id);
        }
    }
}
