using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
namespace CuteDefense.LegacyRebuild.Editor
{
    public static class CatalogPedestalCleanup
    {
        const string Backup="Backups/CatalogRevision_20260924";
        static void Copy(string path){string dest=Backup+"/"+path;if(File.Exists(dest))return;Directory.CreateDirectory(Path.GetDirectoryName(dest));File.Copy(path,dest);}
        static int Remove(GameObject[] roots)
        {
            int count=0;
            foreach(var t in roots.SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).Where(t=>t.name=="Outrigger island").ToArray())
            {
                // Keep the non-rendering placement anchor used by extraction tools.
                foreach(var c in t.GetComponents<Component>().Where(c=>c&&!(c is Transform)).ToArray()){UnityEngine.Object.DestroyImmediate(c);count++;}
            }
            return count;
        }
        public static string Run()
        {
            if(EditorApplication.isPlaying)throw new Exception("Edit mode required");
            var report=new List<string>();var old=SceneManager.GetActiveScene();
            foreach(var path in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets"}).Select(AssetDatabase.GUIDToAssetPath).Where(p=>File.ReadAllText(p).Contains("Outrigger island")))
            {Copy(path);var g=PrefabUtility.LoadPrefabContents(path);try{int n=Remove(new[]{g});if(n>0){PrefabUtility.SaveAsPrefabAsset(g,path);report.Add(path+": removed components="+n);}}finally{PrefabUtility.UnloadPrefabContents(g);}}
            foreach(var path in AssetDatabase.FindAssets("t:Scene",new[]{"Assets"}).Select(AssetDatabase.GUIDToAssetPath))
            {
                var scene=SceneManager.GetSceneByPath(path);bool loaded=scene.isLoaded;
                // Prefab instances inherit the foundation fix. Only unpacked scene copies require mutation.
                if(!loaded&&!File.ReadAllText(path).Contains("Outrigger island"))continue;
                if(!loaded)scene=EditorSceneManager.OpenScene(path,OpenSceneMode.Additive);
                bool dirty=scene.isDirty;try{int n=Remove(scene.GetRootGameObjects());if(n>0){Copy(path);EditorSceneManager.MarkSceneDirty(scene);if(!dirty)EditorSceneManager.SaveScene(scene);report.Add(path+": removed components="+n+", saved="+!dirty);}}
                finally{if(!loaded)EditorSceneManager.CloseScene(scene,true);}
            }
            if(old.IsValid()&&old.isLoaded)SceneManager.SetActiveScene(old);AssetDatabase.SaveAssets();
            Directory.CreateDirectory("Reports/Generation/LevelProduction/CatalogRevision");File.WriteAllLines("Reports/Generation/LevelProduction/CatalogRevision/pedestal-cleanup.txt",report);
            return string.Join(Environment.NewLine,report);
        }
    }
}
