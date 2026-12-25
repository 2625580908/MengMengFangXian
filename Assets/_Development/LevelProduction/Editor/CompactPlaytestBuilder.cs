// Historical/developer-only tool: intentionally has no MenuItem registration.
// See Docs/Engineering/Editor-Tools.md before invoking it.
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using CuteDefense.Production.Compact;
using CuteDefense.Production.Presentation;

namespace CuteDefense.Production.Editor
{
    public static class CompactPlaytestBuilder
    {
        public const string Folder="Assets/_Development/LevelProduction/CompactPlaytest";
        public const string ScenePath=Folder+"/CompactFireGarden_Playtest.unity";
        public static void Build()
        {
            if(EditorApplication.isPlaying)throw new Exception("Leave Play Mode before building");
            if(File.Exists(ScenePath))throw new Exception("Playtest scene exists; use targeted edits");
            var source=SceneManager.GetSceneByPath("Assets/_Development/LevelProduction/CompactCatalogLayout/CompactFireGarden.unity");
            if(!source.IsValid()||!source.isLoaded)throw new Exception("Open the static CompactFireGarden scene first");
            Directory.CreateDirectory(Folder);Directory.CreateDirectory(Folder+"/Models");Directory.CreateDirectory(Folder+"/Materials");
            File.WriteAllText(Folder+"/rules.json",ProductionJson.Write(CompactRules.Create()));AssetDatabase.Refresh();
            if(!EditorSceneManager.SaveScene(source,ScenePath,true))throw new Exception("Scene copy failed");
            var scene=EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);SceneManager.SetActiveScene(scene);
            var root=scene.GetRootGameObjects().First(g=>g.name.StartsWith("COMPACT"));root.name="COMPACT FIRE GARDEN • PLAYTEST";root.transform.position=new Vector3(120,0,0);
            var controller=new GameObject("Compact PC Playtest");SceneManager.MoveGameObjectToScene(controller,scene);var game=controller.AddComponent<CompactPlaytest>();game.layoutRoot=root.transform;
            game.rulesJson=AssetDatabase.LoadAssetAtPath<TextAsset>(Folder+"/rules.json");game.interfaceFont=AssetDatabase.LoadAssetAtPath<Font>("Assets/_Game/Art/LegacyImported/UI/站酷仓耳渔阳体-W03.ttf");
            game.view=root.GetComponentInChildren<Camera>(true);game.view.enabled=true;game.view.depth=20;game.view.tag="MainCamera";game.view.cullingMask=1<<30;
            foreach(var light in root.GetComponentsInChildren<Light>(true))light.enabled=true;
            game.movingDecks=new Transform[2];game.baseRotations=new Quaternion[2];
            for(int i=0;i<2;i++){var m=root.transform.Find("02 Catalog mechanisms/M0"+(i+1)+" • default A");var deck=m.Find("Rig_DO_NOT_REPLACE/MovingPart");var initial=m.Find("Layout_DO_NOT_REPLACE/State_A_Position");deck.localRotation=initial.localRotation;deck.localPosition=initial.localPosition;game.movingDecks[i]=deck;game.baseRotations[i]=initial.localRotation;}
            game.enemyModels=new GameObject[4];string[] names={"EnemyGI","EnemyMinion","EnemyArmor","EnemyMinion"};float[] sizes={.58f,.45f,.82f,.35f};
            for(int i=0;i<4;i++)game.enemyModels[i]=MakeEnemy(names[i],i,sizes[i]);
            Color[] colors={new Color(1,.65f,.3f),new Color(1,.4f,.3f),new Color(1,.7f,.18f),new Color(.2f,.8f,.5f),new Color(.65f,.35f,1)};
            game.effectMaterials=colors.Select((c,i)=>Material("Effect"+i,c)).ToArray();
            root.transform.Find("05 COVERAGE • toggle").gameObject.SetActive(false);root.transform.Find("06 LABELS • toggle").gameObject.SetActive(false);
            EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
            Selection.activeGameObject=controller;SceneView.lastActiveSceneView?.LookAt(root.transform.position+new Vector3(3,1.4f,-4.4f),Quaternion.Euler(53,-32,0),15);
            Debug.Log("COMPACT_PLAYTEST_BUILT "+ScenePath);
        }
        static Material Material(string name,Color color)
        {var mat=new Material(Shader.Find("Universal Render Pipeline/Unlit")){color=color};AssetDatabase.CreateAsset(mat,Folder+"/Materials/"+name+".mat");return mat;}
        static GameObject MakeEnemy(string key,int index,float height)
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Resources/Pool/"+key+".prefab");
            var source=prefab.GetComponentsInChildren<MeshFilter>(true).First(m=>m.name!="Sphere"&&m.GetComponent<MeshRenderer>());
            var root=new GameObject("Test enemy "+index);root.layer=30;var model=new GameObject("Existing "+source.name);model.layer=30;model.transform.SetParent(root.transform,false);
            model.AddComponent<MeshFilter>().sharedMesh=source.sharedMesh;model.AddComponent<MeshRenderer>().sharedMaterials=source.GetComponent<MeshRenderer>().sharedMaterials;
            model.transform.rotation=source.transform.rotation;model.transform.localScale=source.transform.lossyScale;
            var renderer=model.GetComponent<Renderer>();float scale=height/renderer.bounds.size.y;model.transform.localScale*=scale;var b=renderer.bounds;model.transform.position=new Vector3(-b.center.x,-b.min.y,-b.center.z);
            var result=PrefabUtility.SaveAsPrefabAsset(root,Folder+"/Models/Enemy"+index+".prefab");UnityEngine.Object.DestroyImmediate(root);return result;
        }
        public static void SyncRules(){File.WriteAllText(Folder+"/rules.json",ProductionJson.Write(CompactRules.Create()));AssetDatabase.Refresh();}
    }
}
