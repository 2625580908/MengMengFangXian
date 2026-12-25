using System;
using System.Linq;
using System.Collections.Generic;
namespace CuteDefense.Production
{
    public static class CommandReplay
    {
        public static Battle Run(LevelSpec spec,RuleCatalog catalog,RunResult recording)
        {
            if(recording.inputHash!=ProductionJson.Hash(spec)||recording.catalogHash!=ProductionJson.Hash(catalog))throw new ArgumentException("Replay dependency mismatch");
            var b=new Battle(spec,catalog,false);
            foreach(var record in recording.commands)
            {
                if(record.tick<b.Tick||record.tick>100000)throw new ArgumentException("Invalid replay tick");
                while(b.Tick<record.tick){long before=b.Tick;b.Step();if(before==b.Tick)throw new ArgumentException("Replay stalled before command");}
                bool accepted=b.Submit(record.command);
                if(accepted!=record.accepted||b.Commands.Last().reason!=record.reason)throw new ArgumentException("Command acceptance diverged");
            }
            while(b.Tick<recording.ticks){long before=b.Tick;b.Step();if(before==b.Tick)throw new ArgumentException("Replay stalled before end");}
            // A loss can occur without tick advancing.
            if(b.Phase.ToString()!=recording.phase)b.Step();
            if(b.ResultHash()!=recording.resultHash)throw new ArgumentException("Replay result diverged");
            return b;
        }
    }
    [Serializable] public sealed class CandidateAssessment
    {
        public string id,inputHash,catalogHash,structure,reason;
        public ProductionState state;public double pressure,seconds;public int runCount,wins,bestLives,baselineLives;
        public string[] strategies;public bool replay,perturbation,heldOut,distinctInvestments;
        public string witnessStrategy;public double[] coverageSeconds;
    }
    public static class CandidateEvaluator
    {
        public static CandidateAssessment Assess(LevelSpec s,RuleCatalog c,double pressure,StrategyPlan[] plans,RunResult[] runs)
        {
            var wins=runs.Where(r=>r.phase=="Won"&&r.commands.All(x=>x.accepted)).OrderByDescending(r=>r.lives).ToArray();
            var baseline=runs.First(r=>r.strategy=="no_investment");
            var signatures=wins.Select(r=>string.Join(";",r.commands.Where(x=>x.accepted&&x.command.kind==CommandKind.Upgrade).Select(x=>x.command.subject+":"+x.command.value).OrderBy(x=>x))).Distinct().ToArray();
            var a=new CandidateAssessment{id=s.id,inputHash=ProductionJson.Hash(s),catalogHash=ProductionJson.Hash(c),structure=LayoutGrammar.Fingerprint(s),pressure=pressure,runCount=runs.Length,wins=wins.Length,bestLives=wins.Length==0?0:wins[0].lives,baselineLives=baseline.lives,strategies=runs.Select(r=>r.strategy+":"+r.phase+":"+r.lives).ToArray(),distinctInvestments=signatures.Length>=2};
            if(runs.Any(r=>r.phase=="Running"||r.phase=="Preparing")){a.state=ProductionState.Rejected;a.reason="Simulation timed out; investigate rule termination before recommendation";return a;}
            a.state=wins.Length==0?ProductionState.SearchExhausted:ProductionState.Solved;
            a.reason=wins.Length==0?"No witness within finite strategy budget; not a proof of impossibility":"Needs robustness and runtime review";
            if(wins.Length>0)
            {
                a.witnessStrategy=wins[0].strategy;a.seconds=wins[0].seconds;
                CommandReplay.Run(s,c,wins[0]);a.replay=true;
                a.coverageSeconds=Coverage(s,c);
                if(baseline.phase=="Won"&&baseline.lives>=s.initialLives-2)a.reason="No-investment baseline too strong";
                else if(!a.distinctInvestments)a.reason="Only one investment pattern found";
                else if(a.bestLives<4)a.reason="Witness has insufficient life margin";
                else {a.state=ProductionState.Robust;a.reason="Eligible for reserved perturbation tests";}
            }
            return a;
        }
        public static double[] Coverage(LevelSpec s,RuleCatalog c)
        {
            var b=new Battle(s,c,false);var result=new List<double>();
            foreach(var r in s.roads)
            {
                double length=Geometry.Length(r),covered=0;
                for(double d=0;d<length;d+=.1)
                {var p=Geometry.Sample(r,d)+new Point3(0,.15,0);if(b.Towers.Any(t=>Point3.Distance(t.slot.position,p)<=t.weapon.range&&b.Visible(t.slot.position,p)))covered+=Math.Min(.1,length-d);}
                result.Add(covered/.8);
            }
            return result.ToArray();
        }
    }
}
