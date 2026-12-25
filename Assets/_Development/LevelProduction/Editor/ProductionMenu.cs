// Historical/developer-only tool: intentionally has no MenuItem registration.
// See Docs/Engineering/Editor-Tools.md before invoking it.
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using CuteDefense.Production.Presentation;

namespace CuteDefense.Production.Editor
{
    public static class ProductionMenu
    {
        public const string ScenePath="Assets/_Development/LevelProduction/Scenes/ProductionPlayground.unity";
        public static void Open()
        {
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(!File.Exists(ScenePath))CreateScene();
            EditorSceneManager.OpenScene(ScenePath);
        }
        public static void CreateScene()
        {
            Directory.CreateDirectory("Assets/_Development/LevelProduction/Scenes");
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var playground=new GameObject("Level Production Playground").AddComponent<ProductionPlayground>();
            playground.interfaceFont=AssetDatabase.LoadAssetAtPath<Font>("Assets/_Game/Art/LegacyImported/UI/站酷仓耳渔阳体-W03.ttf");
            playground.levelJson=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Development/LevelProduction/Data/calibration-level.json");
            playground.catalogJson=AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Development/LevelProduction/Data/catalog.json");
            EditorSceneManager.SaveScene(scene,ScenePath);
        }
        public static void Check()
        {var results=FoundationChecks.Run();Debug.Log("Production foundation checks passed: "+string.Join(", ",results));}
        // Unity batchmode -executeMethod entry. Does not edit the existing game scenes.
        public static void VerifyBatch()
        {
            try
            {
                var checks=FoundationChecks.Run();
                Directory.CreateDirectory("Reports/Generation/LevelProduction/Generated");
                var catalog=CatalogFactory.Create();var spec=CandidateGenerator.Create(catalog,100);
                var battle=new Battle(spec,catalog,false);
                var root=new GameObject("Geometry verification");var board=root.AddComponent<ProductionBoard>();board.Build(battle);
                foreach(var mesh in root.GetComponentsInChildren<MeshFilter>())if(mesh.sharedMesh==null||mesh.sharedMesh.vertexCount==0)throw new Exception("Empty generated mesh");
                UnityEngine.Object.DestroyImmediate(root);
                CreateScene();
                File.WriteAllText("Reports/Generation/LevelProduction/Generated/unity-verification.json",ProductionJson.Write(new{status="PASS",scope="Unity compile, foundation checks, procedural mesh construction and scene creation; mouse interaction not exercised",unity=Application.unityVersion,checks=checks,levelHash=ProductionJson.Hash(spec),catalogHash=ProductionJson.Hash(catalog)}));
                Debug.Log("PRODUCTION_UNITY_VERIFY_PASS");
            }
            catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
        }
    }
}
