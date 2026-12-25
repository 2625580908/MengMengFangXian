namespace CuteDefense.Production
{
    public static class CatalogFactory
    {
        // v0.4 reference damage and costs; geometry/flight parameters are explicit new calibration values.
        public static RuleCatalog Create()
        {
            var c = new RuleCatalog
            {
                schemaVersion = ProductionJson.SchemaVersion, rulesVersion = "production-0.2", catalogVersion = "foundation-0.2",
                tickSeconds = .02, refundFraction = .8, maxSlow = .4,
                enemies = new[] { E("E01","普通兵",80,.8,0,1,1,1), E("E04","群行小兵",30,.95,0,1,1,1), E("E07","疾行者",45,1.5,0,1,1,1), E("E10","甲壳兵",180,.65,.4,2,2,4) },
                weapons = new[]
                {
                    W("T01","T01","直射",null,24,.8,0,AttackKind.Direct,1),
                    W("T01-A","T01","连射","T01",12,.3,100,AttackKind.Direct,1),
                    W("T01-B","T01","穿甲","T01",60,1.5,100,AttackKind.Direct,1,.75),
                    W("T02","T02","爆炸",null,20,2,0,AttackKind.Blast,3),
                    W("T02-A","T02","高爆","T02",36,2,120,AttackKind.Blast,4),
                    W("T02-B","T02","黏胶","T02",12,1.5,120,AttackKind.Blast,4),
                    W("T03","T03","滚石",null,20,2.4,0,AttackKind.Rolling,4),
                    W("T03-A","T03","贯穿","T03",30,2.4,110,AttackKind.Rolling,6),
                    W("T03-B","T03","震荡","T03",48,3,110,AttackKind.Rolling,2),
                    W("T04","T04","激光",null,4,.2,0,AttackKind.Beam,1,.5),
                    W("T04-A","T04","聚焦","T04",5.2,.2,130,AttackKind.Beam,1,.5),
                    W("T04-B","T04","腐蚀","T04",2.4,.2,130,AttackKind.Beam,1,.5)
                },
                mechanisms = new[]
                {
                    new MechanismDefinition { id="M01-A", name="双向转盘",kind=MechanismKind.Rotor,animation=.6,cooldown=4,status=CapabilityStatus.Implemented },
                    new MechanismDefinition { id="M02-A", name="两路滑桥",kind=MechanismKind.Slide,animation=.6,cooldown=4,status=CapabilityStatus.Implemented }
                }
            };
            c.weapons[3].radius=.8; c.weapons[4].radius=c.weapons[5].radius=.9;
            c.weapons[5].slow=.35; c.weapons[5].slowDuration=2;
            c.weapons[6].travelLength=3; c.weapons[7].travelLength=4;
            c.weapons[8].travelLength=2; c.weapons[8].radius=.55; c.weapons[8].stun=.5;
            c.weapons[10].focusAfter=1; c.weapons[10].focusedDamage=8;
            c.weapons[11].corrosion=.2; c.weapons[11].corrosionDuration=2;
            return c;
        }
        static EnemyDefinition E(string id,string name,double hp,double speed,double armor,int bounty,int leak,int weight)
        { return new EnemyDefinition { id=id,name=name,hp=hp,speed=speed,armor=armor,bounty=bounty,leak=leak,weight=weight,status=CapabilityStatus.Implemented }; }
        static WeaponDefinition W(string id,string family,string name,string parent,double damage,double interval,int cost,AttackKind attack,int targets,double ignore=0)
        { return new WeaponDefinition { id=id,family=family,name=name,parentId=parent,tier=parent==null?0:1,cost=cost,damage=damage,interval=interval,attack=attack,targets=targets,armorIgnore=ignore,range=2.6,projectileSpeed=attack==AttackKind.Beam?0:6,status=CapabilityStatus.Implemented }; }
    }
}
