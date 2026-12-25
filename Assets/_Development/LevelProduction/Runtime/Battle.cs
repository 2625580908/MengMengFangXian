using System;
using System.Collections.Generic;
using System.Linq;

namespace CuteDefense.Production
{
    public enum BattlePhase { Preparing, Running, Won, Lost }
    public enum CommandKind { StartWave, Upgrade, Refund, Target, Switch, Pause, Resume }
    [Serializable] public sealed class BattleCommand
    {
        public CommandKind kind; public string subject, value; public int choice;
    }
    [Serializable] public sealed class CommandRecord
    {
        public long tick; public BattleCommand command; public bool accepted; public string reason;
    }
    [Serializable] public sealed class BattleEvent
    {
        public long tick; public string kind, source; public int target; public double amount;
    }
    public sealed class EnemyState
    {
        public int id; public EnemyDefinition definition; public string road; public double distance,hp; public bool alive=true;
        public double slow,slowUntil,corrosion,corrosionUntil,stunUntil,stunProtectedUntil;
        public readonly List<Tuple<double,double>> stunHistory=new List<Tuple<double,double>>();
        public Point3 position;
    }
    public sealed class TowerState
    {
        public TowerSlot slot; public WeaponDefinition weapon; public int spent; public double nextShot; public TargetMode mode;
        public int focusTarget=-1; public double focusSince, damage; public int shots,kills;
    }
    public sealed class MechanismState
    {
        public MechanismSlot slot; public MechanismDefinition definition; public int selected,pending=-1; public double completes,readyAt;
        public bool waitingClear;
        public bool Moving {get{return pending>=0;}}
    }
    public sealed class ShotState
    {
        public int id,target; public string source,road; public WeaponDefinition weapon; public Point3 position,destination;
        public double distance,travel; public bool rollingOnRoad; public HashSet<int> hit=new HashSet<int>();
    }
    public sealed class Battle
    {
        public readonly LevelSpec Spec; public readonly RuleCatalog Catalog;
        public readonly Dictionary<string,RouteEdge> Roads; public readonly Dictionary<string,RouteNode> Nodes;
        public readonly List<EnemyState> Enemies=new List<EnemyState>();
        public readonly List<TowerState> Towers=new List<TowerState>();
        public readonly List<MechanismState> Mechanisms=new List<MechanismState>();
        public readonly List<ShotState> Shots=new List<ShotState>();
        public readonly List<CommandRecord> Commands=new List<CommandRecord>();
        public readonly List<BattleEvent> Events=new List<BattleEvent>();
        readonly Dictionary<string,EnemyDefinition> enemyDefinitions;
        readonly Dictionary<string,WeaponDefinition> weapons;
        readonly Dictionary<string,RouteEdge[]> outgoing;
        readonly Dictionary<string,double> roadLengths;
        List<Tuple<double,string>> births=new List<Tuple<double,string>>();
        int birthIndex,nextEnemyId=1,nextShotId=1; double waveStart;
        public BattlePhase Phase {get;private set;}
        public int Wave {get;private set;}
        public int Gold {get;private set;} public int Lives {get;private set;}
        public int Leaked {get;private set;} public int Killed {get;private set;}
        public bool Paused {get;private set;} public long Tick {get;private set;}
        public double Time {get{return Tick*Catalog.tickSeconds;}}
        public double WaveTime {get{return Time-waveStart;}}
        public Battle(LevelSpec spec,RuleCatalog catalog,bool requireVerified=true)
        {
            ProductionValidator.Level(spec,catalog,requireVerified).ThrowIfInvalid();
            Spec=ProductionJson.Clone(spec);Catalog=ProductionJson.Clone(catalog);
            Nodes=Spec.nodes.ToDictionary(n=>n.id);Roads=Spec.roads.ToDictionary(e=>e.id);
            roadLengths=Spec.roads.ToDictionary(e=>e.id,e=>Geometry.Length(e));
            outgoing=Spec.nodes.ToDictionary(n=>n.id,n=>Spec.roads.Where(e=>e.from==n.id).ToArray());
            enemyDefinitions=Catalog.enemies.ToDictionary(e=>e.id);weapons=Catalog.weapons.ToDictionary(w=>w.id);
            foreach(var t in Spec.towers) Towers.Add(new TowerState {slot=t,weapon=weapons[t.baseWeapon],mode=t.targetMode});
            foreach(var m in Spec.mechanisms) Mechanisms.Add(new MechanismState {slot=m,definition=Catalog.mechanisms.First(d=>d.id==m.definition),selected=m.initialExit});
            Gold=Spec.initialGold;Lives=Spec.initialLives;Phase=BattlePhase.Preparing;
        }
        public bool Submit(BattleCommand command)
        {
            if(command==null)throw new ArgumentNullException("command");
            string reason=Execute(command);
            Commands.Add(new CommandRecord {tick=Tick,command=ProductionJson.Clone(command),accepted=reason==null,reason=reason});
            return reason==null;
        }
        string Execute(BattleCommand c)
        {
            if(Phase==BattlePhase.Won||Phase==BattlePhase.Lost)return "Battle finished";
            if(c.kind==CommandKind.Pause){Paused=true;return null;}
            if(c.kind==CommandKind.Resume){Paused=false;return null;}
            if(c.kind==CommandKind.StartWave)
            {
                if(Phase!=BattlePhase.Preparing||Paused)return "Not ready for wave";
                births=new List<Tuple<double,string>>();
                foreach(var g in Spec.waves[Wave].groups)for(int i=0;i<g.count;i++)births.Add(Tuple.Create(g.at+i*g.gap,g.enemy));
                births=births.OrderBy(b=>b.Item1).ToList();birthIndex=0;waveStart=Time;Phase=BattlePhase.Running;Log("wave_started",Spec.waves[Wave].id,0,Wave+1);return null;
            }
            if(c.kind==CommandKind.Switch)
            {
                var m=Mechanisms.FirstOrDefault(x=>x.slot.id==c.subject);
                if(m==null||c.choice<0||c.choice>=m.slot.exits.Length)return "Invalid mechanism/exit";
                if(m.Moving||Time+1e-9<m.readyAt)return "Mechanism cooling";
                if(m.selected==c.choice)return "Already selected";
                // A paused command is queued by the adapter, never executed in frozen time.
                if(Paused)return "Resume to execute switch";
                if(Phase==BattlePhase.Preparing){m.selected=c.choice;Log("switch",m.slot.id,0,c.choice);return null;}
                m.pending=c.choice;m.waitingClear=true;m.completes=Time+m.definition.animation;m.readyAt=m.completes+m.definition.cooldown;
                Log("switch",m.slot.id,0,c.choice);return null;
            }
            var t=Towers.FirstOrDefault(x=>x.slot.id==c.subject);if(t==null)return "Unknown tower";
            if(c.kind==CommandKind.Target)
            {
                if(Phase!=BattlePhase.Preparing)return "Target mode changes only between waves";
                TargetMode mode;if(!Enum.TryParse(c.value,out mode)||!Enum.IsDefined(typeof(TargetMode),mode))return "Invalid target mode";
                t.mode=mode;return null;
            }
            if(c.kind==CommandKind.Upgrade)
            {
                WeaponDefinition w;
                if(c.value==null||!weapons.TryGetValue(c.value,out w)||!t.slot.upgrades.Contains(c.value)||w.parentId!=t.weapon.id||!Spec.unlockedWeapons.Contains(c.value))return "Illegal upgrade";
                if(Gold<w.cost)return "Insufficient gold";
                Gold-=w.cost;t.spent+=w.cost;ChangeWeapon(t,w);Log("purchase",t.slot.id,0,w.cost);return null;
            }
            if(c.kind==CommandKind.Refund)
            {
                if(Phase!=BattlePhase.Preparing)return "Refund only between waves";
                if(t.spent==0)return "Nothing invested";
                int refund=(int)Math.Floor(t.spent*(Wave==0?1:Catalog.refundFraction));
                Gold+=refund;t.spent=0;ChangeWeapon(t,weapons[t.slot.baseWeapon]);Log("refund",t.slot.id,0,refund);return null;
            }
            return "Unsupported command";
        }
        void ChangeWeapon(TowerState t,WeaponDefinition w)
        {
            double fraction=Math.Max(0,t.nextShot-Time)/t.weapon.interval;
            t.nextShot=Time+fraction*w.interval;t.weapon=w;t.focusTarget=-1;
        }
        void Log(string kind,string source,int target,double amount){Events.Add(new BattleEvent {tick=Tick,kind=kind,source=source,target=target,amount=amount});}
        string NextRoad(string node)
        {
            var m=Mechanisms.FirstOrDefault(x=>x.slot.node==node);
            return m!=null?m.slot.exits[m.selected]:outgoing[node].Length>0?outgoing[node][0].id:null;
        }
        public double Remaining(EnemyState e)
        {
            double length=roadLengths[e.road]-e.distance;var n=Roads[e.road].to;
            for(int i=0;i<Nodes.Count&&n!=Spec.exit;i++){string id=NextRoad(n);if(id==null)return double.PositiveInfinity;length+=roadLengths[id];n=Roads[id].to;}
            return length;
        }
        public void Step()
        {
            if(Paused||Phase==BattlePhase.Won||Phase==BattlePhase.Lost)return;
            foreach(var m in Mechanisms)if(m.Moving)
            {
                if(m.waitingClear)
                {
                    bool occupied=Enemies.Any(e=>e.alive&&((Roads[e.road].to==m.slot.node&&roadLengths[e.road]-e.distance<.55-1e-8)||(Roads[e.road].from==m.slot.node&&e.distance<.65)));
                    if(!occupied){m.waitingClear=false;m.completes=Time+m.definition.animation;m.readyAt=m.completes+m.definition.cooldown;Log("switch_motion",m.slot.id,0,m.pending);}
                }
                else if(Time+1e-9>=m.completes){m.selected=m.pending;m.pending=-1;Log("switch_complete",m.slot.id,0,m.selected);}
            }
            if(Phase==BattlePhase.Preparing){Tick++;return;}
            while(birthIndex<births.Count&&births[birthIndex].Item1<=WaveTime+1e-9)
            {
                var d=enemyDefinitions[births[birthIndex++].Item2];var road=NextRoad(Spec.entry);
                var e=new EnemyState {id=nextEnemyId++,definition=d,hp=d.hp,road=road,position=Roads[road].points[0]};Enemies.Add(e);Log("spawn",d.id,e.id,d.hp);
            }
            foreach(var e in Enemies.Where(x=>x.alive))Move(e);
            if(Lives<=0){Phase=BattlePhase.Lost;Log("lost",Spec.id,0,Lives);return;}
            var pendingStatuses=new List<Action>();
            for(int i=0;i<Shots.Count;) { if(UpdateShot(Shots[i],pendingStatuses))Shots.RemoveAt(i);else i++; }
            foreach(var t in Towers)Fire(t,pendingStatuses);
            foreach(var status in pendingStatuses)status();
            Tick++;
            if(birthIndex==births.Count&&!Enemies.Any(e=>e.alive)&&Shots.Count==0)
            {Gold+=Spec.waves[Wave].reward;Log("wave_cleared",Spec.waves[Wave].id,0,Spec.waves[Wave].reward);Wave++;Phase=Wave==Spec.waves.Length?BattlePhase.Won:BattlePhase.Preparing;}
        }
        void Move(EnemyState e)
        {
            if(Time<e.stunUntil)return;
            double remaining=e.definition.speed*(1-(Time<e.slowUntil?e.slow:0))*Catalog.tickSeconds;
            for(int guard=0;guard<Nodes.Count&&remaining>0;guard++)
            {
                double length=roadLengths[e.road];
                var approaching=Mechanisms.FirstOrDefault(m=>m.slot.node==Roads[e.road].to&&m.Moving);
                double stop=length;
                if(approaching!=null&&e.distance<=length-.55+1e-8)stop=Math.Max(e.distance,length-.55);
                double step=Math.Min(stop-e.distance,remaining);e.distance+=step;remaining-=step;
                e.position=Geometry.Sample(Roads[e.road],e.distance);
                if(e.distance+1e-9<length)break;
                string node=Roads[e.road].to;
                if(node==Spec.exit){e.alive=false;Lives=Math.Max(0,Lives-e.definition.leak);Leaked++;Log("leak",e.definition.id,e.id,e.definition.leak);return;}
                var gate=Mechanisms.FirstOrDefault(m=>m.slot.node==node);
                if(gate!=null&&gate.Moving&&!gate.waitingClear) return;
                // Once entered, an edge is immutable for this enemy; a later switch never strands it.
                e.road=NextRoad(node);e.distance=0;Log("enter_road",e.road,e.id,0);
            }
        }
        public bool Visible(Point3 from,Point3 to)
        {
            foreach(var b in Spec.obstacles)if(Geometry.IntersectsBox(from,to,b))return false;
            // Decks block cross-layer fire. Same-layer rays run above their deck.
            foreach(var road in Spec.roads)for(int i=1;i<road.points.Length;i++)
            {
                var a=road.points[i-1];var b=road.points[i];
                var d=b-a;var side=new Point3(d.z,0,-d.x)*(road.width/(2*Math.Sqrt(d.x*d.x+d.z*d.z)));
                if(Geometry.IntersectsTriangle(from,to,a-side,a+side,b+side)||Geometry.IntersectsTriangle(from,to,a-side,b+side,b-side))return false;
            }
            return true;
        }
        Point3 Aim(EnemyState e){return e.position+new Point3(0,.15,0);}
        bool CanTarget(TowerState t,EnemyState e){return e.alive&&Point3.Distance(t.slot.position,Aim(e))<=t.weapon.range&&Visible(t.slot.position,Aim(e));}
        EnemyState Select(TowerState t)
        {
            if(t.weapon.focusAfter>0){var locked=Enemies.FirstOrDefault(e=>e.id==t.focusTarget&&CanTarget(t,e));if(locked!=null)return locked;}
            return Enemies.Where(e=>CanTarget(t,e)).OrderByDescending(e=>t.mode==TargetMode.Armor?e.definition.armor:t.mode==TargetMode.Support&&e.definition.support?1:0).ThenBy(e=>Remaining(e)).ThenBy(e=>e.id).FirstOrDefault();
        }
        void Fire(TowerState t,List<Action> statuses)
        {
            var target=Select(t);
            if(target==null){t.focusTarget=-1;return;}
            if(t.focusTarget!=target.id){t.focusTarget=target.id;t.focusSince=Time;}
            if(Time+1e-9<t.nextShot)return;
            var w=t.weapon;t.nextShot=Time+w.interval;t.shots++;Log("shot",t.slot.id,target.id,0);
            if(w.attack==AttackKind.Beam)
            {double damage=w.focusAfter>0&&Time-t.focusSince+1e-9>=w.focusAfter?w.focusedDamage:w.damage;Hit(t.slot.id,w,target,damage,statuses);return;}
            Shots.Add(new ShotState {id=nextShotId++,target=target.id,source=t.slot.id,weapon=w,position=t.slot.position,destination=Aim(target),road=target.road,distance=target.distance});
        }
        bool UpdateShot(ShotState s,List<Action> statuses)
        {
            var w=s.weapon;double step=w.projectileSpeed*Catalog.tickSeconds;
            if(w.attack==AttackKind.Rolling&&s.rollingOnRoad)
            {
                var edge=Roads[s.road];double start=s.distance;
                double end=Math.Min(Geometry.StraightEnd(edge,start),start+Math.Min(step,Math.Max(0,w.travelLength-s.travel)));
                foreach(var e in Enemies.Where(e=>e.alive&&e.road==s.road&&!s.hit.Contains(e.id)&&e.distance>=start-.2&&e.distance<=end+.2).OrderBy(e=>e.distance).ThenBy(e=>e.id).ToArray())
                {
                    if(w.stun>0){Area(s.source,w,Aim(e),statuses);return true;}
                    s.hit.Add(e.id);Hit(s.source,w,e,w.damage,statuses);if(s.hit.Count>=w.targets)return true;
                }
                s.travel+=end-start;s.distance=end;s.position=Geometry.Sample(edge,end)+new Point3(0,.15,0);
                // Rolling stays on the authored straight lane; it cannot turn corners or jump layers.
                return s.travel>=w.travelLength-1e-8||end>=Geometry.StraightEnd(edge,start)-1e-9;
            }
            if(w.attack==AttackKind.Direct)
            {
                var e=Enemies.FirstOrDefault(x=>x.id==s.target&&x.alive);if(e==null)return true;s.destination=Aim(e);
            }
            var delta=s.destination-s.position;
            var next=delta.Length<=step?s.destination:s.position+delta*(step/delta.Length);
            if(!Visible(s.position,next))return true;
            s.position=next;if(delta.Length>step)return false;
            if(w.attack==AttackKind.Blast){Area(s.source,w,s.destination,statuses);return true;}
            if(w.attack==AttackKind.Direct){var e=Enemies.FirstOrDefault(x=>x.id==s.target&&x.alive);if(e!=null)Hit(s.source,w,e,w.damage,statuses);return true;}
            s.rollingOnRoad=true;s.position=Geometry.Sample(Roads[s.road],s.distance)+new Point3(0,.15,0);return false;
        }
        void Area(string source,WeaponDefinition w,Point3 center,List<Action> statuses)
        {
            var targets=Enemies.Where(e=>e.alive&&Point3.Distance(Aim(e),center)<=w.radius&&Visible(center,Aim(e))).OrderBy(e=>Point3.Distance(Aim(e),center)).ThenBy(e=>e.id).Take(w.targets).ToArray();
            foreach(var e in targets)Hit(source,w,e,w.damage,statuses);
        }
        public static double Damage(double raw,double armor,double corrosion,double ignore){return raw*(1-Math.Max(0,armor-corrosion)*(1-ignore));}
        void Hit(string source,WeaponDefinition w,EnemyState e,double raw,List<Action> statuses)
        {
            if(!e.alive)return;double damage=Damage(raw,e.definition.armor,Time<e.corrosionUntil?e.corrosion:0,w.armorIgnore);double actual=Math.Min(e.hp,damage);e.hp-=damage;
            var tower=Towers.First(t=>t.slot.id==source);tower.damage+=actual;Log("damage",source,e.id,actual);
            if(e.hp<=1e-8){e.alive=false;Gold+=e.definition.bounty;Killed++;tower.kills++;Log("kill",source,e.id,e.definition.bounty);return;}
            statuses.Add(()=>
            {
                if(!e.alive)return;
                if(w.slow>0){if(Time>=e.slowUntil||w.slow>=e.slow){e.slow=Math.Min(Catalog.maxSlow,w.slow);e.slowUntil=Time+w.slowDuration;}}
                if(w.corrosion>0){if(Time>=e.corrosionUntil||w.corrosion>=e.corrosion){e.corrosion=w.corrosion;e.corrosionUntil=Time+w.corrosionDuration;}}
                if(w.stun>0&&Time>=e.stunProtectedUntil)
                {
                    e.stunHistory.RemoveAll(h=>h.Item2<=Time-10);
                    double used=e.stunHistory.Sum(h=>Math.Max(0,h.Item2-Math.Max(h.Item1,Time-10)));double duration=Math.Min(w.stun,Math.Max(0,1.2-used));
                    if(duration>0){e.stunUntil=Time+duration;e.stunProtectedUntil=e.stunUntil+3;e.stunHistory.Add(Tuple.Create(Time,e.stunUntil));}
                }
            });
        }
        public string ResultHash()
        {return ProductionJson.Hash(new {phase=Phase,wave=Wave,gold=Gold,lives=Lives,tick=Tick,events=Events});}
    }
}
