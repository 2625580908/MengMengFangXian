// Historical/developer-only tool: intentionally has no MenuItem registration.
// See Docs/Engineering/Editor-Tools.md before invoking it.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using CuteDefense.Production.Compact;
using CuteDefense.Production.Presentation;

namespace CuteDefense.Production.Editor
{
    public sealed class CompactProbeDriver : MonoBehaviour { void LateUpdate(){CompactVerification.Advance();} }
    [InitializeOnLoad]
    public static class CompactVerification
    {
        const string SessionKey="CompactPlaytest.Verifying",Folder="Reports/Generation/LevelProduction/CompactPlaytest";
        static CompactPlaytest game;static Mouse mouse;static Keyboard keyboard;static int stage,frame=-1,cursor,warmup;
        static double start;static CompactRun witness;static readonly List<string> checks=new List<string>();
        static InputSettings.UpdateMode oldUpdate;static InputSettings.EditorInputBehaviorInPlayMode oldBehavior;static bool changedInput;
        static bool oldBackground;static InputSettings.BackgroundBehavior oldInputBackground;
        static CompactVerification(){if(SessionState.GetBool(SessionKey,false)){start=EditorApplication.timeSinceStartup;EditorApplication.update+=Update;}}
        public static void Start()
        {
            if(EditorApplication.isPlaying)throw new Exception("Verification starts from Edit Mode");
            SessionState.SetBool(SessionKey,true);start=EditorApplication.timeSinceStartup;stage=0;frame=-1;cursor=0;checks.Clear();
            EditorApplication.update-=Update;EditorApplication.update+=Update;
            var window=EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor"));window.Show();window.Focus();window.maximized=true;
            EditorApplication.isPlaying=true;
        }
        static void Require(bool condition,string message){if(!condition)throw new Exception(message);checks.Add(message);}
        static void MouseAt(Vector2 p,bool down){InputSystem.QueueStateEvent(mouse,new MouseState{position=p,buttons=(ushort)(down?1:0)});InputSystem.Update();game.ProcessInput();}
        static void Space(bool down){InputSystem.QueueStateEvent(keyboard,down?new KeyboardState(Key.Space):new KeyboardState());InputSystem.Update();game.ProcessInput();}
        static void Update()
        {
            if(!SessionState.GetBool(SessionKey,false)){EditorApplication.update-=Update;return;}
            if(!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
            var active=UnityEngine.Object.FindFirstObjectByType<CompactPlaytest>();if(!active||active.Battle==null)return;
            game=active;game.externalClock=true;game.Initialize();warmup=20;
            if(!active.GetComponent<CompactProbeDriver>())active.gameObject.AddComponent<CompactProbeDriver>();
            EditorApplication.update-=Update;
        }
        public static void Advance()
        {
            if(!SessionState.GetBool(SessionKey,false))return;
            if(EditorApplication.timeSinceStartup-start>240){Finish(false,"Verification timeout at "+stage);return;}
            if(!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
            if(frame==Time.frameCount)return;frame=Time.frameCount;
            if(warmup-->0)return;
            try
            {
                if(!game){game=UnityEngine.Object.FindFirstObjectByType<CompactPlaytest>();if(!game||game.Battle==null)return;game.externalClock=true;}
                switch(stage)
                {
                    case 0:
                        oldUpdate=InputSystem.settings.updateMode;oldBehavior=InputSystem.settings.editorInputBehaviorInPlayMode;changedInput=true;
                        oldBackground=Application.runInBackground;oldInputBackground=InputSystem.settings.backgroundBehavior;Application.runInBackground=true;InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                        InputSystem.settings.updateMode=InputSettings.UpdateMode.ProcessEventsManually;InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                        mouse=InputSystem.AddDevice<Mouse>();keyboard=InputSystem.AddDevice<Keyboard>();
                        Require(game.Battle.Rules.version=="compact-0.1","Runtime configuration loaded");
                        var p=game.view.WorldToScreenPoint(game.World(new Point3(1.8,3.3,0)));MouseAt(p,true);
                        Debug.Log("COMPACT_MOUSE_DIAG point="+p+" current="+(Mouse.current==mouse)+" pressed="+mouse.leftButton.wasPressedThisFrame+" selected="+game.Battle.Mechanisms[0].selected+" inputs="+game.Battle.Inputs.Count+" screen="+Screen.width+"x"+Screen.height);stage++;break;
                    case 1:
                        Require(game.Battle.Mechanisms[0].selected==1,"Mouse ray activates selector");MouseAt(mouse.position.ReadValue(),false);Space(true);stage++;break;
                    case 2:
                        Require(game.Battle.Phase==CompactPhase.Running,"Space starts wave");Space(false);game.Advance(20);stage=30;break;
                    case 30:Space(true);stage=3;break;
                    case 3:
                        Require(game.Battle.Paused,"Space pauses");var tick=game.Battle.Tick;game.Advance(20);Require(tick==game.Battle.Tick,"Paused runtime remains frozen");Space(false);stage=31;break;
                    case 31:Space(true);stage=4;break;
                    case 4:
                        Require(!game.Battle.Paused,"Space resumes");Space(false);
                        MouseAt(game.view.WorldToScreenPoint(game.World(new Point3(4.325,1.3,-9.725))),true);stage++;break;
                    case 5:
                        Require(game.Battle.Mechanisms[1].moving,"Mouse ray activates rotor");MouseAt(mouse.position.ReadValue(),false);
                        float zoom=game.view.orthographicSize;InputSystem.QueueStateEvent(mouse,new MouseState{position=new Vector2(Screen.width*.7f,Screen.height*.4f),scroll=new Vector2(0,120)});InputSystem.Update();game.ProcessInput();Require(game.view.orthographicSize<zoom,"Mouse wheel zooms");
                        game.Initialize();game.externalClock=true;witness=ProductionJson.Read<CompactRun>(File.ReadAllText(Folder+"/witness.json"));
                        var rules=ProductionJson.Read<CompactRules>(File.ReadAllText(Folder+"/rules.json"));Require(ProductionJson.Hash(rules)==ProductionJson.Hash(game.Battle.Rules),"Unity and batch use identical rules");stage++;break;
                    case 6:
                        for(int n=0;n<100;n++){var b=game.Battle;while(cursor<witness.commands.Length&&witness.commands[cursor].tick==b.Tick){var command=witness.commands[cursor++];bool ok=command.action=="wave"?b.StartWave():b.Switch(command.value);if(ok!=command.accepted)throw new Exception("Runtime replay command mismatch");}if(b.Phase==CompactPhase.Won||b.Phase==CompactPhase.Lost)break;b.Step();}game.Synchronize();
                        if(game.Battle.Phase==CompactPhase.Won||game.Battle.Phase==CompactPhase.Lost){Require(game.Battle.ResultHash()==witness.hash,"Unity full seven-wave replay matches standalone simulation");Require(game.Battle.Leaked==0,"Runtime witness has zero leaks");game.SaveRun();stage++;}break;
                    case 7:
                        ScreenCapture.CaptureScreenshot(Folder+"/runtime-victory.png");stage++;break;
                    case 10:
                        game.Initialize(3);game.externalClock=true;game.Battle.Switch(0);game.Battle.StartWave();
                        while(!game.Battle.Enemies.Any(e=>e.alive&&e.stage==4&&e.distance>3.5)&&game.Battle.Time<100)game.Battle.Step();game.Synchronize();
                        Require(game.Battle.Enemies.Any(e=>e.alive&&e.exposure>3.5),"Heavy enemy visibly reaches high beam stage");stage++;break;
                    case 13:ScreenCapture.CaptureScreenshot(Folder+"/runtime-beam.png");stage++;break;
                    case 16:
                        game.Battle.Switch(1);game.Advance(16);ValidateRider();stage++;break;
                    case 19:ScreenCapture.CaptureScreenshot(Folder+"/runtime-carry.png");stage++;break;
                    case 22:
                        game.Initialize(1);game.externalClock=true;game.Battle.StartWave();game.Advance(440);stage++;break;
                    case 25:ScreenCapture.CaptureScreenshot(Folder+"/runtime-chicken.png");stage++;break;
                    case 28:VerifyRouteSurfaces();stage++;break;
                    case 29:Finish(true,null);break;
                    default:stage++;break;
                }
            }
            catch(Exception ex){Finish(false,ex.ToString());}
        }
        static void ValidateRider()
        {
            var e=game.Battle.Enemies.First(e=>e.alive&&e.stage==4);var mf=game.movingDecks[1].GetComponentsInChildren<MeshFilter>().First(m=>m.name=="Walk surface.004");
            var collider=mf.gameObject.AddComponent<MeshCollider>();collider.sharedMesh=mf.sharedMesh;Physics.SyncTransforms();RaycastHit hit;
            bool valid=collider.Raycast(new Ray(game.World(e.position)+Vector3.up*2,Vector3.down),out hit,3);
            UnityEngine.Object.DestroyImmediate(collider);Require(valid&&Mathf.Abs(hit.point.y-game.World(e.position).y)<.03f,"Mid-rotation enemy is supported by actual bridge mesh");
        }
        static void VerifyRouteSurfaces()
        {
            game.Initialize();game.externalClock=true;var temporary=new List<MeshCollider>();int samples=0,misses=0;
            try
            {
                foreach(var mf in game.layoutRoot.GetComponentsInChildren<MeshFilter>(false))
                {
                    bool road=mf.transform.IsChildOf(game.layoutRoot.Find("01 Catalog roads"));
                    bool deck=mf.name.StartsWith("Walk surface");
                    if(!road&&!deck)continue;var c=mf.gameObject.AddComponent<MeshCollider>();c.sharedMesh=mf.sharedMesh;temporary.Add(c);
                }
                for(int route=0;route<2;route++)
                {
                    if(route==1)game.Battle.Switch(0);game.Synchronize();Physics.SyncTransforms();
                    var r=game.Battle.Rules;var segments=new List<Point3[]> {new[]{r.entry,new Point3(0,3,0)},route==0?new[]{new Point3(0,3,0),new Point3(3.6,3,0)}:new[]{new Point3(0,3,0),new Point3(0,3,-3.6)}};
                    if(route==0)segments.Add(r.pathA);else{segments.Add(r.pathB);segments.Add(new[]{new Point3(2.155,1,-9.725),new Point3(6.495,1,-9.725)});segments.Add(r.exitB);}
                    foreach(var points in segments)for(double d=0;d<=CompactBattle.Length(points);d+=.12)
                    {
                        var p=game.World(CompactBattle.Sample(points,d));var ray=new Ray(p+Vector3.up*.3f,Vector3.down);bool found=false;
                        foreach(var c in temporary){RaycastHit h;if(c.Raycast(ray,out h,.6f)&&Math.Abs(h.point.y-p.y)<.035f){found=true;break;}}samples++;if(!found)misses++;
                    }
                }
            }
            finally{foreach(var c in temporary)if(c)UnityEngine.Object.DestroyImmediate(c);}
            Require(misses==0,"Actual path surfaces support all "+samples+" sampled route centers (misses="+misses+")");
        }
        static void Finish(bool success,string error)
        {
            SessionState.SetBool(SessionKey,false);EditorApplication.update-=Update;
            if(mouse!=null&&mouse.added)InputSystem.RemoveDevice(mouse);if(keyboard!=null&&keyboard.added)InputSystem.RemoveDevice(keyboard);
            if(changedInput){InputSystem.settings.updateMode=oldUpdate;InputSystem.settings.editorInputBehaviorInPlayMode=oldBehavior;Application.runInBackground=oldBackground;InputSystem.settings.backgroundBehavior=oldInputBackground;changedInput=false;}
            Directory.CreateDirectory(Folder);File.WriteAllText(Folder+"/unity-verification.json",ProductionJson.Write(new{success,error,checks,unity=Application.unityVersion,screen=new[]{Screen.width,Screen.height},resultHash=witness==null?null:witness.hash,limitations=new[]{"Synthetic input; human experience not evaluated","No headset test"}}));
            if(game){game.Initialize();game.externalClock=false;}
            if(success)Debug.Log("COMPACT_UNITY_VERIFY_PASS — Unity remains open in playable state");else Debug.LogError("COMPACT_UNITY_VERIFY_FAIL "+error);
        }
    }
}
