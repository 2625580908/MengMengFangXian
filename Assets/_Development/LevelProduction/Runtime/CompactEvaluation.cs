using System;
using System.Linq;
using System.Collections.Generic;

namespace CuteDefense.Production.Compact
{
    public sealed class CompactPolicy
    {
        public string name; public double returnAt = 3.8, reaction = 0, cadence = 4;
        double nextDecision, lastRotorTick=-1; readonly Random random;
        public CompactPolicy(string name,int seed=1){this.name=name;random=new Random(seed);}
        public void Apply(CompactBattle b)
        {
            if(b.Phase==CompactPhase.Won||b.Phase==CompactPhase.Lost)return;
            if(b.Phase==CompactPhase.Preparing)
            {
                int preferred=name=="fixed_B"||name=="B_return"?1:0;
                if(name=="adaptive"||name=="early"||name=="late"){string enemy=b.Rules.waves[b.Wave].groups.OrderBy(g=>g.at).First().enemy;preferred=enemy=="heavy"||enemy=="swarm"?1:0;}
                if(name!="idle"&&b.Mechanisms[0].selected!=preferred)b.Switch(0);b.StartWave();nextDecision=b.Time+reaction;return;
            }
            if(b.Time+1e-8<nextDecision)return;nextDecision=b.Time+.1;
            if(name=="periodic"||name=="spam")
            {
                nextDecision=b.Time+(name=="spam"?.1:cadence);b.Switch(0);b.Switch(1);return;
            }
            if(name=="random"){nextDecision=b.Time+1+random.NextDouble()*2;if(random.NextDouble()<.6)b.Switch(0);else b.Switch(1);return;}
            if(name=="adaptive"||name=="early"||name=="late")
            {
                var front=b.Enemies.Where(e=>e.alive&&e.stage==0).OrderByDescending(e=>e.distance).FirstOrDefault();
                if(front!=null&&-b.Rules.entry.x-front.distance<=front.speed*(2.2+reaction))
                {
                    int desired=front.definition.id=="heavy"||front.definition.id=="swarm"?1:0;var m=b.Mechanisms[0];
                    if(desired!=m.selected&&!m.moving&&b.Time>=m.readyAt){b.Switch(0);nextDecision=b.Time+.1+reaction;}
                }
            }
            if(name=="B_return"||name=="adaptive"||name=="early"||name=="late")
            {
                var m=b.Mechanisms[1];if(m.moving||b.Time<m.readyAt)return;
                double threshold=name=="early"?1:name=="late"?4.15:returnAt;
                var e=b.Enemies.Where(x=>x.alive&&x.stage==4&&x.hp>30&&(name=="B_return"||x.definition.id=="heavy")).OrderByDescending(x=>x.distance).FirstOrDefault();
                if(e!=null&&e.distance>=threshold&&b.Tick!=lastRotorTick){b.Switch(1);lastRotorTick=b.Tick;}
            }
        }
    }
    [Serializable] public sealed class CompactRun
    {
        public string strategy, phase, hash;public int seed,wins,perfect,lives,killed,leaked,switches;
        public double seconds,hpScale,speedScale,gapScale;public double[] damage;public int[] shots;
        public int routeA,routeB,beamHigh,carried;public double averageExposure,maxExposure;
        public object[] waves;public CompactInput[] commands;
    }
    public static class CompactEvaluation
    {
        public static CompactBattle Run(CompactRules rules,string strategy,int seed=0,double perturb=0,double reaction=0,double returnAt=3.8,bool capture=false)
        {
            var random=new Random(seed);var b=new CompactBattle(rules){CaptureEvents=capture};
            b.HpScale=1+(random.NextDouble()*2-1)*perturb;b.SpeedScale=1+(random.NextDouble()*2-1)*perturb;b.GapScale=1+(random.NextDouble()*2-1)*perturb;
            var policy=new CompactPolicy(strategy,seed){reaction=reaction,returnAt=returnAt};
            while(b.Time<900&&b.Phase!=CompactPhase.Won&&b.Phase!=CompactPhase.Lost){policy.Apply(b);b.Step();}
            return b;
        }
        public static CompactRun Summarize(CompactBattle b,string strategy,int seed)
        {
            return new CompactRun{strategy=strategy,seed=seed,phase=b.Phase.ToString(),hash=b.ResultHash(),wins=b.Phase==CompactPhase.Won?1:0,perfect=b.Phase==CompactPhase.Won&&b.Leaked==0?1:0,lives=b.Lives,killed=b.Killed,leaked=b.Leaked,seconds=b.Time,damage=b.Damage,shots=b.Shots,switches=b.Mechanisms.Sum(m=>m.switches),hpScale=b.HpScale,speedScale=b.SpeedScale,gapScale=b.GapScale,routeA=b.Enemies.Count(e=>e.route=="A"),routeB=b.Enemies.Count(e=>e.route=="B"),beamHigh=b.Enemies.Count(e=>e.reachedHigh),carried=b.Enemies.Sum(e=>e.carries),averageExposure=b.Enemies.Where(e=>e.totalExposure>0).Select(e=>e.totalExposure).DefaultIfEmpty().Average(),maxExposure=b.Enemies.Select(e=>e.maxExposure).DefaultIfEmpty().Max(),commands=b.Inputs.ToArray(),waves=Enumerable.Range(0,b.Rules.waves.Length).Select(w=>(object)new{wave=w+1,spawned=b.Enemies.Count(e=>e.wave==w),killed=b.Enemies.Count(e=>e.wave==w&&e.ending=="kill"),leaked=b.Enemies.Count(e=>e.wave==w&&e.ending=="leak"),routeA=b.Enemies.Count(e=>e.wave==w&&e.route=="A"),routeB=b.Enemies.Count(e=>e.wave==w&&e.route=="B")}).ToArray()};
        }
        static void Check(bool valid,string message,List<string> checks){if(!valid)throw new Exception("COMPACT CHECK FAILED: "+message);checks.Add(message);}
        public static string[] CheckRules(CompactRules r)
        {
            var checks=new List<string>();
            Check(Math.Abs(CompactBattle.RollLength(new[]{new Point3(0,0,0),new Point3(0,0,12)},r.rollBudget,r.descentBonus)-4)<1e-6,"Flat rolling distance = 4",checks);
            Check(Math.Abs(CompactBattle.RollLength(r.stonePath,r.rollBudget,r.descentBonus)-8)<1e-6,"Actual downhill rolling distance = 8",checks);
            Check(CompactBattle.RollLength(new[]{new Point3(0,0,0),new Point3(0,2,4)},r.rollBudget,r.descentBonus)==0,"Uphill launch disallowed",checks);
            Check(Math.Abs(CompactBattle.RollLength(new[]{new Point3(0,0,0),new Point3(0,0,2),new Point3(3,0,2)},r.rollBudget,r.descentBonus)-2)<1e-6,"Rolling stops at right angle",checks);
            var b=new CompactBattle(r);Check(b.BeamDps(0)<b.BeamDps(2)&&b.BeamDps(2)<b.BeamDps(5),"Beam damage grows per exposure stage",checks);
            Check(b.InBeam(new Point3(4.3,1,-9.725))&&!b.InBeam(new Point3(4.3,3,-9.725)),"Beam does not hit another height layer",checks);
            foreach(int route in new[]{0,1})
            {
                var rr=ProductionJson.Clone(r);rr.waves=new[]{new CompactWave{name="path",groups=new[]{new CompactGroup{enemy="heavy",count=1,gap=1}}}};rr.lives=100;
                b=new CompactBattle(rr){DamageEnabled=false};if(route==1)b.Switch(0);b.StartWave();
                double jump=0;while(b.Time<150&&b.Phase==CompactPhase.Running){b.Step();foreach(var e in b.Enemies)if(e.age>r.tick*2)jump=Math.Max(jump,Point3.Distance(e.previous,e.position));}
                Check(b.Leaked==1&&jump<.05,"Route "+route+" completes without movement jumps",checks);
            }
            var test=ProductionJson.Clone(r);test.waves=new[]{new CompactWave{name="carrier",groups=new[]{new CompactGroup{enemy="heavy",count=1,gap=1}}}};test.lives=100;
            b=new CompactBattle(test){DamageEnabled=false};b.Switch(0);b.StartWave();while(!b.Enemies.Any(e=>e.stage==4&&e.distance>3.4))b.Step();
            var rider=b.Enemies.First();var before=rider.position;Check(b.Switch(1)&&!b.Switch(1),"Repeated click rejected during rotation",checks);double maxJump=0;
            while(b.Mechanisms[1].moving){var p=rider.position;b.Step();maxJump=Math.Max(maxJump,Point3.Distance(p,rider.position));}
            Check(rider.position.x<before.x-2&&maxJump<.3,"Late rotor switch carries enemy backward continuously",checks);
            Check(!b.Switch(1),"Rotor cooldown prevents immediate reverse",checks);
            Check(rider.exposure>1,"Short rotation interruption preserves accumulated exposure",checks);
            b.Paused=true;long tick=b.Tick;b.Step();Check(b.Tick==tick&&!b.Switch(0),"Pause freezes clock and rejects mechanism actions",checks);
            b.Paused=false;while(b.Time<200&&b.Phase==CompactPhase.Running)b.Step();Check(b.Leaked==1,"Carried enemy resumes valid exit route",checks);
            Check(rider.exposure==0,"Exposure resets after leaving beam beyond grace period",checks);
            b=new CompactBattle(test){DamageEnabled=false};b.StartWave();while(!b.Enemies.Any(e=>e.stage==1&&e.distance>2))b.Step();
            Check(b.Switch(0),"Occupied selector accepts carry operation",checks);while(b.Time<200&&b.Phase==CompactPhase.Running)b.Step();
            Check(b.Enemies[0].route=="B"&&b.Leaked==1,"Selector occupant exits newly connected branch",checks);
            var swarm=ProductionJson.Clone(r);swarm.waves=new[]{r.waves[2]};b=Run(swarm,"fixed_A",capture:true);
            Check(b.Events.Where(e=>e.kind=="stone_hit").GroupBy(e=>e.amount).All(g=>g.Count()<=r.stoneTargets),"Rolling penetration target cap enforced",checks);
            b=Run(swarm,"fixed_B",capture:true);Check(b.Events.Any(e=>e.kind=="blast"&&e.amount>=2),"Dense formation receives real multi-target explosions",checks);
            return checks.ToArray();
        }
        public static void Replay(CompactRules rules,CompactRun recording)
        {
            var b=new CompactBattle(rules){HpScale=recording.hpScale,SpeedScale=recording.speedScale,GapScale=recording.gapScale};int cursor=0;
            while(b.Time<900&&b.Phase!=CompactPhase.Won&&b.Phase!=CompactPhase.Lost)
            {while(cursor<recording.commands.Length&&recording.commands[cursor].tick==b.Tick){var c=recording.commands[cursor++];bool accepted=c.action=="wave"?b.StartWave():b.Switch(c.value);if(accepted!=c.accepted)throw new Exception("Replay acceptance mismatch");}b.Step();}
            if(b.ResultHash()!=recording.hash)throw new Exception("Replay result mismatch");
        }
    }
}
