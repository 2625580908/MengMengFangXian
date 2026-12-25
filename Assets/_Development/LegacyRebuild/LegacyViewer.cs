using System;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CuteDefense.LegacyRebuild
{
    public sealed class LegacyViewer : MonoBehaviour
    {
        LegacyMap map;LegacyNavigation navigation;LegacyStateResult route;LineRenderer line;GameObject probe;
        int mask;bool running,sourceSettings;float distance;Vector2 scroll;GUIStyle label,button,title;
        int movingControl=-1,targetMask,carrier=-1;float motionTime,clock;Vector3 carriedLocal;readonly System.Collections.Generic.Dictionary<int,float> ready=new System.Collections.Generic.Dictionary<int,float>();
        public int Mask=>mask;public LegacyStateResult Route=>route;
        public bool Moving=>movingControl>=0;public bool ProbeRunning=>running;public Vector3 ProbePosition=>probe?probe.transform.position:Vector3.zero;public int CompletedTrips{get;private set;}
        void Start(){Initialize();}
        public void Initialize()
        {
            if(map)return;map=GetComponent<LegacyMap>();navigation=new LegacyNavigation(map);
            var g=new GameObject("Validated route");g.transform.SetParent(transform,false);line=g.AddComponent<LineRenderer>();line.sharedMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit"));line.sharedMaterial.color=new Color(.85f,.23f,.35f);line.startWidth=line.endWidth=.08f*map.units;
            probe=GameObject.CreatePrimitive(PrimitiveType.Sphere);probe.name="Route probe";probe.transform.SetParent(transform);probe.transform.localScale=Vector3.one*.23f*map.units;probe.SetActive(false);
            Rebuild();
        }
        public void SetControl(int id)
        {
            int index=Array.IndexOf(map.controls,id);if(index<0||Moving||ready.TryGetValue(id,out var until)&&clock<until)return;
            movingControl=id;targetMask=mask^(1<<index);motionTime=0;ready[id]=clock+3;carrier=-1;
            if(running)for(int i=0;i<map.motions.Length;i++){var m=map.motions[i];if(m.id!=id||m.kind=="portal"||m.kind=="beam-endpoint")continue;
                if(IsStandingOn(m,probe.transform.position)){carrier=i;carriedLocal=m.body.InverseTransformPoint(probe.transform.position);break;}}
        }
        public bool IsStandingOn(LegacyMotion motion,Vector3 position)
        {
            // Catalog meshes have different local axes. Test the actual upward-facing deck in world space.
            Physics.SyncTransforms();
            var ray=new Ray(position+Vector3.up*.1f*map.units,Vector3.down);
            foreach(var mf in map.surfaces.Where(s=>s&&s.transform.IsChildOf(motion.body)))
            {
                var collider=mf.GetComponent<MeshCollider>();
                if(collider&&collider.Raycast(ray,out var hit,.55f*map.units)&&hit.normal.y>.5f)return true;
            }
            return false;
        }
        void Rebuild(){navigation.Build();route=navigation.Query(mask);line.positionCount=route.path.Length;line.SetPositions(route.path.Select(p=>p+Vector3.up*.08f*map.units).ToArray());distance=0;running=false;probe.SetActive(false);}
        void Update()
        {
            if(!map)return;var mouse=Mouse.current;
            if(mouse!=null)
            {
                if(mouse.rightButton.isPressed){var d=mouse.delta.ReadValue();map.view.transform.RotateAround(map.bounds.center,Vector3.up,d.x*.2f);map.view.transform.RotateAround(map.bounds.center,map.view.transform.right,-d.y*.15f);}
                map.view.orthographicSize=Mathf.Clamp(map.view.orthographicSize-mouse.scroll.ReadValue().y*.005f*map.units,2*map.units,150*map.units);
                if(mouse.leftButton.wasPressedThisFrame&&mouse.position.ReadValue().x>340){RaycastHit hit;if(Physics.Raycast(map.view.ScreenPointToRay(mouse.position.ReadValue()),out hit)){var m=map.motions.FirstOrDefault(m=>m.body&&hit.transform.IsChildOf(m.body));if(m!=null)SetControl(m.id);}}
            }
            if(Keyboard.current!=null&&Keyboard.current.spaceKey.wasPressedThisFrame)RunProbe();Advance(Time.deltaTime);
        }
        public void SetSourceSettings(bool value){sourceSettings=value;navigation.Dispose();navigation=new LegacyNavigation(map,value);Rebuild();}
        public void RunProbe(){if(Moving)return;running=!running&&route.path.Length>1;if(running&&distance==0){probe.transform.position=route.path[0]+Vector3.up*.2f*map.units;probe.SetActive(true);}}
        public void Advance(float dt)
        {
            clock+=dt;
            if(Moving)
            {
                motionTime=Mathf.Min(1,motionTime+dt);
                foreach(var m in map.motions.Where(m=>m.id==movingControl)){int bit=Array.IndexOf(map.controls,m.id);bool from=(mask&(1<<bit))!=0,to=(targetMask&(1<<bit))!=0;m.body.localPosition=Vector3.Lerp(from?m.positionB:m.positionA,to?m.positionB:m.positionA,motionTime);m.body.localRotation=Quaternion.Slerp(from?m.rotationB:m.rotationA,to?m.rotationB:m.rotationA,motionTime);}
                if(carrier>=0)probe.transform.position=map.motions[carrier].body.TransformPoint(carriedLocal);
                if(motionTime>=1){bool resume=running;Vector3 p=probe.transform.position-Vector3.up*.2f*map.units;mask=targetMask;map.SetMask(mask);movingControl=-1;navigation.Build();route=navigation.Query(mask,resume?p:(Vector3?)null);distance=0;running=resume;line.positionCount=route.path.Length;line.SetPositions(route.path.Select(x=>x+Vector3.up*.08f*map.units).ToArray());}return;
            }
            if(running&&route.path.Length>1){distance+=dt*map.units;float remaining=distance;for(int i=1;i<route.path.Length;i++){float len=Vector3.Distance(route.path[i-1],route.path[i]);if(remaining<=len){probe.SetActive(true);probe.transform.position=Vector3.Lerp(route.path[i-1],route.path[i],remaining/Mathf.Max(.001f,len))+Vector3.up*.2f*map.units;break;}remaining-=len;if(i==route.path.Length-1){running=false;distance=0;if(route.complete)CompletedTrips++;}}}
        }
        void OnGUI()
        {
            if(!map||route==null)return;
            if(label==null){label=new GUIStyle(GUI.skin.label){font=map.font,fontSize=16,wordWrap=true};button=new GUIStyle(GUI.skin.button){font=map.font,fontSize=16,wordWrap=true};title=new GUIStyle(label){fontSize=22};}
            GUILayout.BeginArea(new Rect(12,12,320,Screen.height-24),GUI.skin.box);scroll=GUILayout.BeginScrollView(scroll);
            GUILayout.Label(System.IO.Path.GetFileNameWithoutExtension(map.sourceScene),title);GUILayout.Label(map.revision>=3?"原布局 · ElementCatalog 修订":map.revision==2?"ElementCatalog · 组合原型":"旧关卡 · 模板重建",label);
            GUILayout.Label("道路与机关结构检查\n右键转视角 · 滚轮缩放\n点击机关切档，或使用下方控制",label);
            if(map.revision<2){bool settings=GUILayout.Toggle(sourceSettings,"使用原工程跨步参数（0.75）");if(settings!=sourceSettings&&!Moving)SetSourceSettings(settings);}
            for(int i=0;i<map.controls.Length;i++){int id=map.controls[i];float cd=ready.TryGetValue(id,out var end)?Mathf.Max(0,end-clock):0;GUI.enabled=!Moving&&cd<=0;if(GUILayout.Button("机关 "+id+"  ·  "+((mask&(1<<i))==0?"A":"B")+(cd>0?"  "+cd.ToString("F1")+"s":""),button,GUILayout.Height(38)))SetControl(id);}GUI.enabled=true;
            GUILayout.Space(10);GUILayout.Label(route.complete?"当前状态：入口可到出口":"当前状态：道路未连通",label);
            GUILayout.Label("路长 "+route.length.ToString("F1")+" u\n理论火力覆盖 "+(route.length>0?100*route.covered/route.length:0).ToString("F0")+"%",label);
            GUI.enabled=!Moving&&route.path.Length>1;if(GUILayout.Button(running?"暂停路径探针 [空格]":"运行路径探针 [空格]",button,GUILayout.Height(40)))RunProbe();GUI.enabled=true;
            GUILayout.Space(10);GUILayout.Label("这是结构验收视图。红线是当前几何寻路结果，圆球是通行探针；覆盖率不代表战斗胜率。",label);
            GUILayout.EndScrollView();GUILayout.EndArea();
        }
        void OnDestroy(){navigation?.Dispose();if(line&&line.sharedMaterial){if(Application.isPlaying)Destroy(line.sharedMaterial);else DestroyImmediate(line.sharedMaterial);}}
    }
}
