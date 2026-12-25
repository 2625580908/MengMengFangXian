using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CuteDefense.Chapter1;
using CuteDefense.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Explicit batch entry: Chapter1M5IsolationChecks.Run, without -quit. Copy into Editor only when no other Play run is active.
// Real Chapter1_3 first wave twice. Only attack Behaviours are suspended; no stats, clocks, occupancy or victory are simulated.
[InitializeOnLoad]
public static class Chapter1M5IsolationChecks
{
    const string Active = "Chapter1M5Isolation.Active", Progress = "CuteDefense.Chapter1.Completed", ScenePath = "Assets/_Game/Scenes/Chapter1_3.unity";
    static Report r; static Chapter1UI ui; static StatusManager manager, oldManager; static TabletopMechanism m1, m5;
    static int m1Button, m5Button, frame = -1; static double transition, frameAt; static bool finishing, entering;
    static readonly List<MonoBehaviour> disabled = new List<MonoBehaviour>();
    static readonly Dictionary<EnemyPathFollower, Seen> seen = new Dictionary<EnemyPathFollower, Seen>();
    static double Now => EditorApplication.timeSinceStartup;
    static Round Result => r.rounds[r.rounds.Count - 1];
    static Chapter1M5IsolationChecks()
    {
        if (!SessionState.GetBool(Active, false)) return;
        try { r = JsonUtility.FromJson<Report>(File.ReadAllText(SessionState.GetString(Active + ".path", ""))); entering = r.stage == "enter"; finishing = r.stage == "exit"; transition = frameAt = Now; Hook(); }
        catch { }
        EditorApplication.delayCall += Resume;
    }
    public static void Run()
    {
        Require(Application.isBatchMode && !EditorApplication.isPlayingOrWillChangePlaymode && !SessionState.GetBool(Active, false), "Start an explicit isolated batch in Edit Mode");
        string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../SetupEvidence/chapter1-remaining-scenes-20261022")); Directory.CreateDirectory(folder);
        r = new Report { path = Path.Combine(folder, "m5-isolation-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0,8) + ".json"), started = DateTime.UtcNow.ToString("O"),
            hadProgress = PlayerPrefs.HasKey(Progress), progress = PlayerPrefs.GetInt(Progress, 0), capture = Time.captureDeltaTime, scale = Time.timeScale, vsync = QualitySettings.vSyncCount, fps = Application.targetFrameRate };
        SessionState.SetString(Active + ".path", r.path); SessionState.SetBool(Active + ".had", r.hadProgress); SessionState.SetInt(Active + ".progress", r.progress); SessionState.SetBool(Active, true);
        transition = frameAt = Now; Hook(); Save();
        try { for (int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++) Require(!UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty, "Save open scenes first"); EditorSceneManager.OpenScene(ScenePath); EditorApplication.EnterPlaymode(); }
        catch (Exception e) { Finish(e.ToString()); }
    }
    static void Hook()
    {
        EditorApplication.update -= Tick; EditorApplication.update += Tick; EditorApplication.playModeStateChanged -= State; EditorApplication.playModeStateChanged += State;
        Application.logMessageReceived -= Capture; Application.logMessageReceived += Capture;
    }
    static void Resume()
    {
        try { if (r == null) r = JsonUtility.FromJson<Report>(File.ReadAllText(SessionState.GetString(Active + ".path", ""))); Hook(); if (finishing) { if (!EditorApplication.isPlayingOrWillChangePlaymode) Exit(); } else if (entering) { if (r.stage == "enter" && EditorApplication.isPlaying) Entered(); } else Finish("Unexpected mid-fixture domain reload"); }
        catch (Exception e) { Application.logMessageReceived -= Capture; RestoreProgress(); SessionState.SetBool(Active, false); Debug.LogException(e); EditorApplication.Exit(1); }
    }
    static void State(PlayModeStateChange state)
    {
        if (r == null) return;
        if (state == PlayModeStateChange.EnteredPlayMode && r.stage == "enter") Entered();
        if (state == PlayModeStateChange.ExitingPlayMode && !finishing) Finish("Unexpected Play exit", false);
        if (state == PlayModeStateChange.EnteredEditMode && finishing) Exit();
    }
    static void Entered() { Time.captureDeltaTime = 0; Time.timeScale = 1; QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; r.stage = "load"; transition = frameAt = Now; Save(); }
    static void Tick()
    {
        if (r == null || !SessionState.GetBool(Active, false)) return;
        if (EditorApplication.isPlaying) EditorApplication.QueuePlayerLoopUpdate();
        try
        {
            if (finishing) { if (!EditorApplication.isPlayingOrWillChangePlaymode || Now-transition>20) Exit(); return; }
            Require((DateTime.UtcNow-DateTime.Parse(r.started, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)).TotalSeconds < 180, "180-second wall timeout");
            Require(r.errors.Count == 0, "Game/SDK/checker error captured");
            if (!EditorApplication.isPlaying) { Require(Now-transition<20, "Play entry timeout"); return; }
            Require(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Chapter1_3", "Unexpected scene navigation");
            if (frame == Time.frameCount) { Require(Now-frameAt<20, "Player loop stalled"); return; } frame = Time.frameCount; frameAt = Now;
            if (r.stage == "load") { Ready(); return; }
            Require(manager.Phase != LevelPhase.Lost && manager.Phase != LevelPhase.Won, "Fixture reached an unexpected terminal phase");
            if (r.stage == "prepare")
            {
                if (manager.CanStartRound && !m1.IsMoving && m1.Alternate && m1.RemainingCooldown<=0 && ui.startWave.interactable)
                { Result.startTime=Time.time; Click(ui.startWave,"start-first-wave"); Require(manager.Phase==LevelPhase.Combat && LevelStatus.Round==1,"Real start did not enter wave1"); r.stage="observe"; Save(); }
                return;
            }
            Require(Time.time-Result.startTime<60,"First-wave M5 observation exceeded 60 game seconds");
            Observe();
            if (Result.liveExit && (r.rounds.Count==1 ? Result.headWait && Result.deadlineRelease : Result.earlyRelease))
            {
                Result.completed=true; Log("case-complete","living exit; fixture does not claim a defended wave");
                if (r.rounds.Count==2) { Finish(null); return; }
                oldManager=manager; r.stage="load"; transition=Now; Click(ui.restart,"real-restart"); Save();
            }
        }
        catch (Exception e) { Finish(e.ToString()); }
    }
    static void Ready()
    {
        Require(Now-transition<20,"Scene/restart initialization timeout");
        if (Time.timeSinceLevelLoad<.1f || StatusManager.Current==null || LevelContext.Current==null || !LevelContext.Current.Ready || ReferenceEquals(StatusManager.Current,oldManager)) return;
        ui=Object.FindObjectsByType<Chapter1UI>(FindObjectsSortMode.None).Single(x=>!x.mainMenu && x.levelIndex==3); manager=StatusManager.Current;
        Require(manager.Phase==LevelPhase.Preparing && LevelStatus.Round==0 && LevelStatus.EnemyBaseList.Count==0 && manager.PreparationRemaining>9,"Fresh first-wave preparation missing");
        var first=LevelContext.Current.definition.waves.rounds[0]; Require(first.groups.Sum(x=>x.count)==4,"Fixture expects the actual four-enemy first wave");
        r.configuration=JsonUtility.ToJson(first); r.enemyStats=JsonUtility.ToJson(first.groups[0].enemy.Resolve());
        foreach (var attack in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Where(x=>x.isActiveAndEnabled && (x is TurretShoot || x is TurretLazer || x is TurretThrowStone || x is TurrentAOE)))
        { disabled.Add(attack); r.disabledAttacks.Add(attack.GetType().Name+":"+attack.name); attack.enabled=false; attack.CancelInvoke(); attack.StopAllCoroutines(); }
        m1Button=Array.FindIndex(ui.mechanismBindings,x=>x.chapterOneKind==ChapterOneMechanismKind.M1); m5Button=Array.FindIndex(ui.mechanismBindings,x=>x.chapterOneKind==ChapterOneMechanismKind.M5);
        Require(m1Button>=0 && m5Button>=0,"Real M1/M5 UI bindings missing"); m1=ui.mechanismBindings[m1Button]; m5=ui.mechanismBindings[m5Button];
        Require(m5.OccupiedUnits==0 && m1.ReservedUnits==0,"Restart retained ownership");
        r.rounds.Add(new Round { mode=r.rounds.Count==0?"natural-deadline":"UI-early-release" }); seen.Clear();
        r.stage="prepare"; Log("ready",Result.mode+"; attacks suspended, original stats retained");
        if (!m1.Alternate) Click(ui.operations[m1Button],"select-B"); Save();
    }
    static void Observe()
    {
        Require(LevelStatus.Round==1 && Time.timeScale==1 && Time.captureDeltaTime==0,"Fixture clock/round changed");
        if (m5.OccupantCount>0 && !Result.entered)
        { Result.entered=true; Result.firstObserved=Time.time; Result.deadline=m5.HoldDeadline; Require(Result.deadline-Time.time>1.8f && Result.deadline-Time.time<=2.001f,"First-entry deadline is not two seconds"); Log("occupied","deadline="+Result.deadline); }
        if (m5.OccupantCount>0 && Result.entered) Require(Mathf.Abs(m5.HoldDeadline-Result.deadline)<.001f,"Occupied gate extended its deadline");
        foreach (var enemy in LevelStatus.EnemyBaseList.Where(x=>x!=null && !x.isdead && x.CurrentHealth>0).ToArray())
        {
            var path=enemy.GetComponent<EnemyPathFollower>(); if (path==null || !path.IsOnRoad) continue;
            Require(Mathf.Abs(enemy.CurrentHealth-enemy.startHealth)<.001f,"Attack isolation did not preserve enemy HP");
            bool onGate=TabletopLevel.Instance.Graph.roads[path.RoadIndex].mechanism==m5.id;
            if (seen.TryGetValue(path,out var previous) && previous.version==enemy.SpawnVersion && previous.onGate && !onGate)
            { if (!Result.liveExit) Log("living-exit","HP="+enemy.CurrentHealth+" road="+path.RoadIndex); Result.liveExit=true; Result.exitTime=Time.time; }
            seen[path]=new Seen { version=enemy.SpawnVersion,onGate=onGate };
            if (onGate && path.Waiting && !path.Paused && !enemy.IsCrowdControlled && !m5.IsReleasing && m5.RemainingHold>0 && path.Distance>=TabletopLevel.Instance.Graph.Length(path.RoadIndex)-.001f)
            { if (!Result.headWait) Log("head-wait","remaining="+m5.RemainingHold+" HP="+enemy.CurrentHealth); Result.headWait=true; }
        }
        if (r.rounds.Count==1 && m5.OccupantCount>0 && m5.IsReleasing && Time.time>=Result.deadline && !Result.deadlineRelease)
        { Result.deadlineRelease=true; Result.releaseTime=Time.time; Log("natural-release","deadline="+Result.deadline); }
        if (r.rounds.Count==2 && Result.headWait && !Result.earlyRelease && m5.OccupantCount>0 && !m5.IsReleasing && m5.RemainingHold>0)
        { Result.releaseTime=Time.time; Click(ui.operations[m5Button],"UI-early-release"); Require(m5.IsReleasing && m5.LastOperationRejection==MechanismRejection.None && Result.releaseTime<Result.deadline,"Actual early-release button failed"); Result.earlyRelease=true; Save(); }
    }
    static void Click(UnityEngine.UI.Button button,string action) { Require(button!=null && button.gameObject.activeInHierarchy && button.interactable,"UI button unavailable: "+action); Log("before-"+action,""); button.onClick.Invoke(); Log("after-"+action,""); }
    static void Require(bool ok,string message) { if (!ok) throw new InvalidOperationException(message); }
    static void RestoreProgress() { if (SessionState.GetBool(Active+".had",false)) PlayerPrefs.SetInt(Progress,SessionState.GetInt(Active+".progress",0)); else PlayerPrefs.DeleteKey(Progress); PlayerPrefs.Save(); }
    static void Restore()
    {
        foreach (var attack in disabled) if (attack!=null) attack.enabled=true;
        RestoreProgress(); Time.captureDeltaTime=r.capture; Time.timeScale=r.scale; QualitySettings.vSyncCount=r.vsync; Application.targetFrameRate=r.fps;
    }
    static void Finish(string error,bool stop=true)
    {
        if (finishing) return; finishing=true; r.stage="exit"; transition=Now; if (error!=null) r.errors.Add(error);
        Restore(); Save(); if (stop && EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.ExitPlaymode(); else if (!EditorApplication.isPlayingOrWillChangePlaymode) Exit();
    }
    static void Exit()
    {
        Restore(); r.progressRestored=PlayerPrefs.HasKey(Progress)==r.hadProgress && (!r.hadProgress || PlayerPrefs.GetInt(Progress)==r.progress);
        r.passed=r.rounds.Count==2 && r.rounds.All(x=>x.completed) && r.errors.Count==0 && r.progressRestored; r.finished=DateTime.UtcNow.ToString("O"); r.stage="finished"; Save(); SessionState.SetBool(Active,false);
        EditorApplication.update-=Tick; EditorApplication.playModeStateChanged-=State; Application.logMessageReceived-=Capture;
        Debug.Log("M5_ISOLATION_"+(r.passed?"PASS ":"FAIL ")+r.path+"; not level victory/balance; unresolved editor infrastructure="+r.infrastructure.Count); EditorApplication.Exit(r.passed?0:1);
    }
    static void Capture(string message,string stack,LogType type)
    {
        if (r==null || !SessionState.GetBool(Active,false) || (type!=LogType.Error && type!=LogType.Exception && type!=LogType.Assert)) return;
        bool known=type!=LogType.Assert && message!=null && stack!=null && stack.Replace('\\','/').IndexOf("Assets/_Game",StringComparison.OrdinalIgnoreCase)<0 &&
            ((message.StartsWith("ArgumentOutOfRangeException:",StringComparison.Ordinal) && stack.Contains("UnityEditor.Search.SearchDatabase.GetDefaultSearchDatabase (") && stack.Contains("UnityEditor.Search.SearchInit.IndexationOnStartup (")) ||
            (message.StartsWith("connection.state_change",StringComparison.Ordinal) && message.Contains("oldState=Connecting newState=Failed") && message.Contains("WebSocketException: Unable to connect to the remote server (after 10 attempts)") && stack.Contains("Unity.Relay.Editor.RelayService") && stack.Contains("Unity.AI.Tracing")));
        (known?r.infrastructure:r.errors).Add(type+": "+message+"\n"+stack); Log(known?"editor-infrastructure":"runtime-error",message+"\n"+stack);
    }
    static void Log(string action,string detail) { File.AppendAllText(r.path+".log",JsonUtility.ToJson(new Entry { action=action,detail=detail,time=Time.time,frame=Time.frameCount,caseNumber=r.rounds.Count,occupied=m5!=null?m5.OccupantCount:0 })+Environment.NewLine); Save(); }
    static void Save() { File.WriteAllText(r.path,JsonUtility.ToJson(r,true)); }
    [Serializable] sealed class Report
    {
        public string scope="Isolated real Play M5 test, attacks temporarily suspended. Not chapter victory, budget/balance, controller/hand or SDK acceptance. Exact known Editor Search/AI relay errors remain separate and unresolved.";
        public string path,started,finished,stage="enter",configuration,enemyStats; public bool hadProgress,progressRestored,passed; public int progress,vsync,fps; public float capture,scale;
        public List<Round> rounds=new List<Round>(); public List<string> disabledAttacks=new List<string>(),errors=new List<string>(),infrastructure=new List<string>();
    }
    [Serializable] sealed class Round { public string mode; public float startTime,firstObserved,deadline,releaseTime,exitTime; public bool entered,headWait,deadlineRelease,earlyRelease,liveExit,completed; }
    [Serializable] sealed class Entry { public string action,detail; public float time; public int frame,caseNumber,occupied; }
    sealed class Seen { public int version; public bool onGate; }
}
