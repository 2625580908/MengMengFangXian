using System;
using System.Collections.Generic;
using UnityEngine;

namespace CuteDefense.Data
{
    public enum CombatElement { Neutral, Water, Fire, Ice, Wind, Electric }
    public enum Chapter1TowerSpecial { None, Crocodile, Octopus, Penguin, ElectricRabbit, Chicken }
}

namespace CuteDefense.Runtime
{
    using CuteDefense.Data;

    public struct CombatHit
    {
        public EnemyBase enemy;
        public float damage;
        public int statusLevel;
        public CombatHit(EnemyBase enemy, float damage, int statusLevel=1)
        { this.enemy=enemy; this.damage=damage; this.statusLevel=statusLevel; }
    }

    public static class Chapter1Combat
    {
        public static event Action<EnemyBase,EnemyBase,float> Conducted;
        public static event Action<EnemyBase,float> ThermalHit;
        public static event Action<EnemyBase> FreezeHit;
        public static event Action<EnemyBase,int,CombatElement> ConductionResolved;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetEvents() { Conducted=null; ThermalHit=null; FreezeHit=null; ConductionResolved=null; }
        // Original water-court floors differ by at least 1.229 LU. Keep nearby slope targets,
        // but never infer a shared attack layer from an XZ projection alone.
        public const float LayerHeightTolerance = .65f;
        public const float BeamBodyHeight = .55f;
        public static Vector3 SurfaceLocalPosition(EnemyBase enemy)
        {
            var follower=enemy.GetComponent<EnemyPathFollower>();
            return follower!=null?follower.SurfaceLocalPosition:TabletopLevel.Local(enemy.transform.position);
        }
        public static bool BeamContains(Vector3 surface, Vector3 start, Vector3 end, float width)
        {
            Vector3 segment=end-start, offset=surface-start;
            Vector3 horizontal=new Vector3(segment.x,0,segment.z);
            float t=horizontal.sqrMagnitude>0?Vector3.Dot(new Vector3(offset.x,0,offset.z),horizontal)/horizontal.sqrMagnitude:-1;
            if(t<0 || t>1) return false;
            Vector3 axis=start+segment*t;
            Vector3 side=surface-axis; side.y=0;
            return side.sqrMagnitude<=width*width*.25f &&
                Mathf.Abs(surface.y+BeamBodyHeight-axis.y)<=LayerHeightTolerance;
        }
        public static bool CanHit(EnemyBase enemy) => enemy!=null && enemy.gameObject.activeInHierarchy && !enemy.isdead;
        public static float Affinity(CombatElement attack, CombatElement defense)
        {
            return (attack==CombatElement.Water && defense==CombatElement.Fire) ||
                (attack==CombatElement.Fire && defense==CombatElement.Ice) ||
                (attack==CombatElement.Ice && defense==CombatElement.Wind) ||
                (attack==CombatElement.Wind && defense==CombatElement.Electric) ||
                (attack==CombatElement.Electric && defense==CombatElement.Water) ? 2f : 1f;
        }

        public static EnemyBase SelectTarget(IEnumerable<EnemyBase> candidates, bool preferHalfHealth)
        {
            EnemyBase selected=null;
            foreach(var enemy in candidates)
            {
                if(!CanHit(enemy)) continue;
                bool low=enemy.HealthRatio<=.5f;
                bool chosenLow=selected!=null && selected.HealthRatio<=.5f;
                if(selected==null || (preferHalfHealth && low && !chosenLow) ||
                    ((!preferHalfHealth || low==chosenLow) && (enemy.remainingDistance<selected.remainingDistance ||
                    (enemy.remainingDistance==selected.remainingDistance && enemy.GetEntityId()<selected.GetEntityId())))) selected=enemy;
            }
            return selected;
        }

        public static List<EnemyBase> InRadius(Vector3 localCenter, float radius, int floor, EnemyBase except=null)
        {
            var result=new List<EnemyBase>();
            foreach(var enemy in LevelStatus.EnemyBaseList)
            {
                if(!CanHit(enemy) || enemy==except || enemy.FloorId!=floor) continue;
                Vector3 delta=SurfaceLocalPosition(enemy)-localCenter;
                if(Mathf.Abs(delta.y)>LayerHeightTolerance) continue;
                delta.y=0;
                if(delta.sqrMagnitude<=radius*radius) result.Add(enemy);
            }
            result.Sort((a,b)=>
            {
                float da=HorizontalDistanceSquared(a,localCenter), db=HorizontalDistanceSquared(b,localCenter);
                return da!=db?da.CompareTo(db):a.GetEntityId().CompareTo(b.GetEntityId());
            });
            return result;
        }
        static float HorizontalDistanceSquared(EnemyBase enemy, Vector3 center)
        {
            var d=SurfaceLocalPosition(enemy)-center; d.y=0; return d.sqrMagnitude;
        }

        struct Arc { public EnemyBase source; public Vector3 position; public int floor, count; public float damage; }
        // First finish every direct hit, then conduction. Dead sources retain their hit-time position.
        public static void ResolveHits(IReadOnlyList<CombatHit> hits, CombatElement element, float now, bool rabbit=false)
        {
            var direct=new List<CombatHit>();
            var seen=new HashSet<EnemyBase>();
            foreach(var hit in hits)
                if(CanHit(hit.enemy) && seen.Add(hit.enemy)) direct.Add(hit);
            direct.Sort((a,b)=>a.enemy.GetEntityId().CompareTo(b.enemy.GetEntityId()));
            foreach(var hit in direct) hit.enemy.AttachElement(element,now,hit.statusLevel);
            var arcs=new List<Arc>();
            var damaged=new HashSet<EnemyBase>();
            foreach(var hit in direct)
            {
                var enemy=hit.enemy;
                float multiplier=rabbit && enemy.HealthRatio<=.5f?2f:1f;
                float frost=enemy.HasElement(CombatElement.Ice,now)
                    ? enemy.HasElement(CombatElement.Fire,now)?1.3f:1.1f : 1f;
                float actual=enemy.ReceiveCombatDamage(hit.damage*multiplier*Affinity(element,enemy.element)*frost,now);
                if(actual>0 && enemy.RefreshFreezeOnHit(now)) FreezeHit?.Invoke(enemy);
                if(actual>0 && frost>1.2f) ThermalHit?.Invoke(enemy,actual);
                damaged.Add(enemy);
                if(actual>0 && enemy.HasElement(CombatElement.Electric,now)) arcs.Add(new Arc {
                    source=enemy, position=SurfaceLocalPosition(enemy), floor=enemy.FloorId,
                    count=enemy.HasElement(CombatElement.Water,now)?3:2, damage=actual*.3f });
            }
            foreach(var arc in arcs)
            {
                var neighbors=InRadius(arc.position,1f,arc.floor,arc.source);
                int actualTargets=0;
                for(int i=0;i<Mathf.Min(arc.count,neighbors.Count);i++)
                {
                    float actual=neighbors[i].ReceiveCombatDamage(arc.damage,now);
                    if(actual>0) { actualTargets++; Conducted?.Invoke(arc.source,neighbors[i],actual); }
                    damaged.Add(neighbors[i]);
                }
                ConductionResolved?.Invoke(arc.source,actualTargets,element);
            }
            foreach(var enemy in damaged) enemy.FinishCombatDeath();
        }

        public static void Explode(Vector3 localCenter, float radius, int floor, float damage, CombatElement element, float now, Component source=null)
        {
            var hits=new List<CombatHit>();
            foreach(var enemy in InRadius(localCenter,radius,floor)) hits.Add(new CombatHit(enemy,damage));
            if(source!=null) Chapter1CombatQueue.Submit(hits,element,now,source);
            else ResolveHits(hits,element,now);
        }
    }

    // One tracker per pair of penguins, independent of the two visual beams and colliders.
    public sealed class Chapter1BeamRound
    {
        struct Streak { public int count, spawn; }
        readonly Dictionary<EnemyBase,Streak> streaks=new Dictionary<EnemyBase,Streak>();
        public void Reset() => streaks.Clear();
        public void Pulse(Vector3 localStart, Vector3 localEnd, float width, float damage, CombatElement element, float now, int floor=0, Component source=null)
        {
            var hits=new List<CombatHit>();
            var present=new HashSet<EnemyBase>();
            foreach(var enemy in LevelStatus.EnemyBaseList)
            {
                if(!Chapter1Combat.CanHit(enemy) || enemy.FloorId!=floor || !present.Add(enemy)) continue;
                if(!Chapter1Combat.BeamContains(Chapter1Combat.SurfaceLocalPosition(enemy),localStart,localEnd,width))
                { present.Remove(enemy); continue; }
                streaks.TryGetValue(enemy,out var streak);
                if(streak.spawn!=enemy.SpawnVersion) streak.count=0;
                streak.spawn=enemy.SpawnVersion;
                streak.count++; streaks[enemy]=streak;
                hits.Add(new CombatHit(enemy,damage*(streak.count>4?1.25f:1f)));
            }
            var previous=new List<EnemyBase>(streaks.Keys);
            foreach(var enemy in previous) if(!present.Contains(enemy)) streaks.Remove(enemy);
            if(source!=null) Chapter1CombatQueue.Submit(hits,element,now,source);
            else Chapter1Combat.ResolveHits(hits,element,now);
        }
    }
}
