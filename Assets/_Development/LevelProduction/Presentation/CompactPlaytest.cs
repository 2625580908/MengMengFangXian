using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using CuteDefense.Production.Compact;

namespace CuteDefense.Production.Presentation
{
    public sealed class CompactPlaytest : MonoBehaviour
    {
        public TextAsset rulesJson; public Font interfaceFont; public Camera view;
        public Transform layoutRoot; public Transform[] movingDecks; public Quaternion[] baseRotations;
        public GameObject[] enemyModels; public Material[] effectMaterials;
        public CompactBattle Battle {get;private set;}
        public bool externalClock; public string LastSavedPath {get;private set;}
        public float UiScale {get{return Mathf.Clamp(Screen.height/900f,.7f,1.8f);}}
        readonly Dictionary<int,Transform> enemies=new Dictionary<int,Transform>();
        readonly Dictionary<int,Transform> projectiles=new Dictionary<int,Transform>();
        readonly List<Tuple<LineRenderer,double>> flashes=new List<Tuple<LineRenderer,double>>();
        readonly List<Collider> selectors=new List<Collider>();
        Transform actors;LineRenderer beam;int eventCursor;float yaw=-32,pitch=53,zoom=11;
        double accumulator;int speed=1,mode;bool showCoverage,showHelp=true,saved;
        string selected="",feedback="",difficulty="适中",fun="待判断";
        Vector2 scroll;GUIStyle title,label,small,button;CompactPolicy policy;
        public static Vector3 V(Point3 p){return new Vector3((float)p.x,(float)p.y,(float)p.z);}
        public Vector3 World(Point3 p){return layoutRoot.TransformPoint(V(p));}
        public void Initialize(int localWave=-1)
        {
            if(actors){actors.gameObject.SetActive(false);Destroy(actors.gameObject);}
            enemies.Clear();projectiles.Clear();flashes.Clear();selectors.Clear();eventCursor=0;accumulator=0;saved=false;LastSavedPath=null;
            var rules=rulesJson?ProductionJson.Read<CompactRules>(rulesJson.text):CompactRules.Create();
            if(localWave>=0)rules.waves=new[]{rules.waves[localWave]};
            Battle=new CompactBattle(rules);policy=new CompactPolicy("adaptive");
            actors=new GameObject("Playtest actors and effects").transform;actors.SetParent(layoutRoot,false);actors.gameObject.layer=30;
            for(int i=0;i<2;i++){var g=new GameObject("Mouse mechanism "+i);g.layer=30;g.transform.SetParent(actors,false);var box=g.AddComponent<BoxCollider>();box.size=new Vector3(i==0?3.6f:4.34f,.6f,1.4f);selectors.Add(box);}
            beam=Line("企鹅照射线",new[]{new Vector3(-1.5f,1.3f,-9.725f),new Vector3(10.15f,1.3f,-9.725f)},effectMaterials[4],.07f);
            SetCamera();Synchronize();
        }
        void Start(){Initialize();}
        void OnDisable(){if(Battle!=null&&!saved&&Battle.Inputs.Count>0)SaveRun();}
        void SetCamera()
        {
            float left=Mathf.Min(.42f,300*UiScale/Screen.width);view.rect=new Rect(left,0,1-left,1);view.orthographic=true;
            var target=layoutRoot.position+new Vector3(3,1.4f,-4.4f);view.transform.position=target+Quaternion.Euler(pitch,yaw,0)*new Vector3(0,0,-35);view.transform.LookAt(target);view.orthographicSize=zoom;
        }
        public void ProcessInput()
        {
            if(Battle==null)return;var mouse=Mouse.current;var keyboard=Keyboard.current;
            if(mouse!=null)
            {
                var p=mouse.position.ReadValue();bool scene=p.x>300*UiScale&&p.y>54*UiScale&&p.y<Screen.height-72*UiScale;
                if(scene){if(mouse.rightButton.isPressed){var d=mouse.delta.ReadValue();yaw+=d.x*.2f;pitch=Mathf.Clamp(pitch-d.y*.2f,25,85);SetCamera();}
                    float wheel=mouse.scroll.ReadValue().y;if(wheel!=0){zoom=Mathf.Clamp(zoom-wheel*.008f,5,17);SetCamera();}
                    if(mouse.leftButton.wasPressedThisFrame){Physics.SyncTransforms();RaycastHit hit;if(Physics.Raycast(view.ScreenPointToRay(p),out hit,100,1<<30)){int index=selectors.FindIndex(c=>c==hit.collider);if(index>=0)Switch(index);}}}
            }
            if(keyboard!=null){if(keyboard.spaceKey.wasPressedThisFrame)StartOrPause();if(keyboard.digit1Key.wasPressedThisFrame)Switch(0);if(keyboard.digit2Key.wasPressedThisFrame)Switch(1);}
        }
        public void StartOrPause(){if(Battle.Phase==CompactPhase.Preparing)Battle.StartWave();else if(Battle.Phase==CompactPhase.Running)Battle.Paused=!Battle.Paused;}
        public void Switch(int i){if(mode==0)Battle.Switch(i);else Battle.LastNotice="自动演示中；切回手动后操作机关。";}
        public void Advance(int steps){for(int i=0;i<steps;i++){if(mode==1)policy.Apply(Battle);Battle.Step();}Synchronize();}
        void Update()
        {
            if(Battle==null)return;SetCamera();
            if(!externalClock){ProcessInput();accumulator+=Math.Min(Time.unscaledDeltaTime,.1f)*speed;while(accumulator>=Battle.Rules.tick){if(mode==1)policy.Apply(Battle);Battle.Step();accumulator-=Battle.Rules.tick;}}
            Synchronize();
            if((Battle.Phase==CompactPhase.Won||Battle.Phase==CompactPhase.Lost)&&!saved)SaveRun();
        }
        LineRenderer Line(string name,Vector3[] points,Material mat,float width)
        {var g=new GameObject(name);g.layer=30;g.transform.SetParent(actors,false);var line=g.AddComponent<LineRenderer>();line.useWorldSpace=false;line.sharedMaterial=mat;line.positionCount=points.Length;line.SetPositions(points);line.startWidth=line.endWidth=width;line.numCapVertices=4;return line;}
        public void Synchronize()
        {
            if(Battle==null)return;
            for(int i=0;i<2;i++){movingDecks[i].localRotation=Quaternion.AngleAxis((float)Battle.Angle(i),Vector3.up)*baseRotations[i];var t=selectors[i].transform;t.localPosition=i==0?V(CompactBattle.Turn(new Point3(1.8,3.2,0),new Point3(0,3.2,0),Battle.Angle(0))):new Vector3(4.325f,1.2f,-9.725f);t.localRotation=Quaternion.Euler(0,(float)Battle.Angle(i),0);}
            foreach(var e in Battle.Enemies)
            {
                Transform t;if(!enemies.TryGetValue(e.id,out t)){int k=Array.FindIndex(Battle.Rules.enemies,x=>x.id==e.definition.id);t=Instantiate(enemyModels[k],actors).transform;t.name=e.definition.name+" #"+e.id;enemies.Add(e.id,t);}
                t.gameObject.SetActive(e.alive);if(!e.alive)continue;t.localPosition=V(e.position);var direction=V(e.position-e.previous);direction.y=0;if(direction.sqrMagnitude>.00001f)t.localRotation=Quaternion.LookRotation(direction);
            }
            foreach(var s in Battle.Projectiles)
            {
                Transform t;if(!projectiles.TryGetValue(s.id,out t)){var g=GameObject.CreatePrimitive(PrimitiveType.Sphere);Destroy(g.GetComponent<Collider>());g.layer=30;t=g.transform;t.SetParent(actors,false);t.localScale=Vector3.one*(s.stone?.32f:.23f);g.GetComponent<Renderer>().sharedMaterial=effectMaterials[s.source];projectiles.Add(s.id,t);}
                t.localPosition=V(s.position)+Vector3.up*.16f;t.Rotate(Vector3.right,8,Space.Self);
            }
            foreach(var id in projectiles.Keys.Where(id=>!Battle.Projectiles.Any(s=>s.id==id)).ToArray()){Destroy(projectiles[id].gameObject);projectiles.Remove(id);}
            while(eventCursor<Battle.Events.Count){var e=Battle.Events[eventCursor++];if(Battle.Time-e.time>.3)continue;
                if(e.kind=="shot"&&(e.source=="0"||e.source=="1")){int i=int.Parse(e.source);var p=i==0?Battle.Rules.gateCroc:Battle.Rules.endCroc;var line=Line("鳄鱼射击",new[]{V(p)+Vector3.up*.6f,V(e.position)+Vector3.up*.2f},effectMaterials[i],.06f);flashes.Add(Tuple.Create(line,Battle.Time+.15));}
                if(e.kind=="blast"){var p=new Vector3[33];for(int j=0;j<p.Length;j++){float a=j*Mathf.PI*2/32;p[j]=V(e.position)+new Vector3(Mathf.Cos(a),.1f,Mathf.Sin(a))*(float)Battle.Rules.blastRadius;}flashes.Add(Tuple.Create(Line("章鱼爆炸",p,effectMaterials[3],.08f),Battle.Time+.3));}}
            for(int i=flashes.Count-1;i>=0;i--)if(Battle.Time>flashes[i].Item2||Battle.Phase==CompactPhase.Won||Battle.Phase==CompactPhase.Lost){Destroy(flashes[i].Item1.gameObject);flashes.RemoveAt(i);}
            beam.startWidth=beam.endWidth=Battle.Enemies.Any(e=>e.alive&&Battle.InBeam(e.position))?.11f:.035f;
            var coverage=layoutRoot.Find("05 COVERAGE • toggle");if(coverage)coverage.gameObject.SetActive(showCoverage);
        }
        void Styles()
        {
            if(title!=null)return;var f=interfaceFont?interfaceFont:Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label=new GUIStyle(GUI.skin.label){font=f,fontSize=16,wordWrap=true};label.normal.textColor=new Color(.86f,.94f,.96f);
            title=new GUIStyle(label){fontSize=23,fontStyle=FontStyle.Bold};small=new GUIStyle(label){fontSize=13};
            button=new GUIStyle(GUI.skin.button){font=f,fontSize=15,wordWrap=true,padding=new RectOffset(8,8,9,9)};
        }
        string State(int i){var m=Battle.Mechanisms[i];return m.moving?"旋转中":Battle.Time<m.readyAt?"冷却 "+(m.readyAt-Battle.Time).ToString("F1")+"s":i==0?(m.selected==0?"A · 滚石路":"B · 企鹅路"):"可以旋转";}
        void OnGUI()
        {
            if(Battle==null)return;Styles();var matrix=GUI.matrix;GUI.matrix=Matrix4x4.Scale(Vector3.one*UiScale);float h=Screen.height/UiScale,w=Screen.width/UiScale;
            var color=GUI.color;GUI.color=new Color(.055f,.12f,.16f);GUI.DrawTexture(new Rect(0,0,300,h),Texture2D.whiteTexture);GUI.color=color;
            GUILayout.BeginArea(new Rect(20,20,260,h-40));scroll=GUILayout.BeginScrollView(scroll);
            GUILayout.Label("火力花园",title);GUILayout.Label("机关 × 固定塔位 · PC 试玩 0.1",small);GUILayout.Space(12);
            GUILayout.Label("基地 "+Battle.Lives+" / "+Battle.Rules.lives+"    漏怪 "+Battle.Leaked,label);
            GUILayout.Label("波次 "+Math.Min(Battle.Wave+1,Battle.Rules.waves.Length)+" / "+Battle.Rules.waves.Length+"    "+TimeSpan.FromSeconds(Battle.Time).ToString(@"mm\:ss"),label);
            if(Battle.Phase==CompactPhase.Preparing||Battle.Phase==CompactPhase.Running){var wave=Battle.Rules.waves[Battle.Wave];GUILayout.Space(10);GUILayout.Label(wave.name,title);GUILayout.Label(wave.purpose,small);foreach(var g in wave.groups){var def=Battle.Rules.enemies.First(e=>e.id==g.enemy);GUILayout.Label(def.name+" × "+g.count+"  / "+g.at+"s 起",small);}
                if(GUILayout.Button(Battle.Phase==CompactPhase.Preparing?"开始本波  [空格]":Battle.Paused?"继续  [空格]":"暂停  [空格]",button))StartOrPause();}
            else GUILayout.Label(Battle.Phase==CompactPhase.Won?(Battle.Leaked==0?"零漏怪 · 满分防守":"防守成功"):"防线失守",title);
            GUILayout.Space(12);for(int i=0;i<2;i++){GUI.enabled=mode==0&&!Battle.Paused&&Battle.Phase!=CompactPhase.Won&&Battle.Phase!=CompactPhase.Lost&&!Battle.Mechanisms[i].moving&&Battle.Time>=Battle.Mechanisms[i].readyAt;if(GUILayout.Button((i==0?"① 单端桥 · ":"② 中心桥 · ")+State(i),button))Switch(i);GUI.enabled=true;}
            GUILayout.Label("中心桥：敌人在后半段时回送有利；前半段会被提前送向出口。",small);
            GUILayout.BeginHorizontal();if(GUILayout.Button(speed==1?"● 1×":"1×",button))speed=1;if(GUILayout.Button(speed==2?"● 2×":"2×",button))speed=2;GUILayout.EndHorizontal();
            if(GUILayout.Button(mode==0?"观察自动策略演示":"切回手动操作",button)){mode=1-mode;policy=new CompactPolicy("adaptive");}
            showCoverage=GUILayout.Toggle(showCoverage,"显示静态火力示意",button);showHelp=GUILayout.Toggle(showHelp,"显示玩法提示",button);
            if(showHelp){GUILayout.Label("小鸡：平地滚 4，下坡滚 8；最多命中 3 个敌人，不上坡、不拐弯。\n企鹅：持续受照每秒 6→14→26 伤害，忽略护甲；断线 0.9 秒内保留增伤，断线期间不计时、不伤害。\n章鱼：范围爆炸，坡道没有减速。\n鳄鱼：单体补刀，先打接近出口的目标。",small);}
            GUILayout.Space(10);GUILayout.BeginHorizontal();foreach(var t in new[]{"C1","C2","小鸡","章鱼","企鹅"})if(GUILayout.Button(t,small))selected=t;GUILayout.EndHorizontal();
            if(selected!="")GUILayout.Label("伤害："+string.Join(" / ",Battle.Damage.Select(d=>d.ToString("F0"))),small);
            if(GUILayout.Button("重新开始整关",button)){SaveRun();Initialize();}
            GUILayout.Label("局部验证（点击后重开该波）",small);GUILayout.BeginHorizontal();foreach(int wave in new[]{1,2,3})if(GUILayout.Button(new[]{"","快跑","集群","重装"}[wave],button)){SaveRun();Initialize(wave);}GUILayout.EndHorizontal();
            if(Battle.Phase==CompactPhase.Won||Battle.Phase==CompactPhase.Lost){GUILayout.Space(10);GUILayout.Label("记录试玩反馈",label);GUILayout.BeginHorizontal();foreach(var d in new[]{"太简单","适中","太难"})if(GUILayout.Button(d,button))difficulty=d;GUILayout.EndHorizontal();GUILayout.BeginHorizontal();foreach(var f in new[]{"有趣","一般","重复"})if(GUILayout.Button(f,button))fun=f;GUILayout.EndHorizontal();feedback=GUILayout.TextArea(feedback,600,GUILayout.Height(55));if(GUILayout.Button("保存反馈",button))SaveFeedback();}
            GUILayout.Label("左键点黄桥 / 1、2 键\n右键拖动视角 · 滚轮缩放\n满分条件：全关零漏怪",small);GUILayout.EndScrollView();GUILayout.EndArea();
            GUI.color=new Color(.055f,.12f,.16f,.94f);GUI.DrawTexture(new Rect(310,12,Math.Max(40,w-324),52),Texture2D.whiteTexture);GUI.color=color;GUI.Label(new Rect(325,22,w-355,43),Battle.LastNotice,label);
            GUI.color=new Color(.055f,.12f,.16f,.9f);GUI.DrawTexture(new Rect(310,h-42,w-324,30),Texture2D.whiteTexture);GUI.color=color;GUI.Label(new Rect(320,h-38,w-344,25),mode==0?"手动试玩  ·  先看队列，再选路线，观察回送时机":"自动策略演示  ·  可随时切回手动",small);
            GUI.matrix=matrix;DrawEnemyBars();
        }
        void DrawEnemyBars()
        {
            foreach(var e in Battle.Enemies.Where(e=>e.alive)){var p=view.WorldToScreenPoint(World(e.position)+Vector3.up*.8f);if(p.z<=0||p.x<300*UiScale)continue;float width=42*UiScale,y=Screen.height-p.y;var old=GUI.color;GUI.color=new Color(.07f,.13f,.17f);GUI.DrawTexture(new Rect(p.x-width/2,y,width,6*UiScale),Texture2D.whiteTexture);GUI.color=e.definition.id=="heavy"?new Color(1,.65f,.2f):new Color(.2f,.8f,.45f);GUI.DrawTexture(new Rect(p.x-width/2,y,width*(float)(e.hp/e.maxHp),6*UiScale),Texture2D.whiteTexture);if(e.exposure>0){GUI.color=new Color(.68f,.3f,1);GUI.DrawTexture(new Rect(p.x-width/2,y+7*UiScale,width*(float)Math.Min(1,e.exposure/Battle.Rules.beamSecond),3*UiScale),Texture2D.whiteTexture);}GUI.color=old;}
        }
        public void SaveRun()
        {
            if(Battle==null||Battle.Inputs.Count==0)return;
            try{string dir=Path.Combine(Application.persistentDataPath,"CompactPlaytest");Directory.CreateDirectory(dir);LastSavedPath=Path.Combine(dir,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff")+".json");File.WriteAllText(LastSavedPath,ProductionJson.Write(new{rulesHash=ProductionJson.Hash(Battle.Rules),rules=Battle.Rules,result=CompactEvaluation.Summarize(Battle,mode==0?"human":"demo",0),events=Battle.Events}));saved=true;}catch(Exception ex){Debug.LogWarning("试玩记录保存失败："+ex.Message);}
        }
        void SaveFeedback(){if(LastSavedPath==null)SaveRun();if(LastSavedPath!=null){File.WriteAllText(LastSavedPath+".feedback.json",ProductionJson.Write(new{difficulty,fun,feedback,mode}));Battle.LastNotice="反馈已保存，可用于下一轮调整。";}}
    }
}
