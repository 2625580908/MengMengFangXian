using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum LevelPhase { Preparing, Combat, Won, Lost }

public class StatusManager : MonoBehaviour
{
    [Header("Round Spawner")]
    public List<RoundSpawner> roundSpawners = new List<RoundSpawner>();
    private int totalRoundNum = 0;
    [Header("Parameters,ignore")]
    [SerializeField] private bool wavesAllOut = true;
    public static StatusManager Current { get; private set; }
    public LevelPhase Phase { get; private set; } = LevelPhase.Preparing;
    private float preparationEndsAt;
    private int settledRound;
    public float PreparationRemaining => Phase == LevelPhase.Preparing ? Mathf.Max(0f, preparationEndsAt - Time.time) : 0f;
    public bool CanStartRound => initialized && !LevelStatus.Die && Phase == LevelPhase.Preparing
        && PreparationRemaining <= 0f && LevelStatus.Round < LevelStatus.TotalRound
        && !HasEnemies && SpawnersReady
        && (CompactSampleLesson.Current == null || CompactSampleLesson.Current.CanStartRound);
    private bool HasEnemies
    {
        get
        {
            LevelStatus.EnemyBaseList.RemoveAll(enemy => enemy == null);
            return LevelStatus.EnemyBaseList.Count > 0;
        }
    }
    private bool SpawnersReady
    {
        get
        {
            bool hasRound = false;
            foreach (var spawner in roundSpawners)
            {
                if (!spawner.waveAllOut) return false;
                if (spawner.roundList == null || spawner.roundList.rounds == null) continue;
                if (LevelStatus.Round < spawner.roundList.rounds.Count)
                {
                    if (!spawner.ReadyToSpawn) return false;
                    hasRound = true;
                }
            }
            return hasRound;
        }
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic() { Current = null; }
    void OnDestroy() { if (Current == this) Current = null; }
    private bool initialized;
    public List<Wave> previewWaves = new List<Wave>();

    [Header("Enemy")]
    public List<EnemyBase> enemyList;

    private void Awake()
    {
        Current = this;
        Phase = LevelPhase.Preparing;
        preparationEndsAt = Time.time + 10f;
        LevelStatus.ResetForLevel();
        roundSpawners.RemoveAll(spawner => spawner == null);
        if (roundSpawners.Count == 0)
        {
            roundSpawners.AddRange(FindObjectsByType<RoundSpawner>(FindObjectsSortMode.None));
        }

        foreach (RoundSpawner go in roundSpawners)
        {
            if (!go.EnsureRoundDataLoaded())
            {
                Debug.LogError($"No valid round data is available for {go.name} in {SceneManager.GetActiveScene().name}.", go);
                continue;
            }

            if (totalRoundNum < go.roundList.rounds.Count)
            {
                totalRoundNum = go.roundList.rounds.Count;
            }
            go.SetStatusManager(this);
        }
        LevelStatus.MoneyInit = true;
        LevelStatus.TotalRound = totalRoundNum;
        LevelStatus.Round = 0;
        var context = CuteDefense.Runtime.LevelContext.Current;
        if (context != null) context.RequireReady();
        else foreach (var tower in FindObjectsByType<TurretLevel>(FindObjectsSortMode.None)) tower.currentLevel = 1;
        LevelStatus.Lives = context != null ? context.Config.StartLives : 20;
        LevelStatus.Money = context != null ? context.Config.StartMoney : 400;
    }
    private void Start()
    {
        GameEvents.Instance.OnStatusManagerInit += StatusManagerInit;

        if (SceneManager.GetActiveScene().name == "Level_1_3") {
            return;
        }
        StatusManagerInit();
    }
    private void OnDisable()
    {
        if (GameEvents.Instance != null)
        {
            GameEvents.Instance.OnStatusManagerInit -= StatusManagerInit;
            GameEvents.Instance.OnSpawnRound -= TrySpawnARound;
            GameEvents.Instance.OnSwitchPath -= RecalculateAllEnemiesPath;
        }
        StopAllCoroutines();
        CancelInvoke();
    }

    public void StatusManagerInit()
    {
        if (initialized || Phase == LevelPhase.Won || Phase == LevelPhase.Lost)
            return;
        initialized = true;
        //GameEvents.Instance.UpdateDisplay();  //This line somehow doesn't work
        GameEvents.Instance.OnSpawnRound += TrySpawnARound;
        GameEvents.Instance.OnSwitchPath += RecalculateAllEnemiesPath;
        InvokeRepeating(nameof(CalculateAllEnemiesDistance), 1f, 0.5f);
        //PreviewEnemy();
        Invoke(nameof(PreviewEnemy), 0.1f);
        enemyList = LevelStatus.EnemyBaseList;
        Time.timeScale= 1f;
    }

    public void TrySpawnARound()
    {
        if (!CanStartRound) return;
        Phase = LevelPhase.Combat;
        wavesAllOut = false;
        LevelStatus.Round++;
        foreach (RoundSpawner spawner in roundSpawners)
            spawner.StartRoundForManager();
        GameEvents.Instance?.UpdateDisplay();
        GameEvents.Instance?.RoundSpawned();
    }

    private void Update()
    {
        CheckRoundClear();
    }

    // The manager owns both phase transitions and the single reward for the global round.
    private void CheckRoundClear()
    {
        if (LevelStatus.Die || LevelStatus.Lives <= 0)
        {
            NotifyLost();
            return;
        }
        if (Phase != LevelPhase.Combat) return;
        wavesAllOut = true;
        foreach (var spawner in roundSpawners)
            if (!spawner.waveAllOut) wavesAllOut = false;
        if (!wavesAllOut || HasEnemies || settledRound >= LevelStatus.Round) return;
        settledRound = LevelStatus.Round;
        if (LevelStatus.Round == LevelStatus.TotalRound)
        {
            Phase = LevelPhase.Won;
            GameEvents.Instance?.WinTheGame();
            return;
        }
        Phase = LevelPhase.Preparing;
        preparationEndsAt = Time.time + 10f;
        var context = CuteDefense.Runtime.LevelContext.Current;
        if (context != null)
        {
            LevelStatus.MoneyInit = false;
            LevelStatus.Money += context.ClearGold(settledRound - 1);
        }
        GameEvents.Instance?.UpdateDisplay();
        PreviewEnemy();
    }

    public void NotifyLost()
    {
        if (Phase == LevelPhase.Lost || Phase == LevelPhase.Won) return;
        Phase = LevelPhase.Lost;
        foreach (var spawner in roundSpawners) spawner.StopSpawning();
        StopAllCoroutines();
        CancelInvoke();
    }

    public void PreviewEnemy()
    {
        previewWaves = null;
        if (LevelStatus.Round < LevelStatus.TotalRound)
        {
            foreach (RoundSpawner go in roundSpawners)
            {
                previewWaves = go.GetNextRound();
                //foreach (Wave wave in previewWaves)
                //{
                //    Debug.Log("Enemy: " + wave.enemyPrefab + " Amount: " + wave.count);
                //}
                //Debug.Log("Preview Enemy");
                GameEvents.Instance?.PreviewEnemy(previewWaves);
            }
        }
    }

    public void CalculateAllEnemiesDistance()
    {
        enemyList = LevelStatus.EnemyBaseList;
        enemyList.RemoveAll(enemy => enemy == null);
        if (enemyList.Count > 0)
        {
            foreach (EnemyBase enemy in enemyList)
            {
                if(enemy != null)
                    enemy.remainingDistance = enemy.GetPathRemainingDistance(true);
            }
        }
    }

    public void RecalculateAllEnemiesPath(int id)
    {
        if (Phase == LevelPhase.Lost || Phase == LevelPhase.Won) return;
        enemyList = LevelStatus.EnemyBaseList;
        if (enemyList.Count > 0)
        {
            StartCoroutine(Recalculate());
        }
    }
    IEnumerator Recalculate()
    {
        yield return new WaitForSeconds(1);
        foreach (EnemyBase enemy in enemyList)
        {
            enemy.RecalculatePath();
        }
    }

}
