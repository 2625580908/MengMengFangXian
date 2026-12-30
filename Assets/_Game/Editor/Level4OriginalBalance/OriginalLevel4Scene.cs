using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Object = UnityEngine.Object;

// Explicit inspection, restoration and delivery of the preserved Level4. No automatic execution or menu.
public static class OriginalLevel4Scene
{
    public const string Original = "Assets/_Development/Level4StrategySource/Level_4_Original.unity";
    public const string Current = "Assets/_Game/Scenes/PlayableLevels/Level_4.unity";
    const string LevelPath = "Assets/_Game/Data/Level4OriginalBalance/Level.asset";
    static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath,"../../SetupEvidence/level4-independent-movement-20261105"));
    public static void Setup() { OriginalLevel4Data.Build(); RestoreOriginal(); }
    public static void RestoreOriginal()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Restore requires Edit Mode");
        RequireOriginalBytes();
        Directory.CreateDirectory(Folder);
        string snapshot=Path.Combine(Folder,"before",Current);
        if(!File.Exists(snapshot)) { Directory.CreateDirectory(Path.GetDirectoryName(snapshot));File.Copy(Current,snapshot); }
        byte[] meta=File.ReadAllBytes(Current+".meta");
        var source=EditorSceneManager.OpenScene(Original,OpenSceneMode.Single);
        var originalTable=Table(source.path);var original=Signature(originalTable);
        FixSlideApproach(originalTable);string expected=Signature(originalTable);
        Require(EditorSceneManager.SaveScene(source,Current),"Could not restore original Level4 scene");
        var scene=EditorSceneManager.OpenScene(Current,OpenSceneMode.Single);
        var table=Table(Current);
        // Load after switching scenes: Unity can unload an unreferenced ScriptableObject during OpenScene.
        var level=AssetDatabase.LoadAssetAtPath<LevelDefinition>(LevelPath);
        Require(level!=null,"Build original-scene balance data first: "+LevelPath);
        table.GetComponent<LevelContext>().definition=level;
        if(table.GetComponent<Level4ComboFeedback>()==null)table.gameObject.AddComponent<Level4ComboFeedback>();
        Require(Signature(table)==expected,"Original environment, mechanisms, UI or expected three-road navigation fix changed");
        GameDataValidation.Validate(level,table.GetComponent<LevelContext>());
        EditorSceneManager.MarkSceneDirty(scene);Require(EditorSceneManager.SaveScene(scene),"Could not save restored Level4 data binding");
        Require(meta.SequenceEqual(File.ReadAllBytes(Current+".meta")),"Main scene meta changed");
        Validate();
        File.WriteAllText(Path.Combine(Folder,"original-scene-restored.json"),JsonUtility.ToJson(new RestoreReport { source=Original,target=Current,sourceSignature=original,expectedSignature=expected,currentSignature=Signature(Table(Current)),sceneGuid=AssetDatabase.AssetPathToGUID(Current),roads=17,mechanisms=3,towers=5,originalEnvironment=true,originalUI=true,originalNavigation=false,originalMechanismPoses=true,navigationFix="Only road 1/3/10 points: branch at slide B entry; remove west-route backtracking overlap; all 17 models, graph edges and conditions unchanged" },true));
        Debug.Log("ORIGINAL_LEVEL4_RESTORED source geometry, mechanism poses and UI preserved; road1/3/10 navigation backtracking removed");
    }
    public static void Validate()
    {
        RequireOriginalBytes();
        EditorSceneManager.OpenScene(Original,OpenSceneMode.Single);var source=Table(Original);FixSlideApproach(source);string expected=Signature(source);
        EditorSceneManager.OpenScene(Current,OpenSceneMode.Single);var table=Table(Current);
        Require(AssetDatabase.AssetPathToGUID(Current)=="2447b648060c79042b1cf7410d4afd85","Original Level4 GUID changed");
        Require(Signature(table)==expected,"Original environment, mechanisms, UI or expected three-road navigation fix changed");
        Require(table.Graph.roads.Length==17,"Original 17 roads required");
        Require(table.GetComponentsInChildren<TabletopMechanism>(true).Length==3,"Original three mechanisms required");
        Require(table.GetComponentsInChildren<TowerSlotBinding>(true).Length==5,"Five original tower stations required");
        var context=table.GetComponent<LevelContext>();Require(AssetDatabase.GetAssetPath(context.definition)==LevelPath,"Original-scene balance data missing");
        Require(table.GetComponent<Level4DemoProfile>()!=null&&table.GetComponent<Level4DemoUI>()!=null&&table.GetComponent<Level4CombatPresentation>()!=null&&table.GetComponent<Level4ComboFeedback>()!=null,"Original demo components or true combo feedback missing");
        GameDataValidation.Validate(context.definition,context);
        Debug.Log("ORIGINAL_LEVEL4_VALIDATED: original environment/UI/three mechanism poses; 17 roads, only expected road1/3/10 point fix; independent data");
    }
    public static void FixSlideApproach()
    {
        Require(!Application.isPlaying,"Navigation fix requires Edit Mode");
        var scene=EditorSceneManager.OpenScene(Current,OpenSceneMode.Single);FixSlideApproach(Table(Current));
        EditorSceneManager.MarkSceneDirty(scene);Require(EditorSceneManager.SaveScene(scene),"Could not save west approach navigation fix");Validate();
    }
    static void FixSlideApproach(TabletopLevel table)
    {
        var roads=table.Graph.roads;
        Require(roads.Length==17&&roads[1].name=="West upper"&&roads[3].name=="Approach slide1 A"&&roads[10].name=="Approach slide1 B","Unexpected original west approach graph");
        Require(roads[1].points.Length>=8,"West upper approach requires original eight prefix points");
        // Branch at the first physical slide entrance. The old B approach walked past it
        // to A, then reversed through following enemies on the same narrow corridor.
        Vector3 branch=roads[10].points.Last().World;Vector3 entranceA=roads[3].points.Last().World;
        var frame=roads[1].points[0].frame;
        TabletopRouteGraph.Point Point(Vector3 world)=>new TabletopRouteGraph.Point { frame=frame,local=frame.InverseTransformPoint(world) };
        roads[1].points=roads[1].points.Take(8).Concat(new[] { Point(branch) }).ToArray();
        roads[3].points=new[] { Point(branch),Point(entranceA) };
        roads[10].points=new[] { Point(branch),Point(branch) };
    }
    public static void BuildAndroid()
    {
        Validate();
        var feature=UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android).GetFeature<OpenXRExtensionLifetime>();
        Require(feature!=null&&feature.enabled,"Preserve verified Swan OpenXR startup fix");
        Directory.CreateDirectory(Folder);string apk=Path.Combine(Folder,"萌萌防线_Level4_独立行走与鳄鱼调频.apk");
        var build=BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes=EditorBuildSettings.scenes.Where(x=>x.enabled).Select(x=>x.path).ToArray(),target=BuildTarget.Android,locationPathName=apk,options=BuildOptions.Development });
        File.WriteAllText(Path.Combine(Folder,"android-build.json"),JsonUtility.ToJson(new BuildData { outcome=build.summary.result.ToString(),errors=build.summary.totalErrors,seconds=build.summary.totalTime.TotalSeconds,apkBytes=File.Exists(apk)?new FileInfo(apk).Length:0 },true));
        Require(build.summary.result==BuildResult.Succeeded,"Original-scene APK build failed");
    }
    static void RequireOriginalBytes()
    {
        string baseline=Path.GetFullPath(Path.Combine(Application.dataPath,"../../SetupEvidence/level4-strategy-redesign-20261104/before",Current));
        Require(File.Exists(baseline)&&File.ReadAllBytes(Original).SequenceEqual(File.ReadAllBytes(baseline)),"Frozen original scene differs from verified 11/04 baseline");
    }
    static TabletopLevel Table(string scene)=>Object.FindObjectsByType<TabletopLevel>(FindObjectsInactive.Include,FindObjectsSortMode.None).Single(x=>x.gameObject.scene.path==scene);
    static void Require(bool condition,string message) { if(!condition)throw new InvalidOperationException("[Original Level4] "+message); }
    static string Signature(TabletopLevel table)
    {
        var rows=new List<string> { EnvironmentSignature(table),"graph="+table.Graph.chapterOneRules+"/"+table.Graph.compactChoiceSample };
        foreach(var road in table.Graph.roads) rows.Add("road="+road.name+"|"+string.Join(",",road.next)+"|"+road.mechanism+"|"+road.condition+"|"+road.alternate+"|"+road.condition2+"|"+road.alternate2+"|"+road.portal+"|"+road.reverseMechanism+"|"+road.bypass+"|"+road.lane+"|"+road.admissionMechanism+"|"+string.Join(";",road.points.Select(x=>PathOf(x.frame,table.transform)+x.local.ToString("F6"))));
        foreach(var mechanism in table.GetComponentsInChildren<TabletopMechanism>(true).OrderBy(x=>x.id)) rows.Add("mech="+mechanism.id+"|"+mechanism.rotate+"|"+mechanism.changeMaterial+"|"+mechanism.transform.localPosition.ToString("F6")+"|"+mechanism.transform.localRotation.ToString("F6")+"|"+mechanism.transform.localScale.ToString("F6")+"|"+mechanism.alternatePosition.ToString("F6")+"|"+mechanism.alternateRotation.ToString("F6"));
        foreach(var rect in table.GetComponentsInChildren<RectTransform>(true)) rows.Add("ui="+PathOf(rect,table.transform)+"|"+rect.anchorMin.ToString("F6")+"|"+rect.anchorMax.ToString("F6")+"|"+rect.pivot.ToString("F6")+"|"+rect.anchoredPosition3D.ToString("F6")+"|"+rect.sizeDelta.ToString("F6")+"|"+rect.localRotation.ToString("F6")+"|"+rect.localScale.ToString("F6"));
        foreach(var graphic in table.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
        {
            string extra=graphic is UnityEngine.UI.Image image?AssetDatabase.GetAssetPath(image.sprite):graphic is TMPro.TMP_Text text?AssetDatabase.GetAssetPath(text.font):graphic is UnityEngine.UI.Text label?AssetDatabase.GetAssetPath(label.font):"";
            rows.Add("uiMaterial="+PathOf(graphic.transform,table.transform)+"|"+AssetDatabase.GetAssetPath(graphic.material)+"|"+extra+"|"+graphic.color.ToString());
        }
        return Hash(rows);
    }
    static string Hash(IEnumerable<string> rows)
    {
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(string.Join("\n",rows)))).Replace("-","").ToLowerInvariant();
    }
    [Serializable] sealed class RestoreReport { public string source,target,sourceSignature,expectedSignature,currentSignature,sceneGuid,navigationFix;public int roads,mechanisms,towers;public bool originalEnvironment,originalUI,originalNavigation,originalMechanismPoses; }
    [Serializable] sealed class BuildData { public string outcome;public int errors;public double seconds;public long apkBytes; }
    public static void InspectOriginal() { Inspect(Original,"original-scene-inventory.json"); }
    public static void InspectCurrent() { Inspect(Current,"original-scene-current.json"); }
    static void Inspect(string scenePath,string filename)
    {
        if (Application.isPlaying) throw new InvalidOperationException("Inspection requires Edit Mode");
        var scene = EditorSceneManager.OpenScene(scenePath,OpenSceneMode.Single);
        var table = Object.FindObjectsByType<TabletopLevel>(FindObjectsInactive.Include,FindObjectsSortMode.None).Single(x=>x.gameObject.scene==scene);
        var graph = table.Graph;
        var slots = table.GetComponentsInChildren<TowerSlotBinding>(true).OrderBy(x=>x.slotId).ToArray();
        var mechanisms = table.GetComponentsInChildren<TabletopMechanism>(true).OrderBy(x=>x.id).ToArray();
        var poses = mechanisms.Select(x=>(x.transform.localPosition,x.transform.localRotation)).ToArray();
        var report = new Report { scene=scenePath,sceneGuid=AssetDatabase.AssetPathToGUID(scenePath),definition=AssetDatabase.GetAssetPath(table.GetComponent<LevelContext>().definition),
            tableScale=table.transform.lossyScale, environmentSignature=EnvironmentSignature(table),roadGraph=EditorJsonUtility.ToJson(graph) };
        foreach (var slot in slots)
        {
            var config=slot.Preview(); var stage=config.Stage(1); var beam=slot.GetComponent<TurretLazer>(); var roll=slot.GetComponent<TurretThrowStone>();
            report.towers.Add(new TowerRow { id=slot.slotId,path=PathOf(slot.transform,table.transform),name=config.Name,kind=config.Kind.ToString(),element=config.Element.ToString(),special=config.Special.ToString(),
                position=table.transform.InverseTransformPoint(slot.transform.position),forward=table.transform.InverseTransformDirection(slot.transform.forward),range=config.Range,verticalRange=config.VerticalRange,
                cooldown=stage.cooldown,damage=stage.damage,radius=stage.radius,
                beamStart=beam!=null?table.transform.InverseTransformPoint(beam.beacon_0.position):Vector3.zero,beamEnd=beam!=null?table.transform.InverseTransformPoint(beam.beacon_1.position):Vector3.zero,
                rollMuzzle=roll!=null?table.transform.InverseTransformPoint(roll.transform.Find("ThrowPosition").position):Vector3.zero,
                rollTrigger=roll!=null?EditorJsonUtility.ToJson(roll.GetComponent<BoxCollider>()):"" });
        }
        foreach(var mechanism in mechanisms) report.mechanisms.Add(new MechanismRow { id=mechanism.id,path=PathOf(mechanism.transform,table.transform),
            rotate=mechanism.rotate,position=mechanism.transform.localPosition,rotation=mechanism.transform.localRotation,alternatePosition=mechanism.alternatePosition,alternateRotation=mechanism.alternateRotation });
        try
        {
            for(int mask=0;mask<(1<<mechanisms.Length);mask++)
            {
                for(int m=0;m<mechanisms.Length;m++)
                {
                    var mechanism=mechanisms[m]; bool alternate=(mask&(1<<m))!=0;
                    mechanism.transform.localPosition=mechanism.rotate?poses[m].Item1:(alternate?mechanism.alternatePosition:poses[m].Item1);
                    mechanism.transform.localRotation=mechanism.rotate&&alternate?mechanism.alternateRotation:poses[m].Item2;
                    graph.Complete(mechanism.id,alternate);
                }
                Physics.SyncTransforms();
                var state=new StateRow { mask=mask,selection=string.Join(",",mechanisms.Select((x,i)=>x.id+"="+((mask&(1<<i))!=0?"B":"A"))) };
                for(int i=0;i<graph.roads.Length;i++)
                {
                    var road=graph.roads[i]; var points=road.points.Select(x=>table.transform.InverseTransformPoint(x.World)).ToArray();
                    float length=0; for(int j=1;j<points.Length;j++) length+=Vector3.Distance(points[j-1],points[j]);
                    var row=new RoadRow { index=i,name=road.name,available=graph.Available(i),next=road.next,selectedNext=graph.Next(i),mechanism=road.mechanism,condition=road.condition,alternate=road.alternate,condition2=road.condition2,alternate2=road.alternate2,points=points,length=length };
                    if(row.available && length>.00001f)
                    {
                        int samples=Mathf.CeilToInt(length/.05f);
                        foreach(var slot in slots)
                        {
                            int hits=0;
                            for(int s=0;s<samples;s++) if(Covers(table,slot,Sample(points,(s+.5f)*length/samples))) hits++;
                            row.coverage.Add(new CoverageRow { tower=slot.slotId,geometricLength=length*hits/samples });
                        }
                    }
                    state.roads.Add(row);
                }
                var visited=new HashSet<int>();int current=0;
                while(current>=0 && visited.Add(current)) { state.spawnPath.Add(current);current=graph.Next(current); }
                state.spawnPathEndsAtExit=current<0&&state.spawnPath.Count>0&&graph.roads[state.spawnPath.Last()].next.Length==0;
                report.states.Add(state);
            }
        }
        finally { for(int m=0;m<mechanisms.Length;m++) { mechanisms[m].transform.localPosition=poses[m].Item1;mechanisms[m].transform.localRotation=poses[m].Item2;graph.Complete(mechanisms[m].id,false); } }
        report.coverageLimits="Static geometric coverage at road surface + 0.1 hover; shoot includes configured ellipsoid but not Physics LoS/projectile travel; beam uses native 0.6 corridor; roll is forward trigger corridor approximation. Actual Play must establish real attacks and benefits.";
        Directory.CreateDirectory(Folder);File.WriteAllText(Path.Combine(Folder,filename),JsonUtility.ToJson(report,true));
        Debug.Log("ORIGINAL_LEVEL4_INSPECTED "+Path.Combine(Folder,filename));
    }
    static bool Covers(TabletopLevel table,TowerSlotBinding slot,Vector3 surface)
    {
        var config=slot.Preview(); var shoot=slot.GetComponent<TurretShoot>();
        if(shoot!=null)
        {
            var d=surface+Vector3.up*.1f-table.transform.InverseTransformPoint(slot.transform.position);
            float vertical=config.VerticalRange>0?config.VerticalRange:config.Range;
            return (d.x*d.x+d.z*d.z)/(config.Range*config.Range)+d.y*d.y/(vertical*vertical)<=1;
        }
        var beam=slot.GetComponent<TurretLazer>();
        if(beam!=null) return Chapter1Combat.BeamContains(surface,table.transform.InverseTransformPoint(beam.beacon_0.position),table.transform.InverseTransformPoint(beam.beacon_1.position),.6f);
        var roll=slot.GetComponent<TurretThrowStone>(); if(roll==null)return false;
        var start=table.transform.InverseTransformPoint(roll.transform.Find("ThrowPosition").position);var direction=table.transform.InverseTransformDirection(slot.transform.forward);direction.y=0;direction.Normalize();
        var box=roll.GetComponent<BoxCollider>();var end=table.transform.InverseTransformPoint(box.transform.TransformPoint(box.center+Vector3.forward*box.size.z*.5f));
        var delta=surface-start;float along=Vector3.Dot(delta,direction);float side=Mathf.Abs(Vector3.Dot(delta,Vector3.Cross(Vector3.up,direction)));
        return along>=0&&along<=Vector3.Dot(end-start,direction)&&side<=.42f&&Mathf.Abs(delta.y)<=3;
    }
    static Vector3 Sample(Vector3[] points,float distance)
    {
        for(int i=1;i<points.Length;i++) { float length=Vector3.Distance(points[i-1],points[i]);if(distance<=length)return Vector3.Lerp(points[i-1],points[i],distance/Mathf.Max(.000001f,length));distance-=length; }
        return points[points.Length-1];
    }
    public static string EnvironmentSignature(TabletopLevel table)
    {
        var rows=new List<string>();
        foreach(var renderer in table.GetComponentsInChildren<Renderer>(true))
        {
            if(renderer.GetComponentInParent<TowerSlotBinding>()!=null||renderer.GetComponentInParent<Canvas>()!=null||(!(renderer is MeshRenderer)&&!(renderer is SkinnedMeshRenderer)))continue;
            var mesh=renderer is SkinnedMeshRenderer skin?skin.sharedMesh:renderer.GetComponent<MeshFilter>()?.sharedMesh;
            rows.Add(PathOf(renderer.transform,table.transform)+"|"+(table.transform.worldToLocalMatrix*renderer.transform.localToWorldMatrix).ToString("F6")+"|"+AssetDatabase.GetAssetPath(mesh)+"|"+(mesh!=null?mesh.name:"")+"|"+string.Join(";",renderer.sharedMaterials.Select(AssetDatabase.GetAssetPath))+"|"+renderer.enabled);
        }
        rows.Sort(StringComparer.Ordinal);using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(string.Join("\n",rows)))).Replace("-","").ToLowerInvariant();
    }
    static string PathOf(Transform item,Transform root)=>item==root?"":PathOf(item.parent,root)+"/"+item.name;
    [Serializable] sealed class Report { public string scene,sceneGuid,definition,environmentSignature,roadGraph,coverageLimits;public Vector3 tableScale;public List<TowerRow> towers=new List<TowerRow>();public List<MechanismRow> mechanisms=new List<MechanismRow>();public List<StateRow> states=new List<StateRow>(); }
    [Serializable] sealed class TowerRow { public string id,path,name,kind,element,special,rollTrigger;public Vector3 position,forward,beamStart,beamEnd,rollMuzzle;public float range,verticalRange,cooldown,damage,radius; }
    [Serializable] sealed class MechanismRow { public int id;public string path;public bool rotate;public Vector3 position,alternatePosition;public Quaternion rotation,alternateRotation; }
    [Serializable] sealed class StateRow { public int mask;public string selection;public List<RoadRow> roads=new List<RoadRow>();public List<int> spawnPath=new List<int>();public bool spawnPathEndsAtExit; }
    [Serializable] sealed class RoadRow { public int index,mechanism,condition,condition2,selectedNext;public string name;public bool available,alternate,alternate2;public int[] next;public Vector3[] points;public float length;public List<CoverageRow> coverage=new List<CoverageRow>(); }
    [Serializable] sealed class CoverageRow { public string tower;public float geometricLength; }
}
