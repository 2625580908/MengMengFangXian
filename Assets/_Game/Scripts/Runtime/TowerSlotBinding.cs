using System;
using System.Collections.Generic;
using CuteDefense.Data;
using UnityEngine;
namespace CuteDefense.Runtime
{
    [DisallowMultipleComponent, RequireComponent(typeof(TurretLevel))]
    public sealed class TowerSlotBinding : MonoBehaviour
    {
        [InspectorName("稳定塔位 ID")] public string slotId;
        [InspectorName("中文名称")] public string displayName;
        [NonSerialized] public ResolvedTower Config;
        readonly Stack<int> paidCosts=new Stack<int>();
        public int MaxLevel => Config.Count;
        public int UpgradeCost => Level<MaxLevel?Config.Stage(Level+1).node.cost:0;
        public int Level => GetComponent<TurretLevel>().currentLevel;
        public int Refund => Level>1?(paidCosts.Count>0?paidCosts.Peek():0):0;
        public void Initialize(ResolvedTower config, string nodeId)
        {
            Config=config; paidCosts.Clear();
            var tower=GetComponent<TurretLevel>(); tower.currentLevel=1;
            config.Apply(tower);
        }
        public bool TryUpgrade()
        {
            if(CompactSampleLesson.Current is { AllowTowerUpgrades: false } || !LevelStatus.CanUpgrade || Config==null) return false;
            int cost=UpgradeCost;
            if(Level>=MaxLevel || LevelStatus.Money<cost) return false;
            LevelStatus.Money-=cost; paidCosts.Push(cost);
            var tower=GetComponent<TurretLevel>(); tower.currentLevel++; Config.Apply(tower); return true;
        }
        public bool TryDowngrade()
        {
            if(CompactSampleLesson.Current is { AllowTowerUpgrades: false } || !LevelStatus.CanRefund || Config==null || Level<=1 || paidCosts.Count==0) return false;
            int refund=Refund; if(paidCosts.Count>0) paidCosts.Pop();
            var tower=GetComponent<TurretLevel>(); tower.currentLevel--; Config.Apply(tower);
            LevelStatus.Money+=refund; return true;
        }
        public ResolvedTower Preview()
        {
            if(Application.isPlaying && Config!=null) return Config;
            var context=GetComponentInParent<LevelContext>();
            if(context==null || context.definition==null || context.definition.deployment==null) return null;
            foreach(var assignment in context.definition.deployment.towers)
                if(assignment.slotId==slotId && assignment.tower.definition!=null) return new ResolvedTower(assignment.tower,TowerUpgradePricing.Load());
            return null;
        }
        public int PreviewLevel()
        {
            if(Application.isPlaying) return Level;
            var context=GetComponentInParent<LevelContext>(); var preview=Preview();
            if(context!=null&&preview!=null)
                foreach(var a in context.definition.deployment.towers)
                    if(a.slotId==slotId) return preview.LevelOf(a.initialNodeId);
            return Level;
        }
    }
}
