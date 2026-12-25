using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
namespace CuteDefense.LegacyRebuild.Editor
{
    public static partial class SourceLayoutBuilder
    {
        static void Road(Vector3 a,Vector3 b,float width,string source,bool repair=false)
        {
            float run=Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z));if(run<.03f)return;
            bool slope=Mathf.Abs(a.y-b.y)>.015f;if(slope&&a.y>b.y){var tmp=a;a=b;b=tmp;}
            int count=Mathf.Max(1,Mathf.CeilToInt(run/4));
            for(int i=0;i<count;i++)
            {
                var p=Vector3.Lerp(a,b,i/(float)count);var q=Vector3.Lerp(a,b,(i+1f)/count);var d=q-p;d.y=0;float len=d.magnitude;
                string key=slope?"Ramp_Run4_Rise1":len<=1?"Straight_1":len<=2?"Straight_2":"Straight_4";float baseLength=key=="Straight_1"?1:key=="Straight_2"?2:4;
                var go=Module("Roads",key,roadRoot);go.name=(repair?"接缝修正 • ":"原路段 • ")+source.Split('/').Last()+" • "+i;
                if(repair)repairModules.Add(go);
                go.transform.SetPositionAndRotation(p,Quaternion.LookRotation(d));go.transform.localScale=new Vector3(width/1.25f,slope?q.y-p.y:1,len/baseLength);Surface(go.transform.Find("Visual_REPLACE_HERE").GetComponent<MeshFilter>());
                var detail=go.transform.Find("Visual_REPLACE_HERE/Readability details");if(detail)foreach(var r in detail.GetComponentsInChildren<Renderer>())if(Mathf.Abs(r.transform.localPosition.x)<.5f)r.enabled=false;
            }
            records.Add(new{source,kind=repair?"seam":"road",from=a,to=b,width,module=slope?"Ramp_Run4_Rise1":"Straight",sourceEndpointError=0});
        }
        static void BakeVariant(GameObject go,Func<Vector3,Vector3> fit,Transform body,Vector3 pivot)
        {
            // Bake dimensions into new meshes; preserve every catalog visual part, unit hierarchy scale.
            var filters=go.GetComponentsInChildren<MeshFilter>(true);var points=filters.Select(m=>m.sharedMesh.vertices.Select(v=>fit(m.transform.TransformPoint(v))).ToArray()).ToArray();
            var moving=filters.Select(m=>m.transform.IsChildOf(body)).ToArray();
            var layout=go.transform.Find("Layout_DO_NOT_REPLACE");
            var anchors=layout?layout.GetComponentsInChildren<Transform>().Where(t=>t!=layout&&t.childCount==0).ToArray():Array.Empty<Transform>();
            var anchorPoints=anchors.Select(t=>fit(t.position)).ToArray();
            foreach(var t in go.GetComponentsInChildren<Transform>(true)){t.localPosition=Vector3.zero;t.localRotation=Quaternion.identity;t.localScale=Vector3.one;}
            body.localPosition=pivot;
            for(int i=0;i<anchors.Length;i++)anchors[i].position=anchorPoints[i];
            for(int i=0;i<filters.Length;i++)
            {
                var f=filters[i];var mesh=UnityEngine.Object.Instantiate(f.sharedMesh);mesh.name="mesh_"+assetIndex;
                mesh.vertices=points[i].Select(p=>moving[i]?p-pivot:p).ToArray();mesh.RecalculateBounds();mesh.RecalculateNormals();
                string path=Generated+"/"+level+"/mesh_"+(assetIndex++)+".asset";
                var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(existing){EditorUtility.CopySerialized(mesh,existing);UnityEngine.Object.DestroyImmediate(mesh);mesh=existing;EditorUtility.SetDirty(existing);}else AssetDatabase.CreateAsset(mesh,path);
                f.sharedMesh=mesh;var collider=f.GetComponent<MeshCollider>();if(collider)collider.sharedMesh=mesh;
            }
        }
        static void Mechanism(Component c)
        {
            var deck=c.GetComponentsInChildren<MeshFilter>(false).Where(Deck).OrderByDescending(m=>ReadDeck(m).width*Vector3.Distance(ReadDeck(m).a,ReadDeck(m).b)).FirstOrDefault();
            if(!deck){changes.Add(new{source=PathOf(c.transform),reason="No active walkable deck; source control omitted"});return;}
            var seg=ReadDeck(deck,true);if(seg.width<1.05f){changes.Add(new{source=seg.source,reason="Moving deck widened to catalog usable width",before=seg.width,after=1.25f});seg.width=1.25f;}segments.Add(seg);var st=c.transform;bool rotate=Flag(c,"isRotate")||Flag(c,"rotate");
            Vector3 alt=Field(c,"altTrans") is Vector3 ap?ap:Field(c,"alternatePosition") is Vector3 bp?bp:st.localPosition;
            var aRot=frame?Quaternion.Inverse(frame.rotation)*st.rotation:st.rotation;
            var bRot=rotate?(frame?Quaternion.Inverse(frame.rotation):Quaternion.identity)*Quaternion.Euler(alt):aRot;
            if(rotate&&Field(c,"alternateRotation") is Quaternion br)bRot=(frame?Quaternion.Inverse(frame.rotation):Quaternion.identity)*(st.parent?st.parent.rotation:Quaternion.identity)*br;
            var pivot=P(st.position);var delta=rotate?Vector3.zero:P(st.parent?st.parent.TransformPoint(alt):alt)-pivot;float angle=Quaternion.Angle(aRot,bRot);
            string key=rotate?(angle>135?"M02":"M01"):"M03";
            if(!rotate&&delta.magnitude<.05f){changes.Add(new{source=PathOf(st),reason="Zero-travel mover retained as fixed source deck"});Road(seg.a,seg.b,seg.width,seg.source);return;}
            // Stale copied target far outside the local neighborhood: preserve direction but bound to nearest parallel source lane.
            if(!rotate&&delta.magnitude>20)
            {
                var along=(seg.b-seg.a).normalized;var lateral=Vector3.Cross(Vector3.up,along).normalized;
                var center=(seg.a+seg.b)*.5f;
                var candidate=segments.Where(s=>!s.moving&&Mathf.Abs(Vector3.Dot((s.b-s.a).normalized,along))>.8f).Select(s=>(s.a+s.b)*.5f-center).Where(d=>Mathf.Abs(Vector3.Dot(d,lateral))>1.4f&&Mathf.Abs(d.y)<3).OrderBy(d=>Mathf.Abs(Vector3.Dot(d,along))+d.magnitude*.15f).FirstOrDefault();
                if(candidate.sqrMagnitude>0){var before=delta;delta=lateral*Vector3.Dot(candidate,lateral);changes.Add(new{source=PathOf(st),reason="Copied target left the local floor; align translation to nearest parallel source lane",before,after=delta});}
            }
            var go=Module("Mechanisms",key,mechRoot);PrefabUtility.UnpackPrefabInstance(go,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);go.name=key+" • "+st.name;
            var body=go.transform.Find("Rig_DO_NOT_REPLACE/MovingPart");var mf=body.GetComponentsInChildren<MeshFilter>().First(m=>m.name.StartsWith("Walk surface"));
            var bb=mf.GetComponent<Renderer>().bounds;Vector3 canonicalDir=key=="M03"?Vector3.forward:Vector3.right;
            float length=key=="M03"?bb.size.z:bb.size.x;Vector3 canonicalCenter=new Vector3(bb.center.x,bb.max.y,bb.center.z);
            var direction=(seg.b-seg.a).normalized;
            // Choose longitudinal sign to preserve the old pivot side of single-ended bridges.
            if(key=="M01"&&Vector3.Dot((seg.a+seg.b)*.5f-pivot,direction)<0)direction=-direction;
            var side=Vector3.Cross(Vector3.up,direction).normalized;var normal=Vector3.Cross(direction,side).normalized;
            float width=key=="M03"?bb.size.x:bb.size.z;
            var canonicalSide=Vector3.Cross(Vector3.up,canonicalDir);var dstCenter=(seg.a+seg.b)*.5f;
            Func<Vector3,Vector3> fit=p=>{var d=p-canonicalCenter;return dstCenter+direction*(Vector3.Dot(d,canonicalDir)*Vector3.Distance(seg.a,seg.b)/length)+side*(Vector3.Dot(d,canonicalSide)*seg.width/width)+normal*d.y;};
            if(key=="M03")
            {
                // Catalog slide direction is +X, while canonicalSide is +X. Fit its rail travel to source translation.
                var moveScale=delta/3f;fit=p=>{var d=p-canonicalCenter;float lane=3*Mathf.Clamp01((d.x-width*.5f)/(3-width));return dstCenter+direction*(d.z*Vector3.Distance(seg.a,seg.b)/length)+moveScale*lane+side*((d.x-lane)*seg.width/width)+normal*d.y;};
                // Preserve road width independently from the distance between tracks.
                var meshWidth=delta.magnitude/3*width;if(meshWidth>2.5f)changes.Add(new{source=PathOf(st),reason="Long source travel retained in an explicit M03 dimension variant",travel=delta.magnitude});
            }
            BakeVariant(go,fit,body,pivot);
            var motion=new LegacyMotion{source=PathOf(st),id=Id(c),kind=rotate?(key=="M02"?"center-rotation":"end-rotation"):"translation",body=body,positionA=pivot,positionB=pivot+delta,rotationA=Quaternion.identity,rotationB=rotate?bRot*Quaternion.Inverse(aRot):Quaternion.identity};motions.Add(motion);
            // Original fixed roads supply the docks. Only the moving deck is an additional navigation surface.
            foreach(var f in body.GetComponentsInChildren<MeshFilter>(false).Where(m=>m.name.StartsWith("Walk surface")))Surface(f);
            var plan=go.transform.Find("Layout_DO_NOT_REPLACE");plan.Find("State_A_Position").localPosition=pivot;plan.Find("State_B_Position").localPosition=pivot+delta;plan.Find("State_B_Position").localRotation=motion.rotationB;
            records.Add(new{source=PathOf(st),kind="mechanism",catalog=key,sourcePivot=pivot,sourceDeckA=seg.a,sourceDeckB=seg.b,sourceControl=Id(c),translation=delta,angle,variant="Catalog visual meshes adapted to source deck and motion; root scale 1"});
        }
    }
}
