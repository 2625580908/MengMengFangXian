using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using CuteDefense.LegacyRebuild;

namespace CuteDefense.CampaignArt.Editor
{
    public static class CampaignArtClearance
    {
        sealed class Solid { public string name; public MeshFilter filter; public Vector3[] vertices; public int[] triangles; public Bounds bounds; }
        static string Path(Transform t,Transform root) { string s=t.name;while(t.parent&&t.parent!=root){t=t.parent;s=t.name+"/"+s;}return s; }
        static Solid Read(MeshFilter f,Transform root)
        {
            var matrix=root.worldToLocalMatrix*f.transform.localToWorldMatrix;
            var v=f.sharedMesh.vertices.Select(matrix.MultiplyPoint3x4).ToArray();var b=new Bounds(v[0],Vector3.zero);foreach(var p in v)b.Encapsulate(p);
            return new Solid{name=Path(f.transform,root),filter=f,vertices=v,triangles=f.sharedMesh.triangles,bounds=b};
        }
        static bool Axis(Vector3 a,Vector3 b,Vector3 c,Vector3 half,Vector3 axis)
        {if(axis.sqrMagnitude<1e-10f)return true;float x=Vector3.Dot(a,axis),y=Vector3.Dot(b,axis),z=Vector3.Dot(c,axis),r=Vector3.Dot(half,new Vector3(Mathf.Abs(axis.x),Mathf.Abs(axis.y),Mathf.Abs(axis.z)));return Mathf.Min(x,y,z)<=r&&Mathf.Max(x,y,z)>=-r;}
        static bool TriangleBox(Vector3 a,Vector3 b,Vector3 c,Vector3 half)
        {
            var axes=new[]{Vector3.right,Vector3.up,Vector3.forward};
            foreach(var axis in axes)if(!Axis(a,b,c,half,axis))return false;
            if(!Axis(a,b,c,half,Vector3.Cross(b-a,c-a)))return false;
            foreach(var edge in new[]{b-a,c-b,a-c})foreach(var axis in axes)if(!Axis(a,b,c,half,Vector3.Cross(edge,axis)))return false;
            return true;
        }
        static bool Hits(Solid s,Vector3 center,Quaternion rotation,Vector3 half)
        {
            var world=new Bounds(center,Vector3.zero);foreach(float x in new[]{-1f,1f})foreach(float y in new[]{-1f,1f})foreach(float z in new[]{-1f,1f})world.Encapsulate(center+rotation*Vector3.Scale(half,new Vector3(x,y,z)));
            if(!world.Intersects(s.bounds))return false;
            var inv=Quaternion.Inverse(rotation);
            for(int i=0;i<s.triangles.Length;i+=3)if(TriangleBox(inv*(s.vertices[s.triangles[i]]-center),inv*(s.vertices[s.triangles[i+1]]-center),inv*(s.vertices[s.triangles[i+2]]-center),half))return true;
            return false;
        }
        public static object Check(LegacyMap map)
        {
            var root=map.transform;var active=map.motions.Where(m=>m.body&&m.kind!="portal").ToArray();
            var all=map.GetComponentsInChildren<MeshFilter>().Where(f=>f.sharedMesh&&f.GetComponent<Renderer>()&&f.GetComponent<Renderer>().enabled).ToArray();
            var fixedSolids=all.Where(f=>!active.Any(m=>f.transform.IsChildOf(m.body))).Select(f=>Read(f,root)).ToArray();
            var contacts=new Dictionary<string,object>();var skipped=new HashSet<string>();int poses=0,boxes=0;
            try
            {
                foreach(var motion in active)
                {
                    var decks=map.surfaces.Where(f=>f.transform.IsChildOf(motion.body)).ToArray();
                    for(int otherState=0;otherState<2;otherState++)
                    {
                        foreach(var other in active)other.Set(otherState==1);
                        var otherSolids=all.Where(f=>active.Any(m=>m!=motion&&f.transform.IsChildOf(m.body))).Select(f=>Read(f,root)).ToArray();
                        for(int sample=0;sample<=90;sample++)
                        {
                            float t=sample/90f;motion.body.localPosition=Vector3.Lerp(motion.positionA,motion.positionB,t);motion.body.localRotation=Quaternion.Slerp(motion.rotationA,motion.rotationB,t);poses++;
                            foreach(var deck in decks)
                            {
                                var matrix=root.worldToLocalMatrix*deck.transform.localToWorldMatrix;var mesh=deck.sharedMesh;
                                var top=mesh.vertices.Where((p,i)=>mesh.normals[i].y>.5f).Select(matrix.MultiplyPoint3x4).Distinct().ToArray();
                                if(top.Length!=4){skipped.Add(Path(deck.transform,root));continue;}
                                var midpoint=top.Aggregate(Vector3.zero,(sum,p)=>sum+p)/4;var v=top.OrderBy(p=>Mathf.Atan2(p.z-midpoint.z,p.x-midpoint.x)).ToArray();
                                // Winding may be reversed by Shape.Quad; identify the width edge by length.
                                for(int q=0;q+3<v.Length;q+=4)
                                {
                                    bool shortAB=Vector3.Distance(v[q],v[q+1])<Vector3.Distance(v[q],v[q+3]);
                                    var a=(v[q]+v[q+(shortAB?1:3)])*.5f;var b=(v[q+2]+v[q+(shortAB?3:1)])*.5f;float length=Vector3.Distance(a,b),width=Vector3.Distance(v[q],v[q+(shortAB?1:3)]);
                                    int slices=Mathf.Max(1,Mathf.CeilToInt(length/.2f));
                                    for(int slice=0;slice<slices;slice++)
                                    {
                                    // Thin horizontal slices model the deck's vertical extrusion without
                                    // falsely extending a sloped OBB through the docking faces.
                                    float depth=deck.name.Contains("Rotor bridge")?.1f:deck.name.StartsWith("Source deck")?.22f:.28f;
                                    var flat=b-a;flat.y=0;var rot=Quaternion.LookRotation(flat,Vector3.up);var center=Vector3.Lerp(a,b,(slice+.5f)/slices)+Vector3.down*depth/2;var half=new Vector3(Mathf.Max(.01f,width/2-.04f),depth/2-.015f,Mathf.Max(.005f,flat.magnitude/slices/2-.002f));boxes++;
                                    foreach(var solid in fixedSolids.Concat(otherSolids))
                                    {
                                        // Functional bearings intentionally touch the underside; report exclusions explicitly.
                                        if(solid.name.Contains("Rotation bearing")||solid.name.Contains("Rotor axle")||solid.name.Contains("Pivot docking shoe"))continue;
                                        if(!Hits(solid,center,rot,half))continue;
                                        string id=motion.source+" -> "+solid.name;
                                        if(!contacts.ContainsKey(id))contacts.Add(id,new{motion=motion.source,obstacle=solid.name,firstFraction=t,otherState});
                                    }
                                    }
                                }
                            }
                        }
                    }
                }
            }
            finally{map.SetMask(0);}
            return new{method="Triangle vs thin deck-volume slice SAT; 91 poses per mechanism with other mechanisms at A and B",poses,boxes,covered=skipped.Count==0&&(active.Length==0||boxes>0),skippedMeshes=skipped.ToArray(),penetratingPairs=contacts.Count,contacts=contacts.Values.ToArray(),toleranceTiles=.04f,excluded="Functional rotation bearing, rotor axle and recessed pivot docking shoe",limits="Sampled deck skin and fascia only; not continuous swept-volume proof, arbitrary simultaneous motion, carriage clearance or passenger headroom certification"};
        }
    }
}
