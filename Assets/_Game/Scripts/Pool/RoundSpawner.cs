using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class RoundSpawner : MonoBehaviour
{
    [System.Serializable]
    public class Round
    {
        public List<Wave> waves;
    }

    [System.Serializable]
    public class RoundList
    {
        public List<Round> rounds;
    }

    public RoundList roundList;

    [Header("Test parameter, ignore")]
    public int roundNum = 0;
    public float intervalAdded = 1f;
    public bool waveAllOut = true;
    public bool roundFinished = false;

    public Transform startPoint;
    //This variable is for pooling
    public PoolManager poolManager;

    public Wave theWave = null;

    public StatusManager statusManager;
    private int activeWaves;
    private CuteDefense.Runtime.LevelContext dataContext;
    [SerializeField, HideInInspector] bool usesConfiguredData;
    public bool UsesConfiguredData => usesConfiguredData;
    public event System.Action<EnemyBase, Wave> ConfiguredEnemySpawned;
    public bool SourceHolding { get; private set; }
    public int DeferredGroupIndex { get; private set; } = -1;

    private void Awake()
    {
        EnsureRoundDataLoaded();
    }

    private void Start()
    {
        if (startPoint == null)
        {
            GameObject start = GameObject.Find("Start");
            if (start != null)
                startPoint = start.transform;
        }
        roundFinished = false;
        waveAllOut = true;
        roundNum = 0;
        poolManager = PoolManager.Instance;
        //Debug.Log("There are " + roundList.rounds.Count + " rounds in this level");
    }
    public void SetStatusManager(StatusManager statusManager)
    {
        this.statusManager = statusManager;
    }
    public bool ReadyToSpawn => startPoint != null && poolManager != null;
    public void OnClickStartARound()
    {
        var manager = statusManager != null ? statusManager : StatusManager.Current;
        if (manager != null) manager.TrySpawnARound();
    }
    internal void StartRoundForManager()
    {
        if (statusManager == null || statusManager.Phase != LevelPhase.Combat || LevelStatus.Die) return;
        if (!waveAllOut || !EnsureRoundDataLoaded() || roundNum >= roundList.rounds.Count) return;
        waveAllOut = false;
        StartCoroutine(SpawnARound());
    }
    public void StopSpawning()
    {
        StopAllCoroutines();
        activeWaves = 0;
        SourceHolding = false; DeferredGroupIndex = -1;
        waveAllOut = true;
    }
    IEnumerator SpawnARound()
    {
        if (roundNum < roundList.rounds.Count)
        {
            Round round = roundList.rounds[roundNum];
            float roundStart = Time.time;

            for (int groupIndex = 0; groupIndex < round.waves.Count; groupIndex++)
            {
                Wave wave = round.waves[groupIndex];
                var lesson = CompactSampleLesson.Current;
                while (lesson != null && !lesson.CanReleaseGroup(roundNum, groupIndex, activeWaves == 0, Time.time))
                {
                    DeferredGroupIndex = groupIndex;
                    if (LevelStatus.Die || statusManager == null || statusManager.Phase != LevelPhase.Combat) yield break;
                    yield return null;
                }
                DeferredGroupIndex = -1;
                if (dataContext != null)
                {
                    float wait = wave.startAt - (Time.time - roundStart);
                    if (wait > 0f) yield return new WaitForSeconds(wait);
                }
                if (LevelStatus.Die || statusManager == null || statusManager.Phase != LevelPhase.Combat) yield break;
                theWave = wave;
                Debug.Log("RoundSpawner: A new wave is realsed with: " + theWave.enemyPrefabName);
                activeWaves++;
                StartCoroutine(SpawnAWave(theWave));

                if (dataContext == null)
                    yield return new WaitForSeconds(wave.interval + intervalAdded);

            }

            roundNum++;
        }
        else
        {
            Debug.Log("All rounds are released");
        }

        //Set the round state when all waves are out
        while (activeWaves > 0)
            yield return null;
        waveAllOut = true;
        // Full-field clear, rewards and preview are owned by StatusManager.
    }

    IEnumerator SpawnAWave(Wave theWave)
    {
        for (int i = 0; i < theWave.count; i++)
        {
            if (LevelStatus.Die || statusManager == null || statusManager.Phase != LevelPhase.Combat) break;
            var lesson = CompactSampleLesson.Current;
            while ((lesson != null || Level4DemoProfile.Active) && !CanSpawnConfigured(theWave))
            {
                SourceHolding = true;
                if (LevelStatus.Die || statusManager == null || statusManager.Phase != LevelPhase.Combat) yield break;
                yield return null;
            }
            SourceHolding = false;
            if (theWave.configuredEnemy != null) SpawnConfiguredEnemy(theWave);
            else SpawnAEnemy(theWave.enemyPrefabName);
            if (i + 1 < theWave.count)
                yield return new WaitForSeconds(1f / Mathf.Max(0.01f, theWave.rate));
        }
        activeWaves--;
    }

    private Dictionary<string, GameObject> prefabCache = new Dictionary<string, GameObject>();

    bool CanSpawnConfigured(Wave wave)
    {
        if (Level4DemoProfile.Active || wave.configuredEnemy == null) return true;
        var stats = wave.configuredEnemy.Stats;
        return TabletopLevel.Instance.Graph.CanSpawn(dataContext.SpawnPoint(wave.spawnPointId).roadIndex,
            stats.bodyRadius > 0 ? stats.bodyRadius : .2f, stats.floorId);
    }
    void SpawnConfiguredEnemy(Wave wave)
    {
        var point = dataContext.SpawnPoint(wave.spawnPointId);
        var go = poolManager.SpawnFromSubPool(wave.configuredEnemy.Prefab, point.transform, wave.configuredEnemy.Prepare);
        go.GetComponent<EnemyPathFollower>().TeleportTo(point.roadIndex);
        LevelStatus.EnemyBaseList.Add(go.GetComponent<EnemyBase>());
        ConfiguredEnemySpawned?.Invoke(go.GetComponent<EnemyBase>(), wave);
    }

    void SpawnAEnemy(string prefabName)
    {
        if (!prefabCache.ContainsKey(prefabName))
        {
            GameObject prefab = Resources.Load<GameObject>("pool/" + prefabName);
            if (prefab != null)
            {
                prefabCache[prefabName] = prefab;
            }
            else
            {
                Debug.LogError("Cannot find prefab: " + prefabName);
                return;
            }
        }

        GameObject obj = poolManager.SpawnFromSubPool(prefabName, startPoint.transform);
        obj.transform.SetParent(TabletopLevel.Instance != null ? TabletopLevel.Instance.poolRoot : startPoint.transform, true);

        if (obj.TryGetComponent<EnemyBase>(out EnemyBase enemy))
        {
            LevelStatus.EnemyBaseList.Add(enemy);
        }
    }

    public List<Wave> GetNextRound()
    {
        Round round = new Round();
        if (roundNum < roundList.rounds.Count)
        {
            round = roundList.rounds[roundNum];
        }
        return round.waves;
    }
    public void OnButtonClear()
    {
        poolManager.ClearAllSubPool(); //This line needed for pooling
    }

    public void LoadRoundDataFromJson()
    {
        dataContext = CuteDefense.Runtime.LevelContext.Current;
        if (usesConfiguredData && dataContext == null) throw new System.InvalidOperationException("本场景需要 LevelContext，禁止回退旧波次");
        if (dataContext != null)
        {
            dataContext.RequireReady();
            roundList = new RoundList { rounds = dataContext.MakeRounds() };
            return;
        }
        TextAsset jsonFile = Resources.Load<TextAsset>("EnemyRoundJson/" + SceneManager.GetActiveScene().name);
        if (jsonFile)
        {
            string jsonData = jsonFile.text;
            roundList = JsonUtility.FromJson<RoundList>(jsonData);
        }
        else
        {
            Debug.LogError("Cannot find round data JSON file!");
        }
    }

    public bool EnsureRoundDataLoaded()
    {
        if (CuteDefense.Runtime.LevelContext.Current != null)
        {
            if (dataContext == null || roundList == null) LoadRoundDataFromJson();
            return roundList != null && roundList.rounds != null && roundList.rounds.Count > 0;
        }
        if (roundList != null && roundList.rounds != null && roundList.rounds.Count > 0)
        {
            return true;
        }

        LoadRoundDataFromJson();
        return roundList != null && roundList.rounds != null && roundList.rounds.Count > 0;
    }
}
