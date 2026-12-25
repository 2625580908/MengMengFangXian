using System;
using System.Collections.Generic;
using System.Reflection;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEngine;
using Object = UnityEngine.Object;

// Explicit real-combat regression check. No menus, saved scenes or asset writes.
public static class RepeatComboChecks
{
    static readonly List<GameObject> created=new List<GameObject>();
    static int checks;
    static GameObject New(string name) { var go=new GameObject(name);created.Add(go);return go; }
    static void Check(bool ok,string message) { checks++;if(!ok)throw new InvalidOperationException(message); }
    static void Equal(float actual,float expected,string message)=>Check(Mathf.Abs(actual-expected)<.003f,message+": "+actual+" != "+expected);
    static float Clock(EnemyBase enemy,string name)=>(float)typeof(EnemyBase).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(enemy);
    static void Call(object target,string method)=>target.GetType().GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(target,null);
    static EnemyBase Enemy(Vector3 position,int floor=0,CombatElement element=CombatElement.Neutral)
    {
        var enemy=New("Repeated combo check enemy").AddComponent<EnemyBase>();
        enemy.startHealth=1000;enemy.armor=0;enemy.value=0;enemy.floorId=floor;enemy.element=element;
        enemy.transform.position=TabletopLevel.World(position);enemy.RestoreValues();LevelStatus.EnemyBaseList.Add(enemy);return enemy;
    }
    static void Hit(EnemyBase enemy,float damage,CombatElement element,float now)=>Chapter1Combat.ResolveHits(new[]{new CombatHit(enemy,damage)},element,now);
    static void ClearEnemies()
    {
        foreach(var enemy in LevelStatus.EnemyBaseList.ToArray())if(enemy!=null)Object.DestroyImmediate(enemy.gameObject);
        LevelStatus.EnemyBaseList.Clear();
    }
    public static void RunAll()
    {
        CuteDefense.EditorData.Chapter1CombatChecks.Run();
        CuteDefense.EditorData.Level4CombatChecks.Run();
        Run();
    }
    public static void Run()
    {
        checks=0;
        Check(!Application.isPlaying&&TabletopLevel.Instance==null&&LevelStatus.EnemyBaseList.Count==0,"Run in an idle batch Editor");
        int money=LevelStatus.Money,freezes=0,thermal=0,arcs=0,batches=0;
        var profileField=typeof(Level4DemoProfile).GetField("<Current>k__BackingField",BindingFlags.Static|BindingFlags.NonPublic);
        var originalProfile=profileField.GetValue(null);
        Level4ComboFeedback feedback=null;
        Action<EnemyBase> onFreeze=enemy=>freezes++;
        Action<EnemyBase,float> onThermal=(enemy,amount)=>thermal++;
        Action<EnemyBase,EnemyBase,float> onArc=(source,target,amount)=>arcs++;
        Action<EnemyBase,int,CombatElement> onBatch=(source,count,element)=>{if(count>0)batches++;};
        Chapter1Combat.FreezeHit+=onFreeze;Chapter1Combat.ThermalHit+=onThermal;
        Chapter1Combat.Conducted+=onArc;Chapter1Combat.ConductionResolved+=onBatch;
        try
        {
            // Opt into the actual demo feedback callbacks. Rendering is checked separately in Play.
            var host=New("Repeated combo feedback check");
            var profile=host.AddComponent<Level4DemoProfile>();profileField.SetValue(null,profile);
            feedback=host.AddComponent<Level4ComboFeedback>();Call(feedback,"OnDisable");Call(feedback,"OnEnable");
            float t=Time.time;
            var duration=Enemy(Vector3.left*10);
            foreach(var element in new[]{CombatElement.Water,CombatElement.Ice,CombatElement.Fire,CombatElement.Electric})
            {
                duration.AttachElement(element,t);
                Check(duration.HasElement(element,t+8.1f),element+" remains active beyond the old eight-second boundary");
                Check(duration.HasElement(element,t+15.999f),element+" remains active until sixteen seconds");
                Check(!duration.HasElement(element,t+16f),element+" expires exactly at sixteen seconds");
            }
            var frozen=Enemy(Vector3.zero);
            frozen.AttachElement(CombatElement.Water,t);frozen.AttachElement(CombatElement.Ice,t);
            Check(!frozen.IsFrozen&&freezes==0,"Status coexistence alone does not auto-freeze");
            Hit(frozen,10,CombatElement.Neutral,t);Equal(Clock(frozen,"freezeUntil"),t+1.6f,"First direct hit freezes for exactly doubled duration");
            Hit(frozen,10,CombatElement.Neutral,t+.2f);Equal(Clock(frozen,"freezeUntil"),t+1.8f,"Second hit refreshes through old protection");
            Hit(frozen,10,CombatElement.Fire,t+.35f);Equal(Clock(frozen,"freezeUntil"),t+1.95f,"Third arbitrary-element hit refreshes");
            Check(freezes==3,"Every valid hit emits a freeze reaction");
            frozen.TickCombat(t+2f);Equal(Clock(frozen,"freezeUntil"),0,"No attacks means freeze expires");
            frozen.TickCombat(t+4f);Equal(Clock(frozen,"freezeUntil"),0,"Update cannot autonomously refreeze coexisting states");
            Hit(frozen,10,CombatElement.Neutral,t+4.1f);Equal(Clock(frozen,"freezeUntil"),t+5.7f,"A new attack replays freeze");
            Hit(frozen,10,CombatElement.Neutral,t+16.01f);Check(freezes==4,"Expired water cannot trigger a dual reaction");
            frozen.RestoreValues();Check(!frozen.IsFrozen&&!frozen.HasElement(CombatElement.Water,t),"Pool reuse clears combo clocks");
            Hit(frozen,10,CombatElement.Neutral,t);Check(freezes==4,"New pooled spawn cannot inherit freeze");
            var stun=Enemy(Vector3.right*3);Check(stun.TryControl(.25f,t),"Ordinary stun starts");
            Check(!stun.TryControl(.25f,t+.1f),"Ordinary stun does not stack");
            stun.AttachElement(CombatElement.Water,t);stun.AttachElement(CombatElement.Ice,t);Hit(stun,1,CombatElement.Neutral,t+.1f);
            Equal(Clock(stun,"controlUntil"),t+.25f,"Freeze does not extend the ordinary stun clock");
            Check(!stun.TryControl(.25f,t+3.6f),"Doubled freeze retains ordinary two-second stun protection");
            Check(stun.TryControl(.25f,t+3.71f),"Ordinary stun resumes after protection");
            var resistant=Enemy(Vector3.right*6,0,CombatElement.Electric);resistant.isBoss=true;
            resistant.AttachElement(CombatElement.Water,t);Hit(resistant,1,CombatElement.Ice,t);
            Equal(Clock(resistant,"freezeUntil"),t+.8f,"Boss/electric freeze resistance is applied once to the doubled duration");
            ClearEnemies();

            thermal=0;int thermalFeedback=feedback.ThermalBursts;
            var shell=Enemy(Vector3.zero,0,CombatElement.Ice);
            shell.AttachElement(CombatElement.Fire,t);shell.AttachElement(CombatElement.Ice,t);
            Hit(shell,10,CombatElement.Neutral,t);Equal(shell.CurrentHealth,987,"First thermal hit bypasses ice shell");
            Hit(shell,10,CombatElement.Fire,t+.2f);Equal(shell.CurrentHealth,961,"Second thermal hit retains affinity and bonus");
            Hit(shell,10,CombatElement.Neutral,t+.3f);Equal(shell.CurrentHealth,948,"Third direct hit retains thermal bonus");
            Check(thermal==3&&feedback.ThermalBursts-thermalFeedback==3,"Rapid thermal hits each reach the feedback callback");
            Hit(shell,10,CombatElement.Neutral,t+16.31f);Equal(shell.CurrentHealth,941,"Expired combo returns to ordinary ice shell");
            Check(thermal==3,"Expired thermal is not replayed");
            ClearEnemies();

            arcs=batches=0;int arcFeedback=feedback.ConductionBursts;
            var source=Enemy(Vector3.zero);source.AttachElement(CombatElement.Water,t);source.AttachElement(CombatElement.Electric,t);
            var neighbors=new List<EnemyBase>();for(int i=1;i<=4;i++)neighbors.Add(Enemy(new Vector3(i*.2f,0,0)));
            neighbors[0].AttachElement(CombatElement.Electric,t);
            var upper=Enemy(new Vector3(.1f,1.3f,0));var floor=Enemy(new Vector3(.1f,0,0),1);
            Hit(source,100,CombatElement.Neutral,t);
            Hit(source,50,CombatElement.Fire,t+.2f);
            Hit(source,20,CombatElement.Neutral,t+.3f);
            Equal(source.CurrentHealth,830,"All three direct attacks resolve normally");
            for(int i=0;i<3;i++)Equal(neighbors[i].CurrentHealth,949,"Each wet-electric hit conducts actual lost HP to neighbor "+i);
            Equal(neighbors[3].CurrentHealth,1000,"No fourth receiver or recursive conduction");
            Equal(upper.CurrentHealth,1000,"Conduction cannot jump to an upper road");Equal(floor.CurrentHealth,1000,"Conduction cannot jump floor IDs");
            Check(arcs==9&&batches==3&&feedback.ConductionBursts-arcFeedback==3,"Second and third hits replay actual conduction and feedback");
            source.ResolveBurn(t+.3f);Check(arcs==9&&batches==3,"Burn ticks do not recursively trigger conduction");
            source.AttachElement(CombatElement.Electric,t+15.9f);Hit(source,10,CombatElement.Neutral,t+16.01f);
            Check(arcs==11&&batches==4,"Without wet, electric returns to two receivers");
            Hit(source,10,CombatElement.Neutral,t+32f);Check(arcs==11&&batches==4,"Expired electricity cannot conduct");
            source.RestoreValues();Hit(source,10,CombatElement.Neutral,t);Check(arcs==11,"Pooled source does not inherit electricity");
            Debug.Log("REPEAT_COMBO_CHECKS_PASS assertions="+checks+"; per-hit freeze, thermal, water-electric, expiry, resistance, control protection and pool resets");
        }
        finally
        {
            Chapter1Combat.FreezeHit-=onFreeze;Chapter1Combat.ThermalHit-=onThermal;
            Chapter1Combat.Conducted-=onArc;Chapter1Combat.ConductionResolved-=onBatch;
            if(feedback!=null)Call(feedback,"OnDisable");
            profileField.SetValue(null,originalProfile);Chapter1CombatQueue.Flush();
            foreach(var go in created)if(go!=null)Object.DestroyImmediate(go);created.Clear();LevelStatus.EnemyBaseList.Clear();LevelStatus.Money=money;
        }
    }
}
