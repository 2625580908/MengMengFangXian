using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CuteDefense.Production.Presentation
{
    public sealed class ProductionPlayground : MonoBehaviour
    {
        public TextAsset levelJson,catalogJson;public Font interfaceFont;
        public float UiScale {get{return Mathf.Clamp(Screen.height/900f,1,2);}}
        public int seed=100,variant;
        public Battle Battle {get;private set;}
        ProductionBoard board; Camera view;
        public string Selected {get{return selected;}}
        public Camera View {get{return view;}}
        public bool externalClock;
        Vector2 panelScroll;string feedback="",difficulty="适中",fun="一般",runId;
        string selected,notice="点击炮塔选择升级，点击黄色机关切换路线。";
        double accumulator;float yaw=0,pitch=53,distance=13;int speed=1;
        GUIStyle title,label,small,button;Font font;
        BattleCommand queued;
        int lastWave=-1;bool saved;
        public void Initialize()
        {
            if(board!=null){board.gameObject.SetActive(false);Destroy(board.gameObject);}
            var catalog=catalogJson!=null?ProductionJson.Read<RuleCatalog>(catalogJson.text):CatalogFactory.Create();
            var spec=levelJson!=null?ProductionJson.Read<LevelSpec>(levelJson.text):CandidateGenerator.Create(catalog,seed,variant);
            Battle=new Battle(spec,catalog,false);selected=null;queued=null;accumulator=0;lastWave=-1;saved=false;
            var root=new GameObject("Generated battlefield");root.transform.SetParent(transform,false);board=root.AddComponent<ProductionBoard>();board.Build(Battle);
            if(view==null)
            {
                var existing=Camera.main;view=existing!=null?existing:new GameObject("Production camera").AddComponent<Camera>();
                view.tag="MainCamera";view.clearFlags=CameraClearFlags.SolidColor;view.backgroundColor=new Color(.055f,.085f,.13f);view.nearClipPlane=.05f;view.farClipPlane=100;
                if(FindFirstObjectByType<Light>()==null){var light=new GameObject("Production light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.6f;light.transform.rotation=Quaternion.Euler(48,-30,0);}
                RenderSettings.ambientLight=new Color(.5f,.55f,.65f);
            }
            PositionCamera();
        }
        void Start(){if(Battle==null)Initialize();}
        void PositionCamera()
        {
            if(view==null)return;view.rect=new Rect(Mathf.Min(.48f,320f*UiScale/Screen.width),0,1-Mathf.Min(.48f,320f*UiScale/Screen.width),1);var focus=new Vector3(0,0,1);view.transform.position=focus+Quaternion.Euler(pitch,yaw,0)*new Vector3(0,0,-distance);view.transform.LookAt(focus);
        }
        public void ProcessInput()
        {
            if(Battle==null)return;PositionCamera();var mouse=Mouse.current;var keyboard=Keyboard.current;
            if(mouse!=null)
            {
                var p=mouse.position.ReadValue();bool overPanel=p.x<320*UiScale||p.y>Screen.height-82*UiScale||p.y<52*UiScale;
                if(!overPanel)
                {
                    if(mouse.rightButton.isPressed){var d=mouse.delta.ReadValue();yaw+=d.x*.25f;pitch=Mathf.Clamp(pitch-d.y*.2f,25,80);PositionCamera();}
                    float scroll=mouse.scroll.ReadValue().y;if(scroll!=0){distance=Mathf.Clamp(distance-scroll*.015f,7,23);PositionCamera();}
                    if(mouse.leftButton.wasPressedThisFrame)
                    {
                        RaycastHit hit;if(Physics.Raycast(view.ScreenPointToRay(p),out hit,100))
                        {var item=hit.collider.GetComponent<ProductionSelectable>();if(item!=null){if(item.mechanism)Switch(item.id);else selected=item.id;}else selected=null;}
                    }
                }
            }
            if(keyboard!=null){if(keyboard.spaceKey.wasPressedThisFrame){if(Battle.Phase==BattlePhase.Preparing)Send(CommandKind.StartWave);else TogglePause();}if(keyboard.escapeKey.wasPressedThisFrame)selected=null;}
        }
        void Update()
        {
            if(Battle==null)return;PositionCamera();if(!externalClock)ProcessInput();
            if(!externalClock&&Battle.Phase==BattlePhase.Running&&!Battle.Paused)
            {
                accumulator+=Math.Min(UnityEngine.Time.unscaledDeltaTime,.1f)*speed;
                while(accumulator>=Battle.Catalog.tickSeconds){Battle.Step();accumulator-=Battle.Catalog.tickSeconds;if(Battle.Phase!=BattlePhase.Running)break;}
            }
            else if(!externalClock&&Battle.Phase==BattlePhase.Preparing&&!Battle.Paused)
            {
                accumulator+=Math.Min(UnityEngine.Time.unscaledDeltaTime,.1f);while(accumulator>=Battle.Catalog.tickSeconds){Battle.Step();accumulator-=Battle.Catalog.tickSeconds;}
            }
            if(queued!=null&&!Battle.Paused){var m=Battle.Mechanisms.First(x=>x.slot.id==queued.subject);if(!m.Moving&&Battle.Time>=m.readyAt){var c=queued;queued=null;Battle.Submit(c);}}
            if(lastWave!=Battle.Wave){lastWave=Battle.Wave;notice=Battle.Phase==BattlePhase.Won?"防守完成。可以重开尝试不同投资。":Battle.Phase==BattlePhase.Running?"当前波："+Battle.Spec.waves[Battle.Wave].intent:"准备下一波：查看队伍，调整升级和初始路线。";}
            if((Battle.Phase==BattlePhase.Won||Battle.Phase==BattlePhase.Lost)&&!saved){SaveRun();saved=true;}
            board.Synchronize(selected);
        }
        public void Send(CommandKind kind,string subject=null,string value=null,int choice=0)
        {
            bool ok=Battle.Submit(new BattleCommand{kind=kind,subject=subject,value=value,choice=choice});
            if(!ok)notice="操作未执行："+Battle.Commands.Last().reason;
            else if(kind==CommandKind.StartWave)notice="当前波："+Battle.Spec.waves[Battle.Wave].intent;
            else if(kind==CommandKind.Upgrade)notice="已升级："+Battle.Towers.First(t=>t.slot.id==subject).weapon.name;
        }
        public void TogglePause(){Send(Battle.Paused?CommandKind.Resume:CommandKind.Pause);}
        public void Switch(string id)
        {
            var m=Battle.Mechanisms.First(x=>x.slot.id==id);
            if(Battle.Paused){queued=new BattleCommand{kind=CommandKind.Switch,subject=id,choice=1-m.selected};notice="已安排切换，恢复后按冷却执行。";return;}
            Send(CommandKind.Switch,id,null,1-m.selected);
        }
        void Styles()
        {
            if(title!=null)return;
            font=interfaceFont!=null?interfaceFont:Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","Arial Unicode MS","Heiti SC","Arial"},18);
            title=new GUIStyle(GUI.skin.label){font=font,fontSize=23,fontStyle=FontStyle.Bold,wordWrap=true};title.normal.textColor=Color.white;
            label=new GUIStyle(GUI.skin.label){font=font,fontSize=16,wordWrap=true};label.normal.textColor=new Color(.84f,.91f,.97f);
            small=new GUIStyle(label){fontSize=13};
            button=new GUIStyle(GUI.skin.button){font=font,fontSize=15,wordWrap=true,padding=new RectOffset(8,8,7,7)};
        }
        void OnGUI()
        {
            if(Battle==null)return;Styles();var previousMatrix=GUI.matrix;GUI.matrix=Matrix4x4.Scale(Vector3.one*UiScale);float width=Screen.width/UiScale,height=Screen.height/UiScale;
            var previousColor=GUI.color;GUI.color=new Color(.055f,.09f,.13f,1);GUI.DrawTexture(new Rect(0,0,320,height),Texture2D.whiteTexture);GUI.color=previousColor;
            GUI.Box(new Rect(10,10,300,height-20),GUIContent.none);
            GUILayout.BeginArea(new Rect(24,22,272,height-40));
            panelScroll=GUILayout.BeginScrollView(panelScroll,false,false);
            GUILayout.Label("防线 · 关卡实验室",title);GUILayout.Label(Battle.Spec.title,label);GUILayout.Space(10);
            GUILayout.Label("生命 "+Battle.Lives+" / "+Battle.Spec.initialLives+"     金币 "+Battle.Gold,label);
            GUILayout.Label("波次 "+Math.Min(Battle.Wave+1,Battle.Spec.waves.Length)+" / "+Battle.Spec.waves.Length+"     "+(Battle.Paused?"暂停":PhaseLabel()),label);
            GUILayout.Space(10);
            if(Battle.Phase==BattlePhase.Preparing)
            {
                var wave=Battle.Spec.waves[Battle.Wave];GUILayout.Label("下一波 · "+wave.intent,label);
                foreach(var g in wave.groups){var e=Battle.Catalog.enemies.First(x=>x.id==g.enemy);GUILayout.Label(e.name+" × "+g.count+"  （"+g.at+"秒起）",small);}
                if(GUILayout.Button("开始这一波  [空格]",button))Send(CommandKind.StartWave);
            }
            else if(Battle.Phase==BattlePhase.Running&&GUILayout.Button(Battle.Paused?"继续  [空格]":"暂停  [空格]",button))TogglePause();
            GUILayout.BeginHorizontal();if(GUILayout.Button(speed==1?"● 1 倍速":"1 倍速",button))speed=1;if(GUILayout.Button(speed==2?"● 2 倍速":"2 倍速",button))speed=2;GUILayout.EndHorizontal();
            GUILayout.Space(14);
            GUILayout.BeginHorizontal();
            for(int i=0;i<Battle.Towers.Count;i++){var t=Battle.Towers[i];if(GUILayout.Button((i+1)+"号",button))selected=t.slot.id;}
            GUILayout.EndHorizontal();
            var tower=Battle.Towers.FirstOrDefault(t=>t.slot.id==selected);
            if(tower!=null)
            {
                GUILayout.Label(tower.weapon.name,title);GUILayout.Label("射程 "+tower.weapon.range.ToString("F1")+"  ·  "+tower.weapon.damage+"伤 / "+tower.weapon.interval+"秒",small);
                foreach(var id in tower.slot.upgrades)
                {
                    var w=Battle.Catalog.weapons.First(x=>x.id==id);if(w.parentId!=tower.weapon.id)continue;
                    GUI.enabled=Battle.Gold>=w.cost;
                    if(GUILayout.Button(w.name+"  ·  "+w.cost+" 金",button))Send(CommandKind.Upgrade,tower.slot.id,w.id);GUI.enabled=true;
                    GUILayout.Label(WeaponHelp(w),small);
                }
                GUI.enabled=Battle.Phase==BattlePhase.Preparing;
                GUILayout.Label("波间目标原则",small);
                GUILayout.BeginHorizontal();if(GUILayout.Button("终点优先",button))Send(CommandKind.Target,tower.slot.id,"First");if(GUILayout.Button("重甲优先",button))Send(CommandKind.Target,tower.slot.id,"Armor");GUILayout.EndHorizontal();
                GUI.enabled=Battle.Phase==BattlePhase.Preparing&&tower.spent>0;
                if(GUILayout.Button("重配（返还 "+(Battle.Wave==0?100:80)+"%）",button))Send(CommandKind.Refund,tower.slot.id);GUI.enabled=true;
            }
            else GUILayout.Label("点击地图上的炮塔查看升级。塔位固定，分支决定职责。",label);
            GUILayout.Space(12);
            foreach(var m in Battle.Mechanisms)
            {
                string state=m.Moving?(m.waitingClear?"等待通行清空":"切换中"):m.selected==0?"A 路":"B 路";double cd=Math.Max(0,m.readyAt-Battle.Time);
                GUI.enabled=!m.Moving&&cd<=0; if(GUILayout.Button(m.definition.name+"  ·  "+state+(cd>0?"  "+cd.ToString("F1")+"s":"  ⇄"),button))Switch(m.slot.id);GUI.enabled=true;
            }
            if(queued!=null&&GUILayout.Button("取消待执行切换",button))queued=null;
            GUILayout.Space(12);
            if(GUILayout.Button("重新开始本关",button)){SaveRun();Initialize();}
            GUILayout.Label("左键选择与操作\n右键拖动旋转视角 · 滚轮缩放",small);
            if(Battle.Phase==BattlePhase.Won||Battle.Phase==BattlePhase.Lost)
            {
                GUILayout.Space(12);GUILayout.Label("记录这次体验（可选）",label);
                GUILayout.BeginHorizontal();foreach(var option in new[]{"太简单","适中","太难"})if(GUILayout.Button((difficulty==option?"●":"")+option,button))difficulty=option;GUILayout.EndHorizontal();
                GUILayout.BeginHorizontal();foreach(var option in new[]{"有趣","一般","重复"})if(GUILayout.Button((fun==option?"●":"")+option,button))fun=option;GUILayout.EndHorizontal();
                feedback=GUILayout.TextArea(feedback,1800,GUILayout.MinHeight(55));
                if(GUILayout.Button("保存体验反馈",button))SaveFeedback();
            }
            GUILayout.EndScrollView();GUILayout.EndArea();
            GUI.Box(new Rect(324,12,Math.Max(100,width-338),62),GUIContent.none);GUI.Label(new Rect(338,21,Math.Max(80,width-360),50),notice,label);
            if(Battle.Phase==BattlePhase.Won||Battle.Phase==BattlePhase.Lost)GUI.Label(new Rect(350,height/2-30,500,80),Battle.Phase==BattlePhase.Won?"防守成功":"防线失守 · 调整策略后再试",title);
            GUI.Label(new Rect(328,height-40,width-340,30),"校准试玩 · 难度与乐趣等待你的反馈",small);
            GUI.matrix=previousMatrix;
        }
        string PhaseLabel(){return Battle.Phase==BattlePhase.Preparing?"准备":Battle.Phase==BattlePhase.Running?"进行中":Battle.Phase==BattlePhase.Won?"完成":"失败";}
        static string WeaponHelp(WeaponDefinition w)
        {if(w.corrosion>0)return "削减护甲，帮助后续炮塔接力。";if(w.slow>0)return "范围减速，延长友塔输出窗口。";if(w.stun>0)return "首撞震荡与短暂停顿。";if(w.armorIgnore>.5)return "单发穿甲，适合厚目标。";if(w.focusAfter>0)return "持续锁定同一目标后增伤。";if(w.attack==AttackKind.Blast)return "范围爆发，适合密集小兵。";if(w.attack==AttackKind.Rolling)return "沿直线道路贯穿多个目标。";return "快速射击，适合低甲和补刀。";}
        void SaveRun()
        {
            if(Battle==null||Battle.Commands.Count==0)return;
            try{string dir=Path.Combine(Application.persistentDataPath,"LevelProductionRuns");Directory.CreateDirectory(dir);File.WriteAllText(Path.Combine(dir,(runId=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"))+".json"),ProductionJson.Write(new{level=Battle.Spec,catalogHash=ProductionJson.Hash(Battle.Catalog),inputHash=ProductionJson.Hash(Battle.Spec),ticks=Battle.Tick,commands=Battle.Commands,events=Battle.Events,resultHash=Battle.ResultHash(),phase=Battle.Phase,lives=Battle.Lives}));}
            catch(Exception ex){Debug.LogWarning("Could not save playtest log: "+ex.Message);}
        }
        void SaveFeedback()
        {
            try
            {
                string dir=Path.Combine(Application.persistentDataPath,"LevelProductionRuns");Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir,(runId??DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"))+"-feedback.json"),ProductionJson.Write(new FeedbackRecord{levelId=Battle.Spec.id,inputHash=ProductionJson.Hash(Battle.Spec),runId=runId,comment=difficulty+" / "+fun+" / "+feedback,attempt=1,accepted=false}));
                notice="体验反馈已保存在本机，下次修改可对应这次试玩。";
            }
            catch(Exception ex){notice="保存失败："+ex.Message;}
        }
        void OnApplicationQuit(){if(!saved)SaveRun();}
    }
}
