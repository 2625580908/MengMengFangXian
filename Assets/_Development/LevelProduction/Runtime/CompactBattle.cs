using System;
using System.Collections.Generic;
using System.Linq;

namespace CuteDefense.Production.Compact
{
    [Serializable] public sealed class CompactEnemyDefinition
    {
        public string id, name, visual; public double hp, speed, armor; public int leak = 1;
    }
    [Serializable] public sealed class CompactGroup
    {
        public string enemy; public int count; public double at, gap;
    }
    [Serializable] public sealed class CompactWave
    {
        public string name, purpose; public CompactGroup[] groups;
    }
    [Serializable] public sealed class CompactRules
    {
        public string version = "compact-0.1";
        public double tick = .025; public int lives = 10;
        public double crocDamage = 28, crocInterval = .9, crocRange = 4.8;
        public double octopusDamage = 30, octopusInterval = 2.2, octopusRange = 2.8, blastRadius = 1.25;
        public double chickenDamage = 75, chickenInterval = 1.6, stoneSpeed = 6, rollBudget = 4, descentBonus = 2;
        public int stoneTargets = 3;
        public double beamLow = 6, beamMid = 14, beamHigh = 26, beamFirst = 1.5, beamSecond = 3.5, beamGrace = .9, beamHalfWidth = .35;
        public double selectorMotion = .65, selectorCooldown = 1.6, rotorMotion = .8, rotorCooldown = 12;
        public Point3 entry = new Point3(-5.625, 3, 0);
        public Point3 gateCroc = new Point3(1.4, 3, 1.55), endCroc = new Point3(10.4, 1, -5.5), octopus = new Point3(1.7, 2, -5.8);
        public Point3[] pathA = { new Point3(3.6,3,0),new Point3(8.65,3,0),new Point3(8.65,3,-.625),new Point3(8.65,1,-4.625),new Point3(8.65,1,-7.975),new Point3(10.65,1,-7.975) };
        public Point3[] pathB = { new Point3(0,3,-3.6),new Point3(0,3,-5.1),new Point3(0,1,-9.1),new Point3(0,1,-9.725),new Point3(2.155,1,-9.725) };
        public Point3[] exitB = { new Point3(6.495,1,-9.725),new Point3(8.65,1,-9.725),new Point3(8.65,1,-7.975),new Point3(10.65,1,-7.975) };
        public Point3[] stonePath = {new Point3(8.65,3,0),new Point3(8.65,3,-.625),new Point3(8.65,1,-4.625),new Point3(8.65,1,-7.975)};
        public CompactEnemyDefinition[] enemies; public CompactWave[] waves;
        public static CompactRules Create()
        {
            return new CompactRules { enemies = new[]{
                new CompactEnemyDefinition{id="standard",name="普通兵",visual="EnemyGI",hp=200,speed=1},
                new CompactEnemyDefinition{id="fast",name="快跑兵",visual="EnemyMinion",hp=172,speed=1.8},
                new CompactEnemyDefinition{id="heavy",name="重装兵",visual="EnemyArmor",hp=680,speed=.65,armor=.55,leak=2},
                new CompactEnemyDefinition{id="swarm",name="集群小兵",visual="EnemyMinion",hp=120,speed=1.1}
            }, waves = new[]{
                Wave("01 · 看懂分路","比较两路基础输出", G("standard",8,0,1.8)),
                Wave("02 · 快跑队","短照射与单体争抢",G("fast",12,0,.9)),
                Wave("03 · 密集小队","范围攻击需要真实编队",G("swarm",20,0,.4)),
                Wave("04 · 重装来袭","持续增伤与中心桥回送",G("heavy",3,0,13)),
                Wave("05 · 先快后重","观察入口编队后切换方向",G("fast",8,0,.9),G("heavy",2,12,13)),
                Wave("06 · 两批小队","两类敌人要求不同路线",G("swarm",14,0,.4),G("fast",8,12,.85)),
                Wave("07 · 综合防守","同时照看入口与回送时机",G("heavy",2,0,13),G("swarm",12,21,.4),G("fast",8,33,1.1))
            }};
        }
        static CompactGroup G(string e,int n,double t,double g){return new CompactGroup{enemy=e,count=n,at=t,gap=g};}
        static CompactWave Wave(string n,string p,params CompactGroup[] g){return new CompactWave{name=n,purpose=p,groups=g};}
    }
    public enum CompactPhase { Preparing, Running, Won, Lost }
    public sealed class CompactEnemy
    {
        public int id, wave, stage; // entry, selector deck, A, B approach, rotor deck, B exit
        public CompactEnemyDefinition definition; public Point3 position, previous;
        public double distance, hp, maxHp, speed, exposure, offBeam, totalExposure, maxExposure, age, uncovered;
        public bool alive = true, reachedHigh; public string route, ending; public int carries;
    }
    public sealed class CompactMechanism
    {
        public int selected; public bool moving; public double started, readyAt; public int switches, rejected;
    }
    [Serializable] public sealed class CompactInput
    { public long tick; public string action; public int value; public bool accepted; public string reason; }
    [Serializable] public sealed class CompactEvent
    { public double time; public string kind, source; public int target, wave; public double amount; public Point3 position; }
    public sealed class CompactProjectile
    {
        public int id, source; public bool stone; public double distance, travel, duration, elapsed; public Point3 start, position, destination;
        public readonly HashSet<int> hits = new HashSet<int>();
    }
    // This simulation is the only authority for both the Unity view and automated evaluation.
    // Moving decks carry occupants; no parallel ghost path survives a switch.
    public sealed class CompactBattle
    {
        public readonly CompactRules Rules;
        public readonly List<CompactEnemy> Enemies = new List<CompactEnemy>();
        public readonly List<CompactProjectile> Projectiles = new List<CompactProjectile>();
        public readonly List<CompactInput> Inputs = new List<CompactInput>();
        public readonly List<CompactEvent> Events = new List<CompactEvent>();
        public readonly CompactMechanism[] Mechanisms = {new CompactMechanism(),new CompactMechanism()};
        public readonly double[] Damage = new double[5]; // C1, C2, H1, O1, paired beam
        public readonly int[] Shots = new int[5];
        public CompactPhase Phase {get;private set;} public int Wave {get;private set;}
        public long Tick {get;private set;} public double Time {get{return Tick*Rules.tick;}}
        public int Lives {get;private set;} public int Killed {get;private set;} public int Leaked {get;private set;}
        public bool Paused; public bool DamageEnabled = true; public bool CaptureEvents = true;
        public double HpScale=1, SpeedScale=1, GapScale=1;
        readonly double[] nextShot = new double[4];
        List<Tuple<double,string>> births; int birthIndex, nextId, nextProjectile; double waveStart;
        public string LastNotice = "选择路线，开始第一波。";
        public CompactBattle(CompactRules rules) { Rules=ProductionJson.Clone(rules);Lives=Rules.lives; Phase=CompactPhase.Preparing; }
        public static double Length(Point3[] p){double l=0;for(int i=1;i<p.Length;i++)l+=Point3.Distance(p[i-1],p[i]);return l;}
        public static Point3 Sample(Point3[] p,double d)
        {for(int i=1;i<p.Length;i++){double l=Point3.Distance(p[i-1],p[i]);if(d<=l)return p[i-1]+(p[i]-p[i-1])*(Math.Max(0,d)/l);d-=l;}return p[p.Length-1];}
        public static Point3 Turn(Point3 p,Point3 pivot,double degrees)
        {double a=degrees*Math.PI/180;var d=p-pivot;return pivot+new Point3(d.x*Math.Cos(a)+d.z*Math.Sin(a),d.y,-d.x*Math.Sin(a)+d.z*Math.Cos(a));}
        public double MotionProgress(int i){return Mechanisms[i].moving?Math.Min(1,(Time-Mechanisms[i].started)/(i==0?Rules.selectorMotion:Rules.rotorMotion)):0;}
        public double Angle(int i) {var m=Mechanisms[i];return i==0?(m.selected==0?90*MotionProgress(i):90*(1-MotionProgress(i))):180*(m.selected+MotionProgress(i));}
        public bool StartWave()
        {
            if(Phase!=CompactPhase.Preparing||Paused)return false;
            births=new List<Tuple<double,string>>();
            foreach(var g in Rules.waves[Wave].groups)for(int j=0;j<g.count;j++)births.Add(Tuple.Create(g.at+j*g.gap*GapScale,g.enemy));
            births=births.OrderBy(b=>b.Item1).ToList();birthIndex=0;waveStart=Time;Phase=CompactPhase.Running;
            LastNotice="本波："+Rules.waves[Wave].purpose;Inputs.Add(new CompactInput{tick=Tick,action="wave",value=Wave,accepted=true});Log("wave_start",Rules.waves[Wave].name);return true;
        }
        public bool Switch(int i)
        {
            if(i<0||i>1)return false;var m=Mechanisms[i];string reason=null;
            if(Phase==CompactPhase.Won||Phase==CompactPhase.Lost)reason="本局已经结束";
            else if(Paused)reason="请先继续游戏";
            else if(m.moving)reason="机关正在运动";
            else if(Time+1e-8<m.readyAt)reason="机关尚未冷却";
            Inputs.Add(new CompactInput{tick=Tick,action="switch",value=i,accepted=reason==null,reason=reason});
            if(reason!=null){m.rejected++;LastNotice=reason;return false;}
            if(Phase==CompactPhase.Preparing){m.selected=1-m.selected;LastNotice="已调整初始方向";return true;}
            m.moving=true;m.started=Time;m.readyAt=Time+(i==0?Rules.selectorMotion+Rules.selectorCooldown:Rules.rotorMotion+Rules.rotorCooldown);m.switches++;
            if(i==1)foreach(var e in Enemies.Where(e=>e.alive&&e.stage==4))e.carries++;
            LastNotice=i==0?"单端桥转向：桥上敌人随桥移动":"中心桥旋转：后半段敌人回送，前半段敌人会被送近出口";Log("switch",i==0?"M01":"M02");return true;
        }
        void Log(string kind,string source,int target=0,double amount=0,Point3 position=default(Point3))
        {if(CaptureEvents)Events.Add(new CompactEvent{time=Time,kind=kind,source=source,target=target,amount=amount,wave=Wave,position=position});}
        public Point3 Position(CompactEnemy e)
        {
            if(e.stage==0)return Rules.entry+new Point3(e.distance,0,0);
            if(e.stage==1)return Turn(new Point3(e.distance,3,0),new Point3(0,3,0),Angle(0));
            if(e.stage==2)return Sample(Rules.pathA,e.distance);
            if(e.stage==3)return Sample(Rules.pathB,e.distance);
            if(e.stage==4)return Turn(new Point3(2.155+e.distance,1,-9.725),new Point3(4.325,1,-9.725),180*MotionProgress(1));
            return Sample(Rules.exitB,e.distance);
        }
        double StageLength(int s){return s==0?-Rules.entry.x:s==1?3.6:s==2?Length(Rules.pathA):s==3?Length(Rules.pathB):s==4?4.34:Length(Rules.exitB);}
        public double Remaining(CompactEnemy e)
        {
            double d=StageLength(e.stage)-e.distance;
            if(e.stage==0)d+=3.6+(Mechanisms[0].selected==0?Length(Rules.pathA):Length(Rules.pathB)+4.34+Length(Rules.exitB));
            if(e.stage==1)d+=Mechanisms[0].selected==0?Length(Rules.pathA):Length(Rules.pathB)+4.34+Length(Rules.exitB);
            if(e.stage==3)d+=4.34+Length(Rules.exitB);if(e.stage==4)d+=Length(Rules.exitB);return d;
        }
        void Move(CompactEnemy e)
        {
            e.previous=e.position;e.age+=Rules.tick;
            if((e.stage==1&&Mechanisms[0].moving)||(e.stage==4&&Mechanisms[1].moving)){e.position=Position(e);return;}
            double budget=e.speed*Rules.tick;
            for(int guard=0;guard<8&&budget>1e-10;guard++)
            {
                double len=StageLength(e.stage);bool waiting=(e.stage==0&&Mechanisms[0].moving)||(e.stage==3&&Mechanisms[1].moving);
                double stop=waiting?Math.Max(e.distance,len-.22):len;double step=Math.Min(budget,stop-e.distance);e.distance+=step;budget-=step;e.position=Position(e);
                if(e.distance<len-1e-9)return;
                if(waiting)return;
                if(e.stage==2||e.stage==5){e.alive=false;e.ending="leak";Leaked++;Lives=Math.Max(0,Lives-e.definition.leak);Log("leak",e.definition.id,e.id,e.hp,e.position);return;}
                if(e.stage==0)e.stage=1;
                else if(e.stage==1){e.stage=Mechanisms[0].selected==0?2:3;e.route=e.stage==2?"A":"B";Log("route",e.route,e.id);}
                else if(e.stage==3)e.stage=4;else e.stage=5;
                e.distance=0;e.position=Position(e);
            }
        }
        public bool InBeam(Point3 p){return p.x>=-1.5&&p.x<=10.15&&Math.Abs(p.y-1)<.15&&Math.Abs(p.z+9.725)<=Rules.beamHalfWidth;}
        public double BeamDps(double t){return t<Rules.beamFirst?Rules.beamLow:t<Rules.beamSecond?Rules.beamMid:Rules.beamHigh;}
        public static double RollLength(Point3[] path,double budget,double descentBonus)
        {
            double distance=0;Point3? direction=null;
            for(int i=1;i<path.Length;i++){var d=path[i]-path[i-1];if(d.y>1e-6)break;var horizontal=new Point3(d.x,0,d.z);double h=horizontal.Length;if(h<1e-6)break;horizontal=horizontal*(1/h);if(direction.HasValue&&Point3.Dot(direction.Value,horizontal)<.999)break;direction=horizontal;double l=d.Length;double cost=1+descentBonus*d.y/l;double travel=cost>0?Math.Min(l,budget/cost):l;distance+=travel;budget-=travel*cost;if(travel<l-1e-6||budget<=1e-6)break;}return distance;
        }
        void Hit(int source,CompactEnemy e,double amount)
        {
            if(!e.alive)return;double actual=Math.Min(e.hp,amount*(source==4?1:1-e.definition.armor));e.hp-=actual;Damage[source]+=actual;Log("damage",new[]{"C1","C2","H1","O1","P1+P2"}[source],e.id,actual,e.position);
            if(e.hp<=1e-7){e.alive=false;e.ending="kill";Killed++;Log("kill",source.ToString(),e.id,0,e.position);}
        }
        public void Step()
        {
            if(Paused||Phase==CompactPhase.Won||Phase==CompactPhase.Lost)return;
            for(int i=0;i<2;i++){var m=Mechanisms[i];if(m.moving&&Time-m.started+1e-8>=(i==0?Rules.selectorMotion:Rules.rotorMotion)){if(i==1)foreach(var e in Enemies.Where(e=>e.alive&&e.stage==4))e.distance=4.34-e.distance;m.moving=false;m.selected=1-m.selected;Log("dock",i==0?"M01":"M02");}}
            if(Phase==CompactPhase.Preparing){Tick++;return;}
            while(birthIndex<births.Count&&births[birthIndex].Item1<=Time-waveStart+1e-8){string key=births[birthIndex++].Item2;var d=Rules.enemies.First(def=>def.id==key);var e=new CompactEnemy{id=++nextId,definition=d,wave=Wave,hp=d.hp*HpScale,maxHp=d.hp*HpScale,speed=d.speed*SpeedScale,position=Rules.entry};Enemies.Add(e);Log("spawn",d.id,e.id,e.hp,e.position);}
            foreach(var e in Enemies.Where(e=>e.alive))Move(e);
            foreach(var e in Enemies.Where(e=>e.alive))
            {
                bool beam=InBeam(e.position);
                if(beam){e.exposure+=Rules.tick;e.offBeam=0;e.totalExposure+=Rules.tick;e.maxExposure=Math.Max(e.maxExposure,e.exposure);if(e.exposure>=Rules.beamSecond)e.reachedHigh=true;if(DamageEnabled)Hit(4,e,BeamDps(e.exposure)*Rules.tick);}
                else{e.offBeam+=Rules.tick;if(e.offBeam>Rules.beamGrace)e.exposure=0;}
                if(!beam&&Point3.Distance(e.position,Rules.gateCroc)>Rules.crocRange&&Point3.Distance(e.position,Rules.endCroc)>Rules.crocRange&&Point3.Distance(e.position,Rules.octopus)>Rules.octopusRange&&!(Math.Abs(e.position.x-8.65)<.4&&e.position.z<0&&e.position.z>-7.528))e.uncovered+=Rules.tick;
            }
            if(DamageEnabled){UpdateProjectiles();Fire();}
            Tick++;
            if(Lives<=0){Phase=CompactPhase.Lost;Log("lost","base");return;}
            if(birthIndex==births.Count&&!Enemies.Any(e=>e.alive)&&Projectiles.Count==0&&!Mechanisms.Any(m=>m.moving)){Log("wave_end",Rules.waves[Wave].name);Wave++;Phase=Wave==Rules.waves.Length?CompactPhase.Won:CompactPhase.Preparing;}
        }
        void Fire()
        {
            for(int i=0;i<4;i++)
            {
                if(Time+1e-9<nextShot[i])continue;
                var origin=i==0?Rules.gateCroc:i==1?Rules.endCroc:i==3?Rules.octopus:Rules.stonePath[0];
                double range=i==3?Rules.octopusRange:Rules.crocRange;
                var candidates=Enemies.Where(e=>e.alive&&(i==2?(e.stage==2&&Math.Abs(e.position.x-8.65)<.35&&e.position.z<=0&&e.position.z>=-7.528):Point3.Distance(origin,e.position)<=range)).OrderBy(Remaining).ThenBy(e=>e.id);
                var target=candidates.FirstOrDefault();if(target==null)continue;
                Shots[i]++;nextShot[i]=Time+(i==2?Rules.chickenInterval:i==3?Rules.octopusInterval:Rules.crocInterval);
                Log("shot",i.ToString(),target.id,0,target.position);
                if(i<2)Hit(i,target,Rules.crocDamage);
                else if(i==2)Projectiles.Add(new CompactProjectile{id=++nextProjectile,source=2,stone=true,position=origin,travel=RollLength(Rules.stonePath,Rules.rollBudget,Rules.descentBonus)});
                else Projectiles.Add(new CompactProjectile{id=++nextProjectile,source=3,start=origin,position=origin,destination=target.position,duration=.45});
            }
        }
        static double SegmentDistance(Point3 p,Point3 a,Point3 b){var d=b-a;double v=Point3.Dot(d,d);double t=v<1e-12?0:Math.Max(0,Math.Min(1,Point3.Dot(p-a,d)/v));return Point3.Distance(p,a+d*t);}
        void UpdateProjectiles()
        {
            for(int i=Projectiles.Count-1;i>=0;i--)
            {
                var s=Projectiles[i];if(s.stone){var old=s.position;s.distance=Math.Min(s.travel,s.distance+Rules.stoneSpeed*Rules.tick);s.position=Sample(Rules.stonePath,s.distance);foreach(var e in Enemies.Where(e=>e.alive&&!s.hits.Contains(e.id)&&SegmentDistance(e.position,old,s.position)<.32).OrderBy(e=>Point3.Distance(old,e.position)).ToArray()){if(s.hits.Count>=Rules.stoneTargets)break;s.hits.Add(e.id);Hit(2,e,Rules.chickenDamage);Log("stone_hit","H1",e.id,s.id,e.position);}if(s.distance>=s.travel-1e-8||s.hits.Count>=Rules.stoneTargets)Projectiles.RemoveAt(i);}
                else{s.elapsed+=Rules.tick;double t=Math.Min(1,s.elapsed/s.duration);s.position=s.start+(s.destination-s.start)*t+new Point3(0,1.2*4*t*(1-t),0);if(t>=1){int hits=0;foreach(var e in Enemies.Where(e=>e.alive&&Point3.Distance(e.position,s.destination)<=Rules.blastRadius).ToArray()){Hit(3,e,Rules.octopusDamage);hits++;}Log("blast","O1",0,hits,s.destination);Projectiles.RemoveAt(i);}}
            }
        }
        public string ResultHash(){return ProductionJson.Hash(new{Tick,Wave,Lives,Killed,Leaked,Phase,Damage,Enemies=Enemies.Select(e=>new{e.id,e.hp,e.position,e.ending,e.route,e.exposure,e.carries}).ToArray()});}
    }
}
