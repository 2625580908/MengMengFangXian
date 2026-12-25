using System;
using System.Collections.Generic;
using CuteDefense.Data;
using UnityEngine;

namespace CuteDefense.Runtime
{
    // Towers submit during Update/LateUpdate; resolve before EnemyPathFollower (order 200).
    [DefaultExecutionOrder(100)]
    public sealed class Chapter1CombatQueue : MonoBehaviour
    {
        struct Pending
        {
            public List<CombatHit> hits;
            public CombatElement element;
            public bool rabbit;
            public float now;
            public Component source;
            public string slot;
            public TurretShoot stunOwner;
            public EnemyBase stunTarget;
        }
        static readonly List<Pending> pending=new List<Pending>();
        static Chapter1CombatQueue instance;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatic() { pending.Clear(); instance=null; }
        public static void EnsureRuntime()
        {
            if(Application.isPlaying && instance==null)
            {
                var go=new GameObject("Chapter 1 combat order");
                go.hideFlags=HideFlags.HideAndDontSave;
                instance=go.AddComponent<Chapter1CombatQueue>();
            }
        }
        public static void Submit(IReadOnlyList<CombatHit> hits,CombatElement element,float now,Component source,
            bool rabbit=false,TurretShoot stunOwner=null,EnemyBase stunTarget=null)
        {
            EnsureRuntime();
            var slot=source!=null?source.GetComponent<TowerSlotBinding>():null;
            pending.Add(new Pending { hits=new List<CombatHit>(hits), element=element, now=now,
                source=source, slot=slot!=null?slot.slotId:"", rabbit=rabbit, stunOwner=stunOwner, stunTarget=stunTarget });
        }
        public static void Flush()
        {
            pending.Sort((a,b)=>
            {
                int slot=string.Compare(a.slot,b.slot,StringComparison.Ordinal);
                if(slot!=0 || a.source==null || b.source==null) return slot;
                return a.source.GetEntityId().CompareTo(b.source.GetEntityId());
            });
            foreach(var hit in pending)
            {
                Chapter1Combat.ResolveHits(hit.hits,hit.element,hit.now,hit.rabbit);
                if(hit.stunOwner!=null) hit.stunOwner.TryCrocodileStun(hit.stunTarget,hit.now);
            }
            pending.Clear();
        }
        void LateUpdate()
        {
            Flush();
            // Burn resolves after all towers and non-recursive conduction, once per shared status clock.
            var enemies=LevelStatus.EnemyBaseList.ToArray();
            foreach(var enemy in enemies) if(enemy!=null) enemy.ResolveBurn(Time.time);
        }
        void OnDestroy() { if(instance==this) { instance=null; pending.Clear(); } }
    }
}
