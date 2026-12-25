using System;
using System.Collections.Generic;
using System.Linq;

namespace CuteDefense.Production
{
    public static class CandidateGenerator
    {
        public static LevelSpec Create(RuleCatalog c,int seed,int variant=0)
        {
            var random=new Random(seed);double span=2.7+random.NextDouble()*.5;double bend=variant%2==0?0:.65;
            var nodes=new[]
            {
                N("entry",0,0,-4),N("choice",0,0,-2.5),
                N("left",-span,0,-1.5+bend),N("right",span,0,-1.5-bend),
                N("merge",0,0,2),N("exit",0,0,4.5)
            };
            var roads=new[]
            {R("approach",nodes[0],nodes[1]),R("west_entry",nodes[1],nodes[2]),R("east_entry",nodes[1],nodes[3]),
             R("west_fire",nodes[2],nodes[4]),R("east_fire",nodes[3],nodes[4]),R("finish",nodes[4],nodes[5])};
            var towers=new[]
            {
                T("west_gun",variant%3==0?"T03":"T02",-span-.85,0),
                T("east_gun","T04",span+.85,0),
                T("middle_gun","T01",0,.1),
                T("exit_gun","T01",.9,3.5),
                T("west_support",variant%3==0?"T02":"T03",-1.5,2.6)
            };
            var spec = new LevelSpec
            {
                schemaVersion=ProductionJson.SchemaVersion,id="generated-"+seed+"-"+variant,parentId=null,
                rulesVersion=c.rulesVersion,catalogVersion=c.catalogVersion,title="分路接力 "+(variant+1),intent="根据密度与护甲选择投资和路线",seed=seed,
                initialGold=120,initialLives=20,entry="entry",exit="exit",bounds=new Point3(10,3,10),
                unlockedWeapons=c.weapons.Where(w=>w.tier>0).Select(w=>w.id).ToArray(),knownEnemies=c.enemies.Select(e=>e.id).ToArray(),
                nodes=nodes,roads=roads,towers=towers,obstacles=new SolidBox[0],
                mechanisms=new[]{new MechanismSlot {id="fork",definition=variant%2==0?"M01-A":"M02-A",node="choice",exits=new[]{"west_entry","east_entry"},initialExit=0}},
                waves=new[]
                {
                    W("w1","观察火力区",40,G("E01",6,0,2.7)),
                    W("w2","密度压力",45,G("E04",9,0,.7),G("E04",7,13,.8)),
                    W("w3","速度与追赶",45,G("E01",4,0,2.3),G("E07",5,14,1.8)),
                    W("w4","装甲火力分工",50,G("E10",5,0,3),G("E01",5,19,2)),
                    W("w5","两类压力接续",50,G("E04",12,0,.65),G("E10",5,18,3)),
                    W("w6","综合应用",0,G("E04",14,0,.65),G("E10",6,20,2.7),G("E07",6,42,1.6))
                }
            };
            LayoutGrammar.Compose(spec,variant);
            return spec;
        }
        static RouteNode N(string id,double x,double y,double z){return new RouteNode{id=id,position=new Point3(x,y,z)};}
        static RouteEdge R(string id,RouteNode a,RouteNode b){return new RouteEdge{id=id,from=a.id,to=b.id,points=new[]{a.position,b.position},width=.5};}
        static TowerSlot T(string id,string family,double x,double z){return new TowerSlot{id=id,baseWeapon=family,position=new Point3(x,.4,z),upgrades=new[]{family+"-A",family+"-B"},targetMode=TargetMode.First};}
        static SpawnGroup G(string enemy,int count,double at,double gap){return new SpawnGroup{enemy=enemy,count=count,at=at,gap=gap};}
        static WaveSpec W(string id,string intent,int reward,params SpawnGroup[] groups){return new WaveSpec{id=id,intent=intent,reward=reward,groups=groups};}
        public static LevelSpec Micro(RuleCatalog c)
        {
            var s=Create(c,1);
            s.id="micro-fixture";s.intent="Independently check combat and timing";
            s.nodes=new[]{N("entry",0,0,-2),N("exit",0,0,2)};
            s.roads=new[]{R("lane",s.nodes[0],s.nodes[1])};
            s.towers=new[]{T("gun","T01",.8,0)};s.mechanisms=new MechanismSlot[0];
            s.waves=new[]{W("test","single target",10,G("E01",1,0,1))};s.initialGold=200;
            return s;
        }
    }
    [Serializable] public sealed class PurchasePlan
    {public int beforeWave;public string tower,weapon;}
    [Serializable] public sealed class StrategyPlan
    {public string id;public int initialRoute;public bool dynamicRoute;public double reactionDelay;public int mistakenWave;public double recoveryDelay;public PurchasePlan[] purchases;}
    [Serializable] public sealed class RunResult
    {
        public string strategy,level,phase,resultHash;public int lives,killed,leaked,gold;public double seconds;
        public List<CommandRecord> commands;public List<BattleEvent> events;public long ticks;public string inputHash,catalogHash;public double[] towerDamage;
    }
    public static class AutoPlayer
    {
        public static RunResult Run(LevelSpec spec,RuleCatalog catalog,StrategyPlan plan,int maxTicks=50000)
        {
            var b=new Battle(spec,catalog,false);int prepared=-1;double nextDecision=0;
            for(int iteration=0;iteration<maxTicks&&b.Phase!=BattlePhase.Won&&b.Phase!=BattlePhase.Lost;iteration++)
            {
                if(b.Phase==BattlePhase.Preparing&&prepared!=b.Wave)
                {
                    prepared=b.Wave;
                    foreach(var p in plan.purchases.Where(p=>p.beforeWave==b.Wave+1))if(b.Gold>=catalog.weapons.First(w=>w.id==p.weapon).cost)b.Submit(new BattleCommand{kind=CommandKind.Upgrade,subject=p.tower,value=p.weapon});
                    int route=plan.mistakenWave==b.Wave+1?0:plan.initialRoute;
                    foreach(var m in b.Mechanisms)if(!m.Moving&&b.Time>=m.readyAt&&m.selected!=route)b.Submit(new BattleCommand{kind=CommandKind.Switch,subject=m.slot.id,choice=route});
                    b.Submit(new BattleCommand{kind=CommandKind.StartWave});
                }
                if(plan.dynamicRoute&&b.Time>=nextDecision)
                {
                    // Read only visible enemies approaching the branch, not hidden future spawn events.
                    foreach(var m in b.Mechanisms)
                    {
                        var incoming=b.Enemies.Where(e=>e.alive&&b.Roads[e.road].to==m.slot.node).OrderByDescending(e=>e.distance).FirstOrDefault();
                        if(incoming==null)continue;
                        int desired=incoming.definition.armor>0?1:0;
                        if(plan.mistakenWave==b.Wave+1&&b.WaveTime<plan.recoveryDelay)desired=1-desired;
                        if(!m.Moving&&m.selected!=desired&&b.Time>=m.readyAt)b.Submit(new BattleCommand{kind=CommandKind.Switch,subject=m.slot.id,choice=desired});
                    }
                    nextDecision=b.Time+Math.Max(.2,plan.reactionDelay);
                }
                b.Step();
            }
            return new RunResult {strategy=plan.id,level=spec.id,phase=b.Phase.ToString(),lives=b.Lives,killed=b.Killed,leaked=b.Leaked,gold=b.Gold,seconds=b.Time,resultHash=b.ResultHash(),commands=b.Commands,events=b.Events,ticks=b.Tick,inputHash=ProductionJson.Hash(spec),catalogHash=ProductionJson.Hash(catalog),towerDamage=b.Towers.Select(t=>t.damage).ToArray()};
        }
        public static StrategyPlan[] Strategies(LevelSpec s)
        {
            var west=s.towers.First(t=>t.id=="west_gun");
            return new[]
            {
                new StrategyPlan{id="group_then_armor",initialRoute=0,dynamicRoute=true,reactionDelay=.2,purchases=new[]{P(1,west.id,west.baseWeapon+"-A"),P(4,"middle_gun","T01-B"),P(6,"east_gun","T04-A")}},
                new StrategyPlan{id="rapid_corrosion",initialRoute=1,dynamicRoute=true,reactionDelay=.2,purchases=new[]{P(1,"middle_gun","T01-A"),P(4,"east_gun","T04-B"),P(6,west.id,west.baseWeapon+"-B")}},
                new StrategyPlan{id="static_rapid",initialRoute=0,dynamicRoute=false,reactionDelay=.2,purchases=new[]{P(1,"middle_gun","T01-A"),P(4,"exit_gun","T01-A"),P(6,west.id,west.baseWeapon+"-A")}}
            };
        }
        public static StrategyPlan[] SearchPlans(LevelSpec s,int budget)
        {
            var list=Strategies(s).ToList();
            list.Add(new StrategyPlan{id="no_investment",initialRoute=0,purchases=new PurchasePlan[0]});
            for(int mask=0;mask<32&&list.Count<budget;mask++)for(int route=0;route<2&&list.Count<budget;route++)
            {
                var ordered=s.towers.OrderBy(t=>t.baseWeapon=="T02"?0:t.baseWeapon=="T01"?1:2).ToArray();
                var purchases=ordered.Select((t,i)=>P(i==0?1:i+2,t.id,t.baseWeapon+(((mask>>i)&1)==0?"-A":"-B"))).ToArray();
                list.Add(new StrategyPlan{id="branches_"+mask+"_route_"+route,initialRoute=route,dynamicRoute=mask%2==0,reactionDelay=.8,purchases=purchases});
            }
            return list.ToArray();
        }
        static PurchasePlan P(int wave,string tower,string weapon){return new PurchasePlan{beforeWave=wave,tower=tower,weapon=weapon};}
    }
}
