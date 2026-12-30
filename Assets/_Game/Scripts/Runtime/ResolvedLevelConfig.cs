using System;
using System.Collections.Generic;
using CuteDefense.Data;
using UnityEngine;

namespace CuteDefense.Runtime
{
    public sealed class ResolvedEnemy
    {
        public string Id { get; }
        public string Name { get; }
        public EnemyStats Stats { get; }
        public GameObject Prefab { get; }
        public Sprite Icon { get; }
        public ResolvedEnemy(EnemySelection selection)
        {
            Id=selection.Id; Name=selection.Name; Stats=selection.Resolve();
            Prefab=selection.definition.visual.prefab; Icon=selection.definition.visual.icon;
        }
        public void Prepare(GameObject instance)
        {
            var enemy=instance.GetComponent<EnemyBase>();
            var s=Stats;
            enemy.startHealth=s.health; enemy.speed=s.speed; enemy.armor=s.armorRatio*100;
            enemy.value=s.killGold; enemy.deathCount=s.leakDamage;
            enemy.element=s.element; enemy.isBoss=s.isBoss;
            enemy.bodyRadius=s.bodyRadius>0?s.bodyRadius:.2f;
            enemy.capacityUnits=s.capacityUnits>0?s.capacityUnits:1; enemy.floorId=s.floorId;
            // Absolute assignment is essential when variants reuse the same pool object.
            instance.transform.localScale=Prefab.transform.localScale*s.sizeMultiplier;
            var follower=instance.GetComponent<EnemyPathFollower>();
            if(follower!=null) follower.hoverHeight=s.hoverHeight;
        }
    }

    public sealed class ResolvedTower
    {
        readonly TowerStage[] stages;
        public string Id { get; }
        public string Name { get; }
        public AttackKind Kind { get; }
        public CombatElement Element { get; }
        public Chapter1TowerSpecial Special { get; }
        public float Range { get; }
        public float VerticalRange { get; }
        public float CheckingInterval { get; }
        public int FloorId { get; }
        public float BurnTriggerSeconds { get; }
        public float AttackSeconds { get; }
        public float DizzySeconds { get; }
        public int Count => stages.Length;
        public ResolvedTower(TowerSelection selection, TowerUpgradePricing pricing = null)
        {
            var d=selection.definition;
            if(selection.variant!=null && selection.variant.basis!=d) throw new InvalidOperationException("炮塔变体与基础定义不匹配");
            Id=selection.variant!=null?selection.variant.id:d.id;
            Name=selection.variant!=null?selection.variant.displayName:d.displayName;
            Element=d.element; Special=d.special;
            Kind=d.Kind; stages=selection.variant!=null?selection.variant.Resolve():d.GetStages();
            if(pricing!=null)
                for(int i=1;i<stages.Length;i++)
                    stages[i].node.cost=pricing.Resolve(i+1,stages[i].node.cost);
            if(d is DirectTowerDefinition direct) { Range=direct.range; VerticalRange=direct.verticalRange; }
            if(d is SplashTowerDefinition splash) { Range=splash.range; VerticalRange=splash.verticalRange; }
            if(d is BeamTowerDefinition beam)
            {
                FloorId=beam.floorId; Range=beam.detectionRadius; CheckingInterval=beam.checkingInterval;
                BurnTriggerSeconds=beam.burnTriggerSeconds; AttackSeconds=beam.attackSeconds; DizzySeconds=beam.dizzySeconds;
            }
        }
        public TowerStage Stage(int level)
        {
            if(level<1 || level>Count) throw new InvalidOperationException("炮塔等级超出配置："+Name+" / "+level);
            return stages[level-1];
        }
        public int LevelOf(string nodeId) => Array.FindIndex(stages,x=>x.node.id==nodeId)+1;
        public void Apply(TurretLevel tower)
        {
            var s=Stage(tower.currentLevel);
            if(Kind==AttackKind.Direct || Kind==AttackKind.Splash)
            {
                var shoot=tower.GetComponent<TurretShoot>();
                shoot.range=Range; shoot.verticalRange=VerticalRange; shoot.coolDown=s.cooldown;
                shoot.element=Element; shoot.special=Special; shoot.chapterDamage=s.damage;
                shoot.projectileDamage=Mathf.RoundToInt(s.damage); shoot.projectileExplosionRadius=s.radius;
                shoot.projectileMaxTargets=s.maxTargets;
                var collider=shoot.GetComponent<SphereCollider>(); if(collider!=null) collider.radius=Range;
            }
            else if(Kind==AttackKind.Rolling)
            {
                var stone=tower.GetComponent<TurretThrowStone>();
                stone.coolDown=s.cooldown; stone.stoneDamage=Mathf.RoundToInt(s.damage); stone.rollingSpeed=s.rollingSpeed; stone.stoneMaxTargets=s.maxTargets;
                stone.special=Special; stone.element=Element;
            }
            else
            {
                var beam=tower.GetComponent<TurretLazer>();
                beam.detectionRadius=Range; beam.checkingRate=CheckingInterval; beam.burnWait=BurnTriggerSeconds;
                beam.attackSeconds=AttackSeconds; beam.dizzySeconds=DizzySeconds;
                beam.floorId=FloorId; beam.element=Element; beam.special=Special; beam.chapterDamage=s.damage;
                beam.lazerDamage=Mathf.RoundToInt(s.damage); beam.burnDamage=s.burnDamage; beam.burnDuration=s.burnDuration;
            }
        }
    }

    public sealed class ResolvedLevelConfig
    {
        public string Id { get; }
        public string Name { get; }
        public int StartMoney { get; }
        public int StartLives { get; }
        public float EnemySpeedScale { get; }
        public float RefundRatio { get; }
        public bool MakeSpawnedUnlit { get; }
        readonly Dictionary<GameObject,float> effects=new Dictionary<GameObject,float>();
        public ResolvedLevelConfig(LevelDefinition definition)
        {
            Id=definition.id; Name=definition.displayName; StartMoney=definition.startMoney; StartLives=definition.startLives;
            EnemySpeedScale=definition.enemySpeedScale; RefundRatio=definition.rules.refundRatio;
            MakeSpawnedUnlit=definition.presentation.makeSpawnedUnlit;
            foreach(var fx in definition.presentation.effects) effects.Add(fx.prefab,fx.sizeMultiplier);
        }
        public float EffectScale(GameObject prefab) => effects.TryGetValue(prefab,out var scale)?scale:1;
    }
}
