using System;
using System.Collections.Generic;
using System.Linq;

namespace CuteDefense.Production
{
    public static class FoundationChecks
    {
        static void Assert(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
        static void Near(double value,double expected,string message){Assert(Math.Abs(value-expected)<1e-7,message+": "+value);}
        static void Reject(Action action,string message){bool failed=false;try{action();}catch(ArgumentException){failed=true;}catch(Newtonsoft.Json.JsonException){failed=true;}Assert(failed,message);}
        public static List<string> Run()
        {
            var passed=new List<string>();var c=CatalogFactory.Create();var s=CandidateGenerator.Micro(c);
            ProductionValidator.Level(s,c,false).ThrowIfInvalid();
            Reject(()=>ProductionValidator.Level(s,c,true).ThrowIfInvalid(),"Unverified capability admitted");passed.Add("capability readiness gate");
            Reject(()=>ProductionJson.Read<LevelSpec>("{\"unknown\":1}"),"Unknown JSON member admitted");
            Reject(()=>ProductionJson.Read<LevelSpec>("{\"id\":\"a\",\"id\":\"b\"}"),"Duplicate JSON admitted");
            Reject(()=>ProductionJson.Read<LevelSpec>("{\"bounds\":{\"x\":NaN}}"),"NaN admitted");passed.Add("strict JSON and duplicate/nonfinite rejection");
            var bad=ProductionJson.Clone(s);bad.towers[0].upgrades=new[]{"T02-A"};Reject(()=>ProductionValidator.Level(bad,c,false).ThrowIfInvalid(),"Cross-family upgrade admitted");
            bad=ProductionJson.Clone(s);bad.unlockedWeapons=new string[0];Reject(()=>ProductionValidator.Level(bad,c,false).ThrowIfInvalid(),"Locked upgrade admitted");
            bad=ProductionJson.Clone(s);bad.rulesVersion="unknown";Reject(()=>ProductionValidator.Level(bad,c,false).ThrowIfInvalid(),"Wrong version admitted");passed.Add("family unlock and version validation");
            bad=ProductionJson.Clone(s);bad.roads[0].points[0]=new Point3(1,0,-2);Reject(()=>ProductionValidator.Level(bad,c,false).ThrowIfInvalid(),"Detached road admitted");
            bad=ProductionJson.Clone(s);bad.waves[0].groups[0].count=-1;Reject(()=>ProductionValidator.Level(bad,c,false).ThrowIfInvalid(),"Negative spawn admitted");passed.Add("geometry and spawn rejection");
            Near(Battle.Damage(60,.4,0,.75),54,"Armor ignore");Near(Battle.Damage(24,.4,.2,.5),21.6,"Corrosion order");passed.Add("independent armor arithmetic");
            var a=new Battle(s,c,false);var b=new Battle(s,c,false);
            a.Submit(new BattleCommand{kind=CommandKind.StartWave});b.Submit(new BattleCommand{kind=CommandKind.StartWave});
            for(int i=0;i<2000;i++){a.Step();b.Step();}
            Assert(a.Phase==BattlePhase.Won&&a.Killed==1&&a.Gold==211&&a.Lives==20,"Single-target outcome/reward");
            Assert(a.ResultHash()==b.ResultHash(),"Replay mismatch");passed.Add("reproducible single-target victory and reward");
            a=new Battle(s,c,false);a.Submit(new BattleCommand{kind=CommandKind.StartWave});a.Step();
            long tick=a.Tick;var pos=a.Enemies[0].position;a.Submit(new BattleCommand{kind=CommandKind.Pause});for(int i=0;i<50;i++)a.Step();
            Assert(a.Tick==tick&&Point3.Distance(a.Enemies[0].position,pos)==0,"Pause advances simulation");passed.Add("pause freezes movement and time");
            Assert(!a.Submit(new BattleCommand{kind=CommandKind.Upgrade,subject="gun",value="T02-A"}),"Illegal command accepted");
            double fraction=(a.Towers[0].nextShot-a.Time)/a.Towers[0].weapon.interval;
            Assert(a.Submit(new BattleCommand{kind=CommandKind.Upgrade,subject="gun",value="T01-A"}),"Valid upgrade rejected");
            Near((a.Towers[0].nextShot-a.Time)/a.Towers[0].weapon.interval,fraction,"Upgrade cooldown migration");
            Assert(!a.Submit(new BattleCommand{kind=CommandKind.Refund,subject="gun"}),"Combat refund accepted");passed.Add("legal commands and upgrade cooldown preservation");
            a=new Battle(s,c,false);a.Submit(new BattleCommand{kind=CommandKind.Upgrade,subject="gun",value="T01-A"});a.Submit(new BattleCommand{kind=CommandKind.Refund,subject="gun"});Assert(a.Gold==200,"Preparation refund mismatch");passed.Add("pre-wave full refund");
            var weak=ProductionJson.Clone(c);foreach(var w in weak.weapons)w.damage=0;
            a=new Battle(s,weak,false);a.Submit(new BattleCommand{kind=CommandKind.StartWave});for(int i=0;i<2000;i++)a.Step();
            Assert(a.Leaked==1&&a.Gold==210&&a.Lives==19,"Leak must not grant bounty");passed.Add("leak bounty conservation");
            s=CandidateGenerator.Create(c,7);ProductionValidator.Level(s,c,false).ThrowIfInvalid();
            a=new Battle(s,weak,false);a.Submit(new BattleCommand{kind=CommandKind.StartWave});
            for(int i=0;i<3000&&a.Phase==BattlePhase.Running;i++)
            {if(i%240==0)a.Submit(new BattleCommand{kind=CommandKind.Switch,subject="fork",choice=1-a.Mechanisms[0].selected});a.Step();}
            Assert(a.Phase==BattlePhase.Preparing&&a.Leaked==6,"In-flight switching stranded enemy");passed.Add("occupied-edge switching preserves termination");
            Reject(()=>ProductionJson.Read<LevelSpec>("{}"),"Missing fields accepted");
            bad=ProductionJson.Clone(CandidateGenerator.Micro(c));bad.towers[0].targetMode=(TargetMode)99;Reject(()=>ProductionValidator.Level(bad,c,false).ThrowIfInvalid(),"Invalid enum accepted");
            passed.Add("required fields and programmatic enum rejection");
            var road=new RouteEdge{points=new[]{new Point3(0,0,0),new Point3(0,0,2),new Point3(2,0,2)}};
            Near(Geometry.StraightEnd(road,.7),2,"Rolling corner limit");
            Assert(Geometry.IntersectsTriangle(new Point3(0,2,0),new Point3(0,-1,0),new Point3(-1,0,-1),new Point3(1,0,-1),new Point3(0,1,1)),"Slope ray missed");
            passed.Add("rolling corner and slope occlusion geometry");
            var rolling=CandidateGenerator.Create(c,100);var noInvestment=new StrategyPlan{id="termination",purchases=new PurchasePlan[0]};
            var recording=AutoPlayer.Run(rolling,c,noInvestment,30000);
            Assert(recording.phase=="Won"||recording.phase=="Lost","Rolling projectile failed to expire");
            CommandReplay.Run(rolling,c,recording);passed.Add("rolling expiry and recorded-command replay");
            var fixture=CandidateGenerator.Micro(c);fixture.towers[0].baseWeapon="T04";fixture.towers[0].upgrades=new[]{"T04-A","T04-B"};
            fixture.waves[0].groups[0].enemy="E10";
            a=new Battle(fixture,c,false);a.Submit(new BattleCommand{kind=CommandKind.Upgrade,subject="gun",value="T04-B"});a.Submit(new BattleCommand{kind=CommandKind.StartWave});a.Step();
            Near(a.Enemies[0].hp,180-2.4*.8,"Corrosion cannot benefit its own first hit");Near(a.Enemies[0].corrosion,.2,"Corrosion applied after hits");
            for(int i=0;i<10;i++)a.Step();Near(a.Enemies[0].hp,180-2.4*.8-2.4*.9,"Subsequent hit corrosion");
            passed.Add("corrosion same-tick ordering and subsequent hit");
            return passed;
        }
    }
}
