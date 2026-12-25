using System;
using System.Linq;
namespace CuteDefense.Production
{
    public static class LayoutGrammar
    {
        static RouteNode N(string id,double x,double y,double z){return new RouteNode{id=id,position=new Point3(x,y,z)};}
        static RouteEdge R(string id,RouteNode a,RouteNode b){return new RouteEdge{id=id,from=a.id,to=b.id,points=new[]{a.position,b.position},width=.5};}
        // Three graph grammars, each with two geometric realizations. Not six independent graph structures.
        public static void Compose(LevelSpec s,int variant)
        {
            int grammar=(variant/2)%3;bool raised=variant%2==1;
            s.title=new[]{"分路接力","双段调度","支路再分流"}[grammar]+(raised?" · 高台":" · 平地");
            var ns=s.nodes.ToList();var rs=s.roads.ToList();var ms=s.mechanisms.ToList();
            if(grammar==1)
            {
                ns.RemoveAll(n=>n.id=="exit");rs.RemoveAll(r=>r.id=="finish");
                ns.Add(N("choice2",0,0,3));ns.Add(N("left2",-2.8,0,4.4));ns.Add(N("right2",2.8,0,4.4));ns.Add(N("exit",0,0,6.5));
                rs.Add(R("finish",ns.First(n=>n.id=="merge"),ns.First(n=>n.id=="choice2")));
                rs.Add(R("second_west",ns.First(n=>n.id=="choice2"),ns.First(n=>n.id=="left2")));
                rs.Add(R("second_east",ns.First(n=>n.id=="choice2"),ns.First(n=>n.id=="right2")));
                rs.Add(R("west_home",ns.First(n=>n.id=="left2"),ns.First(n=>n.id=="exit")));
                rs.Add(R("east_home",ns.First(n=>n.id=="right2"),ns.First(n=>n.id=="exit")));
                ms.Add(new MechanismSlot{id="fork2",definition="M02-A",node="choice2",exits=new[]{"second_west","second_east"},initialExit=0});
                s.towers[3].position=new Point3(1.3,.4,5.6);s.towers[4].position=new Point3(-1.7,.4,4.8);
            }
            if(grammar==2)
            {
                rs.RemoveAll(r=>r.id=="west_fire");ns.Add(N("inner",-1.2,0,.2));ns.Add(N("outer",-4.2,0,.2));
                var a=ns.First(n=>n.id=="left");var b=ns.First(n=>n.id=="merge");
                rs.Add(R("west_inner",a,ns.First(n=>n.id=="inner")));rs.Add(R("west_outer",a,ns.First(n=>n.id=="outer")));
                rs.Add(R("inner_merge",ns.First(n=>n.id=="inner"),b));rs.Add(R("outer_merge",ns.First(n=>n.id=="outer"),b));
                ms.Add(new MechanismSlot{id="fork2",definition="M02-A",node="left",exits=new[]{"west_inner","west_outer"},initialExit=0});
            }
            if(raised)
            {
                foreach(var n in ns)if(n.id=="right"||n.id=="right2")n.position.y=.8;
                foreach(var r in rs){r.points[0]=ns.First(n=>n.id==r.from).position;r.points[r.points.Length-1]=ns.First(n=>n.id==r.to).position;}
                s.towers[1].position.y=1.2;
            }
            s.bounds=new Point3(12,3,14);s.nodes=ns.ToArray();s.roads=rs.ToArray();s.mechanisms=ms.ToArray();
            foreach(var tower in s.towers)
            {
                var origin=tower.position;Point3 best=origin;double score=double.MaxValue;
                for(int x=-12;x<=12;x++)for(int z=-12;z<=12;z++)
                {
                    var p=origin+new Point3(x*.15,0,z*.15);
                    if(Math.Abs(p.x)>5.3||Math.Abs(p.z)>6.4)continue;
                    bool clear=rs.All(r=>Enumerable.Range(1,r.points.Length-1).All(i=>Geometry.DistanceToSegment(p-new Point3(0,.4,0),r.points[i-1],r.points[i])>=r.width/2+.34));
                    if(!clear||s.towers.Any(t=>t!=tower&&Point3.Distance(t.position,p)<.8))continue;
                    double cost=Point3.Distance(origin,p);if(cost<score){score=cost;best=p;}
                }
                tower.position=best;
            }
        }
        public static LevelSpec Pressure(LevelSpec baseline,double multiplier)
        {
            var s=ProductionJson.Clone(baseline);
            for(int i=0;i<s.waves.Length;i++)foreach(var g in s.waves[i].groups)
            {
                double factor=i==0?1:multiplier;
                g.count=Math.Max(1,(int)Math.Round(g.count*factor));g.gap=Math.Max(.12,g.gap/Math.Sqrt(factor));
            }
            return s;
        }
        public static string Fingerprint(LevelSpec s)
        {
            // Recursive branch structure ignores IDs, node order and degree-two subdivisions.
            Func<string,string> visit=null;
            visit=id=>{var children=s.roads.Where(r=>r.from==id).Select(r=>visit(r.to)).OrderBy(x=>x).ToArray();return children.Length==0?"E":children.Length==1?children[0]:"("+string.Join("|",children)+")";};
            return visit(s.entry);
        }
    }
}
