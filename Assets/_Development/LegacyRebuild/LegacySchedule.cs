using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
namespace CuteDefense.LegacyRebuild
{
    [Serializable] public sealed class LegacyScheduleResult
    {
        public bool reachable;public int initialMask,visited,changes;public string limitation="Single carried probe; safe waiting allowed; does not prove multi-enemy timing or combat balance";
        public LegacyScheduleStep[] steps=Array.Empty<LegacyScheduleStep>();
    }
    [Serializable] public sealed class LegacyScheduleStep
    {public int mask,control=-1;public Vector3[] path;public int carrier=-1;public Vector3 localPoint;}
    public static class LegacySchedule
    {
        sealed class Site {public Transform carrier;public int motion=-1;public Vector3 p;public Vector3 World=>carrier?carrier.TransformPoint(p):p;}
        public static LegacyScheduleResult Find(LegacyMap map,bool sourceSettings=false)
        {
            var sites=new List<Site>{new Site{p=map.entry},new Site{p=map.finish}};
            foreach(var mf in map.surfaces)
            {
                int index=Array.FindIndex(map.motions,m=>m.kind!="portal"&&mf.transform.IsChildOf(m.body));var carrier=index>=0?map.motions[index].body:null;
                var b=mf.GetComponent<Renderer>().bounds;foreach(float fraction in carrier?new[]{.12f,.5f,.88f}:new[]{.5f})
                {
                    var p=b.center;if(b.size.x>b.size.z)p.x=Mathf.Lerp(b.min.x,b.max.x,fraction);else p.z=Mathf.Lerp(b.min.z,b.max.z,fraction);
                    var collider=mf.GetComponent<MeshCollider>();if(collider&&collider.Raycast(new Ray(new Vector3(p.x,b.max.y+1,p.z),Vector3.down),out var hit,b.size.y+2))p=hit.point;else p.y=b.max.y;
                    sites.Add(new Site{carrier=carrier,motion=index,p=carrier?carrier.InverseTransformPoint(p):p});
                }
            }
            // Beam-only controls do not alter walkability; their original IDs remain in the map/viewer.
            int[] bits=map.controls.Select((id,i)=>new{id,i}).Where(x=>map.motions.Any(m=>m.id==x.id&&m.kind!="beam-endpoint")).Select(x=>x.i).ToArray();
            int states=1<<bits.Length,n=sites.Count;var masks=new int[states];var positions=new Vector3[states][];var valid=new bool[states][];var edges=new List<int>[states*n];
            using(var nav=new LegacyNavigation(map,sourceSettings))
            {
                for(int s=0;s<states;s++)
                {
                    int mask=0;for(int b=0;b<bits.Length;b++)if((s&(1<<b))!=0)mask|=1<<bits[b];masks[s]=mask;map.SetMask(mask);nav.Build();
                    positions[s]=new Vector3[n];valid[s]=new bool[n];
                    for(int i=0;i<n;i++){edges[s*n+i]=new List<int>();valid[s][i]=nav.TryClosest(sites[i].World,.22f*map.units,out positions[s][i]);}
                    for(int i=0;i<n;i++)if(valid[s][i])for(int j=0;j<n;j++)if(i!=j&&valid[s][j]&&nav.Connected(positions[s][i],positions[s][j],out _))edges[s*n+i].Add(s*n+j);
                }
                for(int s=0;s<states;s++)for(int bit=0;bit<bits.Length;bit++)
                {int other=s^(1<<bit);for(int i=0;i<n;i++)if(valid[s][i]&&valid[other][i])edges[s*n+i].Add(other*n+i);}
                var predecessor=Enumerable.Repeat(-2,states*n).ToArray();var queue=new Queue<int>();
                // The player can set the initial mechanism configuration before spawning.
                for(int s=0;s<states;s++)if(valid[s][0]){predecessor[s*n]=-1;queue.Enqueue(s*n);}
                int goal=-1,visited=0;while(queue.Count>0){var u=queue.Dequeue();visited++;if(u%n==1){goal=u;break;}foreach(var v in edges[u])if(predecessor[v]==-2){predecessor[v]=u;queue.Enqueue(v);}}
                var result=new LegacyScheduleResult{reachable=goal>=0,visited=visited};
                if(goal>=0)
                {
                    var nodes=new List<int>();for(int u=goal;u>=0;u=predecessor[u])nodes.Add(u);nodes.Reverse();result.initialMask=masks[nodes[0]/n];var steps=new List<LegacyScheduleStep>();
                    for(int k=1;k<nodes.Count;k++)
                    {int a=nodes[k-1],b=nodes[k],sa=a/n,sb=b/n;
                        if(sa==sb){map.SetMask(masks[sa]);nav.Build();nav.Connected(positions[sa][a%n],positions[sb][b%n],out var path);steps.Add(new LegacyScheduleStep{mask=masks[sa],path=path});}
                        else{int xor=masks[sa]^masks[sb];int bit=0;while((xor&(1<<bit))==0)bit++;var site=sites[a%n];steps.Add(new LegacyScheduleStep{mask=masks[sb],control=map.controls[bit],path=new[]{positions[sa][a%n],positions[sb][b%n]},carrier=site.motion,localPoint=site.p});result.changes++;}
                    }result.steps=steps.ToArray();
                }
                map.SetMask(0);return result;
            }
        }
    }
}
