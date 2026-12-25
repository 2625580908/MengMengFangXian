using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace CuteDefense.LegacyRebuild
{
    [Serializable] public class LegacyMotion
    {
        public string source,kind; public int id; public Transform body;
        public Vector3 positionA,positionB; public Quaternion rotationA,rotationB;
        public Vector3 portalEntry,exitA,exitB; public Bounds triggerBounds; public bool alternate;
        public void Set(bool b){alternate=b;if(body){body.localPosition=b?positionB:positionA;body.localRotation=b?rotationB:rotationA;}}
    }
    [Serializable] public class LegacyTower
    {
        public string source,kind; public Transform model; public Vector3 position,forward,beamEnd;
        public float range;public Transform beamStartAnchor,beamEndAnchor;
    }
    [Serializable] public class LegacyStateResult
    {
        public int mask; public bool startFound,endFound,complete; public float startSnap,endSnap,length,covered,maximumGap;
        public Vector3[] path; public float[] towerContact;
    }
    public sealed class LegacyMap : MonoBehaviour
    {
        public string sourceScene; public float sourceScale=1,units=1; public Vector3 entry,finish;
        public Transform geometry; public Camera view; public Font font;
        public MeshFilter[] surfaces; public LegacyMotion[] motions; public LegacyTower[] towers;
        public TextAsset results; public int[] controls; public Bounds bounds;public int revision;
        public void SetMask(int mask){for(int i=0;i<controls.Length;i++)foreach(var m in motions.Where(m=>m.id==controls[i]))m.Set((mask&(1<<i))!=0);foreach(var beam in GetComponentsInChildren<LegacyBeamView>())beam.Sync();}
        public bool[] Coverage(Vector3 p)
        {
            var hit=new bool[towers.Length];
            for(int i=0;i<towers.Length;i++)
            {
                var t=towers[i];var origin=t.beamStartAnchor?t.beamStartAnchor.position:t.position;var end=t.beamEndAnchor?t.beamEndAnchor.position:t.beamEnd;var delta=p-origin;
                if(t.kind=="penguin"){var d=end-origin;var along=d.sqrMagnitude>0?Vector3.Dot(delta,d)/d.sqrMagnitude:-1;hit[i]=along>=0&&along<=1&&Vector3.Distance(p,origin+along*d)<.5f*units;}
                else if(t.kind=="chicken"){var d=t.forward;d.y=0;d.Normalize();var along=Vector3.Dot(delta,d);hit[i]=along>=0&&along<=8*units&&Mathf.Abs(Vector3.Cross(delta,d).y)<.6f*units&&delta.y<.4f*units&&delta.y> -4*units;}
                else hit[i]=delta.magnitude<=t.range;
            }
            return hit;
        }
    }
    // Navigation queries use an isolated agent type so loaded user scenes cannot leak into the result.
    public sealed class LegacyNavigation : IDisposable
    {
        readonly LegacyMap map; readonly NavMeshBuildSettings settings; readonly float navScale;
        NavMeshData data; NavMeshDataInstance instance; readonly List<NavMeshLinkInstance> links=new List<NavMeshLinkInstance>();
        public LegacyNavigation(LegacyMap map,bool sourceSettings=false)
        {
            this.map=map;navScale=map.units<.1f?1/map.units:1;float u=map.units*navScale;settings=NavMesh.CreateSettings();
            settings.agentRadius=.12f*u;settings.agentHeight=.65f*u;settings.agentClimb=.18f*u;settings.agentSlope=50;
            if(sourceSettings){settings.agentRadius=.1f*u;settings.agentHeight=.8f*u;settings.agentClimb=.75f*u;settings.agentSlope=60;}
            settings.overrideVoxelSize=true;settings.voxelSize=.035f*u;settings.minRegionArea=0;
        }
        public void Build()
        {
            Clear();Physics.SyncTransforms();var src=new List<NavMeshBuildSource>();
            foreach(var mf in map.surfaces.Where(m=>m&&m.gameObject.activeInHierarchy))src.Add(new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Mesh,sourceObject=mf.sharedMesh,transform=Matrix4x4.Scale(Vector3.one*navScale)*mf.transform.localToWorldMatrix,area=0});
            var bounds=map.bounds;bounds.Expand(30*map.units);bounds=new Bounds(bounds.center*navScale,bounds.size*navScale);
            data=NavMeshBuilder.BuildNavMeshData(settings,src,bounds,Vector3.zero,Quaternion.identity);
            if(!data)throw new Exception("Navigation bake returned no data");instance=NavMesh.AddNavMeshData(data);
            foreach(var m in map.motions.Where(m=>m.kind=="portal"))
            {
                NavMeshHit a,b;
                var entries=new List<Vector3>{m.portalEntry};
                if(m.triggerBounds.size.sqrMagnitude>0)foreach(var mf in map.surfaces){var deckBounds=mf.sharedMesh.bounds;var q=mf.transform.InverseTransformPoint(m.triggerBounds.center);q=new Vector3(Mathf.Clamp(q.x,deckBounds.min.x,deckBounds.max.x),0,Mathf.Clamp(q.z,deckBounds.min.z,deckBounds.max.z));var p=mf.transform.TransformPoint(q);if(m.triggerBounds.Contains(p+Vector3.up*.15f*map.units))entries.Add(p);}
                foreach(var entry in entries)if(Sample(entry,1.5f*map.units,out a)&&Sample(m.alternate?m.exitB:m.exitA,1.5f*map.units,out b))
                    links.Add(NavMesh.AddLink(new NavMeshLinkData{agentTypeID=settings.agentTypeID,startPosition=a.position*navScale,endPosition=b.position*navScale,width=.4f*map.units*navScale,bidirectional=false,costModifier= -1,area=2}));
            }
        }
        // Bake tiny MR geometry in tile units to avoid Unity's minimum voxel size.
        // Convert all queries back to world metres at this boundary.
        bool Sample(Vector3 p,float radius,out NavMeshHit h){bool found=NavMesh.SamplePosition(p*navScale,out h,radius*navScale,new NavMeshQueryFilter{agentTypeID=settings.agentTypeID,areaMask=NavMesh.AllAreas});h.position/=navScale;h.distance/=navScale;return found;}
        public Vector3 Closest(Vector3 p){NavMeshHit h;return Sample(p,1.5f*map.units,out h)?h.position:p;}
        public bool TryClosest(Vector3 p,float radius,out Vector3 point){NavMeshHit h;bool ok=Sample(p,radius,out h);point=h.position;return ok;}
        public bool Connected(Vector3 a,Vector3 b,out Vector3[] corners)
        {var path=new NavMeshPath();bool ok=NavMesh.CalculatePath(a*navScale,b*navScale,new NavMeshQueryFilter{agentTypeID=settings.agentTypeID,areaMask=NavMesh.AllAreas},path);corners=path.corners.Select(p=>p/navScale).ToArray();return ok&&path.status==NavMeshPathStatus.PathComplete;}
        bool IsTransfer(Vector3 from,Vector3 to)=>map.motions.Any(m=>m.kind=="portal"&&(Vector3.Distance(from,m.portalEntry)<1.7f*map.units||m.triggerBounds.Contains(from+Vector3.up*.15f*map.units))&&Vector3.Distance(to,m.alternate?m.exitB:m.exitA)<1.7f*map.units);
        public LegacyStateResult Query(int mask,Vector3? fromPosition=null)
        {
            Vector3 start=fromPosition??map.entry;NavMeshHit a,b;bool sa=Sample(start,1.5f*map.units,out a),sb=Sample(map.finish,1.5f*map.units,out b);
            var r=new LegacyStateResult{mask=mask,startFound=sa,endFound=sb,startSnap=sa?Vector3.Distance(map.entry,a.position)/map.units:-1,endSnap=sb?Vector3.Distance(map.finish,b.position)/map.units:-1,towerContact=new float[map.towers.Length],path=Array.Empty<Vector3>()};
            if(!sa||!sb)return r;
            var path=new NavMeshPath();NavMesh.CalculatePath(a.position*navScale,b.position*navScale,new NavMeshQueryFilter{agentTypeID=settings.agentTypeID,areaMask=NavMesh.AllAreas},path);
            r.complete=path.status==NavMeshPathStatus.PathComplete;
            // NavMesh corners omit collinear height changes. Sample the surface so the review
            // probe follows ramps and landings instead of interpolating through the air.
            var dense=new List<Vector3>();var corners=path.corners.Select(p=>p/navScale).ToArray();
            if(corners.Length>0)dense.Add(corners[0]);
            for(int i=1;i<corners.Length;i++)
            {
                var from=corners[i-1];var to=corners[i];int steps=IsTransfer(from,to)?1:Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(from,to)/(.1f*map.units)));
                for(int n=1;n<=steps;n++){var p=Vector3.Lerp(from,to,n/(float)steps);dense.Add(steps==1?p:Closest(p));}
            }
            r.path=dense.ToArray();float gap=0;
            for(int i=1;i<r.path.Length;i++)
            {
                var from=r.path[i-1];var to=r.path[i];
                bool portal=IsTransfer(from,to);
                if(portal)continue;
                float length=Vector3.Distance(from,to)/map.units;int count=Mathf.Max(1,Mathf.CeilToInt(length/.05f));float ds=length/count;r.length+=length;
                for(int n=0;n<count;n++){var hits=map.Coverage(Vector3.Lerp(from,to,(n+.5f)/count));for(int t=0;t<hits.Length;t++)if(hits[t])r.towerContact[t]+=ds;if(hits.Any(v=>v)){r.covered+=ds;r.maximumGap=Mathf.Max(r.maximumGap,gap);gap=0;}else gap+=ds;}
            }
            r.maximumGap=Mathf.Max(r.maximumGap,gap);return r;
        }
        void Clear(){foreach(var l in links)if(l.valid)l.Remove();links.Clear();if(instance.valid)instance.Remove();if(data){if(Application.isPlaying)UnityEngine.Object.Destroy(data);else UnityEngine.Object.DestroyImmediate(data);data=null;}}
        public void Dispose(){Clear();NavMesh.RemoveSettings(settings.agentTypeID);}
    }
}
