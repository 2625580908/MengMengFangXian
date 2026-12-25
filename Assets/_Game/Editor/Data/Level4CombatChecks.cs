using System;
using System.Collections.Generic;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEngine;

namespace CuteDefense.EditorData
{
    // Explicit post-change check; no menu, scene save, or automatic execution.
    public static class Level4CombatChecks
    {
        static readonly List<GameObject> objects=new List<GameObject>();
        static int checks;
        static GameObject New(string name)
        {
            var go=new GameObject(name); objects.Add(go); return go;
        }
        static void Check(bool ok,string message)
        {
            checks++; if(!ok) throw new InvalidOperationException(message);
        }
        static void Equal(float actual,float expected,string message)
            => Check(Mathf.Abs(actual-expected)<.003f,message+": "+actual+" != "+expected);
        static EnemyBase Enemy(Vector3 position,int floor=0,CombatElement element=CombatElement.Neutral,float health=1000)
        {
            var enemy=New("Level4 combat check enemy").AddComponent<EnemyBase>();
            enemy.transform.position=TabletopLevel.World(position); enemy.startHealth=health;
            enemy.element=element; enemy.floorId=floor; enemy.armor=0; enemy.value=0;
            enemy.RestoreValues(); LevelStatus.EnemyBaseList.Add(enemy); return enemy;
        }
        static void Clear()
        {
            Chapter1CombatQueue.Flush();
            foreach(var go in objects) if(go!=null) UnityEngine.Object.DestroyImmediate(go);
            objects.Clear(); LevelStatus.EnemyBaseList.Clear();
        }
        public static void Run()
        {
            checks=0;
            Check(!Application.isPlaying && TabletopLevel.Instance==null && LevelStatus.EnemyBaseList.Count==0,
                "Run the Level4 post-change check in an idle batch Editor");
            int money=LevelStatus.Money;
            try
            {
                float t=Time.time;
                var burn=Enemy(Vector3.zero);
                burn.AttachElement(CombatElement.Fire,t,1); burn.ResolveBurn(t);
                Equal(burn.CurrentHealth,996,"Burn immediately ticks once");
                burn.AttachElement(CombatElement.Fire,t+.5f,3); burn.ResolveBurn(t+.5f);
                Equal(burn.CurrentHealth,996,"Refresh and upgrade do not add a first tick");
                burn.ResolveBurn(t+1f); Equal(burn.CurrentHealth,988,"Higher level applies on next original-clock tick");
                burn.AttachElement(CombatElement.Fire,t+1.2f,1); burn.ResolveBurn(t+2f);
                Equal(burn.CurrentHealth,980,"Lower-level refresh retains active highest burn level");
                burn.RestoreValues(); burn.AttachElement(CombatElement.Fire,t,1); burn.ResolveBurn(t+16f);
                Equal(burn.CurrentHealth,936,"Unrefreshed burn has exactly sixteen ticks, at zero through fifteen");
                burn.AttachElement(CombatElement.Fire,t+17f,1); burn.ResolveBurn(t+17f);
                Equal(burn.CurrentHealth,932,"Expired burn starts a new clock and level");
                burn.RestoreValues();
                Check(!burn.HasElement(CombatElement.Fire,t),"Pooled reuse clears fire clock and status");
                Clear();

                var fireEnemy=Enemy(Vector3.zero,0,CombatElement.Fire);
                fireEnemy.AttachElement(CombatElement.Fire,t,3); fireEnemy.ResolveBurn(t+16f);
                Equal(fireEnemy.CurrentHealth,968,"Fire enemy receives a quarter of sixteen burn ticks");
                var iceEnemy=Enemy(Vector3.right,0,CombatElement.Ice);
                iceEnemy.AttachElement(CombatElement.Ice,t);
                Chapter1Combat.ResolveHits(new[]{new CombatHit(iceEnemy,10)},CombatElement.Fire,t);
                Equal(iceEnemy.CurrentHealth,974,"Thermal fracture replaces frost multiplier and disables ice shell");
                iceEnemy.ResolveBurn(t); Equal(iceEnemy.CurrentHealth,966,"Burn uses fire affinity, not frost or thermal direct multiplier");
                Clear();

                var line=new List<EnemyBase>();
                for(int i=0;i<8;i++) line.Add(Enemy(new Vector3(.2f+i*.3f,0,0)));
                var upper=Enemy(new Vector3(.5f,1.229f,0));
                var differentFloor=Enemy(new Vector3(.5f,0,0),1);
                var outside=Enemy(new Vector3(.5f,0,.31f));
                var stone=New("Swept chicken projectile").AddComponent<RollingStone>();
                stone.LaunchChapter(new Vector3(0,.55f,0),Vector3.right,0,10,6,2,null);
                stone.TickChapterStone(.4f,t);
                for(int i=0;i<line.Count;i++)
                {
                    Equal(line[i].CurrentHealth,1000-10*(1+Mathf.Min(i,5)*.1f),"Swept ordered penetration "+i);
                    Check(line[i].HasElement(CombatElement.Fire,t),"Chicken attaches fire "+i);
                }
                Equal(upper.CurrentHealth,1000,"Chicken cannot cross vertically stacked roads");
                Equal(differentFloor.CurrentHealth,1000,"Chicken cannot cross floor IDs");
                Equal(outside.CurrentHealth,1000,"Chicken keeps authored width");
                stone.TickChapterStone(.05f,t+.05f);
                Equal(line[0].CurrentHealth,990,"One projectile cannot damage the same spawn twice");
                line[0].RestoreValues(); line[0].transform.position=TabletopLevel.World(new Vector3(3,0,0));
                stone.TickChapterStone(.1f,t+.15f);
                Equal(line[0].CurrentHealth,985,"Pooled new spawn has independent hit identity");
                stone.TickChapterStone(.2f,t+.35f);
                Check(!stone.IsChapterShot,"Chicken ends after 3.5 logical units");
                Clear();

                int arcs=0; float conducted=0;
                Action<EnemyBase,EnemyBase,float> onArc=(source,target,amount)=>{arcs++;conducted+=amount;};
                Chapter1Combat.Conducted+=onArc;
                try
                {
                    var source=Enemy(Vector3.zero,0,CombatElement.Neutral,10);
                    source.AttachElement(CombatElement.Water,t);
                    for(int i=1;i<=4;i++) Enemy(new Vector3(i*.2f,0,0));
                    Chapter1Combat.ResolveHits(new[]{new CombatHit(source,1000)},CombatElement.Electric,t);
                    Check(arcs==3,"Wet lethal source conducts to exactly three actual neighbors");
                    Equal(conducted,9,"Conduction uses actual ten lost HP, no overkill or recursion");
                }
                finally { Chapter1Combat.Conducted-=onArc; }
                Debug.Log("LEVEL4_COMBAT_CHECKS_PASSED assertions="+checks);
            }
            finally { Clear(); LevelStatus.Money=money; }
        }
    }
}
