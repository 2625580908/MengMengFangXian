using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;

namespace CuteDefense.LegacyRebuild.Editor
{
    public static partial class SourceLayoutBuilder
    {
        const float TileMeters=.1f;
        const string UnitKit="Assets/_Development/LegacyRebuild/UnitKit";
        const int North=1,East=2,South=4,West=8;
        static GameObject unitFloor,unitEdge,unitRail,unitSupport;

        static void RefineLevel11()
        {
            EnsureUnitKit();
            roadRoot.name="01 Fixed road • 10cm tiles";
            mechRoot.name="02 Mechanisms • deck and structure separated";
            surfaces.Clear();motions.Clear();
            // Snap the reference layout's interfaces, keeping its two heights, zigzag,
            // rotating branch, translating ramp and separate fixed ramp.
            for(int z=-20;z< -12;z++)UnitTile(roadRoot,new Vector3(0,10,z),Quaternion.identity,North|South);
            UnitTile(roadRoot,new Vector3(0,10,-12),Quaternion.identity,South|West);
            for(int x=-1;x> -9;x--)UnitTile(roadRoot,new Vector3(x,10,-12),Quaternion.identity,East|West);
            UnitTile(roadRoot,new Vector3(-9,10,-12),Quaternion.identity,East|North);
            for(int z=-11;z< -4;z++)UnitTile(roadRoot,new Vector3(-9,10,z),Quaternion.identity,North|South);
            UnitTile(roadRoot,new Vector3(-9,10,-4),Quaternion.identity,South|North|East);

            for(int x=-14;x<= -9;x++)
            {
                int ports=(x> -14?West:0)|(x< -9?East:0);
                if(x== -14||x== -9)ports|=North;
                if(x== -9)ports|=South;
                UnitTile(roadRoot,new Vector3(x,10,3),Quaternion.identity,ports);
            }
            // West receives the rotated bridge; North leads down the fixed ramp.
            UnitTile(roadRoot,new Vector3(-2,10,-4),Quaternion.identity,West|North);
            UnitRun(roadRoot,new Vector3(-2,10,-3.5f),new Vector3(0,-.6f,.8f),8,false,"Fixed ramp");
            for(int n=0;n<7;n++)UnitTile(roadRoot,new Vector3(-2,5.2f,3.4f+n),Quaternion.identity,North|South);
            for(int x=-14;x<= -2;x++)
            {
                int ports=(x> -14?West:0)|(x< -2?East:0);
                if(x== -14)ports|=North|South;
                if(x== -9||x== -2)ports|=South;
                UnitTile(roadRoot,new Vector3(x,5.2f,10.4f),Quaternion.identity,ports);
            }
            for(int n=0;n<8;n++)UnitTile(roadRoot,new Vector3(-14,5.2f,11.4f+n),Quaternion.identity,North|South);

            var rotor=Node("M01 End rotation",mechRoot);
            var rotatingDeck=Node("Moving deck • six unit tiles",rotor);
            var pivot=new Vector3(-9,10,-4);rotatingDeck.position=pivot;
            UnitRun(rotatingDeck,pivot+Vector3.forward*.5f,Vector3.forward,6,true,"Rotation deck");
            var bearing=Node("Fixed structure • below road",rotor);
            UnitPart(unitSupport,bearing,pivot+Vector3.down*.27f,Quaternion.identity);
            var rotorStructure=Node("Moving structure • under deck",rotatingDeck);
            for(int i=0;i<7;i++)UnitPart(unitRail,rotorStructure,pivot+Vector3.forward*i+Vector3.down*.26f,Quaternion.Euler(0,90,0));
            motions.Add(new LegacyMotion{source="Environment/LevelRouteMesh/MoveableRot2 (1)",kind="end-rotation",id=2,body=rotatingDeck,positionA=pivot,positionB=pivot,rotationA=Quaternion.identity,rotationB=Quaternion.Euler(0,90,0)});

            var slider=Node("M03 Translation",mechRoot);
            var slidingDeck=Node("Moving deck • eight unit tiles",slider);
            var slideOrigin=new Vector3(-9,10,3.5f);slidingDeck.position=slideOrigin;
            var direction=new Vector3(0,-.6f,.8f);
            UnitRun(slidingDeck,slideOrigin,direction,8,true,"Translation ramp");
            var carriage=Node("Moving structure • below deck",slidingDeck);
            var pitch=Quaternion.LookRotation(direction,Vector3.up);
            foreach(float along in new[]{.75f,7.25f})
            {
                var p=slideOrigin+direction*along;
                UnitPart(unitSupport,carriage,p+pitch*Vector3.down*.27f,pitch);
                UnitPart(unitSupport,carriage,p+new Vector3(0,-.45f,-.162f),Quaternion.identity);
            }
            var tracks=Node("Fixed structure • rails below both landings",slider);
            // Tracks sit inside the ramp footprint, below its underside. Neither track
            // crosses the walking surface of the fixed landing or the moving ramp.
            foreach(float along in new[]{.75f,7.25f})
                for(int x=-14;x<= -9;x++)
                {
                    var p=slideOrigin+direction*along;p.x=x;p.y-=.62f;p.z-=.162f;
                    UnitPart(unitRail,tracks,p,Quaternion.identity);
                }
            motions.Add(new LegacyMotion{source="Environment/LevelRouteMesh/MovablePos1 (1)",kind="translation",id=1,body=slidingDeck,positionA=slideOrigin,positionB=slideOrigin+Vector3.left*5,rotationA=Quaternion.identity,rotationB=Quaternion.identity});

            // Keep the four authored tower neighborhoods; seat their model bases level.
            var seats=new[]{new Vector3(-17,5.2f,10.4f),new Vector3(.5f,5.2f,3),new Vector3(-2,5.2f,12.8f),new Vector3(-13.5f,10,0.5f)};
            for(int i=0;i<towers.Count;i++)
            {
                var t=towers[i];var p=seats[i];var before=t.model.position;
                var rs=t.model.GetComponentsInChildren<Renderer>();float bottom=rs.Min(r=>r.bounds.min.y);
                t.model.position=new Vector3(p.x,before.y+p.y-bottom,p.z);
                t.position=t.model.position+Vector3.up*.6f;t.beamEnd=t.position;
            }
            map.entry=new Vector3(0,10,-20);map.finish=new Vector3(-14,5.2f,18.4f);
            // End markers are separate pieces; the base road tile has no arrows or signs.
            UnitGate("Start",map.entry+Vector3.back*.45f,"Entry apple");
            UnitGate("Finish",map.finish+Vector3.forward*.45f,"Finish raspberry");
            map.surfaces=surfaces.ToArray();map.motions=motions.ToArray();map.controls=new[]{1,2};map.revision=4;
            Bounds();
            changes.Add(new{reason="Level_1_1 unit-tile sample: 1x1 shared floor, unit scale, explicit open edges, no arrows, eight unscaled tiles per slope, separate under-deck mechanism structure",tileSize=1,upperHeight=10,lowerHeight=5.2f,slopeRun=6.4f,slopeRise=4.8f});
            DressLevel11();MatchLevel11SourceScale();
        }

        static void UnitGate(string name,Vector3 p,string material)
        {
            var group=Node(name+" • separate marker",roadRoot);
            var color=AssetDatabase.LoadAssetAtPath<Material>("Assets/_Development/LevelProduction/LayoutElements/Materials/"+material+".mat");
            foreach(var part in new[]{UnitPart(unitEdge,group,p+new Vector3(-.5f,.5f,0),Quaternion.Euler(0,0,90)),UnitPart(unitEdge,group,p+new Vector3(.5f,.5f,0),Quaternion.Euler(0,0,90)),UnitPart(unitEdge,group,p+Vector3.up,Quaternion.identity)})
            {
                var r=part.GetComponentInChildren<MeshRenderer>();r.sharedMaterials=new[]{color,color};
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
        }

        static void UnitRun(Transform parent,Vector3 start,Vector3 direction,int count,bool moving,string label)
        {
            var group=Node(label,parent);var rotation=Quaternion.LookRotation(direction,Vector3.up);
            for(int i=0;i<count;i++)UnitTile(group,start+direction*(i+.5f),rotation,North|South,moving);
        }

        static GameObject UnitPart(GameObject prefab,Transform parent,Vector3 position,Quaternion rotation)
        {
            var go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);
            go.transform.SetPositionAndRotation(position,rotation);go.transform.localScale=Vector3.one;
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            return go;
        }

        static void UnitTile(Transform parent,Vector3 center,Quaternion rotation,int ports,bool moving=false)
        {
            var tile=UnitPart(moving?unitMovingFloor:unitFloor,parent,center,rotation);
            tile.name="Tile 10cm • open "+((ports&North)!=0?"N":"")+((ports&East)!=0?"E":"")+((ports&South)!=0?"S":"")+((ports&West)!=0?"W":"");
            Surface(tile.transform.Find("WalkSurface_DO_NOT_REPLACE").GetComponent<MeshFilter>());
            // Edge trim belongs to assembly, never the floor prefab. Explicit ports
            // therefore cannot inherit a hidden cap or an arrow from a catalog demo.
            var edges=Node("Edges • closed sides only",parent);
            edges.SetPositionAndRotation(center,rotation);
            for(int i=0;i<4;i++)if((ports&(1<<i))==0)
            {
                var turn=Quaternion.Euler(0,90*i,0);
                UnitPart(unitEdge,edges,center+rotation*(turn*new Vector3(0,.025f,.48f)),rotation*turn);
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(tile.transform);
        }

        static void EnsureUnitKit()
        {
            Directory.CreateDirectory(UnitKit);AssetDatabase.Refresh();
            MigrateUnitKitToCentimeters();
            Material Mat(string path)=>AssetDatabase.LoadAssetAtPath<Material>(path);
            var aqua=Mat("Assets/_Development/LevelProduction/StaticSample/Materials/Aqua road.mat");
            var fascia=Mat("Assets/_Development/LevelProduction/StaticSample/Materials/Road fascia.mat");
            var ivory=Mat("Assets/_Development/LevelProduction/LayoutElements/Materials/Curb vanilla.mat");
            unitFloor=UnitPrefab("Floor_10cm",new Vector3(1,.18f,1),new Vector3(0,-.09f,0),aqua,fascia);
            unitEdge=UnitPrefab("Edge_10cm",new Vector3(1,.05f,.04f),Vector3.zero,ivory,ivory);
            unitRail=UnitPrefab("Rail_10cm",new Vector3(1,.16f,.18f),Vector3.zero,fascia,fascia);
            unitSupport=UnitPrefab("Carriage",new Vector3(.64f,.18f,.64f),Vector3.zero,fascia,fascia);
            EnsureGardenArt();
        }

        static GameObject UnitPrefab(string name,Vector3 size,Vector3 center,Material top,Material side)
        {
            string path=UnitKit+"/"+name+".prefab";
            var existing=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(existing)return existing;
            var temp=GameObject.CreatePrimitive(PrimitiveType.Cube);var mesh=UnityEngine.Object.Instantiate(temp.GetComponent<MeshFilter>().sharedMesh);
            UnityEngine.Object.DestroyImmediate(temp);
            mesh.name=name;mesh.vertices=mesh.vertices.Select(v=>(Vector3.Scale(v,size)+center)*TileMeters).ToArray();
            var normals=mesh.normals;var triangles=mesh.triangles;var up=new System.Collections.Generic.List<int>();var rest=new System.Collections.Generic.List<int>();
            for(int i=0;i<triangles.Length;i+=3){var list=normals[triangles[i]].y>.9f?up:rest;list.Add(triangles[i]);list.Add(triangles[i+1]);list.Add(triangles[i+2]);}
            mesh.subMeshCount=2;mesh.SetTriangles(up,0);mesh.SetTriangles(rest,1);mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh,UnitKit+"/"+name+".asset");
            var go=new GameObject(name);var visual=Node("Visual_REPLACE_HERE",go.transform).gameObject;
            visual.AddComponent<MeshFilter>().sharedMesh=mesh;visual.AddComponent<MeshRenderer>().sharedMaterials=new[]{top,side};
            visual.AddComponent<MeshCollider>().sharedMesh=mesh;
            var prefab=PrefabUtility.SaveAsPrefabAsset(go,path);UnityEngine.Object.DestroyImmediate(go);return prefab;
        }
    }
}
