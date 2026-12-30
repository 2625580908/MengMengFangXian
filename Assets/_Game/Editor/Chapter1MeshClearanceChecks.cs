using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CuteDefense.Runtime;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Exact triangle-distance review of conservative pillar/tree warnings; no scene or asset changes.
public static class Chapter1MeshClearanceChecks
{
    [Serializable] class Issue { public int level, road; public string obstacle; public float gap, required; public Vector3 surface; }
    [Serializable] class Report
    {
        public string model = "Configured body-radius sphere above road surface; +0.05LU margin; terminal centers stop at length-radius-0.05. Triangle distances replace whole-renderer AABBs. Gameplay motion and device checks remain separate.";
        public List<Issue> issues = new List<Issue>(); public int testedSamples; public bool passed;
    }
    class Obstacle { public string path; public Vector3[] vertices; public int[] triangles; public Bounds bounds; }
    static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent)+"/"+t.name;
    public static void Run()
    {
        var report = new Report();
        for (int level=2;level<=5;level++)
        {
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/PlayableLevels/Chapter1_"+level+".unity");
            var table=Object.FindAnyObjectByType<TabletopLevel>();
            float radius=table.GetComponent<LevelContext>().definition.waves.rounds.SelectMany(x=>x.groups).Max(x=>x.enemy.Resolve().bodyRadius);
            var obstacles=new List<Obstacle>();
            foreach(var renderer in table.GetComponentsInChildren<MeshRenderer>(true))
            {
                if(!renderer.enabled || !renderer.gameObject.activeInHierarchy || !(renderer.name=="Slender shaft" || renderer.name=="Capital" || renderer.name=="Seat" || renderer.name=="Pier" || renderer.name=="Original purple gold ring" || renderer.name.StartsWith("ForestTree"))) continue;
                var mesh=renderer.GetComponent<MeshFilter>()?.sharedMesh; if(mesh==null) continue;
                var vertices=mesh.vertices.Select(v=>table.transform.InverseTransformPoint(renderer.transform.TransformPoint(v))).ToArray();
                if(vertices.Length==0) continue;
                var bounds=new Bounds(vertices[0],Vector3.zero); foreach(var v in vertices) bounds.Encapsulate(v);
                obstacles.Add(new Obstacle { path=PathOf(renderer.transform),vertices=vertices,triangles=mesh.triangles,bounds=bounds });
            }
            var graph=table.Graph;
            for(int index=0;index<graph.roads.Length;index++)
            {
                var points=graph.roads[index].points.Select(x=>table.transform.InverseTransformPoint(x.World)).ToArray();
                float length=0; for(int n=1;n<points.Length;n++) length+=Vector3.Distance(points[n-1],points[n]);
                float limit=graph.roads[index].next.Length==0?Mathf.Max(0,length-radius-.05f):length;
                var minimum=new Dictionary<Obstacle,Issue>();
                for(float distance=0;distance<=limit+.0001f;distance+=.04f)
                {
                    var surface=Sample(points,Mathf.Min(distance,limit));
                    var center=surface+Vector3.up*radius; float required=radius+.05f; report.testedSamples++;
                    foreach(var obstacle in obstacles)
                    {
                        if(obstacle.bounds.max.y<=surface.y+.02f || obstacle.bounds.SqrDistance(center)>required*required) continue;
                        float squared=float.PositiveInfinity;
                        for(int i=0;i<obstacle.triangles.Length;i+=3)
                        {
                            var p=Closest(center,obstacle.vertices[obstacle.triangles[i]],obstacle.vertices[obstacle.triangles[i+1]],obstacle.vertices[obstacle.triangles[i+2]]);
                            squared=Mathf.Min(squared,(center-p).sqrMagnitude);
                        }
                        float gap=Mathf.Sqrt(squared);
                        if(gap<required-.001f && (!minimum.TryGetValue(obstacle,out var old) || gap<old.gap)) minimum[obstacle]=new Issue {level=level,road=index,obstacle=obstacle.path,gap=gap,required=required,surface=surface};
                    }
                }
                report.issues.AddRange(minimum.Values);
            }
        }
        report.passed=report.issues.Count==0;
        string folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../SetupEvidence/chapter1-remaining-scenes-20261022"));
        Directory.CreateDirectory(folder); File.WriteAllText(Path.Combine(folder,"mesh-clearance.json"),JsonUtility.ToJson(report,true));
        Debug.Log("CH1_MESH_CLEARANCE "+(report.passed?"PASS":"NEEDS_REVIEW")+" issues="+report.issues.Count+" samples="+report.testedSamples);
        if (!report.passed) throw new InvalidOperationException("Road body envelope intersects original scenery; inspect mesh-clearance.json");
    }
    static Vector3 Sample(Vector3[] points,float distance)
    {
        for(int i=1;i<points.Length;i++)
        {
            float length=Vector3.Distance(points[i-1],points[i]);
            if(distance<=length) return Vector3.Lerp(points[i-1],points[i],length>0?distance/length:1);
            distance-=length;
        }
        return points[points.Length-1];
    }
    static Vector3 Closest(Vector3 p,Vector3 a,Vector3 b,Vector3 c)
    {
        var ab=b-a; var ac=c-a; var ap=p-a; float d1=Vector3.Dot(ab,ap),d2=Vector3.Dot(ac,ap);
        if(d1<=0&&d2<=0) return a;
        var bp=p-b; float d3=Vector3.Dot(ab,bp),d4=Vector3.Dot(ac,bp); if(d3>=0&&d4<=d3) return b;
        float vc=d1*d4-d3*d2; if(vc<=0&&d1>=0&&d3<=0) return a+ab*(d1/(d1-d3));
        var cp=p-c; float d5=Vector3.Dot(ab,cp),d6=Vector3.Dot(ac,cp); if(d6>=0&&d5<=d6) return c;
        float vb=d5*d2-d1*d6; if(vb<=0&&d2>=0&&d6<=0) return a+ac*(d2/(d2-d6));
        float va=d3*d6-d5*d4; if(va<=0&&(d4-d3)>=0&&(d5-d6)>=0) return b+(c-b)*((d4-d3)/((d4-d3)+(d5-d6)));
        float sum=va+vb+vc; if(Mathf.Abs(sum)<1e-12f) return a;
        return a+ab*(vb/sum)+ac*(vc/sum);
    }
}
