using System;
using System.Collections.Generic;
using System.Linq;

namespace CuteDefense.Production
{
    public sealed class ValidationReport
    {
        public readonly List<string> errors = new List<string>();
        public readonly List<string> warnings = new List<string>();
        public bool Passed { get { return errors.Count == 0; } }
        public void Require(bool condition, string message) { if (!condition) errors.Add(message); }
        public void ThrowIfInvalid() { if (!Passed) throw new ArgumentException(string.Join("\n",errors)); }
    }
    public static class ProductionValidator
    {
        static bool Finite(double v) { return !double.IsNaN(v) && !double.IsInfinity(v); }
        static bool In(double v,double min,double max) { return Finite(v) && v>=min && v<=max; }
        static bool Position(Point3 p) { return Finite(p.x) && Finite(p.y) && Finite(p.z); }
        static bool Id(string id) { return !string.IsNullOrWhiteSpace(id) && id.Length<=100; }
        static Dictionary<string,T> Index<T>(T[] items,Func<T,string> key,string name,ValidationReport r) where T:class
        {
            var d=new Dictionary<string,T>();
            if(items==null) { r.errors.Add(name+" missing");return d; }
            foreach(var item in items)
            {
                if(item==null || !Id(key(item))) { r.errors.Add(name+" invalid ID/null");continue; }
                if(d.ContainsKey(key(item))) r.errors.Add(name+" duplicate: "+key(item));
                else d.Add(key(item),item);
            }
            return d;
        }
        public static ValidationReport Catalog(RuleCatalog c)
        {
            var r=new ValidationReport();
            if(c==null) {r.errors.Add("Missing catalog");return r;}
            r.Require(c.schemaVersion==ProductionJson.SchemaVersion,"Unsupported catalog schema");
            r.Require(Id(c.rulesVersion)&&Id(c.catalogVersion),"Missing rules/catalog version");
            r.Require(In(c.tickSeconds,.001,.05),"tickSeconds out of range");
            r.Require(In(c.refundFraction,0,1)&&In(c.maxSlow,0,.4),"Invalid refund/slow cap");
            var es=Index(c.enemies,e=>e.id,"enemies",r);
            var ws=Index(c.weapons,w=>w.id,"weapons",r);
            var ms=Index(c.mechanisms,m=>m.id,"mechanisms",r);
            foreach(var e in es.Values)
            {
                r.Require(Enum.IsDefined(typeof(CapabilityStatus),e.status),"Invalid enemy status: "+e.id);
                r.Require(In(e.hp,.01,100000)&&In(e.speed,.01,10)&&In(e.armor,0,.95),"Invalid enemy attributes: "+e.id);
                r.Require(e.bounty>=0&&e.bounty<=10000&&e.leak>0&&e.leak<=100&&e.weight>0,"Invalid enemy budget: "+e.id);
            }
            foreach(var w in ws.Values)
            {
                r.Require(Enum.IsDefined(typeof(AttackKind),w.attack)&&Enum.IsDefined(typeof(CapabilityStatus),w.status),"Invalid weapon enum: "+w.id);
                r.Require(In(w.damage,0,100000)&&In(w.interval,c.tickSeconds,20)&&In(w.range,.1,20),"Invalid weapon timing/range: "+w.id);
                r.Require(w.targets>0&&w.targets<=100&&w.cost>=0&&w.cost<=100000&&w.tier>=0&&w.tier<=2,"Invalid weapon tier/cost/targets: "+w.id);
                r.Require(In(w.armorIgnore,0,1)&&In(w.slow,0,c.maxSlow)&&In(w.corrosion,0,1)&&In(w.stun,0,.8),"Invalid weapon status: "+w.id);
                r.Require(In(w.radius,0,5)&&In(w.slowDuration,0,10)&&In(w.corrosionDuration,0,10)&&In(w.focusAfter,0,10)&&In(w.focusedDamage,0,100000),"Invalid weapon duration/area: "+w.id);
                r.Require(w.attack==AttackKind.Beam ? w.projectileSpeed==0 : In(w.projectileSpeed,.1,100),"Invalid flight speed: "+w.id);
                if(w.attack==AttackKind.Rolling) r.Require(In(w.travelLength,.1,10),"Invalid rolling travel: "+w.id);
                if(w.attack==AttackKind.Blast) r.Require(w.radius>0,"Blast radius required: "+w.id);
                if(w.tier==0) r.Require(w.parentId==null&&w.cost==0&&w.family==w.id,"Invalid base weapon: "+w.id);
                else
                {
                    WeaponDefinition parent;
                    r.Require(w.parentId!=null&&ws.TryGetValue(w.parentId,out parent),"Unknown parent: "+w.id);
                    if(w.parentId!=null&&ws.TryGetValue(w.parentId,out parent)) r.Require(parent.family==w.family&&parent.tier+1==w.tier,"Illegal upgrade edge: "+w.id);
                }
            }
            foreach(var m in ms.Values) r.Require(Enum.IsDefined(typeof(MechanismKind),m.kind)&&Enum.IsDefined(typeof(CapabilityStatus),m.status)&&In(m.animation,.1,5)&&In(m.cooldown,.1,30),"Invalid mechanism definition: "+m.id);
            return r;
        }
        public static ValidationReport Level(LevelSpec s,RuleCatalog c,bool requireVerified=true)
        {
            var r=Catalog(c);
            if(!r.Passed) return r;
            if(s==null) {r.errors.Add("Missing level");return r;}
            r.Require(s.schemaVersion==ProductionJson.SchemaVersion,"Unsupported level schema");
            r.Require(s.rulesVersion==c.rulesVersion&&s.catalogVersion==c.catalogVersion,"Rules/catalog version mismatch");
            r.Require(Id(s.id)&&!string.IsNullOrWhiteSpace(s.intent),"Missing level ID/intent");
            r.Require(s.initialGold>=0&&s.initialGold<=10000&&s.initialLives>0&&s.initialLives<=100,"Invalid economy");
            r.Require(Position(s.bounds)&&In(s.bounds.x,1,30)&&In(s.bounds.y,.1,10)&&In(s.bounds.z,1,30),"Invalid bounds");
            var nodes=Index(s.nodes,n=>n.id,"nodes",r);
            var roads=Index(s.roads,e=>e.id,"roads",r);
            var towers=Index(s.towers,t=>t.id,"towers",r);
            var mechanisms=Index(s.mechanisms,m=>m.id,"mechanisms",r);
            var obstacles=Index(s.obstacles,b=>b.id,"obstacles",r);
            var waves=Index(s.waves,w=>w.id,"waves",r);
            var enemies=c.enemies.ToDictionary(e=>e.id);var weapons=c.weapons.ToDictionary(w=>w.id);var defs=c.mechanisms.ToDictionary(m=>m.id);
            r.Require(s.entry!=null&&nodes.ContainsKey(s.entry)&&s.exit!=null&&nodes.ContainsKey(s.exit)&&s.entry!=s.exit,"Invalid entry/exit");
            r.Require(nodes.Count>=2&&nodes.Count<=100&&roads.Count<=200,"Invalid graph size");
            r.Require(towers.Count>=1&&towers.Count<=6&&mechanisms.Count<=3,"Too many/few slots");
            r.Require(waves.Count>=1&&waves.Count<=30,"Invalid wave count");
            var unlocked=new HashSet<string>(s.unlockedWeapons??new string[0]);
            var taught=new HashSet<string>(s.knownEnemies??new string[0]);
            r.Require(s.unlockedWeapons!=null&&s.knownEnemies!=null,"Missing capability whitelist");
            foreach(var id in unlocked) r.Require(weapons.ContainsKey(id),"Unknown unlocked weapon: "+id);
            foreach(var id in taught) r.Require(enemies.ContainsKey(id),"Unknown taught enemy: "+id);
            Action<Point3,string> checkPosition=(p,label)=>r.Require(Position(p)&&Math.Abs(p.x)<=s.bounds.x/2&&Math.Abs(p.z)<=s.bounds.z/2&&p.y>=0&&p.y<=s.bounds.y,"Out of bounds: "+label);
            Action<CapabilityStatus,string> capability=(status,id)=>r.Require(status==CapabilityStatus.Verified||(!requireVerified&&status==CapabilityStatus.Implemented),"Capability not verified/implemented: "+id);
            foreach(var n in nodes.Values) checkPosition(n.position,n.id);
            foreach(var e in roads.Values)
            {
                r.Require(e.from!=null&&e.to!=null&&nodes.ContainsKey(e.from)&&nodes.ContainsKey(e.to)&&e.from!=e.to,"Invalid road endpoints: "+e.id);
                r.Require(In(e.width,.3,2)&&e.points!=null&&e.points.Length>=2&&e.points.Length<=40,"Invalid road shape: "+e.id);
                if(e.points==null||e.points.Length<2) continue;
                foreach(var p in e.points) checkPosition(p,e.id);
                if(e.from!=null&&nodes.ContainsKey(e.from)) r.Require(Point3.Distance(e.points[0],nodes[e.from].position)<.001,"Road start disconnected: "+e.id);
                if(e.to!=null&&nodes.ContainsKey(e.to)) r.Require(Point3.Distance(e.points[e.points.Length-1],nodes[e.to].position)<.001,"Road end disconnected: "+e.id);
                for(int i=1;i<e.points.Length;i++)
                {
                    var d=e.points[i]-e.points[i-1];
                    r.Require(d.Length>=.05&&Math.Abs(d.y)<=Math.Sqrt(d.x*d.x+d.z*d.z)*.65,"Degenerate/steep road: "+e.id);
                }
            }
            foreach(var t in towers.Values)
            {
                r.Require(Enum.IsDefined(typeof(TargetMode),t.targetMode),"Invalid target mode: "+t.id);
                checkPosition(t.position,t.id);
                WeaponDefinition b;
                if(t.baseWeapon==null||!weapons.TryGetValue(t.baseWeapon,out b)) {r.errors.Add("Unknown base: "+t.id);continue;}
                r.Require(b.tier==0,"Slot must start at base: "+t.id);capability(b.status,b.id);
                r.Require(t.upgrades!=null,"Missing upgrade whitelist: "+t.id);
                foreach(var id in t.upgrades??new string[0])
                {
                    WeaponDefinition w;
                    if(id==null||!weapons.TryGetValue(id,out w)) {r.errors.Add("Unknown upgrade: "+id);continue;}
                    r.Require(w.family==b.family&&w.tier>0&&unlocked.Contains(id),"Illegal family/unlock: "+id);
                    if(w.tier>1) r.Require(t.upgrades.Contains(w.parentId),"Upgrade parent unavailable: "+id);
                    capability(w.status,w.id);
                }
            }
            var controlNodes=new HashSet<string>();
            foreach(var m in mechanisms.Values)
            {
                r.Require(m.node!=null&&nodes.ContainsKey(m.node)&&controlNodes.Add(m.node),"Invalid/duplicate mechanism node: "+m.id);
                MechanismDefinition d;
                if(m.definition==null||!defs.TryGetValue(m.definition,out d)) r.errors.Add("Unknown mechanism: "+m.id);else capability(d.status,d.id);
                r.Require(m.exits!=null&&m.exits.Length==2&&m.exits.Distinct().Count()==2&&m.initialExit>=0&&m.initialExit<2,"Invalid mechanism exits: "+m.id);
                foreach(var id in m.exits??new string[0]) r.Require(id!=null&&roads.ContainsKey(id)&&roads[id].from==m.node,"Mechanism exit not attached: "+m.id);
            }
            int total=0;
            foreach(var w in waves.Values)
            {
                r.Require(w.reward>=0&&w.reward<=1000&&w.groups!=null&&w.groups.Length>0,"Invalid wave: "+w.id);
                foreach(var g in w.groups??new SpawnGroup[0])
                {
                    if(g==null) {r.errors.Add("Null group");continue;}
                    r.Require(g.count>0&&g.count<=200&&In(g.at,0,600)&&In(g.gap,.1,60),"Invalid spawn group: "+w.id);
                    EnemyDefinition e;
                    if(g.enemy==null||!enemies.TryGetValue(g.enemy,out e)) r.errors.Add("Unknown enemy: "+g.enemy);
                    else {capability(e.status,e.id);r.Require(taught.Contains(e.id),"Untaught enemy: "+e.id);}
                    if(g.count>0&&g.count<=200) total+=g.count;
                }
            }
            r.Require(total<=1000,"Enemy budget exceeded");
            foreach(var b in obstacles.Values)
            {checkPosition(b.center,b.id);r.Require(Position(b.size)&&b.size.x>0&&b.size.y>0&&b.size.z>0,"Invalid solid: "+b.id);}
            if(r.Passed)
            {
                foreach(var n in nodes.Values)
                {
                    var outgoing=roads.Values.Where(e=>e.from==n.id).ToArray();
                    r.Require(n.id==s.exit ? outgoing.Length==0 : outgoing.Length>0,"Nonterminal dead end/exit outgoing: "+n.id);
                    if(outgoing.Length>1)
                    {
                        var m=mechanisms.Values.FirstOrDefault(x=>x.node==n.id);
                        r.Require(m!=null&&new HashSet<string>(m.exits).SetEquals(outgoing.Select(e=>e.id)),"Branch must have complete explicit mechanism: "+n.id);
                    }
                }
                var visited=new HashSet<string>();var stack=new HashSet<string>();
                Action<string> visit=null;
                visit=id=>{if(stack.Contains(id)) {r.errors.Add("Route cycle at "+id);return;}if(!visited.Add(id))return;stack.Add(id);foreach(var e in roads.Values.Where(e=>e.from==id))visit(e.to);stack.Remove(id);};
                visit(s.entry);r.Require(visited.Count==nodes.Count,"Unreachable nodes");
                foreach(var t in towers.Values) foreach(var e in roads.Values)
                    for(int i=1;i<e.points.Length;i++) r.Require(Geometry.DistanceToSegment(t.position-new Point3(0,.4,0),e.points[i-1],e.points[i])>=e.width/2+.32,"Tower intersects road: "+t.id+"/"+e.id);
                foreach(var t in towers.Values) foreach(var other in towers.Values.Where(o=>string.CompareOrdinal(o.id,t.id)>0))
                    r.Require(Point3.Distance(t.position,other.position)>=.7,"Tower slots overlap: "+t.id+"/"+other.id);
                foreach(var t in towers.Values) foreach(var b in obstacles.Values)
                    r.Require(!Geometry.IntersectsBox(t.position,t.position,b,.32),"Tower intersects solid: "+t.id);
                foreach(var b in obstacles.Values) foreach(var e in roads.Values)
                    for(int i=1;i<e.points.Length;i++) r.Require(!Geometry.IntersectsBox(e.points[i-1],e.points[i],b,e.width/2),"Road intersects solid: "+e.id+"/"+b.id);
            }
            return r;
        }
    }
    public static class Geometry
    {
        static Point3 Cross(Point3 a,Point3 b){return new Point3(a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x);}
        public static bool IntersectsTriangle(Point3 start,Point3 end,Point3 a,Point3 b,Point3 c)
        {
            var ray=end-start;var e1=b-a;var e2=c-a;var h=Cross(ray,e2);double determinant=Point3.Dot(e1,h);
            if(Math.Abs(determinant)<1e-10)return false;
            double inv=1/determinant;var s=start-a;double u=inv*Point3.Dot(s,h);if(u<0||u>1)return false;
            var q=Cross(s,e1);double v=inv*Point3.Dot(ray,q);if(v<0||u+v>1)return false;
            double t=inv*Point3.Dot(e2,q);return t>1e-7&&t<1-1e-7;
        }
        public static double DistanceToSegment(Point3 p,Point3 a,Point3 b)
        {var d=b-a;double n=Point3.Dot(d,d);double t=n==0?0:Math.Max(0,Math.Min(1,Point3.Dot(p-a,d)/n));return Point3.Distance(p,a+d*t);}
        public static bool IntersectsBox(Point3 a,Point3 b,SolidBox box,double padding=0)
        {
            double lo=0,hi=1;var delta=b-a;var min=box.center-box.size*.5-new Point3(padding,padding,padding);var max=box.center+box.size*.5+new Point3(padding,padding,padding);
            double[] start={a.x,a.y,a.z},dir={delta.x,delta.y,delta.z},low={min.x,min.y,min.z},high={max.x,max.y,max.z};
            for(int i=0;i<3;i++)
            {
                if(Math.Abs(dir[i])<1e-10) {if(start[i]<low[i]||start[i]>high[i])return false;}
                else {double x=(low[i]-start[i])/dir[i],y=(high[i]-start[i])/dir[i];lo=Math.Max(lo,Math.Min(x,y));hi=Math.Min(hi,Math.Max(x,y));if(lo>hi)return false;}
            }
            return true;
        }
        public static double Length(RouteEdge e) {double l=0;for(int i=1;i<e.points.Length;i++)l+=Point3.Distance(e.points[i-1],e.points[i]);return l;}
        public static double StraightEnd(RouteEdge e,double distance)
        {
            double end=0;
            for(int i=1;i<e.points.Length;i++)
            {
                end+=Point3.Distance(e.points[i-1],e.points[i]);
                if(end<=distance+1e-8)continue;
                while(i<e.points.Length-1)
                {
                    var a=e.points[i]-e.points[i-1];var b=e.points[i+1]-e.points[i];
                    if(Point3.Dot(a,b)/(a.Length*b.Length)<.9999)break;
                    end+=b.Length;i++;
                }
                return end;
            }
            return end;
        }
        public static Point3 Sample(RouteEdge e,double distance)
        {for(int i=1;i<e.points.Length;i++){double l=Point3.Distance(e.points[i-1],e.points[i]);if(distance<=l)return e.points[i-1]+(e.points[i]-e.points[i-1])*(distance/l);distance-=l;}return e.points[e.points.Length-1];}
    }
}
