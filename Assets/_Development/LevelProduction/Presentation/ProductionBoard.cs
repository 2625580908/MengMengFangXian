using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace CuteDefense.Production.Presentation
{
    // All visible road surfaces are extruded from the same path points used by Battle.
    public sealed class ProductionBoard : MonoBehaviour
    {
        public readonly Dictionary<string,Transform> towerViews=new Dictionary<string,Transform>();
        public readonly Dictionary<string,Transform> mechanismViews=new Dictionary<string,Transform>();
        public readonly Dictionary<int,Transform> enemyViews=new Dictionary<int,Transform>();
        readonly Dictionary<int,Transform> shotViews=new Dictionary<int,Transform>();
        readonly Dictionary<string,LineRenderer> routeLines=new Dictionary<string,LineRenderer>();
        readonly List<Transform> towerLabels=new List<Transform>();
        readonly Dictionary<int,Transform> healthBars=new Dictionary<int,Transform>();
        readonly Dictionary<string,LineRenderer> beams=new Dictionary<string,LineRenderer>();
        readonly Dictionary<string,Material> materials=new Dictionary<string,Material>();
        readonly List<Mesh> meshes=new List<Mesh>();
        LineRenderer range;
        public Battle battle {get;private set;}
        public static Vector3 V(Point3 p){return new Vector3((float)p.x,(float)p.y,(float)p.z);}
        public static Color FamilyColor(string family)
        {switch(family){case "T01":return new Color(.25f,.72f,1);case "T02":return new Color(1,.57f,.27f);case "T03":return new Color(.7f,.59f,1);default:return new Color(.23f,.94f,.7f);}}
        public Material Mat(string key,Color color)
        {
            Material m;if(materials.TryGetValue(key,out m))return m;
            var shader=Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard");
            m=new Material(shader){name="Production "+key,color=color};
            if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",.35f);
            materials.Add(key,m);return m;
        }
        Transform Shape(string name,PrimitiveType type,Vector3 pos,Vector3 scale,Material material,Transform parent=null,bool collider=false)
        {
            var go=GameObject.CreatePrimitive(type);go.name=name;go.transform.SetParent(parent??transform,false);go.transform.localPosition=pos;go.transform.localScale=scale;
            go.GetComponent<Renderer>().sharedMaterial=material;
            if(!collider){var col=go.GetComponent<Collider>();col.enabled=false;if(Application.isPlaying)Destroy(col);else DestroyImmediate(col);}
            return go.transform;
        }
        public void Build(Battle source)
        {
            battle=source;
            Shape("Sandtable",PrimitiveType.Cube,new Vector3(0,-.3f,0),new Vector3((float)source.Spec.bounds.x+.7f,.35f,(float)source.Spec.bounds.z+.7f),Mat("base",new Color(.10f,.16f,.23f)));
            foreach(var road in source.Spec.roads)
            {
                var go=new GameObject(road.id);go.transform.SetParent(transform,false);
                var mesh=RoadMesh(road);meshes.Add(mesh);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=Mat("road",new Color(.26f,.36f,.45f));
                go.AddComponent<MeshCollider>().sharedMesh=mesh;
                var line=new GameObject("Lane markings").AddComponent<LineRenderer>();line.transform.SetParent(go.transform,false);
                line.useWorldSpace=false;line.positionCount=road.points.Length;line.SetPositions(road.points.Select(p=>V(p)+Vector3.up*.015f).ToArray());
                routeLines[road.id]=line;line.widthMultiplier=.04f;line.sharedMaterial=Mat("stripe",new Color(.56f,.72f,.79f));
                for(int i=1;i<road.points.Length;i++)
                {
                    var p=V(road.points[i-1]);var q=V(road.points[i]);
                    if(Math.Max(p.y,q.y)>.35)Shape("Support",PrimitiveType.Cylinder,(p+q)*.5f-Vector3.up*((p.y+q.y)*.25f+.05f),new Vector3(.16f,(p.y+q.y)*.25f+.1f,.16f),Mat("base",Color.gray));
                }
            }
            foreach(var n in source.Spec.nodes)Shape(n.id+" joint",PrimitiveType.Cylinder,V(n.position)-Vector3.up*.04f,new Vector3(.67f,.04f,.67f),Mat("road",Color.gray));
            foreach(var box in source.Spec.obstacles)Shape(box.id,PrimitiveType.Cube,V(box.center),V(box.size),Mat("obstacle",new Color(.16f,.24f,.30f)),null,true);
            int towerNumber=0;
            foreach(var t in source.Towers)
            {
                var root=new GameObject(t.slot.id).transform;root.SetParent(transform,false);root.localPosition=V(t.slot.position);towerViews.Add(t.slot.id,root);
                var mat=Mat(t.weapon.family,FamilyColor(t.weapon.family));
                Shape("Pedestal",PrimitiveType.Cylinder,new Vector3(0,-.2f,0),new Vector3(.64f,.2f,.64f),Mat("tower_base",new Color(.17f,.25f,.32f)),root);
                var body=Shape("Select tower",PrimitiveType.Cylinder,Vector3.zero,new Vector3(.46f,.2f,.46f),mat,root,true);
                var tag=body.gameObject.AddComponent<ProductionSelectable>();tag.id=t.slot.id;
                var badge=new GameObject("Tower number").AddComponent<TextMesh>();badge.transform.SetParent(root,false);badge.transform.localPosition=new Vector3(0,.75f,0);badge.transform.localRotation=Quaternion.Euler(60,0,0);towerLabels.Add(badge.transform);badge.text=(++towerNumber).ToString();badge.fontSize=42;badge.characterSize=.055f;badge.anchor=TextAnchor.MiddleCenter;
                Shape("Turret head",PrimitiveType.Sphere,new Vector3(0,.17f,0),Vector3.one*.43f,mat,root);
                Shape("Barrel",PrimitiveType.Cube,new Vector3(0,.19f,.28f),new Vector3(.16f,.16f,.5f),mat,root);
                var beam=new GameObject("Beam").AddComponent<LineRenderer>();beam.transform.SetParent(root,false);beam.positionCount=2;beam.widthMultiplier=.035f;beam.sharedMaterial=mat;beam.enabled=false;beams[t.slot.id]=beam;
            }
            foreach(var m in source.Mechanisms)
            {
                var position=V(source.Nodes[m.slot.node].position);
                Shape("Junction base",PrimitiveType.Cylinder,position-Vector3.up*.025f,new Vector3(.85f,.06f,.85f),Mat("mech_base",new Color(.19f,.35f,.4f)));
                var root=new GameObject(m.slot.id).transform;root.SetParent(transform,false);root.localPosition=position;mechanismViews.Add(m.slot.id,root);
                var plate=Shape("Switch mechanism",m.definition.kind==MechanismKind.Rotor?PrimitiveType.Cylinder:PrimitiveType.Cube,new Vector3(0,.07f,0),m.definition.kind==MechanismKind.Rotor?new Vector3(.75f,.055f,.75f):new Vector3(.75f,.11f,.4f),Mat("mechanism",new Color(.96f,.81f,.37f)),root,true);
                var tag=plate.gameObject.AddComponent<ProductionSelectable>();tag.id=m.slot.id;tag.mechanism=true;
                Shape("Route pointer",PrimitiveType.Cube,new Vector3(0,.14f,.22f),new Vector3(.09f,.06f,.45f),Mat("pointer",new Color(.18f,.23f,.28f)),root);
            }
            var entry=V(source.Nodes[source.Spec.entry].position);var exit=V(source.Nodes[source.Spec.exit].position);
            Shape("Entry",PrimitiveType.Cube,entry+Vector3.up*.22f,new Vector3(.8f,.4f,.15f),Mat("entry",new Color(.3f,.76f,.75f)));
            Shape("Base",PrimitiveType.Cube,exit+Vector3.up*.35f,new Vector3(.9f,.7f,.65f),Mat("home",new Color(.5f,.74f,1)));
            range=new GameObject("Selected range").AddComponent<LineRenderer>();range.transform.SetParent(transform,false);range.useWorldSpace=false;range.loop=true;range.positionCount=96;range.widthMultiplier=.025f;range.sharedMaterial=Mat("range",new Color(.45f,.84f,1));range.enabled=false;
            Synchronize(null);
        }
        public static Mesh RoadMesh(RouteEdge road)
        {
            var vertices=new List<Vector3>();var triangles=new List<int>();
            for(int i=1;i<road.points.Length;i++)
            {
                var a=V(road.points[i-1]);var b=V(road.points[i]);var side=Vector3.Cross(Vector3.up,(b-a).normalized).normalized*(float)road.width*.5f;
                int k=vertices.Count;var down=Vector3.down*.12f;
                vertices.AddRange(new[]{a-side,a+side,b+side,b-side,a-side+down,a+side+down,b+side+down,b-side+down});
                int[] faces={0,1,2,0,2,3,4,6,5,4,7,6,0,4,5,0,5,1,1,5,6,1,6,2,2,6,7,2,7,3,3,7,4,3,4,0};
                for(int f=0;f<faces.Length;f+=3){triangles.Add(k+faces[f]);triangles.Add(k+faces[f+2]);triangles.Add(k+faces[f+1]);}
            }
            var mesh=new Mesh{name=road.id+" generated mesh"};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }
        public void Synchronize(string selected)
        {
            foreach(var e in battle.Enemies)
            {
                Transform view;
                if(!enemyViews.TryGetValue(e.id,out view)&&e.alive)
                {
                    Color color=e.definition.armor>0?new Color(.9f,.47f,.35f):e.definition.id=="E07"?new Color(1,.82f,.3f):new Color(.95f,.6f,.65f);
                    view=Shape("Enemy "+e.id,PrimitiveType.Capsule,V(e.position),new Vector3(.25f,.22f,.25f)*(e.definition.armor>0?1.3f:1),Mat(e.definition.id,color));enemyViews.Add(e.id,view);
                    var hp=Shape("Health",PrimitiveType.Cube,new Vector3(0,1.35f,0),new Vector3(1,.1f,.1f),Mat("hp",new Color(.4f,1,.5f)),view);healthBars[e.id]=hp;
                }
                if(view==null)continue;view.gameObject.SetActive(e.alive);view.localPosition=V(e.position)+Vector3.up*.22f;if(healthBars.ContainsKey(e.id))healthBars[e.id].localScale=new Vector3((float)Math.Max(0,e.hp/e.definition.hp),.1f,.1f);
            }
            foreach(var s in battle.Shots)
            {
                Transform view;if(!shotViews.TryGetValue(s.id,out view)){view=Shape("Projectile "+s.id,PrimitiveType.Sphere,V(s.position),Vector3.one*(s.weapon.attack==AttackKind.Rolling?.19f:.09f),Mat(s.weapon.family,FamilyColor(s.weapon.family)));shotViews.Add(s.id,view);}
                view.localPosition=V(s.position);
            }
            var aliveShots=new HashSet<int>(battle.Shots.Select(s=>s.id));foreach(var key in shotViews.Keys.Where(k=>!aliveShots.Contains(k)).ToArray()){Destroy(shotViews[key].gameObject);shotViews.Remove(key);}
            foreach(var t in battle.Towers)
            {
                var target=battle.Enemies.FirstOrDefault(e=>e.id==t.focusTarget&&e.alive);
                if(target!=null){var direction=V(target.position)-towerViews[t.slot.id].localPosition;direction.y=0;if(direction.sqrMagnitude>.001f)towerViews[t.slot.id].localRotation=Quaternion.LookRotation(direction);}
                var beam=beams[t.slot.id];beam.enabled=t.weapon.attack==AttackKind.Beam&&target!=null&&battle.Phase==BattlePhase.Running&&!battle.Paused;
                if(beam.enabled){beam.SetPosition(0,transform.TransformPoint(V(t.slot.position)));beam.SetPosition(1,transform.TransformPoint(V(target.position)+Vector3.up*.15f));}
            }
            foreach(var m in battle.Mechanisms)
            {
                for(int i=0;i<m.slot.exits.Length;i++){var line=routeLines[m.slot.exits[i]];line.sharedMaterial=Mat(i==m.selected?"active_route":"inactive_route",i==m.selected?new Color(.98f,.82f,.3f):new Color(.29f,.4f,.46f));line.widthMultiplier=i==m.selected?.065f:.025f;}
                var root=mechanismViews[m.slot.id];
                var from=battle.Roads[m.slot.exits[m.selected]];var direction=V(from.points[1]-from.points[0]);
                var rotation=Quaternion.LookRotation(direction);
                if(m.Moving&&!m.waitingClear){var to=battle.Roads[m.slot.exits[m.pending]];float fraction=(float)(1-(m.completes-battle.Time)/m.definition.animation);rotation=Quaternion.Slerp(rotation,Quaternion.LookRotation(V(to.points[1]-to.points[0])),fraction);}
                root.localRotation=rotation;
                if(m.definition.kind==MechanismKind.Slide){float sign=m.selected==0?-1:1;if(m.Moving&&!m.waitingClear)sign=Mathf.Lerp(sign,-sign,(float)(1-(m.completes-battle.Time)/m.definition.animation));root.localPosition=V(battle.Nodes[m.slot.node].position)+Vector3.right*sign*.18f;}
            }
            if(Camera.main!=null)foreach(var label in towerLabels)label.rotation=Camera.main.transform.rotation;
            var tower=battle.Towers.FirstOrDefault(t=>t.slot.id==selected);range.enabled=tower!=null;
            if(tower!=null)for(int i=0;i<96;i++){float a=i*Mathf.PI*2/96;range.SetPosition(i,new Vector3((float)tower.slot.position.x+Mathf.Sin(a)*(float)tower.weapon.range,(float)tower.slot.position.y-.36f,(float)tower.slot.position.z+Mathf.Cos(a)*(float)tower.weapon.range));}
        }
        void OnDestroy(){foreach(var m in materials.Values)if(m!=null)Destroy(m);foreach(var mesh in meshes)if(mesh!=null)Destroy(mesh);}
    }
    public sealed class ProductionSelectable : MonoBehaviour
    {public string id;public bool mechanism;}
}
