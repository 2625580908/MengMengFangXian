using System;
using System.Collections.Generic;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEngine;

namespace CuteDefense.EditorData
{
    // Explicit batch entry; no scene/assets are saved and no menu is registered.
    public static class Chapter1CombatChecks
    {
        static readonly List<GameObject> created=new List<GameObject>();
        static void Check(bool ok,string message) { if(!ok) throw new Exception(message); }
        static void Equal(float actual,float expected,string message) => Check(Mathf.Abs(actual-expected)<.002f,message+": "+actual+" != "+expected);
        static GameObject New(string name)
        {
            var go=new GameObject(name); created.Add(go); return go;
        }
        static EnemyBase Enemy(float hp,Vector3 position,int floor=0,CombatElement element=CombatElement.Neutral)
        {
            var enemy=New("Combat check enemy").AddComponent<EnemyBase>();
            enemy.startHealth=hp; enemy.armor=0; enemy.value=0; enemy.floorId=floor; enemy.element=element;
            enemy.transform.position=TabletopLevel.World(position); enemy.RestoreValues();
            LevelStatus.EnemyBaseList.Add(enemy); return enemy;
        }
        static void Hit(EnemyBase enemy,float damage,CombatElement element,float now,bool rabbit=false)
            => Chapter1Combat.ResolveHits(new[]{new CombatHit(enemy,damage)},element,now,rabbit);
        static void Clear()
        {
            Chapter1CombatQueue.Flush();
            foreach(var go in created) if(go!=null) UnityEngine.Object.DestroyImmediate(go);
            created.Clear(); LevelStatus.EnemyBaseList.Clear();
        }
        public static void Run()
        {
            Check(!Application.isPlaying && TabletopLevel.Instance==null && LevelStatus.EnemyBaseList.Count==0,
                "Run in an idle batch Editor before loading a gameplay scene");
            int money=LevelStatus.Money;
            try
            {
                float t=Time.time;
                var above=Enemy(100,Vector3.zero); above.TakeDamage(40);
                Hit(above,20,CombatElement.Electric,t,true);
                Equal(above.CurrentHealth,40,"Crossing half health cannot double this hit");
                Hit(above,10,CombatElement.Electric,t,true);
                Equal(above.CurrentHealth,20,"Already half health doubles at impact");
                var high=Enemy(100,new Vector3(5,0,0)); high.remainingDistance=1;
                above.remainingDistance=10;
                Check(Chapter1Combat.SelectTarget(new[]{high,above},true)==above,"Rabbit prioritizes half health over exit distance");
                Clear();

                var onSlope=Enemy(100,new Vector3(.5f,.3f,0));
                var onUpperRoad=Enemy(100,new Vector3(.2f,1.229f,0));
                Chapter1Combat.Explode(Vector3.zero,1.3f,0,10,CombatElement.Water,t);
                Equal(onSlope.CurrentHealth,90,"Nearby ordinary slope remains vulnerable to explosion");
                Equal(onUpperRoad.CurrentHealth,100,"Explosion rejects vertically stacked road with the same FloorId");
                var arcSource=Enemy(100,Vector3.zero);
                Hit(arcSource,10,CombatElement.Electric,t);
                Equal(onSlope.CurrentHealth,87,"Conduction reaches slope neighbor");
                Equal(onUpperRoad.CurrentHealth,100,"Conduction rejects vertically stacked road");
                Check(Chapter1Combat.BeamContains(new Vector3(1,.3f,0),new Vector3(0,.55f,0),new Vector3(4,1.75f,0),.6f),"Sloped beam follows 3D height");
                Check(!Chapter1Combat.BeamContains(new Vector3(1,1.529f,0),new Vector3(0,.55f,0),new Vector3(4,1.75f,0),.6f),"Sloped beam rejects upper stacked road");
                Clear();

                var source=Enemy(10,Vector3.zero); source.armor=50;
                source.AttachElement(CombatElement.Water,t);
                var near=Enemy(100,new Vector3(.2f,0,0)); near.armor=50;
                var second=Enemy(100,new Vector3(.4f,0,0));
                var third=Enemy(100,new Vector3(.6f,0,0));
                var fourth=Enemy(100,new Vector3(.8f,0,0));
                var upper=Enemy(100,new Vector3(.1f,.1f,0),1);
                Hit(source,1000,CombatElement.Electric,t);
                Check(source.isdead,"Lethal source died");
                Equal(near.CurrentHealth,98.5f,"Lethal arc uses actual 10 HP, then receiver armor");
                Equal(second.CurrentHealth,97,"Second receiver"); Equal(third.CurrentHealth,97,"Wet source expands to three receivers");
                Equal(fourth.CurrentHealth,100,"No fourth receiver or recursive arc"); Equal(upper.CurrentHealth,100,"Conduction stays on floor");
                Check(!near.HasElement(CombatElement.Electric,t),"Conduction does not attach electricity");
                Clear();

                var old=Enemy(100,Vector3.zero);
                var neighbor=Enemy(100,new Vector3(.2f,0,0));
                var upstairs=Enemy(100,new Vector3(.2f,.1f,0),1);
                old.gameObject.AddComponent<SphereCollider>(); old.gameObject.AddComponent<BoxCollider>();
                var shot=New("Locked octopus check").AddComponent<Projectile>();
                shot.OnObjectSpawn(); shot.special=Chapter1TowerSpecial.Octopus; shot.element=CombatElement.Water;
                shot.chapterDamage=20.8f; shot.explosionRadius=1.3f; shot.maxTargets=1;
                shot.SetTarget(old.transform);
                old.transform.position=TabletopLevel.World(new Vector3(9,0,0)); old.TakeDamage(1000);
                shot.TickChapterShot(.2f,t+.2f);
                Equal(neighbor.CurrentHealth,79.2f,"Locked center survives dead and moved target; no target cap");
                Equal(upstairs.CurrentHealth,100,"Explosion floor filter");
                var arrival=Enemy(100,new Vector3(.3f,0,0));
                shot.TickChapterShot(.49f,t+.69f); Equal(arrival.CurrentHealth,100,"No early afterblast");
                shot.TickChapterShot(.02f,t+.71f);
                Equal(neighbor.CurrentHealth,68.8f,"Independent half-damage afterblast");
                Equal(arrival.CurrentHealth,89.6f,"Afterblast reselects arrivals");
                Check(arrival.HasElement(CombatElement.Water,t+.71f),"Afterblast attaches water");
                Clear();

                var a=Enemy(1000,new Vector3(1,0,0)); var b=Enemy(1000,new Vector3(2,0,0));
                var sameCoordinatesOtherFloor=Enemy(1000,new Vector3(1,0,0),1);
                var hoveringSameFloor=Enemy(1000,new Vector3(3,7,0));
                var round=new Chapter1BeamRound();
                for(int i=0;i<4;i++) round.Pulse(Vector3.zero,new Vector3(4,0,0),.6f,10,CombatElement.Ice,t+i*.2f);
                Equal(a.CurrentHealth,956,"Ice attaches before direct damage, one shared pulse");
                Equal(sameCoordinatesOtherFloor.CurrentHealth,1000,"Beam rejects another floor even at identical coordinates");
                Equal(hoveringSameFloor.CurrentHealth,1000,"Same FloorId cannot override geometric height separation");
                b.transform.position=TabletopLevel.World(new Vector3(2,0,1));
                round.Pulse(Vector3.zero,new Vector3(4,0,0),.6f,10,CombatElement.Ice,t+.8f);
                Equal(a.CurrentHealth,942.25f,"Fifth consecutive pulse focuses");
                b.transform.position=TabletopLevel.World(new Vector3(2,0,0));
                round.Pulse(Vector3.zero,new Vector3(4,0,0),.6f,10,CombatElement.Ice,t+1f);
                Equal(b.CurrentHealth,945,"Leaving beam resets only that enemy");
                a.RestoreValues(); round.Pulse(Vector3.zero,new Vector3(4,0,0),.6f,10,CombatElement.Ice,t+1.2f);
                Equal(a.CurrentHealth,989,"Pooled reuse cannot retain focus");
                round.Reset(); round.Pulse(Vector3.zero,new Vector3(4,0,0),.6f,10,CombatElement.Ice,t+1.4f);
                Equal(b.CurrentHealth,923,"Round reset clears surviving enemy focus");
                Clear();

                var beamVictim=Enemy(2000,new Vector3(1,0,0));
                var beam=New("Scheduled penguin check").AddComponent<TurretLazer>();
                beam.special=Chapter1TowerSpecial.Penguin; beam.element=CombatElement.Ice; beam.chapterDamage=10;
                beam.beacon_0=New("Beam start").transform; beam.beacon_1=New("Beam end").transform;
                beam.beacon_0.position=TabletopLevel.World(Vector3.zero);
                beam.beacon_1.position=TabletopLevel.World(new Vector3(4,0,0));
                beam.TickChapterBeam(t); Chapter1CombatQueue.Flush();
                beam.TickChapterBeam(t+.19f); Chapter1CombatQueue.Flush();
                Equal(beamVictim.CurrentHealth,2000,"First pulse waits 0.2 seconds");
                for(int i=1;i<=4;i++) { beam.TickChapterBeam(t+i*.2f); Chapter1CombatQueue.Flush(); }
                Equal(beamVictim.CurrentHealth,1956,"Four scheduled shared pulses");
                beam.beacon_1.position=TabletopLevel.World(new Vector3(0,0,4));
                beam.chapterDamage=13;
                beam.TickChapterBeam(t+1f); Chapter1CombatQueue.Flush();
                Equal(beamVictim.CurrentHealth,1938.125f,"Round keeps locked direction; upgrade applies next pulse");
                for(int i=6;i<=8;i++) { beam.TickChapterBeam(t+i*.2f); Chapter1CombatQueue.Flush(); }
                Check(beam.IsDizzy,"Exactly eight pulses end the round");
                float resting=beamVictim.CurrentHealth;
                beam.TickChapterBeam(t+3.99f); Chapter1CombatQueue.Flush(); Equal(beamVictim.CurrentHealth,resting,"Full 2.4-second rest");
                Clear();

                var orderedVictim=Enemy(100,Vector3.zero);
                var later=New("Later tower").AddComponent<TowerSlotBinding>(); later.slotId="b";
                var earlier=New("Earlier tower").AddComponent<TowerSlotBinding>(); earlier.slotId="a";
                Chapter1CombatQueue.Submit(new[]{new CombatHit(orderedVictim,20)},CombatElement.Electric,t,later,true);
                Chapter1CombatQueue.Submit(new[]{new CombatHit(orderedVictim,60)},CombatElement.Neutral,t,earlier);
                Chapter1CombatQueue.Flush();
                Check(orderedVictim.isdead,"Same-frame hits resolve in stable tower-slot order before rabbit half-health test");
                Clear();

                var controlled=Enemy(100,Vector3.zero);
                controlled.AttachElement(CombatElement.Water,t); controlled.AttachElement(CombatElement.Ice,t);
                Check(!controlled.IsCrowdControlled,"Water and ice await an actual hit");
                Hit(controlled,1,CombatElement.Neutral,t);
                Check(controlled.IsFrozen,"Water and ice freeze on a direct hit");
                Check(!controlled.TryControl(.25f,t+.1f),"Ordinary controls do not stack or extend");
                Hit(controlled,1,CombatElement.Neutral,t+.2f);
                controlled.AttachElement(CombatElement.Water,t+1f); controlled.AttachElement(CombatElement.Electric,t+1f);
                Check(controlled.HasElement(CombatElement.Ice,t+15.9f) && !controlled.HasElement(CombatElement.Ice,t+16.1f),"Other elements do not refresh sixteen-second ice");
                Check(controlled.HasElement(CombatElement.Water,t+16.5f),"Same water refresh lasts sixteen seconds");
                var croc=New("Crocodile check").AddComponent<TurretShoot>(); croc.special=Chapter1TowerSpecial.Crocodile;
                Check(!croc.TryCrocodileStun(controlled,t+1f),"Control protection rejects stun");
                Check(croc.TryCrocodileStun(controlled,t+3.81f),"Failed stun did not consume cooldown; 1.6-second freeze keeps ordinary two-second protection");
                controlled.TickCombat(t+6f); Check(!controlled.IsFrozen,"Coexisting water ice do not automatically refreeze without an attack");
                Hit(controlled,1,CombatElement.Neutral,t+6.1f);
                Check(controlled.IsFrozen && !controlled.TryControl(.25f,t+6.2f),"A later hit replays freeze while ordinary controls remain protected");
                controlled.RestoreValues();
                Check(!controlled.IsCrowdControlled && !controlled.HasElement(CombatElement.Water,t) && !controlled.HasElement(CombatElement.Ice,t) && !controlled.HasElement(CombatElement.Electric,t),"Pool reset clears all states and controls");
                Check(controlled.TryControl(.25f,t),"Pool reset clears protection");
                Clear();

                var water=Enemy(100,Vector3.zero,0,CombatElement.Water);
                water.TakeDamage(50); Equal(water.MovementSpeedMultiplier,1.2f,"Water half-health surge");
                water.TakeDamage(1); Equal(water.MovementSpeedMultiplier,1.2f,"Surge does not stack");
                water.AttachElement(CombatElement.Water,t); Equal(water.MovementSpeedMultiplier,1.02f,"Wet slow multiplies surge");
                water.RestoreValues(); Equal(water.MovementSpeedMultiplier,1,"Reuse clears surge");
                var wind=Enemy(100,Vector3.one,0,CombatElement.Wind); wind.AttachElement(CombatElement.Water,t);
                Equal(wind.MovementSpeedMultiplier,1,"Wind ignores wet slow"); wind.AttachElement(CombatElement.Ice,t); Hit(wind,1,CombatElement.Neutral,t);
                Check(wind.IsCrowdControlled,"Wind still freezes");
                var resistant=Enemy(100,new Vector3(3,0,0),0,CombatElement.Electric); resistant.isBoss=true;
                Check(resistant.TryControl(.8f,t),"Resistant control accepted");
                Check(!resistant.TryControl(.8f,t+2.21f),"Boss/electric resistance is not applied twice");
                Check(resistant.TryControl(.8f,t+2.41f),"Boss/electric control lasts 0.4 seconds");
                Debug.Log("PASS MVP-COMBAT-01: impact half-health, locked blast/afterblast, floor/all-target filters, per-enemy focus, lethal actual-loss conduction, control protection and pooled resets.");
            }
            finally { Clear(); LevelStatus.Money=money; }
        }
    }
}
