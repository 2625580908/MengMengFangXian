using System;
using System.Collections.Generic;
using CuteDefense.Data;
using UnityEngine;
namespace CuteDefense.Runtime
{
    [DefaultExecutionOrder(-6000), DisallowMultipleComponent, RequireComponent(typeof(TabletopLevel))]
    public sealed class LevelContext : MonoBehaviour
    {
        [InspectorName("本场景关卡配置")] public LevelDefinition definition;
        public static LevelContext Current { get; private set; }
        public ResolvedLevelConfig Config { get; private set; }
        public bool Ready => Config!=null;
        readonly List<RoundSpawner.Round> rounds=new List<RoundSpawner.Round>();
        readonly List<int> rewards=new List<int>();
        readonly Dictionary<string,SpawnPointBinding> spawnPoints=new Dictionary<string,SpawnPointBinding>();
        readonly Dictionary<string,ResolvedTower> towers=new Dictionary<string,ResolvedTower>();
        readonly Dictionary<string,string> initialNodes=new Dictionary<string,string>();
        readonly Dictionary<string,Vector2> mechanisms=new Dictionary<string,Vector2>();
        public List<RoundSpawner.Round> MakeRounds() { RequireReady(); return new List<RoundSpawner.Round>(rounds); }
        public int ClearGold(int index) { RequireReady(); return rewards[index]; }
        public SpawnPointBinding SpawnPoint(string id) => spawnPoints[id];
        public void RequireReady() { if(!Ready) throw new InvalidOperationException("关卡配置尚未通过初始化："+name); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatic() { Current=null; }
        void Awake()
        {
            Current=this;
            try { Initialize(); }
            catch(Exception e) { enabled=false; Debug.LogError("关卡配置无效，停止运行："+e.Message,this); Time.timeScale=0; throw; }
        }
        public void Initialize()
        {
            Config=null;
            GameDataValidation.Validate(definition,this);
            rounds.Clear(); rewards.Clear(); spawnPoints.Clear(); towers.Clear(); initialNodes.Clear(); mechanisms.Clear();
            foreach(var point in GetComponentsInChildren<SpawnPointBinding>(true)) spawnPoints.Add(point.spawnPointId,point);
            var pricing=TowerUpgradePricing.Load();
            foreach(var item in definition.deployment.towers) { towers.Add(item.slotId,new ResolvedTower(item.tower,pricing)); initialNodes.Add(item.slotId,item.initialNodeId); }
            foreach(var item in definition.deployment.mechanisms) mechanisms.Add(item.instanceId,new Vector2(item.definition.animationSeconds,item.definition.cooldownSeconds));
            var enemies=new Dictionary<string,ResolvedEnemy>();
            foreach(var round in definition.waves.rounds)
            {
                var waves=new List<Wave>();
                foreach(var group in round.groups)
                {
                    if(!enemies.TryGetValue(group.enemy.Id,out var enemy)) { enemy=new ResolvedEnemy(group.enemy); enemies.Add(enemy.Id,enemy); }
                    waves.Add(new Wave { enemyPrefabName=enemy.Prefab.name, count=group.count, rate=1f/group.gapSeconds,
                        startAt=group.startAtSeconds, configuredEnemy=enemy, spawnPointId=group.spawnPointId });
                }
                rounds.Add(new RoundSpawner.Round { waves=waves }); rewards.Add(round.clearGold);
            }
            Config=new ResolvedLevelConfig(definition);
        }
        public void ApplyScene(TabletopLevel level)
        {
            RequireReady(); level.enemySpeedScale=Config.EnemySpeedScale;
            foreach(var tower in GetComponentsInChildren<TowerSlotBinding>(true)) tower.Initialize(towers[tower.slotId],initialNodes[tower.slotId]);
            foreach(var binding in GetComponentsInChildren<MechanismBinding>(true))
            {
                var values=mechanisms[binding.instanceId]; var component=binding.GetComponent<TabletopMechanism>();
                component.animationSeconds=values.x; component.cooldownSeconds=values.y;
            }
        }
        void OnDestroy() { if(Current==this) Current=null; }
    }
}
