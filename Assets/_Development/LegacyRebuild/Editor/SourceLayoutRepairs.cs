using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace CuteDefense.LegacyRebuild.Editor
{
    public static partial class SourceLayoutBuilder
    {
        static void PruneRedundantSeams()
        {
            var required=new Dictionary<int,Vector3[]>();
            using(var nav=new LegacyNavigation(map))for(int mask=0;mask<(1<<map.controls.Length);mask++)
            {
                map.SetMask(mask);nav.Build();var state=nav.Query(mask);if(state.complete)required.Add(mask,state.path);
            }
            map.SetMask(0);
            if(required.Count==0)return;
            int removed=0;
            foreach(var go in repairModules.Where(g=>g).OrderByDescending(g=>g.GetComponentInChildren<Renderer>().bounds.size.magnitude).ToArray())
            {
                var bounds=go.GetComponentInChildren<Renderer>().bounds;bounds.Expand(.8f);
                var affected=required.Where(state=>state.Value.Any(bounds.Contains)).Select(state=>state.Key).ToArray();
                go.SetActive(false);bool safe=true;
                using(var nav=new LegacyNavigation(map))foreach(int mask in affected)
                {
                    map.SetMask(mask);nav.Build();var state=nav.Query(mask);
                    if(state.complete){required[mask]=state.path;continue;}
                    safe=false;break;
                }
                map.SetMask(0);
                if(!safe){go.SetActive(true);continue;}
                surfaces.RemoveAll(m=>m&&m.transform.IsChildOf(go.transform));
                UnityEngine.Object.DestroyImmediate(go);map.surfaces=surfaces.ToArray();removed++;
            }
            changes.Add(new{reason="Removed redundant catalog seam modules while preserving every previously complete control state",removed,retained=repairModules.Count-removed,completeStates=required.Count});
        }
        static void RepairTowerContact()
        {
            var paths=new List<LegacyStateResult>();using(var nav=new LegacyNavigation(map))for(int mask=0;mask<(1<<map.controls.Length);mask++){map.SetMask(mask);nav.Build();var q=nav.Query(mask);if(q.complete)paths.Add(q);}map.SetMask(0);
            if(paths.Count==0)return;
            var fixedRoads=segments.Where(s=>!s.moving).ToArray();
            float cost(Vector3 p)
            {
                return fixedRoads.Min(s=>
                {
                    var q=OnSegment(p,s);float horizontal=Vector2.Distance(new Vector2(p.x,p.z),new Vector2(q.x,q.z));
                    return Mathf.Pow(horizontal-2f,2)+1.5f*Mathf.Pow(p.y-q.y-1f,2);
                });
            }
            var staged=towers.Select((t,i)=>new{t,i}).Where(x=>fixedRoads.Min(s=>Vector3.Distance(x.t.position,OnSegment(x.t.position,s)))>6f).Select(x=>x.i).ToArray();
            if(staged.Length>=3)
            {
                float score(Vector3 delta)=>staged.Average(i=>cost(towers[i].position+delta));
                float baseline=score(Vector3.zero),best=baseline;Vector3 shift=Vector3.zero;
                foreach(var s in fixedRoads)foreach(float f in new[]{0f,.25f,.5f,.75f,1f})foreach(int i in staged)
                {
                    var q=Vector3.Lerp(s.a,s.b,f);var direction=Vector3.ProjectOnPlane(s.b-s.a,Vector3.up).normalized;
                    var side=Vector3.Cross(Vector3.up,direction);
                    foreach(float sign in new[]{-1f,1f})
                    {
                        var delta=q+side*(2f*sign)+Vector3.up-towers[i].position;float value=score(delta);
                        if(value<best){best=value;shift=delta;}
                    }
                }
                if(best<baseline*.6f)
                {
                    foreach(int i in staged)MoveTower(towers[i],shift);
                    changes.Add(new{reason="Staged animal tower group aligned to the source road layout without changing relative tower positions",count=staged.Length,translation=shift,scoreBefore=baseline,scoreAfter=best});
                }
            }
            bool contact(int i)=>paths.Any(q=>q.path.Any(p=>map.Coverage(p)[i]));
            var slots=paths.SelectMany(q=>q.path.Select((p,i)=>new{q.path,p,i}).Where(x=>x.i%15==0&&x.i>0&&x.i<x.path.Length-1).Select(x=>new{point=x.p,tangent=x.path[x.i+1]-x.path[x.i-1]})).Where(x=>x.tangent.magnitude<2f).GroupBy(x=>new Vector3Int(Mathf.RoundToInt(x.point.x*2),Mathf.RoundToInt(x.point.y*2),Mathf.RoundToInt(x.point.z*2))).Select(g=>g.First()).ToArray();
            for(int i=0;i<towers.Count;i++)
            {
                var t=towers[i];var before=t.position;var beforeEnd=t.beamEnd;bool wasStaged=staged.Contains(i);
                if(contact(i)&&!wasStaged)continue;
                float best=float.MaxValue;Vector3 target=default,placed=default,axis=default;
                foreach(var slot in slots)
                {
                    var tangent=Vector3.ProjectOnPlane(slot.tangent,Vector3.up).normalized;if(tangent.sqrMagnitude<.1f)continue;
                    var side=Vector3.Cross(Vector3.up,tangent);if(Vector3.Dot(t.position-slot.point,side)<0)side=-side;
                    var pos=slot.point+side*(t.kind=="penguin"?2.4f:1.7f)+Vector3.up*(t.kind=="chicken"?1.5f:t.kind=="penguin"?.3f:.8f);
                    float move=Vector3.Distance(t.position,pos);if(!wasStaged&&(move>5f||Mathf.Abs(pos.y-t.position.y)>2.5f))continue;
                    float crowd=towers.Where((other,j)=>j!=i).Sum(other=>Mathf.Max(0,3.2f-Vector2.Distance(new Vector2(pos.x,pos.z),new Vector2(other.position.x,other.position.z)))*12f);
                    float value=move+crowd;if(value<best){best=value;target=slot.point;placed=pos;axis=side;}
                }
                if(best==float.MaxValue){changes.Add(new{source=t.source,reason="Tower retained at source position; no safe same-tier defense slot found",position=t.position});continue;}
                if(t.kind=="penguin")
                {
                    MoveTower(t,placed-t.position);
                    var end=target-axis*2.4f+Vector3.up*.3f;var delta=end-t.beamEnd;t.beamEnd=end;
                    if(t.beamEndAnchor){t.beamEndAnchor.position+=delta;foreach(var m in motions.Where(m=>m.body==t.beamEndAnchor)){m.positionA+=delta;m.positionB+=delta;}}
                }
                else
                {
                    MoveTower(t,placed-t.position);t.forward=Vector3.ProjectOnPlane(target-placed,Vector3.up).normalized;t.model.rotation=Quaternion.LookRotation(t.forward);
                }
                changes.Add(new{source=t.source,reason="Tower assigned to a reachable defense section with spacing and tier checks",before,after=t.position,beforeEnd,afterEnd=t.beamEnd});
            }
            map.SetMask(0);
        }
        static void MoveTower(LegacyTower t,Vector3 delta)
        {
            t.position+=delta;t.beamEnd+=delta;t.model.position+=delta;
            if(t.beamStartAnchor)t.beamStartAnchor.position+=delta;
            if(t.beamEndAnchor){t.beamEndAnchor.position+=delta;foreach(var m in motions.Where(m=>m.body==t.beamEndAnchor)){m.positionA+=delta;m.positionB+=delta;}}
        }
        static void RepairDisconnectedInterfaces()
        {
            using(var nav=new LegacyNavigation(map))for(int pass=0;pass<12;pass++)
            {
                bool complete=false;float best=float.MaxValue;Vector3 bestA=default,bestB=default;string bestSource=null;int bestMask=0;
                for(int mask=0;mask<(1<<map.controls.Length);mask++)
                {
                    map.SetMask(mask);nav.Build();var route=nav.Query(mask);if(route.complete){complete=true;break;}if(!route.startFound||route.path.Length==0)continue;
                    var reached=new List<Vector3>();var other=new List<Tuple<Vector3,string>>();
                    foreach(var mf in surfaces)
                    {
                        var b=mf.GetComponent<Renderer>().bounds;var collider=mf.GetComponent<MeshCollider>();
                        foreach(float t in new[]{.04f,.25f,.5f,.75f,.96f})
                        {
                            var p=b.center;if(b.size.x>b.size.z)p.x=Mathf.Lerp(b.min.x,b.max.x,t);else p.z=Mathf.Lerp(b.min.z,b.max.z,t);
                            if(!collider.Raycast(new Ray(new Vector3(p.x,b.max.y+1,p.z),Vector3.down),out var hit,b.size.y+2))continue;
                            if(!nav.TryClosest(hit.point,.18f,out p))continue;
                            if(nav.Connected(route.path[0],p,out _))reached.Add(p);else other.Add(Tuple.Create(p,mf.transform.parent.name));
                        }
                    }
                    foreach(var a in reached)foreach(var item in other)
                    {
                        var b=item.Item1;var delta=b-a;float flat=new Vector2(delta.x,delta.z).magnitude,dy=Mathf.Abs(delta.y);
                        if(flat<.2f||flat>2f||dy>1.1f||dy/flat>.9f)continue;
                        float cost=delta.magnitude;if(cost<best){best=cost;bestA=a;bestB=b;bestSource=item.Item2;bestMask=mask;}
                    }
                }
                if(complete||best==float.MaxValue)break;
                var d=bestB-bestA;d.y=0;d.Normalize();Road(bestA-d*.2f,bestB+d*.2f,1.25f,"Verified local interface "+pass,true);
                changes.Add(new{reason="Navigation-confirmed local disconnected interface; short catalog connector",from=bestA,to=bestB,target=bestSource,witnessMask=bestMask,length=best});map.surfaces=surfaces.ToArray();Bounds();
            }
            map.SetMask(0);
        }
        static Vector3 OnSegment(Vector3 p,Segment s){var d=s.b-s.a;return s.a+d*Mathf.Clamp01(Vector3.Dot(p-s.a,d)/d.sqrMagnitude);}
        static void RepairSeams()
        {
            var fixedRoads=segments.Where(x=>!x.moving).ToArray();var pairs=new HashSet<string>();
            Action<Vector3,Segment,string> join=(p,from,context)=>
            {
                foreach(var target in fixedRoads.Where(s=>s!=from))
                {
                    var horizontal=target.b-target.a;horizontal.y=0;float along=horizontal.sqrMagnitude>.001f?Mathf.Clamp01(Vector3.Dot(p-target.a,horizontal)/horizontal.sqrMagnitude):0;
                    var q=Vector3.Lerp(target.a,target.b,along);var d=q-p;float flat=new Vector2(d.x,d.z).magnitude;
                    if(flat>1.05f||Mathf.Abs(d.y)>.45f||d.magnitude<.04f)continue;
                    string key=context+"|"+target.source+"|"+p.ToString("F1");if(!pairs.Add(key))continue;
                    var dir=flat>.1f?new Vector3(d.x,0,d.z).normalized:Vector3.ProjectOnPlane(from.b-from.a,Vector3.up).normalized;
                    float pad=Mathf.Max(.15f,(Mathf.Abs(d.y)*1.5f-flat)*.5f);
                    var a=p-dir*pad;var b=q+dir*pad;
                    Road(a,b,Mathf.Min(1.25f,Mathf.Max(.9f,Mathf.Min(from.width,target.width))),context,true);
                    changes.Add(new{source=context,target=target.source,reason="Local source interface gap/step repaired with catalog road insert",from=p,to=q,span=Vector3.Distance(a,b)});
                }
            };
            foreach(var s in fixedRoads){join(s.a,s,s.source);join(s.b,s,s.source);}
            foreach(var s in segments.Where(s=>s.moving))
            {
                var motion=motions.FirstOrDefault(m=>s.source.StartsWith(m.source+"/"));if(motion==null)continue;
                join(s.a,s,s.source+" A");join(s.b,s,s.source+" A");
                var a=motion.positionB+motion.rotationB*(s.a-motion.positionA);var b=motion.positionB+motion.rotationB*(s.b-motion.positionA);
                join(a,s,s.source+" B");join(b,s,s.source+" B");
            }
        }
    }
}
