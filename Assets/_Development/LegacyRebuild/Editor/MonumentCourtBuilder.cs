// Historical/developer-only tool: intentionally has no MenuItem registration.
// See Docs/Engineering/Editor-Tools.md before invoking it.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;

namespace CuteDefense.LegacyRebuild.Editor
{
    // A single authored Level 1-1 art pass. Dimensions below use the original layout's units.
    public static class MonumentCourtBuilder
    {
        const string ScenePath="Assets/_Development/LegacyRebuild/Scenes/Level_1_1_Rebuilt.unity";
        const string Folder="Assets/_Game/Art/Environment/CH01_Forest/MonumentCourt";
        const float Meter=.0225f;
        static Transform root,architecture,planting;
        static readonly Dictionary<string,Mesh> sharedMeshes=new Dictionary<string,Mesh>();
        static UnityEngine.Object[] kit;
        static GameObject treePrefab,pillarPrefab;
        static Material ivory,peach,coral,redSide,slate,gold,water,ripple,sage,leaf,ink,contact,pine,youngLeaf,apricotLeaf,pillarColor,entryColor,exitColor,plumLeaf;
        static List<MeshFilter> walks;
        
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        static Transform Node(string name,Transform parent){var t=new GameObject(name).transform;t.SetParent(parent,false);return t;}
        static Color ColorOf(string hex){ColorUtility.TryParseHtmlString("#"+hex,out var c);return c;}
        static Material Mat(string name,string top,string warm,string cool,string bottom,float gradient=.1f)
        {
            string path=Folder+"/Materials/"+name+".mat";
            var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!m){m=new Material(Shader.Find("CuteDefense/Monument Court/Architectural Color"));AssetDatabase.CreateAsset(m,path);}
            m.shader=Shader.Find("CuteDefense/Monument Court/Architectural Color");
            m.SetColor("_TopColor",ColorOf(top));m.SetColor("_WarmColor",ColorOf(warm));m.SetColor("_CoolColor",ColorOf(cool));m.SetColor("_BottomColor",ColorOf(bottom));m.SetFloat("_Gradient",gradient);m.SetFloat("_GradientHeight",12);m.SetFloat("_GradientBase",0);m.SetColor("_GradientColor",ColorOf("827DA8"));
            m.enableInstancing=true;EditorUtility.SetDirty(m);return m;
        }
        static void Palette()
        {
            ivory=Mat("01 Limestone","F5E9CE","DEC9B2","C5B9B1","82738C",.78f);
            peach=Mat("02 Apricot plaster","D1DFBE","B2CCB7","94BDBA","706C99",.85f);
            coral=Mat("03 Coral movable deck","E99078","CC715F","B06262","76556B",.04f);
            redSide=Mat("04 Coral inset","A96F58","925C48","7B5145","574A43",0);
            slate=Mat("05 Petrol structure","61766C","4D655B","3B514A","2D403B",0);
            gold=Mat("06 Saffron interaction","F2D68C","D6AD65","B28B4F","756344",.04f);
            water=Mat("07 Lagoon","7EBAB3","649F9F","467C86","467C86",0);water.SetFloat("_PlanarGradient",1);
            ripple=Mat("08 Water lines","B6D7CA","B6D7CA","B6D7CA","B6D7CA",0);
            sage=Mat("09 Jade character","B9C987","9FB570","7C985E","536E4B",0);
            leaf=Mat("10 Cypress","93AF6C","799856","607E4C","3F6046",.04f);
            ink=Mat("11 Recess","62664B","62664B","62664B","394A3D",0);
            pine=Mat("13 Pine foliage","719D86","538774","3C6C60","2C514D",.03f);
            youngLeaf=Mat("14 Young foliage","C1CC83","A5B76A","819B58","526F48",.03f);
            apricotLeaf=Mat("15 Apricot foliage","E5C686","CBA364","AB8553","7A6948",.03f);
            pillarColor=Mat("16 Mint lavender pillar","D1DFBE","B2CCB7","94BDBA","706C99",.85f);
            entryColor=Mat("17 Cobalt entry","5795EF","367BCB","325B9F","303D75",.95f);
            exitColor=Mat("18 Vermilion exit","FF9664","E85C43","BC454B","773E58",.95f);
            entryColor.SetColor("_GradientColor",ColorOf("554699"));entryColor.SetFloat("_GradientBase",10);entryColor.SetFloat("_GradientHeight",3.43f);
            exitColor.SetColor("_GradientColor",ColorOf("AA315B"));exitColor.SetFloat("_GradientBase",5.2f);exitColor.SetFloat("_GradientHeight",3.43f);
            plumLeaf=Mat("19 Plum foliage","D4A7C2","B380AF","87698F","5C546F",0);
            ivory.SetColor("_GradientColor",ColorOf("B58EAA"));ivory.SetFloat("_GradientBase",.34f);ivory.SetFloat("_GradientHeight",4.5f);
            peach.SetFloat("_GradientBase",.34f);peach.SetFloat("_GradientHeight",9.3f);
            pillarColor.SetFloat("_GradientBase",-.5f);pillarColor.SetFloat("_GradientHeight",1);
            contact=AssetDatabase.LoadAssetAtPath<Material>(Folder+"/Materials/12 Soft contact.mat");
            if(!contact){contact=new Material(Shader.Find("CuteDefense/Monument Court/Soft Contact"));AssetDatabase.CreateAsset(contact,Folder+"/Materials/12 Soft contact.mat");}
            contact.SetColor("_Color",new Color(.16f,.23f,.18f,.22f));contact.enableInstancing=true;EditorUtility.SetDirty(contact);
        }
        // Palette-only editing preserves scene placement, geometry and animal materials.
        public static void ApplyPalette()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=ScenePath)throw new InvalidOperationException("Open Level_1_1_Rebuilt before applying its palette.");
            var mapRoot=scene.GetRootGameObjects().First(g=>g.name=="Level 1-1 · Forest Court").transform;
            Palette();ApplyPlantingPalette(mapRoot);ApplyArchitecturalPalette(mapRoot);
            AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
        }
        static void ApplyPlantingPalette(Transform mapRoot)
        {
            var plants=mapRoot.Find("05 Reusable forest planting");
            if(!plants)return;
            foreach(Transform plant in plants)
            {
                var p=plant.localPosition;
                foreach(var renderer in plant.GetComponentsInChildren<MeshRenderer>())
                {
                    Material color=null;
                    if(plant.name=="ForestTree")
                    {
                        if(renderer.name=="ForestTree_10")
                            color=p.x<-10 && p.x>-16 && (p.z<-10 || p.z>15)?plumLeaf:p.z<-15 || (p.x<-16 && p.z<5)?pine:p.x>-2 && p.z>5?youngLeaf:leaf;
                        if(renderer.name=="ForestTree_09")
                            color=p.x<-10 && p.x>-16 && (p.z<-10 || p.z>15)?plumLeaf:p.z<-15?youngLeaf:p.x<-16 && p.z<5?pine:sage;
                    }
                    if(plant.name=="Shrub")color=(p.z<-17 || (p.x>0 && p.z>9 && p.x<1.5f))?apricotLeaf:leaf;
                    if(!color)continue;
                    renderer.sharedMaterial=color;EditorUtility.SetDirty(renderer);
                    if(PrefabUtility.IsPartOfPrefabInstance(renderer))PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }
            }
        }
        static void ApplyArchitecturalPalette(Transform mapRoot)
        {
            var terraces=mapRoot.Find("04 Animal terraces · independent");
            foreach(var renderer in terraces.GetComponentsInChildren<MeshRenderer>())
            {
                if(renderer.name!="Shaft · adjust height with Y scale")continue;
                renderer.sharedMaterial=pillarColor;EditorUtility.SetDirty(renderer);
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            // The existing scene has combined architecture: partition material slots only.
            // Vertex positions, normals, topology and renderer count stay unchanged.
            var buildings=mapRoot.Find("01 Architecture · static");
            foreach(var filter in buildings.GetComponentsInChildren<MeshFilter>())
            {
                var renderer=filter.GetComponent<MeshRenderer>();
                if(renderer.sharedMaterial!=ivory && renderer.sharedMaterial!=peach && renderer.sharedMaterial!=sage)continue;
                var source=filter.sharedMesh;var vertices=source.vertices;
                var groups=new[]{new List<int>(),new List<int>(),new List<int>()};var triangles=source.triangles;
                for(int i=0;i<triangles.Length;i+=3)
                {
                    var p=mapRoot.InverseTransformPoint(filter.transform.TransformPoint((vertices[triangles[i]]+vertices[triangles[i+1]]+vertices[triangles[i+2]])/3));
                    bool entry=Mathf.Abs(p.x)<1.2f && Mathf.Abs(p.z+19.8f)<.75f && p.y>10.03f;
                    bool exit=Mathf.Abs(p.x+14)<1.2f && Mathf.Abs(p.z-18.2f)<.75f && p.y>5.23f;
                    var group=groups[entry?1:exit?2:0];group.Add(triangles[i]);group.Add(triangles[i+1]);group.Add(triangles[i+2]);
                }
                if(groups[1].Count+groups[2].Count==0)continue;
                string path=Folder+"/Meshes/"+filter.name.Replace(" · ","_")+"_ColorZones.asset";
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(!mesh){mesh=UnityEngine.Object.Instantiate(source);mesh.name=source.name+" color zones";AssetDatabase.CreateAsset(mesh,path);}
                mesh.subMeshCount=3;for(int i=0;i<3;i++)mesh.SetTriangles(groups[i],i,false);
                EditorUtility.SetDirty(mesh);filter.sharedMesh=mesh;
                renderer.sharedMaterials=new[]{renderer.sharedMaterial,entryColor,exitColor};EditorUtility.SetDirty(filter);EditorUtility.SetDirty(renderer);
            }
        }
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
            public void Cylinder(Vector3 p,float radius,float height,int n=24)
            {for(int i=0;i<n;i++){float a=2*Mathf.PI*i/n,b=2*Mathf.PI*(i+1)/n;var x=V(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius);var z=V(Mathf.Cos(b)*radius,0,Mathf.Sin(b)*radius);var up=Vector3.up*height;Quad(p+x,p+z,p+z+up,p+x+up,x+z);Tri(p+up,p+x+up,p+z+up,Vector3.up);Tri(p,p+z,p+x,Vector3.down);}}
        }
        static MeshFilter Put(string name,Shape shape,Material mat,Transform parent)
        {
            var mesh=new Mesh{name=name};mesh.SetVertices(shape.v);mesh.SetTriangles(shape.t,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            // Canonical centered geometry is shared across placements and rebuilds.
            var center=mesh.bounds.center;var vertices=mesh.vertices;
            for(int i=0;i<vertices.Length;i++)vertices[i]-=center;mesh.vertices=vertices;mesh.RecalculateBounds();
            var bytes=new MemoryStream();using(var writer=new BinaryWriter(bytes,System.Text.Encoding.UTF8,true)){
                foreach(var v in vertices){writer.Write(Mathf.RoundToInt(v.x*10000));writer.Write(Mathf.RoundToInt(v.y*10000));writer.Write(Mathf.RoundToInt(v.z*10000));}
                foreach(var index in mesh.triangles)writer.Write(index);
            }
            string key;using(var hash=System.Security.Cryptography.SHA256.Create())key=BitConverter.ToString(hash.ComputeHash(bytes.ToArray())).Replace("-","").Substring(0,24);
            if(sharedMeshes.TryGetValue(key,out var reused)){UnityEngine.Object.DestroyImmediate(mesh);mesh=reused;}
            else {string path=Folder+"/Meshes/Shared/"+key+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(old){UnityEngine.Object.DestroyImmediate(mesh);mesh=old;}else AssetDatabase.CreateAsset(mesh,path);sharedMeshes[key]=mesh;}

            var node=Node(name,parent);node.localPosition=center;var mf=node.gameObject.AddComponent<MeshFilter>();mf.sharedMesh=mesh;
            var r=node.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;return mf;
        }
        static Transform Box(string name,Vector3 p,Vector3 s,Material m,Transform parent=null){var shape=new Shape();shape.Box(Vector3.zero,Vector3.one);var t=Put(name,shape,m,parent?parent:architecture).transform;t.localPosition=p;t.localScale=s;return t;}
        static Transform Cylinder(string name,Vector3 p,float r,float h,Material m,Transform parent=null,int n=24){var shape=new Shape();shape.Cylinder(Vector3.zero,1,1,n);var t=Put(name,shape,m,parent?parent:architecture).transform;t.localPosition=p+Vector3.up*h/2;t.localScale=V(r,h,r);return t;}
        static Transform Detail(string meshName,string name,Vector3 p,Vector3 scale,Material mat,Transform parent)
        {var mesh=kit.OfType<Mesh>().First(m=>m.name==meshName);var t=Node(name,parent);t.localPosition=p;t.localScale=scale;t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=ShadowCastingMode.Off;return t;}
        static void Beam(string name,Vector3 a,Vector3 b,float width,float depth,Material mat,Transform parent)
        {var t=Box(name,(a+b)/2,V(width,depth,Vector3.Distance(a,b)),mat,parent);t.localRotation=Quaternion.LookRotation(b-a,Vector3.up);}
        static void LeafMark(Vector3 p,Transform parent,float scale=.13f)
        {for(int i=0;i<3;i++){var t=Detail("LeafInlay","Leaf inlay",p,V(scale,scale,scale*1.6f),slate,parent);t.localRotation=Quaternion.Euler(0,i*120,0);}}

        static void Walk(string name,Vector3 a,Vector3 b,float width,Material mat,Transform parent)
        {
            var right=Vector3.Cross(Vector3.up,b-a).normalized*width/2;var d=Vector3.down*.38f;
            var s=new Shape();s.Quad(a-right,a+right,b+right,b-right,Vector3.up);
            var top=Put(name+" · walk surface",s,mat,parent);top.gameObject.AddComponent<MeshCollider>().sharedMesh=top.sharedMesh;walks.Add(top);
            s=new Shape();s.Quad(a-right,a+right,a+right+d,a-right+d,a-b);s.Quad(b-right,b+right,b+right+d,b-right+d,b-a);
            s.Quad(a-right,b-right,b-right+d,a-right+d,-right);s.Quad(a+right,b+right,b+right+d,a+right+d,right);s.Quad(a-right+d,a+right+d,b+right+d,b-right+d,Vector3.down);Put(name+" · fascia",s,mat,parent);
        }
        // Open arch from two piers and a sampled semicircular intrados. No hidden solid wall.
        static void Arch(string name,Vector3 center,float span,float spring,float top,float bottom,float depth,float yaw,Material mat)
        {
            var group=Node(name,architecture);group.localPosition=center;group.localRotation=Quaternion.Euler(0,yaw,0);
            bottom=.34f;float r=(span-.34f)/2;
            Box("Pier L",V(-span/2,(top+bottom)/2,0),V(.34f,top-bottom,depth),mat,group);
            Box("Pier R",V(span/2,(top+bottom)/2,0),V(.34f,top-bottom,depth),mat,group);
            var s=new Shape();int n=16;
            for(int i=0;i<n;i++)
            {
                float a=Mathf.PI*i/n,b=Mathf.PI*(i+1)/n;
                var p=V(Mathf.Cos(a)*r,spring+Mathf.Sin(a)*r,0);var q=V(Mathf.Cos(b)*r,spring+Mathf.Sin(b)*r,0);
                var f=Vector3.forward*depth/2;
                s.Quad(p+f,q+f,V(q.x,top,depth/2),V(p.x,top,depth/2),Vector3.forward);
                s.Quad(p-f,q-f,V(q.x,top,-depth/2),V(p.x,top,-depth/2),Vector3.back);
                s.Quad(p-f,p+f,q+f,q-f,-V((p.x+q.x)/2,(p.y+q.y)/2-spring,0));
                s.Quad(V(p.x,top,-depth/2),V(p.x,top,depth/2),V(q.x,top,depth/2),V(q.x,top,-depth/2),Vector3.up);
            }
            Put("Arch vault",s,mat,group);
            foreach(float x in new[]{-span/2,span/2}){Box("Foot",V(x,.48f,0),V(.42f,.28f,depth+.16f),mat,group);Box("Spring band",V(x,spring-.12f,0),V(.30f,.11f,depth+.08f),ivory,group);}
        }
        static void Strip(string name,Vector3 a,Vector3 b,float width,Material mat,Transform parent)
        {var s=new Shape();var side=Vector3.Cross(Vector3.up,b-a).normalized*width/2;s.Quad(a-side,a+side,b+side,b-side,Vector3.up);Put(name,s,mat,parent);}
        static void Ring(string name,Vector3 center,float r,float width,Material mat,Transform parent,float start=0,float end=360)
        {var s=new Shape();int n=40;for(int i=0;i<n;i++){float a=Mathf.Lerp(start,end,i/(float)n)*Mathf.Deg2Rad,b=Mathf.Lerp(start,end,(i+1f)/n)*Mathf.Deg2Rad;Vector3 P(float rad,float ang)=>center+V(Mathf.Cos(ang)*rad,0,Mathf.Sin(ang)*rad);s.Quad(P(r-width/2,a),P(r+width/2,a),P(r+width/2,b),P(r-width/2,b),Vector3.up);}Put(name,s,mat,parent);}
        static void Arrow(Vector3 p,Vector3 direction,Transform parent)
        {var side=Vector3.Cross(Vector3.up,direction).normalized;var s=new Shape();s.Tri(p+direction*.25f,p-direction*.12f+side*.17f,p-direction*.12f-side*.17f,Vector3.up);Put("Inlaid direction",s,ivory,parent);}
        static void Pavilion(Vector3 p,bool roof)
        {
            var g=Node(roof?"Entry pavilion":"Exit pavilion",architecture);g.localPosition=p;
            // A real portal, raised above the road, with no collision across the opening.
            foreach(float x in new[]{-.78f,.78f}){Box("Portal pier",V(x,1.05f,0),V(.32f,2.1f,.65f),peach,g);Box("Capital",V(x,2.08f,0),V(.46f,.18f,.82f),ivory,g);}
            Box("Portal lintel",V(0,2.36f,0),V(1.88f,.43f,.75f),ivory,g);
            var s=new Shape();float w=1.12f,z=.64f,y=2.62f;
            s.Quad(V(-w,y,-z),V(0,y+.75f,-z),V(0,y+.75f,z),V(-w,y,z),V(-1,1,0));
            s.Quad(V(w,y,-z),V(0,y+.75f,-z),V(0,y+.75f,z),V(w,y,z),V(1,1,0));
            s.Tri(V(-w,y,-z),V(w,y,-z),V(0,y+.75f,-z),Vector3.back);s.Tri(V(-w,y,z),V(w,y,z),V(0,y+.75f,z),Vector3.forward);
            Put("Folded sage roof",s,peach,g);Box("Roof ridge",V(0,y+.76f,0),V(.10f,.10f,1.40f),sage,g);
            Box("Golden threshold",V(0,.012f,0),V(.9f,.02f,.18f),gold,g);
        }
        static void Contact(Vector3 p,Vector3 scale,Transform parent)
        {var s=new Shape();s.Quad(V(-.5f,0,-.5f),V(.5f,0,-.5f),V(.5f,0,.5f),V(-.5f,0,.5f),Vector3.up);var t=Put("Soft contact",s,contact,parent).transform;t.localPosition=p;t.localScale=scale;}
        static void Tree(Vector3 p,float scale=1)
        {
            var path=Folder+"/Prefabs/ForestTree.prefab";var prefab=treePrefab;
            if(!prefab){var g=Node("ForestTree",null);
                Contact(V(0,.005f,0),V(1.4f,1,1.1f),g);
                Detail("TreeBranch","Main trunk",Vector3.zero,V(1.4f,2.8f,1.4f),ink,g);
                foreach(var q in new[]{V(-.55f,2.55f,0),V(.62f,3.25f,.03f),V(-.20f,3.9f,-.05f)}){
                    var branch=Detail("TreeBranch","Branch",V(0,1.4f,0),V(1,1,1),ink,g);var d=q-branch.localPosition;branch.localScale=V(.8f,d.magnitude,.8f);branch.localRotation=Quaternion.FromToRotation(Vector3.up,d);
                    Detail("ForestCanopy","Rounded canopy",q,V(1.9f,1.65f,1.20f),q.y>3.5f?sage:leaf,g);}
                MergePrefabParts(g,"ForestTree");prefab=PrefabUtility.SaveAsPrefabAsset(g.gameObject,path);treePrefab=prefab;UnityEngine.Object.DestroyImmediate(g.gameObject);}
            var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,planting);instance.transform.localPosition=p;instance.transform.localScale=Vector3.one*scale;instance.transform.localRotation=Quaternion.Euler(0,p.x*17+p.z*7,0);
        }
        static void Shrub(Vector3 p,float scale=1)
        {Detail("ForestCanopy","Shrub",p+Vector3.up*.25f*scale,V(.9f,.6f,.8f)*scale,leaf,planting);}
        static GameObject TowerPillar()
        {
            string path=Folder+"/Prefabs/TowerPillar.prefab";var prefab=pillarPrefab;if(prefab)return prefab;
            var g=Node("TowerPillar",null);
            Contact(V(0,.005f,0),V(2.7f,1,2.7f),g);
            Cylinder("Shaft · adjust height with Y scale",Vector3.zero,.86f,1,peach,g,8);
            Cylinder("Foot",Vector3.zero,.95f,.20f,peach,g,8);
            Cylinder("Capital",V(0,.76f,0),1.05f,.24f,ivory,g,8);
            Cylinder("Ivory seat",V(0,1,0),.88f,.035f,ivory,g,8);
            prefab=PrefabUtility.SaveAsPrefabAsset(g.gameObject,path);pillarPrefab=prefab;UnityEngine.Object.DestroyImmediate(g.gameObject);return prefab;
        }
        static void Vine(Vector3 p,float length)
        {
            var g=Node("Sparse hanging vine",architecture);g.localPosition=p;
            Box("Vine stem",V(0,-length/2,0),V(.025f,length,.025f),leaf,g);
            for(int i=0;i<6;i++){float side=i%2==0?1:-1;var t=Detail("ForestCanopy","Vine leaf",V(side*.09f,-i*length/6,0),V(.22f,.32f,.08f),leaf,g);t.localRotation=Quaternion.Euler(0,0,side*25);}
        }
        static void MergePrefabParts(Transform parent,string assetName)
        {
            var parts=parent.GetComponentsInChildren<MeshFilter>().Where(f=>f.GetComponent<MeshRenderer>().sharedMaterial!=contact).ToArray();
            foreach(var group in parts.GroupBy(f=>f.GetComponent<MeshRenderer>().sharedMaterial)){
                var mesh=new Mesh{name=assetName+" "+group.Key.name};mesh.CombineMeshes(group.Select(f=>new CombineInstance{mesh=f.sharedMesh,transform=parent.worldToLocalMatrix*f.transform.localToWorldMatrix}).ToArray());
                string path=Folder+"/Meshes/Shared/"+assetName+"_"+group.Key.name.Split(' ')[0]+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if(old){old.Clear();old.vertices=mesh.vertices;old.triangles=mesh.triangles;old.normals=mesh.normals;old.RecalculateBounds();old.UploadMeshData(false);EditorUtility.SetDirty(old);UnityEngine.Object.DestroyImmediate(mesh);mesh=old;}else AssetDatabase.CreateAsset(mesh,path);
                var t=Node(mesh.name,parent);t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=group.Key;r.shadowCastingMode=ShadowCastingMode.Off;
            }
            foreach(var part in parts)UnityEngine.Object.DestroyImmediate(part.gameObject);
        }
        public static void Build()
        {
            sharedMeshes.Clear();treePrefab=null;pillarPrefab=null;walks=new List<MeshFilter>();Directory.CreateDirectory(Folder+"/Materials");Directory.CreateDirectory(Folder+"/Meshes/Shared");Directory.CreateDirectory(Folder+"/Prefabs");Palette();
            kit=AssetDatabase.LoadAllAssetsAtPath(Folder+"/Models/ForestCourt_ReusableKit.fbx");
            if(!kit.OfType<Mesh>().Any(m=>m.name=="ForestCanopy"))throw new InvalidOperationException("Import ForestCourt_ReusableKit.fbx before building.");
            var scene=SceneManager.GetSceneByPath(ScenePath);if(!scene.isLoaded)scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);SceneManager.SetActiveScene(scene);
            var oldRoot=scene.GetRootGameObjects().First(g=>g.GetComponent<LegacyMap>());var oldMap=oldRoot.GetComponent<LegacyMap>();
            var animals=oldMap.towers.Select(t=>UnityEngine.Object.Instantiate(t.model.gameObject)).ToArray();var font=oldMap.font;
            foreach(var animal in animals)SceneManager.MoveGameObjectToScene(animal,scene);
            UnityEngine.Object.DestroyImmediate(oldRoot);
            root=Node("Level 1-1 · Forest Court",null);root.localScale=Vector3.one*Meter;
            architecture=Node("01 Architecture · static",root);var routes=Node("02 Walkways · original layout",root);var mechanisms=Node("03 Moving architecture",root);var towers=Node("04 Animal terraces · independent",root);planting=Node("05 Reusable forest planting",root);
            var map=root.gameObject.AddComponent<LegacyMap>();map.sourceScene="Assets/_Game/Scenes/Level_1_1.unity";map.units=Meter;map.sourceScale=Meter;map.font=font;map.geometry=root;map.revision=8;
            // Fixed walk surfaces remain exactly on the source's docking coordinates.
            Walk("Upper entry",V(0,10,-20.5f),V(0,10,-11.5f),1,ivory,routes);
            Walk("Upper cross gallery",V(-.5f,10,-12),V(-8.5f,10,-12),1,ivory,routes);
            Walk("Upper approach",V(-9,10,-12.5f),V(-9,10,-3.5f),1,ivory,routes);
            Walk("Upper sliding landing",V(-14.5f,10,3),V(-8.5f,10,3),1,ivory,routes);
            Walk("Alternate rotor landing",V(-2,10,-4.5f),V(-2,10,-3.5f),1,ivory,routes);
            Walk("Fixed descent",V(-2,10,-3.5f),V(-2,5.2f,2.9f),1,ivory,routes);
            Walk("Lower approach",V(-2,5.2f,2.9f),V(-2,5.2f,10.9f),1,ivory,routes);
            Walk("Lower sliding landing",V(-2.5f,5.2f,10.4f),V(-13.5f,5.2f,10.4f),1,ivory,routes);
            Walk("Exit gallery",V(-14,5.2f,9.9f),V(-14,5.2f,18.9f),1,ivory,routes);
            // Supporting architecture is confined to the fixed roads, outside both moving sweeps.
            for(int i=0;i<3;i++)Arch("Upper arcade "+i,V(-1.5f-3*i,0,-12),3,6.6f,9.62f,.8f,.70f,0,peach);
            for(int i=0;i<2;i++)Arch("Entrance arcade "+i,V(0,0,-18.1f+3.7f*i),3.7f,6.0f,9.62f,.8f,.70f,90,peach);
            for(int i=0;i<2;i++)Arch("Approach arcade "+i,V(-9,0,-10.45f+3.6f*i),3.6f,5.8f,9.62f,.8f,.70f,90,peach);
            for(int i=0;i<3;i++)Arch("Lower arcade "+i,V(-4-4*i,0,10.4f),4,1.45f,4.82f,.65f,.65f,0,ivory);
            for(int i=0;i<2;i++)Arch("Exit arcade "+i,V(-14,0,12.1f+4*i),4,1.4f,4.82f,.65f,.65f,90,ivory);
            Arch("Upper landing arcade",V(-11.5f,0,3),5.7f,5.4f,9.62f,.8f,.7f,0,peach);
            for(int i=0;i<2;i++)Arch("Inner gallery arcade "+i,V(-2,0,5+3.8f*i),3.8f,1.3f,4.82f,.7f,.65f,90,ivory);
            // One narrow pedestal beneath the separate fixed ramp, leaving the courtyard open.
            Box("Ramp pedestal",V(-2,2.4f,.0f),V(.6f,3.8f,.7f),peach);
            Pavilion(V(0,10,-19.8f),true);Pavilion(V(-14,5.2f,18.2f),false);
            // Rotation uses the original end pivot and both original states.
            var rotor=Node("M01 · Leaf-wheel rotating bridge",mechanisms);rotor.localPosition=V(-9,10,-4);
            Walk("M01 deck",V(0,0,.5f),V(0,0,6.5f),1,coral,rotor);
            Cylinder("Flush pivot deck",V(0,-.18f,0),.46f,.10f,coral,rotor);
            Ring("Rotation inlay",V(0,.025f,1.05f),.29f,.055f,ivory,rotor,20,305);Arrow(V(.16f,.025f,.82f),V(1,0,.5f).normalized,rotor);
            Detail("PivotGearRing","M01 under-deck toothed bearing",V(-9,9.50f,-4),Vector3.one,gold,architecture);
            Box("Rotor axle",V(-9,5,-4),V(.24f,8.7f,.24f),slate);
            for(int i=1;i<3;i++)Strip("M01 deck joint",V(-.45f,.006f,.5f+i*2),V(.45f,.006f,.5f+i*2),.022f,redSide,rotor);
            foreach(float x in new[]{-.49f,.49f})Box("M01 brass edge",V(x,-.035f,3.5f),V(.06f,.08f,6),gold,rotor);
            Box("M01 brass end cap",V(0,0,6.37f),V(1.03f,.018f,.25f),gold,rotor);
            LeafMark(V(0,.024f,6.35f),rotor);
            foreach(float x in new[]{-.46f,.46f})Box("M01 under beam",V(x,-.46f,3.5f),V(.10f,.18f,5.9f),slate,rotor);
            // Sloped translation: two complete docking faces, 5 source units of lateral travel.
            var slider=Node("M03 · Sluice sliding bridge",mechanisms);slider.localPosition=V(-9,10,3.5f);var end=V(0,-4.8f,6.4f);
            Walk("M03 deck",Vector3.zero,end,1,coral,slider);
            for(int i=1;i<4;i++){var p=end*(i/4f)+Vector3.up*.006f;Strip("M03 engraved joint",p+Vector3.left*.46f,p+Vector3.right*.46f,.015f,redSide,slider);}
            var icon=Node("M03 flush inlay",slider);icon.localPosition=end*.5f+Vector3.up*.012f;icon.localRotation=Quaternion.LookRotation(end.normalized,Vector3.up);
            Strip("Translation inlay",V(-.28f,.002f,0),V(.28f,.002f,0),.055f,ivory,icon);Arrow(V(-.27f,.005f,0),Vector3.left,icon);Arrow(V(.27f,.005f,0),Vector3.right,icon);
            foreach(float x in new[]{-.49f,.49f})Beam("M03 flush brass edge",V(x,-.04f,0),end+V(x,-.04f,0),.06f,.08f,gold,slider);
            foreach(float t in new[]{.04f,.96f}){
                var p=V(-11.5f,10,3.5f)+end*t+Vector3.down*.66f;
                Box("M03 transverse guide",p,V(5.8f,.16f,.18f),slate);Box("M03 brass rail",p+Vector3.up*.085f,V(5.8f,.018f,.08f),gold);
                Box("M03 sliding carriage",end*t+Vector3.down*.48f,V(1.22f,.24f,.38f),slate,slider);
                var cap=Node("M03 flush leaf threshold",slider);cap.localPosition=end*t;cap.localRotation=Quaternion.LookRotation(end.normalized,Vector3.up);
                Box("Brass threshold",V(0,0,0),V(1.04f,.018f,.38f),gold,cap);LeafMark(V(0,.024f,0),cap);
                var pinion=Detail("PivotGearRing","M03 side pinion",end*t+V(.64f,-.52f,0),Vector3.one*.34f,gold,slider);pinion.localRotation=Quaternion.Euler(0,0,90);
            }
            map.motions=new[]{new LegacyMotion{id=2,kind="end-rotation",source="Level11/M01",body=rotor,positionA=rotor.localPosition,positionB=rotor.localPosition,rotationA=Quaternion.identity,rotationB=Quaternion.Euler(0,90,0)},new LegacyMotion{id=1,kind="translation",source="Level11/M03",body=slider,positionA=slider.localPosition,positionB=slider.localPosition+Vector3.left*5,rotationA=Quaternion.identity,rotationB=Quaternion.identity}};
            var seats=new[]{V(-17,5.2f,10.4f),V(.5f,5.2f,3),V(-2,5.2f,12.8f),V(-13.5f,10,.5f)};
            var ts=new List<LegacyTower>();
            for(int i=0;i<animals.Length;i++)
            {
                var p=seats[i];var station=Node("Tower "+(i+1).ToString("D2")+" · move entire station",towers);station.localPosition=V(p.x,.34f,p.z);
                var pillar=(GameObject)PrefabUtility.InstantiatePrefab(TowerPillar(),station);pillar.name="Pillar · independently movable";
                float height=p.y-.34f;var shaft=pillar.transform.Find("Shaft · adjust height with Y scale");shaft.localPosition=V(0,height/2,0);shaft.localScale=V(.86f,height,.86f);
                pillar.transform.Find("Capital").localPosition=V(0,height-.12f,0);pillar.transform.Find("Ivory seat").localPosition=V(0,height+.0175f,0);
                var a=animals[i];a.name="Animal "+(i+1)+" · original colors";a.transform.SetParent(station,false);a.transform.localPosition=V(0,height+.035f,0);a.transform.localScale=Vector3.one;
                // Animal meshes retain their original material slots and identity colors.
                ts.Add(new LegacyTower{kind="crocodile",source="Level11/Tower"+i,model=a.transform,position=root.TransformPoint(p+Vector3.up*.6f),range=Meter*6.7f,forward=Vector3.forward});
            }
            // Secondary terraces hold reusable foliage outside both mechanism sweeps.
            Box("Upper garden ledge",V(-10.3f,9.75f,-11),V(2.0f,.50f,2.2f),peach);Tree(V(-10.55f,10,-11),.85f);
            Box("Inner garden ledge",V(-.8f,4.95f,6.3f),V(1.7f,.5f,2),peach);Tree(V(-.6f,5.2f,6.5f),.65f);
            Box("Exit garden ledge",V(-15.2f,4.95f,16.4f),V(1.9f,.5f,2.5f),peach);Tree(V(-15.5f,5.2f,16.6f),.85f);
            // Shared chapter-neutral frame around a bounded water courtyard.
            Box("Sandtable foundation",V(-7.9f,-.12f,-.8f),V(22.8f,.55f,43),peach);
            Box("Still forest water",V(-7.9f,.30f,-.8f),V(22.05f,.06f,42.25f),water);
            foreach(float x in new[]{-19.05f,3.25f})Box("Stone perimeter",V(x,.20f,-.8f),V(.5f,.45f,43),peach);
            foreach(float z in new[]{-22.05f,20.45f})Box("Stone perimeter",V(-7.9f,.20f,z),V(22.8f,.45f,.5f),peach);
            var patches=new[]{V(1.6f,.50f,-18.7f),V(1.4f,.50f,-10.5f),V(-17.3f,.50f,17.2f),V(-17.2f,.50f,2.4f),V(1.2f,.50f,8.5f)};
            for(int i=0;i<patches.Length;i++){var p=patches[i];Box("Garden bed "+i,p-Vector3.up*.17f,V(2.8f,.34f,3.4f),ivory);Tree(p+V(.25f,0,-.5f),i%2==0?1.25f:1.0f);Shrub(p+V(-.7f,0,.6f),1.2f);Shrub(p+V(.5f,0,1),.8f);Shrub(p+V(.1f,0,1.1f),.55f);}
            Vine(V(-7.2f,9.6f,-11.62f),1.45f);Vine(V(-12.6f,9.6f,3.38f),1.25f);Vine(V(-14.4f,4.8f,15.2f),.8f);
            Detail("SpringBasin","Courtyard spring basin",V(1.1f,.36f,4.9f),Vector3.one,ivory,architecture);
            Cylinder("Spring water",V(1.1f,.62f,4.9f),.87f,.025f,water,architecture,32);Cylinder("Spring jet",V(1.1f,.65f,4.9f),.035f,.60f,ripple);Ring("Spring ripple",V(1.1f,.649f,4.9f),.45f,.035f,ripple,architecture);
            var random=new System.Random(14);
            for(int i=0;i<25;i++){float x=-18+(float)random.NextDouble()*20,z=-20+(float)random.NextDouble()*39;Strip("Quiet ripple",V(x,.335f,z),V(x+.25f+(float)random.NextDouble()*.40f,.335f,z),.025f,ripple,architecture);}
            foreach(var p in new[]{V(-11,.341f,-15),V(-13,.341f,5),V(-4,.341f,14),V(0,.341f,1),V(-6,.341f,-6)})
                for(int i=0;i<3;i++){var t=Detail("LilyPad","Water lily",p+V(i*.36f,0,i%2*.4f),Vector3.one*(.48f+i*.12f),sage,planting);t.localRotation=Quaternion.Euler(0,i*63,0);}
            Ring("Pivot water ring",V(-9,.338f,-4),1,.028f,ripple,architecture,40,270);
            map.surfaces=walks.ToArray();map.towers=ts.ToArray();map.controls=new[]{1,2};map.entry=root.TransformPoint(V(0,10,-20));map.finish=root.TransformPoint(V(-14,5.2f,18.4f));
            var camera=Node("Monument Court · Preview Camera",root).gameObject.AddComponent<Camera>();camera.tag="MainCamera";camera.orthographic=true;camera.orthographicSize=.49f;camera.nearClipPlane=.4f;camera.farClipPlane=5;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=ColorOf("D9D8CE");camera.allowHDR=false;camera.allowMSAA=true;
            var target=root.TransformPoint(V(-8,3.5f,-.5f));camera.transform.position=target+V(1.0f,1.45f,1.7f);camera.transform.LookAt(target);map.view=camera;
            var viewer=root.gameObject.AddComponent<LegacyViewer>();viewer.enabled=false;
            map.bounds=new Bounds(root.TransformPoint(V(-8,6,0)),V(.55f,.34f,1.03f));
            MergeStatic();ApplyPlantingPalette(root);ApplyArchitecturalPalette(root);foreach(var t in root.GetComponentsInChildren<Transform>())if(PrefabUtility.IsPartOfPrefabInstance(t))PrefabUtility.RecordPrefabInstancePropertyModifications(t);AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject=root.gameObject;SceneView.lastActiveSceneView?.LookAt(target,camera.transform.rotation,.85f,true);
            Debug.Log("Forest Court saved: "+ScenePath+". Original 11 walk surfaces / 2 mechanisms / 4 animal terraces.");
        }
        static void MergeStatic()
        {
            // Combine architecture by shared material. Mechanism bodies and walk colliders stay separate.
            var originals=architecture.Cast<Transform>().ToArray();
            var filters=architecture.GetComponentsInChildren<MeshFilter>();
            foreach(var group in filters.GroupBy(f=>f.GetComponent<MeshRenderer>().sharedMaterial))
            {
                var mesh=new Mesh{name="Architecture · "+group.Key.name};mesh.CombineMeshes(group.Select(f=>new CombineInstance{mesh=f.sharedMesh,transform=architecture.worldToLocalMatrix*f.transform.localToWorldMatrix}).ToArray(),true,true);
                string p=Folder+"/Meshes/Combined_"+group.Key.name.Split(' ')[0]+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(p);if(old){old.Clear();old.vertices=mesh.vertices;old.triangles=mesh.triangles;old.normals=mesh.normals;old.RecalculateBounds();old.UploadMeshData(false);EditorUtility.SetDirty(old);UnityEngine.Object.DestroyImmediate(mesh);mesh=old;}else AssetDatabase.CreateAsset(mesh,p);
                var node=Node(mesh.name,architecture);node.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;var r=node.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=group.Key;r.shadowCastingMode=ShadowCastingMode.Off;
            }
            foreach(var t in originals)UnityEngine.Object.DestroyImmediate(t.gameObject);
        }
    }
}
