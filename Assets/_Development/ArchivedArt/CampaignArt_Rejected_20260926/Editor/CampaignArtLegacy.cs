using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using CuteDefense.LegacyRebuild;

namespace CuteDefense.CampaignArt.Editor
{
    public static partial class CampaignArtBuilder
    {
        static readonly List<Bounds> reservedSpace=new List<Bounds>();
        static int currentChapter;
        public static string BuildMoonSample()=>BuildScene("CH03_02","MoonGalleries","Assets/_Development/LegacyRebuild/Scenes/Level_3_1_Rebuilt.unity",3,m=>LegacyComposition(m,3));
        public static string BuildVolcanoSample()=>BuildScene("CH04_01","BasaltFort","Assets/_Development/LegacyRebuild/Scenes/Level_7_1_Rebuilt.unity",4,m=>LegacyComposition(m,4));
        static Bounds LocalBounds(MeshFilter f,Transform basis)
        {var v=f.sharedMesh.vertices;var m=basis.worldToLocalMatrix*f.transform.localToWorldMatrix;var b=new Bounds(m.MultiplyPoint3x4(v[0]),Vector3.zero);foreach(var p in v)b.Encapsulate(m.MultiplyPoint3x4(p));return b;}
        static bool FreeColumn(Vector3 center,Vector3 size)
        {var b=new Bounds(center,size);return !reservedSpace.Any(r=>r.Intersects(b));}
        static void ReserveRoads(LegacyMap old)
        {
            reservedSpace.Clear();old.SetMask(0);
            foreach(var f in old.surfaces){var b=LocalBounds(f,old.transform);b.Expand(V(.35f,.65f,.35f));b.center+=Vector3.up*.325f;reservedSpace.Add(b);}
            foreach(var m in old.motions.Where(x=>x.body&&x.kind!="portal"&&x.kind!="beam-endpoint"))
            {
                var fs=old.surfaces.Where(f=>f.transform.IsChildOf(m.body)).ToArray();
                for(int i=0;i<=36;i++){m.body.localPosition=Vector3.Lerp(m.positionA,m.positionB,i/36f);m.body.localRotation=Quaternion.Slerp(m.rotationA,m.rotationB,i/36f);foreach(var f in fs){var b=LocalBounds(f,old.transform);b.Expand(V(.45f,.9f,.45f));b.center+=Vector3.up*.35f;reservedSpace.Add(b);}}m.Set(false);
            }
        }
        static void Needle(Vector3 p,float h,float radius)
        {
            var s=new Shape();for(int i=0;i<8;i++){float a=i*Mathf.PI/4,b=(i+1)*Mathf.PI/4;s.Tri(p+V(Mathf.Cos(a)*radius,0,Mathf.Sin(a)*radius),p+Vector3.up*h,p+V(Mathf.Cos(b)*radius,0,Mathf.Sin(b)*radius),V(Mathf.Cos(a),.3f,Mathf.Sin(a)));}Put("Faceted spire",s,bridge,architecture);
        }
        static void MoonTower(Vector3 p,float h)
        {Cylinder("Moon tower",p,1,h,wall,architecture,8);Cylinder("Tower base",p,1.2f,.3f,ivory,architecture,8);Cylinder("Crown ring",p+Vector3.up*h,1.25f,.2f,ivory,architecture,8);Needle(p+Vector3.up*(h+.2f),2.6f,1.3f);}
        static void FortTower(Vector3 p,float h)
        {Cylinder("Hexagonal fortress",p,1.5f,h,wall,architecture,6);Cylinder("Fort cap",p+Vector3.up*h,1.7f,.35f,ivory,architecture,6);for(int i=0;i<6;i++){float t=i*Mathf.PI/3;Box("Battlement",p+V(Mathf.Cos(t)*1.3f,h+.65f,Mathf.Sin(t)*1.3f),V(.55f,.65f,.55f),wall);}}
        static void TransferPavilion(LegacyMotion source)
        {
            var a=source.exitA;var b=source.exitB;float low=Mathf.Min(a.y,b.y),high=Mathf.Max(a.y,b.y);var c=(a+b)*.5f;
            // Architecture illustrates the existing transfer station; it is not a new walking ramp.
            foreach(float x in new[]{-1.0f,1.0f})Box("Transfer pavilion side pier",V(c.x+x,(high+.9f+.34f)/2,c.z+.95f),V(.3f,high+.56f,.3f),wall);
            for(float y=low;y<=high;y+=.55f)Box("Visible transfer ladder rung",V(c.x,y,c.z+.95f),V(1.5f,.07f,.1f),metal);
            foreach(float y in new[]{low,high}){Box("Transfer station cornice",V(c.x,y+1.7f,c.z+.95f),V(2.45f,.2f,.65f),ivory);Ring("Transfer station halo",V(c.x,y+.018f,c.z),.72f,.065f,metal,architecture);}
            changes.Add(new{kind="Existing transfer architecture",source=source.source,entry=source.portalEntry,source.exitA,source.exitB,note="Paired station and ladder are scene art. Legacy navigation transfer remains metadata; runtime behavior not implemented."});
        }
        static void SourceSupport(MeshFilter f,LegacyMap old,int i)
        {
            var bounds=LocalBounds(f,old.transform);if(bounds.size.y>1.5f)return;
            var c=bounds.center;float top=bounds.min.y-.015f;if(top<1)return;float span=Mathf.Max(bounds.size.x,bounds.size.z);
            bool alongX=bounds.size.x>bounds.size.z;float width=currentChapter==4?.8f:.34f;
            // Sparse paired supports leave open sight lines; reserve all lower routes and motion envelopes.
            var direction=alongX?Vector3.right:Vector3.forward;
            foreach(float sign in new[]{-1f,1f})
            {
                var p=c+direction*span*.36f; if(sign<0)p=c-direction*span*.36f;
                var center=V(p.x,(top+.34f)/2,p.z);var size=V(width,top-.34f,width);
                if(!FreeColumn(center,size))continue;Box("Structural pier "+i,center,size,wall);Box("Pier foot "+i,V(p.x,.44f,p.z),V(width+.22f,.2f,width+.22f),ivory);
            }
            if(span<2.4f)return;
            // A real opening assembled as two angled lintels gives the moon chapter a pointed arch.
            var ac=V(c.x,top-.25f,c.z);var ends=direction*span*.36f;float drop=currentChapter==3?1.2f:.42f;
            var proposed=new Bounds(ac-Vector3.up*drop/2,alongX?V(span*.8f,drop+.35f,.45f):V(.45f,drop+.35f,span*.8f));
            if(reservedSpace.Any(r=>r.Intersects(proposed)))return;
            if(currentChapter==3){Beam("Pointed arch left",ac-ends-Vector3.up*drop,ac,.38f,.3f,wall,architecture);Beam("Pointed arch right",ac,ac+ends-Vector3.up*drop,.38f,.3f,wall,architecture);}
            else Beam("Fortress lintel",ac-ends,ac+ends,.75f,.5f,wall,architecture);
        }
        static void LegacyComposition(LegacyMap old,int chapter)
        {
            currentChapter=chapter;ReserveRoads(old);var bodies=new Dictionary<Transform,Transform>();
            foreach(var source in old.motions.Where(m=>m.body&&m.kind!="beam-endpoint"))
            {
                var g=Node(source.kind+" · "+source.source.Split('/').Last(),moving);g.localPosition=source.positionA;g.localRotation=source.rotationA;bodies[source.body]=g;
                var copy=new LegacyMotion{source=source.source,id=source.id,kind=source.kind,body=g,positionA=source.positionA,positionB=source.positionB,rotationA=source.rotationA,rotationB=source.rotationB,portalEntry=source.portalEntry,exitA=source.exitA,exitB=source.exitB,triggerBounds=source.triggerBounds};
                if(source.kind=="portal")TransferPavilion(source);
                if(source.kind!="portal"&&Vector3.Distance(source.positionA,source.positionB)<.001f&&Quaternion.Angle(source.rotationA,source.rotationB)<.01f)
                    changes.Add(new{kind="Source identical poses",source=source.source,note="Preserved as static architectural span; no invented rotation target and no active control."});
                else motions.Add(copy);
            }
            var fixedMeshes=new List<MeshFilter>();int index=0;
            foreach(var f in old.surfaces)
            {
                var owner=old.motions.FirstOrDefault(m=>m.body&&bodies.ContainsKey(m.body)&&f.transform.IsChildOf(m.body));var parent=owner==null?roads:bodies[owner.body];
                // Keep each deck's local frame. LegacyNavigation's transfer-trigger sampling
                // projects onto deck-local Y=0 and therefore requires the source mesh frame.
                var basis=owner==null?old.transform:owner.body;
                var mf=MeshObject("Source deck "+index,f.sharedMesh,owner==null?ivory:bridge,parent);
                mf.transform.localPosition=basis.InverseTransformPoint(f.transform.position);
                mf.transform.localRotation=Quaternion.Inverse(basis.rotation)*f.transform.rotation;
                var fs=f.transform.lossyScale;var bs=basis.lossyScale;mf.transform.localScale=V(fs.x/bs.x,fs.y/bs.y,fs.z/bs.z);
                Surface(mf);if(owner==null)fixedMeshes.Add(f);index++;
            }
            for(int i=0;i<fixedMeshes.Count;i++)SourceSupport(fixedMeshes[i],old,i);
            var bounds=reservedSpace[0];foreach(var b in reservedSpace)bounds.Encapsulate(b);
            for(int i=0;i<old.towers.Length;i++)
            {
                var t=old.towers[i];var p=old.transform.InverseTransformPoint(t.model.position);var original=p;
                for(int k=0;k<16&&!FreeColumn(V(p.x,p.y/2,p.z),V(2,p.y-.6f,2));k++){var dir=p-bounds.center;dir.y=0;if(dir.sqrMagnitude<.01f)dir=Vector3.right;p+=dir.normalized*.6f;}
                StaticAnimal(t.model,p,t.kind,i+1);
                if(Vector3.Distance(original,p)>.01f)changes.Add(new{kind="Animal terrace offset",source=t.source,from=original,to=p,reason="Keep static animal column outside lower routes and sampled bridge envelope; coverage not evaluated."});
            }
            foreach(var m in old.motions.Where(x=>x.kind=="beam-endpoint"&&x.body))StaticAnimal(m.body,old.transform.InverseTransformPoint(m.body.position),"penguin",towers.Count+1);
            bounds.Encapsulate(old.entry);bounds.Encapsulate(old.finish);foreach(var t in towers)bounds.Encapsulate(t.position);
            var min=bounds.min;var max=bounds.max;float floor=Mathf.Min(.34f,min.y-2);
            // These representative maps have positive source floors, so the foundation stays at template datum.
            Frame(min.x-3.8f,max.x+3.8f,min.z-3.8f,max.z+3.8f);
            if(chapter==3)
            {
                MoonTower(V(min.x-2,.34f,min.z-1.5f),7);MoonTower(V(max.x+2,.34f,max.z+1.5f),9);
                var p=V(max.x+1.8f,.38f,min.z+2);Cylinder("Observatory dais",p,1.5f,.3f,ivory);Ring("Exterior star dial",p+Vector3.up*.31f,1.1f,.07f,metal,architecture);for(int i=0;i<8;i++){float a=i*Mathf.PI/4;Strip("Star ray",p+V(Mathf.Cos(a)*.3f,.315f,Mathf.Sin(a)*.3f),p+V(Mathf.Cos(a)*1.1f,.315f,Mathf.Sin(a)*1.1f),.035f,metal,architecture);}
            }
            else
            {
                architecture.Find("Quiet lagoon").GetComponent<MeshRenderer>().sharedMaterial=dark;
                FortTower(V(min.x-2,.34f,min.z-1.5f),5);FortTower(V(max.x+2,.34f,max.z+1.5f),7);
                Box("Low lava channel",V(bounds.center.x,.335f,min.z-2),V(bounds.size.x,.06f,1.15f),water);Box("Return lava channel",V(min.x-2,.335f,bounds.center.z),V(1.15f,.06f,bounds.size.z),water);
            }
            map.entry=old.entry;map.finish=old.finish;
            Gate("Chapter entry",map.entry,0,true);Gate("Chapter exit",map.finish,0,false);
            changes.Add(new{kind="Legacy structure retained",source=old.sourceScene,surfaces=old.surfaces.Length,note="Source mesh and local deck frames retained for exact routes, seams and transfer sampling; fixed and moving architectural materials separated. Reserved lower roads and sampled motion bounds constrain new supports."});
        }
    }
}
