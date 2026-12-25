using System;
using System.Linq;
using UnityEngine;
using UnityEditor;
using CuteDefense.LegacyRebuild;

namespace CuteDefense.CampaignArt.Editor
{
    public static partial class CampaignArtBuilder
    {
        static void Tint(Material m,string top,string warm,string cool,string bottom,float gradient=.7f)
        {m.SetColor("_TopColor",C(top));m.SetColor("_WarmColor",C(warm));m.SetColor("_CoolColor",C(cool));m.SetColor("_BottomColor",C(bottom));m.SetColor("_GradientColor",C(bottom));m.SetFloat("_Gradient",gradient);EditorUtility.SetDirty(m);}
        static void ChapterPalette(int chapter)
        {
            if(chapter==1)return;
            if(chapter==2)
            {
                Tint(ivory,"F5DEAE","E9BE88","CC956F","B57C73",.3f);Tint(wall,"E6B77F","DDA077","C28279","A77994");Tint(bridge,"74BFC1","569CA5","547E9E","5B6D8B",.25f);
                Tint(water,"B5D9CD","78BCB8","5A9DAA","55949C",0);Tint(entryColor,"69A9BA","5689AB","586B9E","575F91");Tint(exitColor,"DF855F","C47466","AB6174","926C88");wall.SetFloat("_GradientHeight",6);ivory.SetFloat("_GradientHeight",6);
            }
            if(chapter==3)
            {
                Tint(ivory,"E9E8F3","CEC5E0","AEA8CE","8881B4",.25f);Tint(wall,"D7CCE8","B1A4CE","9C9BC4","7776A6");Tint(bridge,"90BFD5","729BC1","737DAD","5D6393",.25f);
                Tint(water,"9AADD0","7888B2","6975A4","5C6696",0);Tint(entryColor,"96B3D8","8094C1","7B80B0","686791");Tint(exitColor,"DAB2DE","B794CC","A381BD","8171A7");
            }
            if(chapter==4)
            {
                Tint(ivory,"D5D5D2","BBBFC3","9AA3B1","777E99",.25f);Tint(wall,"9DABB8","7D8C9E","697A93","5F657C");Tint(bridge,"87B1C4","6893B0","617991","526177",.25f);
                Tint(water,"D38868","B46D64","915B67","74576A",0);Tint(entryColor,"8EAFC0","6E94AC","607C96","545D76");Tint(exitColor,"D9AD81","C08C72","9F746F","805F70");
            }
        }
        static void SquareArcade(string name,Vector3 a,Vector3 b)
        {
            float len=Vector3.Distance(a,b);int n=Mathf.Max(1,Mathf.RoundToInt(len/3.4f));var axis=(b-a).normalized;
            for(int i=0;i<=n;i++){var p=Vector3.Lerp(a,b,i/(float)n);Box(name+" square pier",V(p.x,(p.y-.28f+.34f)/2,p.z),V(.55f,p.y-.62f,.55f),wall);Box(name+" stepped foot",V(p.x,.47f,p.z),V(.85f,.26f,.85f),ivory);}
            Beam(name+" sandstone lintel",a+Vector3.down*.55f,b+Vector3.down*.55f,.85f,.54f,wall,architecture);
        }
        static void WindTower(Vector3 p,float height)
        {
            var g=Node("Windcatcher tower",architecture);g.localPosition=p;
            Box("Sandstone shaft",V(0,height*.5f,0),V(1.8f,height,1.8f),wall,g);Box("Stepped crown",V(0,height+.18f,0),V(2.3f,.36f,2.3f),ivory,g);
            foreach(float x in new[]{-.7f,.7f})foreach(float z in new[]{-.7f,.7f})Box("Wind opening pier",V(x,height+1,z),V(.3f,1.3f,.3f),wall,g);
            Box("Floating shade roof",V(0,height+1.75f,0),V(2.45f,.24f,2.45f),ivory,g);Box("Blue ceramic cap",V(0,height+1.94f,0),V(1.9f,.14f,1.9f),bridge,g);
        }
        static void DesertGate(string name,Vector3 p,float yaw,bool entry)
        {
            var g=Node(name,architecture);g.localPosition=p;g.localRotation=Quaternion.Euler(0,yaw,0);var mat=entry?entryColor:exitColor;
            foreach(float x in new[]{-1f,1f}){Box("Thick portal pier",V(x,1.35f,0),V(.5f,2.7f,1.1f),wall,g);Box("Ceramic jamb",V(x*.74f,1.25f,-.57f),V(.14f,2.5f,.12f),mat,g);}
            Box("Sandstone lintel",V(0,2.75f,0),V(2.5f,.4f,1.1f),wall,g);Box("Stepped cornice",V(0,3.04f,0),V(2.9f,.2f,1.4f),ivory,g);Box("Glazed frieze",V(0,2.78f,-.57f),V(1.55f,.19f,.08f),mat,g);
        }
        public static string BuildDesertSample()=>BuildScene("CH02_01","GlazedCanals","Assets/_Development/LegacyRebuild/Scenes/Level_1_2_Rebuilt.unity",2,DesertSample);
        static void DesertSample(LegacyMap animalSource)
        {
            map.sourceScene="Assets/_Development/LevelProduction/CompactCatalogLayout/CompactFireGarden.unity";
            // Compact source's entry, two downhill branches and shared eastern exit.
            // Normalized to a single 1.25-unit road kit, with low open water courts below.
            float hi=5.5f,lo=3.5f;
            Walk("Entry observation",V(-6,hi,0),V(-.625f,hi,0),1.25f,ivory,roads);
            Walk("Upper A gallery",V(4.9f,hi,0),V(9,hi,0),1.25f,ivory,roads);
            Walk("A descent",V(9,hi,0),V(9,lo,-4.6f),1.25f,ivory,roads);
            Walk("A merge gallery",V(9,lo,-4.6f),V(9,lo,-8.7f),1.25f,ivory,roads);
            Walk("B descent",V(0,hi,-4.9f),V(0,lo,-9.5f),1.25f,ivory,roads);
            Walk("B lower west",V(-.625f,lo,-9.5f),V(2.2f,lo,-9.5f),1.25f,ivory,roads);
            Walk("B lower east",V(6.8f,lo,-9.5f),V(9,lo,-9.5f),1.25f,ivory,roads);
            Walk("B merge",V(9,lo,-9.5f),V(9,lo,-8.1f),1.25f,ivory,roads);
            Walk("Shared exit",V(9,lo,-8.1f),V(12,lo,-8.1f),1.25f,ivory,roads);
            var rotor=Node("M01 · glazed branch bridge",moving);rotor.localPosition=V(0,hi,0);
            Walk("Rotor bridge",Vector3.zero,V(4.7f,0,0),1.25f,bridge,rotor,.1f);BridgeTrim(rotor,Vector3.zero,V(4.7f,0,0),1.25f);
            Ring("Rotation inlay",V(.9f,.012f,0),.28f,.04f,ivory,rotor,20,320);
            motions.Add(new LegacyMotion{id=1,kind="end-rotation",source="CompactFireGarden/M01",body=rotor,positionA=rotor.localPosition,positionB=rotor.localPosition,rotationA=Quaternion.identity,rotationB=Quaternion.Euler(0,90,0)});
            Walk("Pivot docking shoe",V(-.8f,hi-.12f,0),V(.25f,hi-.12f,0),1.25f,ivory,roads,.1f);
            Walk("A docking shoe",V(4.7f,hi-.12f,0),V(5.1f,hi-.12f,0),1.25f,ivory,roads,.1f);
            Walk("B docking shoe",V(0,hi-.12f,-4.7f),V(0,hi-.12f,-5.1f),1.25f,ivory,roads,.1f);
            var bridge2=Node("M02 · lower sluice bridge",moving);bridge2.localPosition=V(4.5f,lo,-9.5f);
            Walk("Rotor bridge lower",V(-2.15f,0,0),V(2.15f,0,0),1.25f,bridge,bridge2,.1f);BridgeTrim(bridge2,V(-2.15f,0,0),V(2.15f,0,0),1.25f);
            Walk("Lower west docking shoe",V(2.05f,lo-.12f,-9.5f),V(2.5f,lo-.12f,-9.5f),1.25f,ivory,roads,.1f);
            Walk("Lower east docking shoe",V(6.5f,lo-.12f,-9.5f),V(6.95f,lo-.12f,-9.5f),1.25f,ivory,roads,.1f);
            motions.Add(new LegacyMotion{id=2,kind="center-rotation",source="CompactFireGarden/M02",body=bridge2,positionA=bridge2.localPosition,positionB=bridge2.localPosition,rotationA=Quaternion.identity,rotationB=Quaternion.Euler(0,180,0)});
            SquareArcade("Entry arcade",V(-6,hi,0),V(-1,hi,0));SquareArcade("Outer terrace",V(5.2f,hi,0),V(9,hi,0));
            SquareArcade("Merge arcade",V(9,lo,-4.6f),V(9,lo,-9.5f));SquareArcade("Exit arcade",V(9,lo,-8.1f),V(12,lo,-8.1f));
            foreach(var p in new[]{V(9,4.5f,-2.3f),V(0,4.5f,-7.2f),V(0,lo,-9.5f)})Box("Ramp square support",V(p.x,(p.y+.06f)/2,p.z),V(.6f,p.y-.62f,.6f),wall);
            Cylinder("Rotor axle",V(0,.34f,0),.24f,hi-.5f,dark);Cylinder("Sluice central column",V(4.5f,.34f,-9.5f),.42f,lo-.7f,wall);
            Frame(-8.5f,14,-13.5f,4.5f);
            architecture.Find("Quiet lagoon").GetComponent<MeshRenderer>().sharedMaterial=ivory;
            Box("Central canal",V(4.5f,.332f,-4.8f),V(5.7f,.045f,6.7f),water);
            Box("Western narrow canal",V(-.8f,.332f,-6.3f),V(2.5f,.045f,8.6f),water);
            Box("Reservoir link",V(4.2f,.332f,-10.4f),V(12,.045f,2.4f),water);
            // Large sandstone platforms enclose two water channels; clear center remains readable.
            Box("Northern city terrace",V(3,.52f,2.3f),V(12,.4f,2.6f),ivory);Box("Western garden terrace",V(-4,.5f,-5),V(5,.35f,8),ivory);
            WindTower(V(-5,.7f,-5.8f),4.2f);WindTower(V(11.8f,.34f,1.6f),6);
            Box("Central low court",V(4.5f,.51f,-4.8f),V(3.4f,.36f,3.2f),ivory);Cylinder("Ceramic pool",V(4.5f,.7f,-4.8f),1.1f,.05f,water,architecture,16);Ring("Pool lip",V(4.5f,.76f,-4.8f),1.13f,.14f,bridge,architecture);
            DesertGate("Blue entry gate",V(-5.4f,hi,0),90,true);DesertGate("Terracotta exit gate",V(11.4f,lo,-8.1f),90,false);
            var seats=new[]{V(1.5f,hi,2.2f),V(11.3f,lo,-4.1f),V(-2.6f,lo,-9.5f)};
            for(int i=0;i<seats.Length;i++)StaticAnimal(animalSource.towers[i].model,seats[i],animalSource.towers[i].kind,i+1);
            map.entry=V(-5.4f,hi,0);map.finish=V(11.4f,lo,-8.1f);
            changes.Add(new{kind="Compact source art adaptation",reason="Retains two downhill branches and shared exit; normalizes geometry to 1.25-wide kit, raises all routes 2.5 units for architecture. Three static animal studies; combat tower positions and beam semantics deferred.",source=map.sourceScene});
        }
    }
}
