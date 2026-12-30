using System.Collections;
using UnityEngine;

public sealed class TabletopMechanism : MonoBehaviour
{
    public int id;
    public ChapterOneMechanismKind chapterOneKind;
    public float endpointTurnDegrees = -90f;
    // Explicit new-sample settings; existing scenes retain their original initial pose and capacity.
    public bool initialAlternate;
    public int sampleCapacity = 3;
    public int SuccessfulOperations { get; private set; }
    // Additional geometric clearance beyond the centerline when the exit turns beside a wide bridge.
    public float exitClearance;
    public ChapterOneMechanismState ChapterState { get; private set; }
    TabletopRouteGraph chapterGraph;
    bool chapterInitialized;
    bool immediateChapterControls;
    float gatePulseUntil, gateLift;
    float exitBlockedAt = float.NegativeInfinity;
    public int OccupiedUnits => ChapterState != null ? ChapterState.OccupiedUnits : 0;
    public int ReservedUnits => ChapterState != null ? ChapterState.ReservedUnits : 0;
    public int OccupantCount => ChapterState != null ? ChapterState.OccupantCount : 0;
    public int Capacity => ChapterState != null ? ChapterState.Capacity : 0;
    public bool IsMoving => ChapterState != null ? ChapterState.Moving || (immediateChapterControls &&
        chapterOneKind == ChapterOneMechanismKind.M5 && !ChapterState.Releasing && (gateLift > 0 || Time.time < gatePulseUntil)) : moving;
    public bool IsReleasing => ChapterState != null && ChapterState.Releasing;
    public bool Alternate => ChapterState != null ? ChapterState.Alternate : alternate;
    public float HoldDeadline => ChapterState != null ? ChapterState.Deadline : 0;
    public float RemainingHold => OccupiedUnits > 0 ? Mathf.Max(0, HoldDeadline - Time.time) : 0;
    public MechanismRejection LastEntryRejection { get; private set; }
    public MechanismRejection LastOperationRejection { get; private set; }
    public bool ExitBlocked => Time.time - exitBlockedAt < .1f;
    public void ReportExitBlocked(float now) { exitBlockedAt = now; }
    public void InitializeChapterOne(TabletopRouteGraph graph)
    {
        if (chapterInitialized) return;
        if (!graph.chapterOneRules || chapterOneKind == ChapterOneMechanismKind.Legacy) return;
        chapterGraph = graph; chapterInitialized = true;
        immediateChapterControls = GetComponentInParent<TabletopLevel>()?.ImmediateChapterMechanisms == true;
        initialPosition = transform.localPosition; initialRotation = transform.localRotation;
        ChapterState = NewChapterState();
        if (ChapterState.Alternate) transform.localRotation = initialRotation * Quaternion.AngleAxis(endpointTurnDegrees, Vector3.up);
        graph.Register(this);
        graph.Complete(id, ChapterState.Alternate);
    }
    ChapterOneMechanismState NewChapterState() => new ChapterOneMechanismState(chapterOneKind,
        chapterGraph.compactChoiceSample ? sampleCapacity : 0, chapterGraph.compactChoiceSample && initialAlternate, !immediateChapterControls);
    public MechanismRejection EntryRejection(int units, float now)
    {
        TickChapterOne(now);
        LastEntryRejection = ChapterState.EntryRejection(units, now); return LastEntryRejection;
    }
    public bool TryReserve(int token, int units, float now)
    {
        TickChapterOne(now);
        bool accepted = ChapterState.TryReserve(token, units, now);
        LastEntryRejection = ChapterState.LastRejection; return accepted;
    }
    public bool TryEnter(int token, int units, float now)
    {
        TickChapterOne(now);
        bool accepted = ChapterState.TryEnter(token, units, now);
        LastEntryRejection = ChapterState.LastRejection; return accepted;
    }
    public bool CanExit(int token, float now) { TickChapterOne(now); return ChapterState.CanExit(token, now); }
    public void Leave(int token, float now) { ChapterState?.Leave(token, now); }
    public bool TryActivate(float now)
    {
        if ((chapterGraph.compactChoiceSample || immediateChapterControls) && (Time.timeScale <= 0 || LevelStatus.Die ||
            (StatusManager.Current != null && (StatusManager.Current.Phase == LevelPhase.Won || StatusManager.Current.Phase == LevelPhase.Lost))))
        { LastOperationRejection = MechanismRejection.Inactive; return false; }
        TickChapterOne(now);
        if (immediateChapterControls && chapterOneKind == ChapterOneMechanismKind.M5 && OccupantCount == 0)
        {
            if (IsMoving) { LastOperationRejection = MechanismRejection.Moving; return false; }
            LastOperationRejection = MechanismRejection.None;
            SuccessfulOperations++;
            PlayChapterMotion(now);
            return true;
        }
        bool accepted = chapterOneKind == ChapterOneMechanismKind.M5 ? ChapterState.TryRelease(now) : ChapterState.TrySwitch(now);
        LastOperationRejection = ChapterState.LastRejection;
        if (accepted) SuccessfulOperations++;
        if (accepted && chapterOneKind == ChapterOneMechanismKind.M1) chapterGraph.Begin(id);
        if (accepted) PlayChapterMotion(now);
        return accepted;
    }
    void PlayChapterMotion(float now)
    {
        if (immediateChapterControls && chapterOneKind == ChapterOneMechanismKind.M5) gatePulseUntil = now + .24f;
        if (!string.IsNullOrEmpty(sound)) AudioManager.Instance?.PlaySFX(sound);
    }
    public void TickChapterOne(float now)
    {
        if (ChapterState == null) return;
        bool wasMoving = ChapterState.Moving;
        bool wasReleasing = ChapterState.Releasing;
        ChapterState.Tick(now);
        if (!wasReleasing && ChapterState.Releasing) PlayChapterMotion(now);
        if (chapterOneKind == ChapterOneMechanismKind.M1 && (wasMoving || ChapterState.Moving))
        {
            Quaternion other = initialRotation * Quaternion.AngleAxis(endpointTurnDegrees, Vector3.up);
            bool target = ChapterState.Moving ? !ChapterState.Alternate : ChapterState.Alternate;
            float t = Mathf.Clamp01(1f - (ChapterState.MovingUntil - now) / .6f);
            transform.localRotation = Quaternion.Slerp(target ? initialRotation : other, target ? other : initialRotation, t);
            if (wasMoving && !ChapterState.Moving) chapterGraph.Complete(id, ChapterState.Alternate);
        }
    }
    void Update()
    {
        TickChapterOne(Time.time);
        if (!immediateChapterControls || chapterOneKind != ChapterOneMechanismKind.M5) return;
        float nextLift = Mathf.MoveTowards(gateLift, IsReleasing || Time.time < gatePulseUntil ? .45f : 0f, 3f * Time.deltaTime);
        if (nextLift == gateLift) return;
        gateLift = nextLift;
        transform.localPosition = initialPosition + Vector3.up * gateLift;
    }
    void OnDisable()
    {
        if (!chapterInitialized) return;
        gatePulseUntil = gateLift = 0;
        transform.localPosition = initialPosition; transform.localRotation = initialRotation;
        ChapterState = NewChapterState(); SuccessfulOperations = 0;
        if (ChapterState.Alternate) transform.localRotation = initialRotation * Quaternion.AngleAxis(endpointTurnDegrees, Vector3.up);
        chapterGraph.Complete(id, ChapterState.Alternate);
    }
    public bool rotate;
    public bool changeMaterial;
    public Vector3 alternatePosition;
    public Quaternion alternateRotation;
    public Material normalMaterial, alternateMaterial;
    public string sound;
    public float animationSeconds = 1f;
    public float cooldownSeconds = 3f;
    Vector3 initialPosition;
    Quaternion initialRotation;
    bool alternate;
    bool requestedAlternate;
    Coroutine demoMove;
    float readyAt;
    bool moving;
    public float RemainingCooldown => Level4DemoProfile.Active ? 0 : Mathf.Max(0, (ChapterState != null ? ChapterState.CooldownUntil : readyAt) - Time.time);
    public bool RequestedAlternate => Level4DemoProfile.Active ? requestedAlternate : Alternate;
    void Start()
    {
        if (!chapterInitialized)
        {
            initialPosition = transform.localPosition;
            initialRotation = transform.localRotation;
        }
        if (chapterGraph == null)
        {
            var level = GetComponentInParent<TabletopLevel>();
            if (level != null && level.ImmediateChapterMechanisms && chapterOneKind == ChapterOneMechanismKind.Legacy && id is 0 or 1)
            {
                chapterGraph = level.Graph;
                immediateChapterControls = true;
            }
        }
        if (TabletopLevel.Instance != null) InitializeChapterOne(TabletopLevel.Instance.Graph);
        if (immediateChapterControls) BindVisibleHitSurfaces();
        if (GameEvents.Instance != null) GameEvents.Instance.OnSwitchPath += Activate;
    }
    void BindVisibleHitSurfaces()
    {
        var target = GetComponent<TabletopTarget>();
        if (target?.renderers == null) return;
        foreach (var surface in target.renderers)
        {
            if (surface == null || surface.GetComponent<MeshFilter>()?.sharedMesh == null) continue;
            if (surface.GetComponent<Collider>() == null) surface.gameObject.AddComponent<MeshCollider>();
            if (!surface.TryGetComponent<TabletopHitProxy>(out var proxy)) proxy = surface.gameObject.AddComponent<TabletopHitProxy>();
            proxy.target = target;
        }
    }
    void OnDestroy() { if (GameEvents.Instance != null) GameEvents.Instance.OnSwitchPath -= Activate; }
    public void Activate(int selectedId)
    {
        if (selectedId != id) return;
        if (Level4DemoProfile.Active)
        {
            if (Time.timeScale <= 0 || LevelStatus.Die ||
                StatusManager.Current != null && (StatusManager.Current.Phase == LevelPhase.Won || StatusManager.Current.Phase == LevelPhase.Lost)) return;
            requestedAlternate = !requestedAlternate;
            if (demoMove != null) StopCoroutine(demoMove);
            demoMove = StartCoroutine(MoveDemo());
            SuccessfulOperations++;
            return;
        }
        if (ChapterState != null) { TryActivate(Time.time); return; }
        if (immediateChapterControls)
        {
            if (Time.timeScale <= 0 || LevelStatus.Die ||
                StatusManager.Current != null && (StatusManager.Current.Phase == LevelPhase.Won || StatusManager.Current.Phase == LevelPhase.Lost)) return;
            if (moving) return;
            SuccessfulOperations++;
        }
        if (moving || RemainingCooldown > 0) return;
        moving = true;
        readyAt = Time.time + animationSeconds + cooldownSeconds;
        StartCoroutine(Move());
    }
    IEnumerator MoveDemo()
    {
        var graph = TabletopLevel.Instance.Graph;
        moving = true;
        graph.Begin(id);
        Vector3 from = transform.localPosition;
        Quaternion rotation = transform.localRotation;
        Vector3 to = requestedAlternate ? alternatePosition : initialPosition;
        Quaternion toRotation = requestedAlternate ? alternateRotation : initialRotation;
        float elapsed = 0;
        if (AudioManager.Instance != null && !string.IsNullOrEmpty(sound)) AudioManager.Instance.PlaySFX(sound);
        while (elapsed < animationSeconds)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0, 1, Mathf.Clamp01(elapsed / Mathf.Max(.01f, animationSeconds)));
            if (rotate) transform.localRotation = Quaternion.Slerp(rotation, toRotation, t);
            else if (!changeMaterial) transform.localPosition = Vector3.Lerp(from, to, t);
            yield return null;
        }
        alternate = requestedAlternate;
        if (changeMaterial) GetComponent<Renderer>().sharedMaterial = alternate ? alternateMaterial : normalMaterial;
        graph.Complete(id, alternate);
        moving = false;
        demoMove = null;
    }
    IEnumerator Move()
    {
        var graph = TabletopLevel.Instance.Graph;
        graph.Begin(id);
        alternate = !alternate;
        if (AudioManager.Instance != null && !string.IsNullOrEmpty(sound)) AudioManager.Instance.PlaySFX(sound);
        Vector3 from = transform.localPosition;
        Quaternion rotation = transform.localRotation;
        float elapsed = 0;
        while (elapsed < animationSeconds)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(.01f, animationSeconds)); t = 1 - (1-t)*(1-t);
            if (rotate) transform.localRotation = Quaternion.Slerp(rotation, alternate ? alternateRotation : initialRotation, t);
            else if (!changeMaterial) transform.localPosition = Vector3.Lerp(from, alternate ? alternatePosition : initialPosition, t);
            yield return null;
        }
        if (changeMaterial) GetComponent<Renderer>().sharedMaterial = alternate ? alternateMaterial : normalMaterial;
        graph.Complete(id, alternate);
        readyAt = Time.time + cooldownSeconds;
        moving = false;
        Debug.Log($"[MR] mechanism {id} state={alternate}");
    }
}
