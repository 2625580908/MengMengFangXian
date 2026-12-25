using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using CuteDefense.LegacyRebuild;

namespace CuteDefense.CampaignArt.Editor
{
    // Editor-only scene construction. LegacyMap is passive pose/navigation metadata;
    // no Viewer, enemy, weapon, input or game manager is added to the Art scenes.
    public static partial class CampaignArtBuilder
    {
        public const string Output="Assets/_Development/ArchivedArt/CampaignArt_Rejected_20260926";
        const string Template="Assets/_Game/Art/Environment/CH01_Forest/MonumentCourt";
        public const string Evidence="Docs/Design/Campaign/Production";
        static Transform root,architecture,roads,moving,animals,plants;
        static LegacyMap map;
        static string key,folder;
        static int meshIndex;
        static Material ivory,wall,bridge,metal,dark,water,leaf,young,plum,entryColor,exitColor;
        static UnityEngine.Object[] kit;
        static List<MeshFilter> surfaces;
        static List<LegacyMotion> motions;
        static List<LegacyTower> towers;
        static List<object> changes;
        static readonly Dictionary<string,Mesh> primitives=new Dictionary<string,Mesh>();
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        static Transform Node(string name,Transform parent){var t=new GameObject(name).transform;t.SetParent(parent,false);return t;}
        static Color C(string s){ColorUtility.TryParseHtmlString("#"+s,out var c);return c;}
        sealed class Shape
        {
            public List<Vector3> v=new List<Vector3>();public List<int> t=new List<int>();
            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal)
            {if(Vector3.Dot(Vector3.Cross(b-a,c-a),normal)<0){var q=b;b=d;d=q;}int n=v.Count;v.AddRange(new[]{a,b,c,d});t.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});}
            public void Tri(Vector3 a,Vector3 b,Vector3 c,Vector3 normal)
            {if(Vector3.Dot(Vector3.Cross(b-a,c-a),normal)<0){var q=b;b=c;c=q;}int n=v.Count;v.AddRange(new[]{a,b,c});t.AddRange(new[]{n,n+1,n+2});}
            public void Box(Vector3 p,Vector3 s)
            {
                var a=p-s/2;var b=p+s/2;
                Quad(V(a.x,b.y,a.z),V(b.x,b.y,a.z),V(b.x,b.y,b.z),V(a.x,b.y,b.z),Vector3.up);
                Quad(V(a.x,a.y,a.z),V(b.x,a.y,a.z),V(b.x,a.y,b.z),V(a.x,a.y,b.z),Vector3.down);
                Quad(V(a.x,a.y,a.z),V(a.x,b.y,a.z),V(a.x,b.y,b.z),V(a.x,a.y,b.z),Vector3.left);
                Quad(V(b.x,a.y,a.z),V(b.x,b.y,a.z),V(b.x,b.y,b.z),V(b.x,a.y,b.z),Vector3.right);
                Quad(V(a.x,a.y,a.z),V(b.x,a.y,a.z),V(b.x,b.y,a.z),V(a.x,b.y,a.z),Vector3.back);
                Quad(V(a.x,a.y,b.z),V(b.x,a.y,b.z),V(b.x,b.y,b.z),V(a.x,b.y,b.z),Vector3.forward);
            }
            public void Cylinder(float radius,float height,int n)
            {for(int i=0;i<n;i++){float a=2*Mathf.PI*i/n,b=2*Mathf.PI*(i+1)/n;var x=V(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius);var z=V(Mathf.Cos(b)*radius,0,Mathf.Sin(b)*radius);var up=Vector3.up*height;Quad(x,z,z+up,x+up,x+z);Tri(up,x+up,z+up,Vector3.up);Tri(Vector3.zero,z,x,Vector3.down);}}
            public Mesh Mesh(string name){var m=new Mesh{name=name,indexFormat=v.Count>65500?IndexFormat.UInt32:IndexFormat.UInt16};m.SetVertices(v);m.SetTriangles(t,0);m.RecalculateNormals();m.RecalculateBounds();return m;}
        }
        static Mesh SaveMesh(Mesh mesh,string name)
        {
            mesh.name=name;string path=folder+"/Meshes/"+name+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(old){EditorUtility.CopySerialized(mesh,old);UnityEngine.Object.DestroyImmediate(mesh);EditorUtility.SetDirty(old);return old;}
            AssetDatabase.CreateAsset(mesh,path);return mesh;
        }
        static MeshFilter Put(string name,Shape shape,Material mat,Transform parent)
        {return MeshObject(name,SaveMesh(shape.Mesh(name),(meshIndex++).ToString("D4")),mat,parent);}
        static MeshFilter MeshObject(string name,Mesh mesh,Material mat,Transform parent)
        {var t=Node(name,parent);var f=t.gameObject.AddComponent<MeshFilter>();f.sharedMesh=mesh;var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;return f;}
        static Transform Box(string name,Vector3 p,Vector3 size,Material mat,Transform parent=null)
        {
            if(!primitives.TryGetValue("box",out var mesh)){var s=new Shape();s.Box(Vector3.zero,Vector3.one);mesh=SaveMesh(s.Mesh("Shared box"),"Box");primitives["box"]=mesh;}
            var t=MeshObject(name,mesh,mat,parent?parent:architecture).transform;t.localPosition=p;t.localScale=size;return t;
        }
        static Transform Cylinder(string name,Vector3 p,float radius,float h,Material mat,Transform parent=null,int sides=16)
        {
            string id="cylinder"+sides;
            if(!primitives.TryGetValue(id,out var mesh)){var s=new Shape();s.Cylinder(1,1,sides);mesh=SaveMesh(s.Mesh(id),id);primitives[id]=mesh;}
            var t=MeshObject(name,mesh,mat,parent?parent:architecture).transform;t.localPosition=p;t.localScale=V(radius,h,radius);return t;
        }
        static Material CopyMat(string source,string name,float gradientBase=0,float gradientHeight=12)
        {
            string p=folder+"/Materials/"+name+".mat";var original=AssetDatabase.LoadAssetAtPath<Material>(Template+"/Materials/"+source+".mat");
            if(!original)throw new Exception("Missing template material "+source);
            var m=AssetDatabase.LoadAssetAtPath<Material>(p);if(!m){m=new Material(original);AssetDatabase.CreateAsset(m,p);}else EditorUtility.CopySerialized(original,m);
            m.name=name;m.SetFloat("_GradientBase",gradientBase);m.SetFloat("_GradientHeight",gradientHeight);EditorUtility.SetDirty(m);return m;
        }
        static void Palette()
        {
            ivory=CopyMat("01 Limestone","Road ivory");wall=CopyMat("02 Apricot plaster","Mint lavender walls",.34f,12);
            bridge=CopyMat("03 Coral movable deck","Coral bridge");metal=CopyMat("06 Saffron interaction","Brass edge");dark=CopyMat("05 Petrol structure","Structural dark");
            water=CopyMat("07 Lagoon","Lagoon");leaf=CopyMat("10 Cypress","Cypress");young=CopyMat("14 Young foliage","Young foliage");plum=CopyMat("19 Plum foliage","Plum foliage");
            entryColor=CopyMat("17 Cobalt entry","Entry cobalt",0,3.5f);exitColor=CopyMat("18 Vermilion exit","Exit coral",0,3.5f);
        }
        static void Surface(MeshFilter mf){surfaces.Add(mf);mf.gameObject.AddComponent<MeshCollider>().sharedMesh=mf.sharedMesh;}
        static void Walk(string name,Vector3 a,Vector3 b,float width,Material mat,Transform parent,float thickness=.28f)
        {
            var right=Vector3.Cross(Vector3.up,b-a).normalized*width/2;var d=Vector3.down*thickness;
            var s=new Shape();s.Quad(a-right,a+right,b+right,b-right,Vector3.up);Surface(Put(name+" · surface",s,mat,parent));
            s=new Shape();s.Quad(a-right,a+right,a+right+d,a-right+d,a-b);s.Quad(b-right,b+right,b+right+d,b-right+d,b-a);
            s.Quad(a-right,b-right,b-right+d,a-right+d,-right);s.Quad(a+right,b+right,b+right+d,a+right+d,right);s.Quad(a-right+d,a+right+d,b+right+d,b-right+d,Vector3.down);Put(name+" · fascia",s,mat,parent);
        }
        static void Strip(string name,Vector3 a,Vector3 b,float width,Material mat,Transform parent)
        {var s=new Shape();var side=Vector3.Cross(Vector3.up,b-a).normalized*width/2;s.Quad(a-side,a+side,b+side,b-side,Vector3.up);Put(name,s,mat,parent);}
        static void Ring(string name,Vector3 center,float radius,float width,Material mat,Transform parent,float start=0,float end=360)
        {var s=new Shape();for(int i=0;i<32;i++){float a=Mathf.Lerp(start,end,i/32f)*Mathf.Deg2Rad,b=Mathf.Lerp(start,end,(i+1)/32f)*Mathf.Deg2Rad;Vector3 P(float r,float t)=>center+V(Mathf.Cos(t)*r,0,Mathf.Sin(t)*r);s.Quad(P(radius-width/2,a),P(radius+width/2,a),P(radius+width/2,b),P(radius-width/2,b),Vector3.up);}Put(name,s,mat,parent);}
        static void Beam(string name,Vector3 a,Vector3 b,float width,float depth,Material mat,Transform parent)
        {var t=Box(name,(a+b)/2,V(width,depth,Vector3.Distance(a,b)),mat,parent);t.localRotation=Quaternion.LookRotation(b-a);}
        static void Arch(string name,Vector3 center,float span,float top,float yaw,Material mat)
        {
            float bottom=.34f,depth=.68f,pier=.34f,r=(span-pier)/2,spring=top-r-.35f;
            if(spring<.65f)return;
            var g=Node(name,architecture);g.localPosition=center;g.localRotation=Quaternion.Euler(0,yaw,0);
            foreach(float x in new[]{-span/2,span/2}){Box("Pier",V(x,(top+bottom)/2,0),V(pier,top-bottom,depth),mat,g);Box("Foot",V(x,.47f,0),V(.46f,.26f,depth+.16f),ivory,g);}
            var s=new Shape();for(int i=0;i<16;i++){float a=Mathf.PI*i/16,b=Mathf.PI*(i+1)/16;var p=V(Mathf.Cos(a)*r,spring+Mathf.Sin(a)*r,0);var q=V(Mathf.Cos(b)*r,spring+Mathf.Sin(b)*r,0);var f=Vector3.forward*depth/2;s.Quad(p+f,q+f,V(q.x,top,depth/2),V(p.x,top,depth/2),Vector3.forward);s.Quad(p-f,q-f,V(q.x,top,-depth/2),V(p.x,top,-depth/2),Vector3.back);s.Quad(p-f,p+f,q+f,q-f,-V((p.x+q.x)/2,(p.y+q.y)/2-spring,0));s.Quad(V(p.x,top,-depth/2),V(p.x,top,depth/2),V(q.x,top,depth/2),V(q.x,top,-depth/2),Vector3.up);}Put("Open arch vault",s,mat,g);
        }
        static void Arcade(string name,Vector3 a,Vector3 b)
        {
            float len=Vector3.Distance(a,b);int count=Mathf.Max(1,Mathf.RoundToInt(len/3.5f));float span=len/count;float yaw=Mathf.Abs(b.x-a.x)>Mathf.Abs(b.z-a.z)?0:90;
            for(int i=0;i<count;i++){var c=Vector3.Lerp(a,b,(i+.5f)/count);Arch(name+" "+i,V(c.x,0,c.z),span,c.y-.28f,yaw,c.y>8?wall:ivory);}
        }
        static void Gate(string name,Vector3 p,float yaw,bool entry)
        {
            var g=Node(name,architecture);g.localPosition=p;g.localRotation=Quaternion.Euler(0,yaw,0);var mat=entry?entryColor:exitColor;
            foreach(float x in new[]{-.92f,.92f}){Box("Portal pier",V(x,1.03f,0),V(.32f,2.06f,.7f),mat,g);Box("Capital",V(x,2.12f,0),V(.46f,.16f,.84f),mat,g);}
            Box("Lintel",V(0,2.35f,0),V(2.18f,.32f,.76f),mat,g);
            var s=new Shape();float w=1.22f,z=.64f,y=2.52f;
            s.Quad(V(-w,y,-z),V(0,y+.75f,-z),V(0,y+.75f,z),V(-w,y,z),V(-1,1,0));s.Quad(V(w,y,-z),V(0,y+.75f,-z),V(0,y+.75f,z),V(w,y,z),V(1,1,0));s.Tri(V(-w,y,-z),V(w,y,-z),V(0,y+.75f,-z),Vector3.back);s.Tri(V(-w,y,z),V(w,y,z),V(0,y+.75f,z),Vector3.forward);Put("Folded roof",s,mat,g);
        }
        static void Tree(Vector3 p,float size,int color)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Template+"/Prefabs/ForestTree.prefab");var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,plants);go.name="Forest planting";go.transform.localPosition=p;go.transform.localScale=Vector3.one*size;
            foreach(var r in go.GetComponentsInChildren<MeshRenderer>())if(r.name.Contains("10")||r.name.Contains("09")){r.sharedMaterial=color==2?plum:color==1?young:leaf;PrefabUtility.RecordPrefabInstancePropertyModifications(r);}
        }
        static void Detail(string meshName,string name,Vector3 p,Vector3 size,Material mat,Transform parent)
        {var mesh=kit.OfType<Mesh>().First(m=>m.name==meshName);var t=MeshObject(name,mesh,mat,parent).transform;t.localPosition=p;t.localScale=size;}
        static void StaticAnimal(Transform source,Vector3 p,string kind,int index)
        {
            var station=Node("Animal terrace "+index.ToString("D2"),animals);
            // Geometry is baked in root-local coordinates so the shader's vertical gradient is stable.
            float h=p.y;Cylinder("Independent column",V(p.x,.34f,p.z),.86f,h-.34f,wall,station,8);Cylinder("Column foot",V(p.x,.34f,p.z),.96f,.2f,ivory,station,8);Cylinder("Column capital",V(p.x,h-.22f,p.z),1.05f,.22f,ivory,station,8);
            var model=Node(kind+" · original materials",station);model.localPosition=p;
            foreach(var mf in source.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer=mf.GetComponent<MeshRenderer>();if(!renderer||!renderer.enabled||!mf.gameObject.activeInHierarchy||mf.GetComponent<TextMesh>())continue;
                if(mf.name.Contains("Foot")||mf.name.Contains("island")||mf.name.Contains("pedestal"))continue;
                var g=Node(mf.name,model);var mesh=UnityEngine.Object.Instantiate(mf.sharedMesh);var matrix=source.worldToLocalMatrix*mf.transform.localToWorldMatrix;mesh.vertices=mesh.vertices.Select(matrix.MultiplyPoint3x4).ToArray();mesh.normals=mesh.normals.Select(n=>matrix.inverse.transpose.MultiplyVector(n).normalized).ToArray();mesh.RecalculateBounds();
                g.gameObject.AddComponent<MeshFilter>().sharedMesh=SaveMesh(mesh,"Animal_"+index+"_"+(meshIndex++));var r=g.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=renderer.sharedMaterials;r.shadowCastingMode=ShadowCastingMode.Off;
            }
            towers.Add(new LegacyTower{source=source.name,kind=kind,model=model,position=p+Vector3.up*.6f,range=0,forward=Vector3.forward});
        }
        static void Frame(float minX,float maxX,float minZ,float maxZ)
        {
            var c=V((minX+maxX)/2,0,(minZ+maxZ)/2);float w=maxX-minX,d=maxZ-minZ;
            Box("Sandtable foundation",c+Vector3.down*.15f,V(w,.6f,d),wall);Box("Quiet lagoon",c+Vector3.up*.29f,V(w-.6f,.06f,d-.6f),water);
            foreach(float x in new[]{minX+.15f,maxX-.15f})Box("Perimeter",V(x,.32f,c.z),V(.3f,.34f,d),ivory);
            foreach(float z in new[]{minZ+.15f,maxZ-.15f})Box("Perimeter",V(c.x,.32f,z),V(w-.6f,.34f,.3f),ivory);
        }
        static void PlantBed(Vector3 p,float size,int color)
        {Box("Garden island",p-Vector3.up*.18f,V(2.7f,.36f,3.0f)*size,ivory);Tree(p+V(.15f,0,-.3f)*size,size,color);Detail("ForestCanopy","Small shrub",p+V(-.7f,.25f,.75f)*size,V(.7f,.6f,.6f)*size,young,plants);}
        static void BridgeTrim(Transform body,Vector3 a,Vector3 b,float width)
        {
            var side=Vector3.Cross(Vector3.up,b-a).normalized;
            foreach(float sign in new[]{-1f,1f})Beam("Brass bridge edge",a+side*(width/2-.02f)*sign+Vector3.down*.025f,b+side*(width/2-.02f)*sign+Vector3.down*.025f,.055f,.06f,metal,body);
            for(int i=1;i<4;i++){var p=Vector3.Lerp(a,b,i/4f)+Vector3.up*.006f;Strip("Deck inset",p-side*(width/2-.08f),p+side*(width/2-.08f),.015f,dark,body);}
        }
        static void Level12(LegacyMap old)
        {
            // Preserve the source's six-road topology, normalizing sub-tile gaps and tiny height mismatches.
            Walk("Entrance gallery",V(-18,12,-10),V(-9.625f,12,-10),1.25f,ivory,roads);
            Walk("Pivot docking shoe",V(-9.625f,11.88f,-10),V(-8.8f,11.88f,-10),1.25f,ivory,roads,.1f);
            Walk("North docking shoe",V(-9,11.88f,.24f),V(-9,11.88f,.6f),1.25f,ivory,roads,.1f);
            Walk("East docking shoe",V(1.24f,11.88f,-10),V(1.55f,11.88f,-10),1.25f,ivory,roads,.1f);
            Walk("Upper landing",V(-18,12,1),V(-8.4f,12,1),1.25f,ivory,roads);
            Walk("Right descent",V(2,12,-10),V(2,5.6f,-2),1.25f,ivory,roads);
            Walk("Lower right gallery",V(2,5.6f,-2),V(2,5.6f,9.6f),1.25f,ivory,roads);
            Walk("Lower crossing",V(-18,5.6f,9.6f),V(2.6f,5.6f,9.6f),1.25f,ivory,roads);
            Walk("Upper corner landing",V(2,12,-10.65f),V(2,12,-9.99f),1.25f,ivory,roads);
            Arcade("Entrance open arcade",V(-18,12,-10),V(-9,12,-10));Arcade("Upper sluice arcade",V(-18,12,1),V(-9,12,1));
            Arcade("Lower water arcade",V(-18,5.6f,9.6f),V(2,5.6f,9.6f));Arcade("Right garden arcade",V(2,5.6f,-2),V(2,5.6f,9.6f));
            // The ramp uses narrow supports; the outer face remains open to the courtyard.
            foreach(float t in new[]{.12f,.52f,.88f}){var p=Vector3.Lerp(V(2,12,-10),V(2,5.6f,-2),t);Box("Descent pier",V(p.x,(p.y-.28f+.34f)/2,p.z),V(.5f,p.y-.62f,.6f),wall);}
            var rotor=Node("M01 · leaf-wheel rotation",moving);rotor.localPosition=V(-9,12,-10);
            Walk("Rotor bridge",V(0,0,0),V(0,0,10.28f),1.25f,bridge,rotor,.1f);BridgeTrim(rotor,Vector3.zero,V(0,0,10.28f),1.25f);
            Ring("Rotation inlay",V(0,.012f,1),.3f,.055f,ivory,rotor,25,320);Detail("PivotGearRing","Rotation bearing",V(-9,11.5f,-10),Vector3.one*.7f,metal,architecture);
            Box("Rotor axle",V(-9,6,-10),V(.25f,10.8f,.25f),dark);
            motions.Add(new LegacyMotion{id=2,kind="end-rotation",source="Level_1_2/M01",body=rotor,positionA=rotor.localPosition,positionB=rotor.localPosition,rotationA=Quaternion.identity,rotationB=Quaternion.Euler(0,90,0)});
            var slider=Node("M03 · sluice slide",moving);slider.localPosition=V(-9,12,1.625f);var end=V(0,-6.4f,7.35f);
            Walk("Sluice bridge",Vector3.zero,end,1.25f,bridge,slider);BridgeTrim(slider,Vector3.zero,end,1.25f);
            foreach(float t in new[]{.045f,.955f}){var p=slider.localPosition+end*t;Beam("Sluice under-rail",p+V(-8.4f,-.66f,0),p+V(.4f,-.66f,0),.12f,.16f,metal,architecture);Box("Sluice carriage",end*t+Vector3.down*.44f,V(1.35f,.2f,.36f),dark,slider);Detail("PivotGearRing","Slide pinion",end*t+V(.74f,-.4f,0),Vector3.one*.25f,metal,slider);}
            var icon=Node("Translation inlay",slider);icon.localPosition=end*.5f+Vector3.up*.012f;icon.localRotation=Quaternion.LookRotation(end.normalized);
            Strip("Slide arrow shaft",V(-.33f,.003f,0),V(.33f,.003f,0),.045f,ivory,icon);
            foreach(float sign in new[]{-1f,1f}){var s=new Shape();s.Tri(V(sign*.38f,.006f,0),V(sign*.18f,.006f,.14f),V(sign*.18f,.006f,-.14f),Vector3.up);Put("Slide arrow head",s,ivory,icon);}
            motions.Add(new LegacyMotion{id=1,kind="translation",source="Level_1_2/M03",body=slider,positionA=slider.localPosition,positionB=slider.localPosition+Vector3.left*8,rotationA=Quaternion.identity,rotationB=Quaternion.identity});
            var seats=new[]{V(-20.5f,5.6f,9.6f),V(4.5f,5.6f,-2),V(-5.9f,5.6f,12.4f),V(-12,12,-7.5f),V(-5.2f,12,2.4f)};
            for(int i=0;i<old.towers.Length;i++)StaticAnimal(old.towers[i].model,seats[i],old.towers[i].kind,i+1);
            Gate("Blue entry pavilion",V(-17.4f,12,-10),90,true);Gate("Coral exit pavilion",V(2,5.6f,9.6f),0,false);
            Frame(-23.4f,7.3f,-13.8f,16.1f);
            PlantBed(V(-20.8f,.55f,-10.8f),1.12f,0);PlantBed(V(4.8f,.55f,-10.5f),1,2);PlantBed(V(4.9f,.55f,12.8f),1.1f,0);PlantBed(V(-19.7f,.55f,13.5f),.9f,1);
            PlantBed(V(-21,.55f,1.4f),.9f,0);PlantBed(V(-2.5f,.55f,13.6f),.65f,2);
            Detail("SpringBasin","Small courtyard spring",V(-3.8f,.34f,4.5f),Vector3.one*1.45f,ivory,architecture);Cylinder("Spring water",V(-3.8f,.72f,4.5f),1.25f,.03f,water);Ring("Spring ripple",V(-3.8f,.756f,4.5f),.7f,.035f,ivory,architecture);
            foreach(var p in new[]{V(-15,.335f,-5),V(-5,.335f,-5),V(-13,.335f,6),V(-3,.335f,11.7f)}){Detail("LilyPad","Water lilies",p,Vector3.one*.8f,young,plants);Ring("Quiet water ring",p+V(1,0,.7f),.55f,.025f,ivory,plants,20,180);}
            map.entry=V(-17.4f,12,-10);map.finish=V(2,5.6f,9.6f);
            changes.Add(new{kind="Authored interface normalization",reason="Preserved six-road two-floor topology, pivot rotation 90 degrees and lateral slide; snapped floors and docking faces to eliminate legacy sub-tile gaps.",highY=12,lowY=5.6,rotationPivot=V(-9,12,-10),slideTravel=8,originalSlideTravel=Vector3.Distance(old.motions.First(m=>m.kind=="translation").positionA,old.motions.First(m=>m.kind=="translation").positionB),animalCount=5});
        }
        public static string BuildLevel12()=>BuildScene("CH01_02","MossBridge","Assets/_Development/LegacyRebuild/Scenes/Level_1_2_Rebuilt.unity",1,Level12);
        static string BuildScene(string id,string slug,string sourcePath,int chapter,Action<LegacyMap> compose)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Edit mode required; active play session is preserved.");
            key=id;folder=Output+"/LevelAssets/"+key;string target=Output+"/Scenes/"+id.Substring(0,4)+"/"+id+"_"+slug+"_Art.unity";
            var existing=SceneManager.GetSceneByPath(target);if(existing.isLoaded)throw new Exception("Close the generated target before rebuilding: "+target);
            foreach(var dir in new[]{folder+"/Meshes",folder+"/Materials",Path.GetDirectoryName(target),Evidence+"/"+key})Directory.CreateDirectory(dir);
            primitives.Clear();meshIndex=0;surfaces=new List<MeshFilter>();motions=new List<LegacyMotion>();towers=new List<LegacyTower>();changes=new List<object>();
            var previous=SceneManager.GetActiveScene();var source=EditorSceneManager.OpenPreviewScene(sourcePath);Scene scene=default;
            try
            {
                var old=source.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<LegacyMap>(true)).First();old.SetMask(0);
                scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);SceneManager.SetActiveScene(scene);
                root=Node(id+" · "+slug+" · ART",null);architecture=Node("01 Architecture",root);roads=Node("02 Walkable surfaces",root);moving=Node("03 Moving architecture",root);animals=Node("04 Independent animal terraces",root);plants=Node("05 Forest planting",root);
                map=root.gameObject.AddComponent<LegacyMap>();map.enabled=false;map.sourceScene=old.sourceScene;map.geometry=root;map.revision=1;Palette();kit=AssetDatabase.LoadAllAssetsAtPath(Template+"/Models/ForestCourt_ReusableKit.fbx");
                ChapterPalette(chapter);compose(old);BakeArchitecturalCoordinates();
                map.surfaces=surfaces.ToArray();map.motions=motions.ToArray();map.towers=towers.ToArray();map.controls=motions.Select(m=>m.id).Distinct().OrderBy(x=>x).ToArray();
                root.localScale=Vector3.one*.025f;map.units=map.sourceScale=.025f;map.entry=root.TransformPoint(map.entry);map.finish=root.TransformPoint(map.finish);foreach(var t in map.towers)t.position=root.TransformPoint(t.position);
                foreach(var motion in map.motions.Where(m=>m.kind=="portal")){motion.portalEntry=root.TransformPoint(motion.portalEntry);motion.exitA=root.TransformPoint(motion.exitA);motion.exitB=root.TransformPoint(motion.exitB);motion.triggerBounds=new Bounds(root.TransformPoint(motion.triggerBounds.center),motion.triggerBounds.size*map.units);}
                map.bounds=new Bounds(root.position,Vector3.zero);foreach(var r in root.GetComponentsInChildren<Renderer>())map.bounds.Encapsulate(r.bounds);
                var cam=Node("Preview camera",root).gameObject.AddComponent<Camera>();map.view=cam;cam.orthographic=true;cam.nearClipPlane=.005f;cam.farClipPlane=20;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=C("DADAD0");cam.enabled=true;SetCamera(cam,map.bounds,new Vector3(-1,1.6f,1.5f));
                foreach(var guid in AssetDatabase.FindAssets("",new[]{folder})){var asset=AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath(guid));if(asset)AssetDatabase.SaveAssetIfDirty(asset);}
                if(!EditorSceneManager.SaveScene(scene,target))throw new Exception("Could not save "+target);
                File.WriteAllText(Evidence+"/"+key+"/design-changes.json",LegacyJson.Write(new{source=map.sourceScene,target,scope="Scene art only",changes}));
                return target;
            }
            finally{EditorSceneManager.ClosePreviewScene(source);if(scene.IsValid())EditorSceneManager.CloseScene(scene,true);if(previous.IsValid()&&previous.isLoaded)SceneManager.SetActiveScene(previous);}
        }
        static void SetCamera(Camera cam,Bounds bounds,Vector3 direction)
        {
            cam.aspect=1.333333f;cam.transform.position=bounds.center+direction.normalized*bounds.size.magnitude*2;cam.transform.LookAt(bounds.center);var inv=Quaternion.Inverse(cam.transform.rotation);float size=0;
            foreach(float x in new[]{-1f,1f})foreach(float y in new[]{-1f,1f})foreach(float z in new[]{-1f,1f}){var p=inv*Vector3.Scale(bounds.extents,V(x,y,z));size=Mathf.Max(size,Mathf.Abs(p.y),Mathf.Abs(p.x)/cam.aspect);}cam.orthographicSize=size*1.12f;
        }
        static void BakeArchitecturalCoordinates()
        {
            // This shader uses mesh-local Y. Bake primitive placements relative to their
            // authored group so a 12-unit column has a 12-unit gradient, not a unit gradient.
            foreach(var mf in root.GetComponentsInChildren<MeshFilter>())
            {
                if(mf.transform.IsChildOf(animals)&&mf.transform.parent.name.Contains("original materials"))continue;
                if(mf.transform.IsChildOf(plants))continue;
                if(mf.name.StartsWith("Source deck"))continue;
                var t=mf.transform;if(t.localPosition==Vector3.zero&&t.localRotation==Quaternion.identity&&t.localScale==Vector3.one)continue;
                var matrix=Matrix4x4.TRS(t.localPosition,t.localRotation,t.localScale);var mesh=UnityEngine.Object.Instantiate(mf.sharedMesh);
                mesh.vertices=mesh.vertices.Select(matrix.MultiplyPoint3x4).ToArray();mesh.normals=mesh.normals.Select(n=>matrix.inverse.transpose.MultiplyVector(n).normalized).ToArray();mesh.RecalculateBounds();
                mf.sharedMesh=SaveMesh(mesh,"Baked_"+(meshIndex++));t.localPosition=Vector3.zero;t.localRotation=Quaternion.identity;t.localScale=Vector3.one;
                var collider=mf.GetComponent<MeshCollider>();if(collider)collider.sharedMesh=mf.sharedMesh;
            }
        }
        public static string ValidateLevel12()=>ValidateScene("CH01_02","MossBridge");
        public static string ValidateScene(string id,string slug)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new Exception("Scene review requires Edit mode; active play session is preserved.");
            string path=Output+"/Scenes/"+id.Substring(0,4)+"/"+id+"_"+slug+"_Art.unity",dir=Evidence+"/"+id;
            var navProject=Unsupported.GetSerializedAssetInterfaceSingleton("NavMeshProjectSettings");
            string navSnapshot=EditorJsonUtility.ToJson(navProject);bool navWasDirty=EditorUtility.IsDirty(navProject);
            var scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
            try
            {
                var m=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<LegacyMap>()).First();var states=new List<object>();
                using(var nav=new LegacyNavigation(m))for(int mask=0;mask<(1<<m.controls.Length);mask++){m.SetMask(mask);nav.Build();var q=nav.Query(mask);states.Add(new{mask,q.complete,q.startSnap,q.endSnap,q.length});}
                m.SetMask(0);foreach(var v in new[]{new{n="overview",d=V(-1,1.6f,1.5f)},new{n="reverse",d=V(1,1.45f,-1.65f)},new{n="top",d=V(0,1,-.001f)},new{n="low",d=V(-.4f,.55f,1.6f)}})Capture(m,dir+"/"+v.n+".png",v.d);
                m.SetMask((1<<m.controls.Length)-1);Capture(m,dir+"/alternate.png",V(-1,1.6f,1.5f));m.SetMask(0);
                var filters=m.GetComponentsInChildren<MeshFilter>();var renderers=m.GetComponentsInChildren<MeshRenderer>();var scripts=m.GetComponentsInChildren<MonoBehaviour>(true);
                var clearance=CampaignArtClearance.Check(m);
                var report=new{scene=path,states,clearance,triangles=filters.Where(f=>f.sharedMesh).Sum(f=>f.sharedMesh.triangles.Length/3),renderers=renderers.Length,materials=renderers.SelectMany(r=>r.sharedMaterials).Distinct().Count(),missingMeshes=filters.Count(f=>!f.sharedMesh),missingMaterials=renderers.Count(r=>r.sharedMaterials.Any(mat=>!mat)),scripts=scripts.Select(s=>s?s.GetType().FullName:"MISSING").Distinct().ToArray(),unexpectedScripts=scripts.Count(s=>!s||s.GetType()!=typeof(LegacyMap)),physicalBounds=m.bounds.size,scope="Saved scene reopened; isolated navigation, actual Unity renders and sampled deck clearance. No runtime combat or device test."};
                File.WriteAllText(dir+"/validation.json",LegacyJson.Write(report));return LegacyJson.Write(report);
            }
            finally{EditorSceneManager.CloseScene(scene,true);EditorJsonUtility.FromJsonOverwrite(navSnapshot,navProject);if(!navWasDirty)EditorUtility.ClearDirty(navProject);}
        }
        static void Capture(LegacyMap m,string file,Vector3 direction)
        {
            var cam=m.view;var pos=cam.transform.position;var rot=cam.transform.rotation;float size=cam.orthographicSize;int mask=cam.cullingMask;
            var external=UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r=>r.gameObject.scene!=m.gameObject.scene&&r.enabled).ToArray();
            var lights=UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l=>l.gameObject.scene!=m.gameObject.scene&&l.enabled).ToArray();
            SetCamera(cam,m.bounds,direction);var rt=RenderTexture.GetTemporary(1600,1200,24,RenderTextureFormat.ARGB32);var previous=RenderTexture.active;var oldTarget=cam.targetTexture;Texture2D tex=null;
            try{foreach(var r in external)r.enabled=false;foreach(var l in lights)l.enabled=false;cam.cullingMask=~0;cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;tex=new Texture2D(1600,1200,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1600,1200),0,0);tex.Apply();File.WriteAllBytes(file,tex.EncodeToPNG());}
            finally{foreach(var r in external)if(r)r.enabled=true;foreach(var l in lights)if(l)l.enabled=true;cam.cullingMask=mask;cam.transform.SetPositionAndRotation(pos,rot);cam.orthographicSize=size;cam.targetTexture=oldTarget;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(rt);if(tex)UnityEngine.Object.DestroyImmediate(tex);}
        }
    }
}
