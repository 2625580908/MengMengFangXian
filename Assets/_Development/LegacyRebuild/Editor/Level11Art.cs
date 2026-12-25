using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;

namespace CuteDefense.LegacyRebuild.Editor
{
    public static partial class SourceLayoutBuilder
    {
        static GameObject unitMovingFloor,rotationBadge,slideBadge,towerPlinth,stoneGate;
        static Material[] gardenPalette;
        const string ArtPath=UnitKit+"/StoneGarden";

        // Stone, timber and brass share the same one-unit construction footprint.
        // Geometry is authored once into prefab assets, never stretched per road span.
        static void EnsureGardenArt()
        {
            Directory.CreateDirectory(ArtPath);AssetDatabase.Refresh();
            string[] names={"Midnight slate","Blue slate","Sandstone","Sunlit stone","Cool stone","Honey timber","Timber shadow","Brass","Grass","Cobalt","Ivory","Deep grout"};
            string[] colors={"334C67","527B9A","DBCEA9","F0E2BD","C8C8AD","C88D49","865C3D","E9B75B","77A848","397FC4","FFF2CF","516270"};
            gardenPalette=names.Select((n,i)=>{
                string path=ArtPath+"/"+n+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m)return m;
                m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=n};ColorUtility.TryParseHtmlString("#"+colors[i],out var color);m.SetColor("_BaseColor",color);m.SetFloat("_Smoothness",.18f);AssetDatabase.CreateAsset(m,path);return m;
            }).ToArray();
            var paver=new GardenMesh();
            paver.Box(new Vector3(0,-.015f,0),new Vector3(.99f,.035f,.99f),.018f,11);
            for(int x=0;x<2;x++)for(int z=0;z<2;z++)paver.Box(new Vector3((x-.5f)*.478f,.014f,(z-.5f)*.478f),new Vector3(.458f,.055f,.458f),.026f,2+(x+z)%3);
            var foundation=new GardenMesh();foundation.Box(new Vector3(0,-.12f,0),new Vector3(1,.24f,1),.035f,1);
            foundation.Box(new Vector3(0,-.232f,0),new Vector3(.96f,.048f,.96f),.014f,0);
            UpgradeUnit(unitFloor,"Stonework",paver,foundation);
            EnsureUnitWalkSurface();

            var edge=new GardenMesh();
            foreach(float x in new[]{-.25f,.25f}){
                edge.Box(new Vector3(x,.008f,0),new Vector3(.492f,.105f,.12f),.024f,1);
                edge.Box(new Vector3(x,.05f,0),new Vector3(.478f,.032f,.12f),.012f,3);
            }
            UpgradeUnit(unitEdge,"Dressed stone edge",edge,null);
            var rail=new GardenMesh();rail.Box(Vector3.zero,new Vector3(1,.16f,.18f),.025f,0);
            rail.Box(new Vector3(0,.058f,0),new Vector3(1,.036f,.095f),.009f,7);
            UpgradeUnit(unitRail,"Brass running rail",rail,null);
            var shoe=new GardenMesh();shoe.Box(Vector3.zero,new Vector3(.64f,.18f,.64f),.048f,0);
            shoe.Box(new Vector3(0,.032f,0),new Vector3(.51f,.112f,.52f),.025f,7);
            foreach(float x in new[]{-.2f,.2f})foreach(float z in new[]{-.2f,.2f})shoe.Cylinder(new Vector3(x,.091f,z),.043f,.014f,8,1);
            UpgradeUnit(unitSupport,"Brass carriage",shoe,null);

            string movingPath=ArtPath+"/MechanismFloor_10cm.prefab";
            unitMovingFloor=AssetDatabase.LoadAssetAtPath<GameObject>(movingPath);
            if(!unitMovingFloor){
                var variant=(GameObject)PrefabUtility.InstantiatePrefab(unitFloor);variant.name="MechanismFloor_10cm";
                variant.transform.Find("Stonework").gameObject.SetActive(false);
                var wood=new GardenMesh();
                for(int z=0;z<3;z++){
                    wood.Box(new Vector3(0,.012f,(z-1)*.312f),new Vector3(.934f,.065f,.295f),.022f,z==1?5:6);
                    foreach(float x in new[]{-.35f,.35f})wood.Cylinder(new Vector3(x,.047f,(z-1)*.312f),.027f,.01f,8,7);
                }
                foreach(float x in new[]{-.471f,.471f})wood.Box(new Vector3(x,.005f,0),new Vector3(.058f,.082f,.98f),.012f,7);
                AddGardenVisual(variant.transform,"Timber and brass",wood,"MovingDeck");
                unitMovingFloor=PrefabUtility.SaveAsPrefabAsset(variant,movingPath);UnityEngine.Object.DestroyImmediate(variant);
            }
            rotationBadge=GardenBadge("RotationBadge",true);slideBadge=GardenBadge("TranslationBadge",false);
            var island=new GardenMesh();island.Cylinder(new Vector3(0,-.23f,0),.84f,.36f,8,0);island.Cylinder(new Vector3(0,-.085f,0),.88f,.12f,8,1);island.Cylinder(new Vector3(0,-.012f,0),.80f,.08f,8,8);
            foreach(float x in new[]{-.55f,.55f})foreach(float z in new[]{-.55f,.55f})island.Box(new Vector3(x,-.013f,z),new Vector3(.2f,.13f,.2f),.035f,3);
            towerPlinth=GardenPrefab("TowerPlinth",island);
            var gate=new GardenMesh();
            foreach(float x in new[]{-.62f,.62f}){
                gate.Box(new Vector3(x,.19f,0),new Vector3(.23f,.55f,.25f),.035f,1);
                gate.Box(new Vector3(x,.48f,0),new Vector3(.28f,.12f,.3f),.028f,3);
                gate.Box(new Vector3(x,.76f,0),new Vector3(.085f,.65f,.085f),.018f,7);
            }
            gate.Box(new Vector3(0,1.06f,0),new Vector3(1.4f,.095f,.11f),.025f,7);
            gate.Box(new Vector3(0,.91f,0),new Vector3(.95f,.25f,.045f),.012f,9);
            gate.Box(new Vector3(0,.91f,-.033f),new Vector3(.11f,.11f,.025f),.022f,7);
            stoneGate=GardenPrefab("GardenGate",gate);
        }

        static void DressLevel11()
        {
            var rotor=mechRoot.Find("M01 End rotation");
            UnitPart(rotationBadge,rotor,new Vector3(-9.82f,10.1f,-4),Quaternion.identity);
            var slider=mechRoot.Find("M03 Translation/Moving deck • eight unit tiles");
            UnitPart(slideBadge,slider,new Vector3(-8.22f,7.85f,6.7f),Quaternion.LookRotation(new Vector3(0,-.6f,.8f),Vector3.up));
            foreach(var t in towers){var rs=t.model.GetComponentsInChildren<Renderer>();float y=rs.Min(r=>r.bounds.min.y);UnitPart(towerPlinth,towerRoot,new Vector3(t.model.position.x,y-.02f,t.model.position.z),Quaternion.identity);}
            var gates=roadRoot.Cast<Transform>().Where(t=>t.name.EndsWith("separate marker")).ToArray();foreach(var g in gates)UnityEngine.Object.DestroyImmediate(g.gameObject);
            UnitPart(stoneGate,roadRoot,map.entry+Vector3.back*.5f,Quaternion.identity).name="Entrance • garden banner";
            UnitPart(stoneGate,roadRoot,map.finish+Vector3.forward*.5f,Quaternion.Euler(0,180,0)).name="Finish • garden banner";
        }

        static void MatchLevel11SourceScale()
        {
            var source=UnityEngine.SceneManagement.SceneManager.GetSceneByPath(map.sourceScene);
            var env=source.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).First(t=>t.name=="LevelRouteMesh");
            // Old coordinates were enlarged by 1.25/.56 for kit authoring. Restore the
            // authored world's current uniform scale, including the user's new parent.
            float units=env.lossyScale.x/scale;
            foreach(var t in root.GetComponentsInChildren<Transform>(true).Where(t=>t!=root&&!towers.Any(tower=>t!=tower.model&&t.IsChildOf(tower.model)))){t.localPosition*=TileMeters;if(PrefabUtility.IsPartOfPrefabInstance(t))PrefabUtility.RecordPrefabInstancePropertyModifications(t);}
            foreach(var t in towers)t.model.localScale*=TileMeters;
            foreach(var m in motions){m.positionA*=TileMeters;m.positionB*=TileMeters;}
            var entry=map.entry*TileMeters;var finish=map.finish*TileMeters;
            root.SetPositionAndRotation(env.position,env.rotation);root.localScale=Vector3.one*(units/TileMeters);
            map.units=units;map.sourceScale=env.lossyScale.x;map.entry=root.TransformPoint(entry);map.finish=root.TransformPoint(finish);
            Bounds();float sourceMatchedArea=map.bounds.size.x*map.bounds.size.z;
            float sandboxFit=Mathf.Min(1,Mathf.Sqrt(.98f/sourceMatchedArea));
            root.localScale*=sandboxFit;map.units*=sandboxFit;
            map.entry=root.TransformPoint(entry);map.finish=root.TransformPoint(finish);
            foreach(var t in towers){t.position=t.model.position+root.up*.6f*map.units;t.beamEnd=t.position;t.range*=map.units;}
            map.revision=6;Bounds();
            changes.Add(new{reason="10cm prefab module, source-relative scale, uniform MR footprint fit below 1 square metre",sourceWorldScale=env.lossyScale,prefabTileMeters=TileMeters,rootScale=root.localScale.x,worldTileMeters=map.units,sourceMatchedArea,sandboxFit,footprintMeters=new Vector2(map.bounds.size.x,map.bounds.size.z),worldOrigin=env.position});
        }

        static void MigrateUnitKitToCentimeters()
        {
            string stamp=UnitKit+"/10cm-units.txt";if(File.Exists(stamp))return;
            foreach(var guid in AssetDatabase.FindAssets("t:Mesh",new[]{UnitKit})){
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(AssetDatabase.GUIDToAssetPath(guid));
                mesh.vertices=mesh.vertices.Select(v=>v*TileMeters).ToArray();mesh.RecalculateBounds();EditorUtility.SetDirty(mesh);
            }
            foreach(var pair in new[]{Tuple.Create("Floor_1x1","Floor_10cm"),Tuple.Create("Edge_1","Edge_10cm"),Tuple.Create("Rail_1","Rail_10cm"),Tuple.Create("StoneGarden/MechanismFloor_1x1","StoneGarden/MechanismFloor_10cm")})
                foreach(string ext in new[]{".prefab",".asset"}){
                    string old=UnitKit+"/"+pair.Item1+ext;if(!File.Exists(old))continue;
                    string error=AssetDatabase.MoveAsset(old,UnitKit+"/"+pair.Item2+ext);if(!string.IsNullOrEmpty(error))throw new Exception(error);
                }
            AssetDatabase.SaveAssets();File.WriteAllText(stamp,"Prefab floor size: 0.1 x 0.1 metres. Meshes migrated once; scene root supplies final MR scale.\n");AssetDatabase.Refresh();
        }

        static void EnsureUnitWalkSurface()
        {
            string path=AssetDatabase.GetAssetPath(unitFloor);var go=PrefabUtility.LoadPrefabContents(path);
            try{
                if(go.transform.Find("WalkSurface_DO_NOT_REPLACE"))return;
                var nav=Node("WalkSurface_DO_NOT_REPLACE",go.transform).gameObject;
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(UnitKit+"/Floor_10cm.asset");
                nav.AddComponent<MeshFilter>().sharedMesh=mesh;nav.AddComponent<MeshRenderer>().enabled=false;nav.AddComponent<MeshCollider>().sharedMesh=mesh;
                var old=go.transform.Find("Visual_REPLACE_HERE").GetComponent<MeshCollider>();if(old)UnityEngine.Object.DestroyImmediate(old);
                PrefabUtility.SaveAsPrefabAsset(go,path);
            }finally{PrefabUtility.UnloadPrefabContents(go);}
        }

        static void UpgradeUnit(GameObject prefab,string label,GardenMesh details,GardenMesh foundation)
        {
            string path=AssetDatabase.GetAssetPath(prefab);var go=PrefabUtility.LoadPrefabContents(path);
            try{
                if(go.transform.Find(label))return;
                var visual=go.transform.Find("Visual_REPLACE_HERE");
                if(foundation!=null){visual.GetComponent<MeshFilter>().sharedMesh=SaveGardenMesh(foundation,prefab.name+"_Foundation");visual.GetComponent<MeshRenderer>().sharedMaterials=gardenPalette;}
                else visual.GetComponent<MeshRenderer>().enabled=false;
                AddGardenVisual(go.transform,label,details,prefab.name+"_Details");
                PrefabUtility.SaveAsPrefabAsset(go,path);
            }finally{PrefabUtility.UnloadPrefabContents(go);}
        }
        static GameObject GardenBadge(string name,bool rotate)
        {
            var m=new GardenMesh();m.Cylinder(new Vector3(0,-.045f,0),.31f,.12f,12,0);m.Cylinder(new Vector3(0,.02f,0),.29f,.06f,12,7);m.Cylinder(new Vector3(0,.053f,0),.24f,.025f,12,9);
            if(rotate){m.Arc(.155f,.031f,.073f,30,315,7);m.Triangle(new Vector3(-.13f,.075f,-.17f),new Vector3(-.18f,.075f,-.055f),new Vector3(-.065f,.075f,-.1f),7);}
            else{
                foreach(float z in new[]{-.095f,.095f})m.Box(new Vector3(0,.073f,z),new Vector3(.31f,.018f,.026f),.004f,10);
                m.Box(new Vector3(0,.081f,0),new Vector3(.13f,.03f,.105f),.013f,7);
                m.Triangle(new Vector3(-.21f,.082f,0),new Vector3(-.12f,.082f,.055f),new Vector3(-.12f,.082f,-.055f),10);
                m.Triangle(new Vector3(.21f,.082f,0),new Vector3(.12f,.082f,-.055f),new Vector3(.12f,.082f,.055f),10);
            }
            return GardenPrefab(name,m);
        }
        static GameObject GardenPrefab(string name,GardenMesh mesh)
        {
            string path=ArtPath+"/"+name+".prefab";var old=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(old)return old;
            var go=new GameObject(name);AddGardenVisual(go.transform,"Visual_REPLACE_HERE",mesh,name);var result=PrefabUtility.SaveAsPrefabAsset(go,path);UnityEngine.Object.DestroyImmediate(go);return result;
        }
        static void AddGardenVisual(Transform parent,string label,GardenMesh mesh,string asset)
        {
            var child=Node(label,parent).gameObject;child.AddComponent<MeshFilter>().sharedMesh=SaveGardenMesh(mesh,asset);child.AddComponent<MeshRenderer>().sharedMaterials=gardenPalette;
        }
        static Mesh SaveGardenMesh(GardenMesh data,string name)
        {
            string path=ArtPath+"/"+name+".asset";var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(existing)return existing;
            var mesh=data.Mesh(name);AssetDatabase.CreateAsset(mesh,path);return mesh;
        }
        class GardenMesh
        {
            readonly List<Vector3> vertices=new List<Vector3>();readonly List<int>[] indices=Enumerable.Range(0,12).Select(_=>new List<int>()).ToArray();
            void Face(Vector3[] points,int material){int start=vertices.Count;vertices.AddRange(points);for(int i=1;i<points.Length-1;i++){indices[material].Add(start);indices[material].Add(start+i);indices[material].Add(start+i+1);}}
            public void Triangle(Vector3 a,Vector3 b,Vector3 c,int mat){if(Vector3.Cross(b-a,c-a).y<0)Face(new[]{a,c,b},mat);else Face(new[]{a,b,c},mat);}
            public void Box(Vector3 c,Vector3 s,float bevel,int mat)
            {
                float x=s.x*.5f,z=s.z*.5f,b=Mathf.Min(bevel,Mathf.Min(x,z)*.4f),yb=Mathf.Min(bevel,s.y*.22f);
                var outline=new[]{new Vector2(-x+b,-z),new Vector2(x-b,-z),new Vector2(x,-z+b),new Vector2(x,z-b),new Vector2(x-b,z),new Vector2(-x+b,z),new Vector2(-x,z-b),new Vector2(-x,-z+b)};
                var rings=new Vector3[4][];for(int r=0;r<4;r++){float inset=(r==0||r==3)?b*.45f:0;float y=r==0?-s.y*.5f:r==1?-s.y*.5f+yb:r==2?s.y*.5f-yb:s.y*.5f;rings[r]=outline.Select(v=>c+new Vector3(v.x-Mathf.Sign(v.x)*inset,y,v.y-Mathf.Sign(v.y)*inset)).ToArray();}
                for(int r=0;r<3;r++)for(int i=0;i<8;i++){int j=(i+1)%8;Face(new[]{rings[r][i],rings[r+1][i],rings[r+1][j],rings[r][j]},mat);}
                Face(rings[3].Reverse().ToArray(),mat);Face(rings[0],mat);
            }
            public void Cylinder(Vector3 c,float radius,float height,int count,int mat)
            {
                var top=new Vector3[count];var bottom=new Vector3[count];
                for(int i=0;i<count;i++){float a=2*Mathf.PI*i/count;var v=new Vector3(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius);top[i]=c+v+Vector3.up*height*.5f;bottom[i]=c+v-Vector3.up*height*.5f;}
                Face(top.Reverse().ToArray(),mat);Face(bottom,mat);for(int i=0;i<count;i++){int j=(i+1)%count;Face(new[]{bottom[i],top[i],top[j],bottom[j]},mat);}
            }
            public void Arc(float radius,float width,float y,float from,float to,int mat)
            {
                for(int i=0;i<24;i++){float a=Mathf.Lerp(from,to,i/24f)*Mathf.Deg2Rad,b=Mathf.Lerp(from,to,(i+1)/24f)*Mathf.Deg2Rad;Vector3 P(float t,float r)=>new Vector3(Mathf.Cos(t)*r,y,Mathf.Sin(t)*r);Face(new[]{P(a,radius-width),P(b,radius-width),P(b,radius+width),P(a,radius+width)},mat);}
            }
            public Mesh Mesh(string name){var m=new Mesh{name=name};m.SetVertices(vertices.Select(v=>v*TileMeters).ToList());m.subMeshCount=12;for(int i=0;i<12;i++)m.SetTriangles(indices[i],i);m.RecalculateNormals();m.RecalculateBounds();return m;}
        }
    }
}
