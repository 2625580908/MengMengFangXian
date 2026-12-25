using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using CuteDefense.Production.Presentation;
namespace CuteDefense.Production.Editor
{
    public sealed class DesktopProbeDriver : MonoBehaviour
    {void LateUpdate(){DesktopVerification.Advance();}}
    [InitializeOnLoad]
    public static class DesktopVerification
    {
        const string ProbeKey="LevelProduction.DesktopProbe";
        static int stage,frame=-1;static double started;static Mouse mouse;static Keyboard keyboard;
        static ProductionPlayground game;static RunResult witness;static int command;static string selectedTower;static long frozen;static Vector3 cameraPosition;
        static DesktopVerification(){if(SessionState.GetBool(ProbeKey,false)){started=EditorApplication.timeSinceStartup;EditorApplication.update+=Update;}}
        public static void Start()
        {
            ProductionMenu.VerifyBatch();
            SessionState.SetBool(ProbeKey,true);started=EditorApplication.timeSinceStartup;EditorApplication.update-=Update;EditorApplication.update+=Update;
            var gameView=EditorWindow.GetWindow(Type.GetType("UnityEditor.GameView,UnityEditor"));gameView.Show();gameView.Focus();gameView.maximized=true;
            EditorApplication.isPlaying=true;
        }
        static void Require(bool value,string message){if(!value)throw new Exception(message);}
        static void MouseAt(Vector2 position,bool down){InputSystem.QueueStateEvent(mouse,new MouseState{position=position,buttons=(ushort)(down?1:0)});InputSystem.Update();game.ProcessInput();}
        static void KeySpace(bool down){InputSystem.QueueStateEvent(keyboard,down?new KeyboardState(Key.Space):new KeyboardState());InputSystem.Update();game.ProcessInput();}
        static void Update()
        {
            if(!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
            var active=UnityEngine.Object.FindFirstObjectByType<ProductionPlayground>();if(active==null||active.Battle==null)return;
            EditorApplication.update-=Update;active.gameObject.AddComponent<DesktopProbeDriver>();
        }
        public static void Advance()
        {
            try
            {
                if(EditorApplication.timeSinceStartup-started>180)throw new Exception("Desktop probe timeout at stage "+stage);
                if(!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
                if(frame==UnityEngine.Time.frameCount)return;frame=UnityEngine.Time.frameCount;
                if(game==null){game=UnityEngine.Object.FindFirstObjectByType<ProductionPlayground>();if(game==null||game.Battle==null)return;game.externalClock=true;}
                var b=game.Battle;
                switch(stage)
                {
                    case 0:
                        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;InputSystem.runInBackground=true;InputSystem.settings.updateMode=InputSettings.UpdateMode.ProcessEventsManually;Application.runInBackground=true;InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                        mouse=InputSystem.AddDevice<Mouse>();keyboard=InputSystem.AddDevice<Keyboard>();
                        selectedTower=b.Towers[1].slot.id;Physics.SyncTransforms();
                        var p=game.View.WorldToScreenPoint(ProductionBoard.V(b.Towers[1].slot.position));
                        Require(p.x>320*game.UiScale&&p.y>52*game.UiScale&&p.y<Screen.height-82*game.UiScale,"Tower outside interaction viewport "+p);
                        MouseAt(p,true);stage++;break;
                    case 1:
                        Require(game.Selected==selectedTower,"Mouse ray selection failed: expected="+selectedTower+" actual="+game.Selected+" mouse="+mouse.position.ReadValue()+" current="+(Mouse.current==mouse));MouseAt(mouse.position.ReadValue(),false);
                        // Purchase uses the same public command adapter as the visible button; physical GUI click remains human review.
                        game.Send(CommandKind.Upgrade,b.Towers[2].slot.id,"T01-A");Require(b.Gold==b.Spec.initialGold-100,"Purchase adapter failed");KeySpace(true);stage++;break;
                    case 2:
                        Require(b.Phase==BattlePhase.Running,"Space did not start wave");KeySpace(false);b.Step();stage++;break;
                    case 3:KeySpace(true);stage++;break;
                    case 4:
                        Require(b.Paused,"Space did not pause");frozen=b.Tick;b.Step();Require(b.Tick==frozen,"Paused time advanced");KeySpace(false);stage++;break;
                    case 5:KeySpace(true);stage++;break;
                    case 6:
                        Require(!b.Paused,"Space did not resume");KeySpace(false);Physics.SyncTransforms();
                        var node=b.Nodes[b.Mechanisms[0].slot.node].position+new Point3(0,.08,0);MouseAt(game.View.WorldToScreenPoint(ProductionBoard.V(node)),true);stage++;break;
                    case 7:
                        Require(b.Mechanisms[0].Moving,"Mouse did not activate mechanism");MouseAt(mouse.position.ReadValue(),false);
                        cameraPosition=game.View.transform.position;
                        InputSystem.QueueStateEvent(mouse,new MouseState{position=new Vector2(Screen.width*.7f,Screen.height*.4f),scroll=new Vector2(0,120)});InputSystem.Update();game.ProcessInput();stage++;break;
                    case 8:
                        Require(Vector3.Distance(cameraPosition,game.View.transform.position)>.01f,"Wheel did not zoom");
                        game.Initialize();game.externalClock=true;
                        witness=ProductionJson.Read<RunResult>(File.ReadAllText("Reports/Generation/LevelProduction/Generated/Batch-002/recommended-witness.json"));
                        Require(witness.inputHash==ProductionJson.Hash(game.Battle.Spec),"PC scene differs from witness level");
                        Require(witness.catalogHash==ProductionJson.Hash(game.Battle.Catalog),"PC catalog mismatch");stage++;break;
                    case 9:
                        for(int i=0;i<80;i++)
                        {
                            b=game.Battle;
                            while(command<witness.commands.Count&&witness.commands[command].tick==b.Tick){var record=witness.commands[command++];Require(b.Submit(record.command)==record.accepted,"Runtime replay command diverged");}
                            if(b.Tick>=witness.ticks){if(b.Phase.ToString()!=witness.phase)b.Step();break;}
                            b.Step();
                        }
                        if(b.Tick>=witness.ticks)
                        {
                            Require(b.ResultHash()==witness.resultHash,"Runtime witness hash mismatch");
                            game.Initialize();game.externalClock=true;game.Send(CommandKind.StartWave);for(int i=0;i<420;i++)game.Battle.Step();stage++;
                        }
                        break;
                    case 10:
                        Directory.CreateDirectory("Reports/Generation/LevelProduction/Generated/Batch-002");
                        ScreenCapture.CaptureScreenshot("Reports/Generation/LevelProduction/Generated/Batch-002/desktop-preview.png");stage++;break;
                    case 40:
                        var image="Reports/Generation/LevelProduction/Generated/Batch-002/desktop-preview.png";
                        Require(File.Exists(image),"Screenshot capture did not complete");
                        File.WriteAllText("Reports/Generation/LevelProduction/Generated/Batch-002/desktop-verification.json",ProductionJson.Write(new{status="PASS",unity=Application.unityVersion,input="Synthetic Input System device events with explicit update and the actual input adapter in Unity Play Mode",checks=new[]{"mouse ray tower selection","upgrade command adapter","space start pause resume","mouse mechanism switch","mouse wheel zoom","exact witness replay in live playground","render screenshot"},notTested=new[]{"physical GUI button clicks","human legibility and fun","MR/headset"},levelHash=witness.inputHash,catalogHash=witness.catalogHash,resultHash=witness.resultHash,screen=new[]{Screen.width,Screen.height}}));
                        SessionState.SetBool(ProbeKey,false);Debug.Log("PRODUCTION_DESKTOP_VERIFY_PASS");EditorApplication.update-=Update;EditorApplication.Exit(0);break;
                    default:stage++;break;
                }
            }
            catch(Exception ex){SessionState.SetBool(ProbeKey,false);Debug.LogException(ex);EditorApplication.update-=Update;EditorApplication.Exit(1);}
        }
    }
}
