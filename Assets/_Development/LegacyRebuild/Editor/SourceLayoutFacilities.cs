using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
namespace CuteDefense.LegacyRebuild.Editor
{
    public static partial class SourceLayoutBuilder
    {
        static void SourceGapLift()
        {
            // The source's vertical Cube (2) marks a change of floor between
            // road (17) and road (18), but has no walkable transfer component.
            var lower=segments.First(s=>s.source.EndsWith("road (17)")).b;
            var upper=segments.First(s=>s.source.EndsWith("road (18)")).a;
            var anchor=(lower+upper)*.5f;float rise=upper.y-lower.y;
            var go=Module("Mechanisms","M04",mechRoot);
            PrefabUtility.UnpackPrefabInstance(go,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            go.name="M04 • source vertical block transfer";
            var body=go.transform.Find("Rig_DO_NOT_REPLACE/MovingPart");
            BakeVariant(go,p=>anchor+new Vector3(p.x,(p.y-2.5075f)*rise/4.4f,p.z),body,anchor);
            motions.Add(new LegacyMotion{source="Environment/LevelRouteMesh/Cube (2)",kind="portal",id=-100,body=body,positionA=anchor,positionB=anchor,rotationA=Quaternion.identity,rotationB=Quaternion.identity,portalEntry=lower,exitA=upper,exitB=upper,triggerBounds=new Bounds(lower,Vector3.one*.5f)});
            records.Add(new{source="Environment/LevelRouteMesh/Cube (2)",kind="missing-source-floor-transfer",catalog="M04",entry=lower,exit=upper});
            changes.Add(new{source="Environment/LevelRouteMesh/Cube (2)",reason="Vertical source block replaced with a visible catalog lift and one-way floor transfer",entry=lower,exit=upper});
        }
        static void Portal(Transform st)
        {
            var e0=st.Find("TeleEnd0");var e1=st.Find("TeleEnd1");if(!e0||!e1)return;
            var c=st.GetComponents<MonoBehaviour>().FirstOrDefault(x=>x&&x.GetType().Name=="SwitchPathTeleport");
            var change=st.GetComponentsInChildren<MonoBehaviour>().FirstOrDefault(x=>x&&(Flag(x,"changeMaterial")||Flag(x,"isChangeMat")));
            int id=c?Id(c):change?Id(change):102;var deck=st.GetComponentsInChildren<MeshFilter>().FirstOrDefault(Deck);
            if(deck){var seg=ReadDeck(deck);segments.Add(seg);Road(seg.a,seg.b,seg.width,seg.source);}
            var box=st.GetComponent<BoxCollider>();var entry=deck?(ReadDeck(deck).a+ReadDeck(deck).b)*.5f:P(st.position);
            var exitA=P(e0.position);var exitB=P(e1.position);var center=(exitA+exitB)*.5f;
            var trigger=new Bounds(entry,Vector3.one*.5f);
            if(box){trigger=new Bounds(P(st.TransformPoint(box.center)),Vector3.zero);foreach(float x in new[]{-1f,1f})foreach(float y in new[]{-1f,1f})foreach(float z in new[]{-1f,1f})trigger.Encapsulate(P(st.TransformPoint(box.center+Vector3.Scale(box.size*.5f,new Vector3(x,y,z)))));}
            var go=Module("Mechanisms","M04",mechRoot);PrefabUtility.UnpackPrefabInstance(go,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);go.name="M04 • "+st.name;
            var body=go.transform.Find("Rig_DO_NOT_REPLACE/MovingPart");var forward=center-entry;forward.y=0;if(forward.magnitude<.5f)forward=Vector3.right;forward.Normalize();var side=Vector3.Cross(Vector3.up,forward);
            float upper=Mathf.Max(exitA.y,exitB.y),lower=Mathf.Min(exitA.y,exitB.y);float rise=Mathf.Max(2.2f,upper-lower);var anchor=new Vector3(center.x,(upper+lower)*.5f,center.z);
            Func<Vector3,Vector3> fit=p=>anchor+forward*p.x+side*p.z+Vector3.up*((p.y-2.5075f)*rise/4.4f);
            BakeVariant(go,fit,body,anchor);
            var movement=Vector3.up*(-rise*.5f);bool aUpper=exitA.y>=exitB.y;
            motions.Add(new LegacyMotion{source=PathOf(st),id=id,kind="portal",body=body,positionA=aUpper?anchor:anchor+movement,positionB=aUpper?anchor+movement:anchor,rotationA=Quaternion.identity,rotationB=Quaternion.identity,portalEntry=entry,exitA=exitA,exitB=exitB,triggerBounds=trigger});
            // The source transfer endpoints define navigation. Catalog fixed docks remain visible but do not invent a bypass.
            records.Add(new{source=PathOf(st),kind="mechanism",catalog="M04",sourceControl=id,entry,exitA,exitB,triggerCenter=trigger.center,triggerSize=trigger.size,variant="Single catalog ladder adapted to source floors; explicit source transfer endpoints"});
        }
        static void Tower(Component c)
        {
            string type=c.GetType().Name;string kind=type=="TurretLazer"?"penguin":type=="TurretThrowStone"?"chicken":type=="TurrentAOE"?"octopus":"crocodile";
            // Older octopus prefabs share TurretShoot with crocodiles. The authored animal
            // mesh is the identity, not that common firing component.
            if(c.GetComponentsInChildren<MeshFilter>(true).Any(m=>m.name.Contains("zhangyu")))kind="octopus";
            string key=kind=="penguin"?"Tower_03a_QIE_(1)":kind=="chicken"?"Tower_01_xiaoji":kind=="octopus"?"Tower_04_zhangyu":"Tower_02_eyu";
            Vector3 p=P(c.transform.position),end=p;var animal=c.GetComponentsInChildren<MeshFilter>().FirstOrDefault(m=>m.name.Contains(kind=="chicken"?"xiaoji":kind=="octopus"?"zhangyu":kind=="penguin"?"QIE":"eyu"));
            var forward=animal?animal.transform.forward:c.transform.forward;if(frame)forward=frame.InverseTransformDirection(forward);forward.y=0;if(forward.sqrMagnitude<.01f)forward=Vector3.forward;
            Transform startAnchor=null,endAnchor=null;
            if(kind=="penguin")
            {
                var a=Field(c,"beacon_0") as Transform;var b=Field(c,"beacon_1") as Transform;
                if(a&&b){p=P(a.position);end=P(b.position);startAnchor=Node("Beam start",root);endAnchor=Node("Beam end",root);startAnchor.position=p;endAnchor.position=end;
                    var move=b.GetComponents<MonoBehaviour>().FirstOrDefault(x=>x&&new[]{"SwitchPathMovement","DynamicSwitchPathMovement","TabletopMechanism"}.Contains(x.GetType().Name));
                    if(move){var alt=Field(move,"altTrans") is Vector3 v?v:Field(move,"alternatePosition") is Vector3 ap?ap:b.localPosition;motions.Add(new LegacyMotion{source=PathOf(b),id=Id(move),kind="beam-endpoint",body=endAnchor,positionA=end,positionB=P(b.parent?b.parent.TransformPoint(alt):alt),rotationA=Quaternion.identity,rotationB=Quaternion.identity});}
                }
                var extra=Module("Facilities",key,towerRoot);extra.name="企鹅配对端点 • "+c.name;extra.transform.position=end-Vector3.up*.6f;if(endAnchor)extra.transform.SetParent(endAnchor,true);
                if(startAnchor&&endAnchor){var g=Node("Penguin beam",root).gameObject;var line=g.AddComponent<LineRenderer>();line.positionCount=2;line.SetPositions(new[]{p,end});line.startWidth=line.endWidth=.04f;line.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Development/LevelProduction/CompactCatalogLayout/Materials/Penguin purple.mat");var beam=g.AddComponent<LegacyBeamView>();beam.start=startAnchor;beam.end=endAnchor;}
            }
            var go=Module("Facilities",key,towerRoot);go.name=kind+" • "+c.name;go.transform.position=p-Vector3.up*.6f;go.transform.rotation=Quaternion.LookRotation(forward);
            var t=new LegacyTower{source=PathOf(c.transform),kind=kind,model=go.transform,position=p,forward=forward.normalized,beamEnd=end,beamStartAnchor=startAnchor,beamEndAnchor=endAnchor,range=(Field(c,"range") is float range?range:3)*scale};towers.Add(t);
            records.Add(new{source=t.source,kind="tower",animal=kind,sourcePosition=p,sourceForward=forward,sourceBeamEnd=end});
        }
        static void Correct()
        {
            // Level_9's authored interfaces already form a route. Its overlapping
            // source plates make proximity-based seam candidates block that route.
            if(level!="Level_9")RepairSeams();map.surfaces=surfaces.ToArray();Bounds();
            using(var nav=new LegacyNavigation(map))
            {
                nav.Build();var beforeEntry=map.entry;var beforeFinish=map.finish;
                map.entry=Project(map.entry);map.finish=Project(map.finish);
                changes.Add(new{reason="Spawn and finish projected onto nearest real source road",beforeEntry,afterEntry=map.entry,beforeFinish,afterFinish=map.finish});
                foreach(var m in motions.Where(x=>x.kind=="portal")){var before=new{m.portalEntry,m.exitA,m.exitB};m.portalEntry=Project(m.portalEntry);m.exitA=Project(m.exitA);m.exitB=Project(m.exitB);changes.Add(new{source=m.source,reason="Source transfer endpoints projected onto authored road surfaces",before,after=new{m.portalEntry,m.exitA,m.exitB}});}
            }
            RepairDisconnectedInterfaces();PruneRedundantSeams();map.surfaces=surfaces.ToArray();Bounds();RepairTowerContact();
            foreach(var pair in new[]{Tuple.Create("Start",map.entry),Tuple.Create("Finish",map.finish)}){var g=Module("Roads",pair.Item1,roadRoot);g.transform.position=pair.Item2+Vector3.up*.015f;g.name=pair.Item1;}
        }
        static Vector3 Project(Vector3 p)
        {
            // Closest point on source-oriented rectangular road top, including slopes.
            return segments.Select(s=>{var d=s.b-s.a;var q=s.a+Mathf.Clamp01(Vector3.Dot(p-s.a,d)/d.sqrMagnitude)*d;var side=Vector3.Cross(Vector3.up,d).normalized;return q+side*Mathf.Clamp(Vector3.Dot(p-q,side),-s.width*.3f,s.width*.3f);}).OrderBy(q=>Vector3.Distance(q,p)).First();
        }
    }
}
