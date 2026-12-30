using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using CuteDefense.Data;
using CuteDefense.Runtime;
using static UnityEngine.GraphicsBuffer;

public class TurretLazer : MonoBehaviour
{
    public int lazerDamage = 10;
    public CombatElement element;
    public Chapter1TowerSpecial special;
    public float chapterDamage;
    public int floorId;
    int chapterFloor;
    readonly Chapter1BeamRound chapterRound = new Chapter1BeamRound();
    bool chapterRoundActive;
    int chapterPulse;
    float nextChapterPulse, chapterRestUntil;
    Vector3 chapterStart, chapterEnd;
    public float burnWait = 2f;
    public float burnDuration = 5f;
    public int burnDamage = 5;

    [Header("Need assign")]
    //public LineRenderer lazerLine;
    public GameObject LazerVFX;
    public Transform beacon_0;
    public Transform beacon_1;
    public TabletopPenguinEyeBeam courtBeam;
    public float detectionRadius = 0.5f;
    private Vector3 detectDirection;
    private float maxDistance;
    public Animator myAnim;
    public Transform[] visibleAnimals;
    private Transform visibleTarget;
    readonly Dictionary<EnemyBase,(int spawn,float next)> courtPulses=new();
    readonly List<EnemyBase> courtTargets=new();
    public bool IsChapterPenguin => special==Chapter1TowerSpecial.Penguin;
    public bool TryGetChapterBeam(out Vector3 start,out Vector3 end)
    {
        start=TabletopLevel.World(chapterStart); end=TabletopLevel.World(chapterEnd);
        return IsChapterPenguin && chapterRoundActive;
    }
    public Transform CurrentTarget => visibleTarget != null && visibleTarget.gameObject.activeInHierarchy ? visibleTarget : null;

    [Header("Enemy Detection")]
    public LayerMask enemyLayer;

    [Header("Change terrain ID")]
    public int id;

    [Header("SFX")]
    public string lazerSFX = "Phasor";
    [SerializeField] private int sfxID;
    private bool playingLoop = false;

    [Header("Tune")]
    [SerializeField] public float checkingRate = 0.5f;
    public float animationGap = 0.2f;
    [Header("Level 4 attack cycle")]
    public float attackSeconds = 5f;
    public float dizzySeconds = 2f;
    public float dizzySpinDegreesPerSecond = 360f;
    [SerializeField] private float firingElapsed;
    [SerializeField] private bool dizzy;
    public bool IsDizzy => dizzy;
    private float dizzyUntil;
    private float animationReadyAt;
    private float spinDegrees;
    private Transform[] dizzyModels;
    private Quaternion[] baseRotations;
    private bool inAnimation = false;
    private void Start()
    {
        //beacon displacement
        detectDirection = beacon_1.position - beacon_0.position;
        maxDistance = Vector3.Magnitude(beacon_1.position - beacon_0.position);
        if (CuteDefense.Runtime.LevelContext.Current != null)
        {
            var beam = LazerVFX.GetComponent<TabletopPenguinEyeBeam>();
            if (beam != null)
            {
                dizzyModels = new[] { beam.firstPenguin, beam.secondPenguin };
                baseRotations = new Quaternion[dizzyModels.Length];
            }
        }

        /*lazerLine.useWorldSpace = true;
        lazerLine.SetPosition(0, beacon_0.position);
        lazerLine.SetPosition(1, beacon_1.position);
        */

        //checking
        if(special!=Chapter1TowerSpecial.Penguin) InvokeRepeating(nameof(CallBurn), 0f, courtBeam ? Mathf.Min(.05f,checkingRate) : checkingRate);
        //lazerLine.enabled = false;//remember to change it back to false

        //change terrain event
        if(GameEvents.Instance!=null) GameEvents.Instance.OnSwitchPath += UpdateBeacon;
    }

    private void OnDisable()
    {
        if(GameEvents.Instance!=null) GameEvents.Instance.OnSwitchPath -= UpdateBeacon;
        chapterRound.Reset(); chapterRoundActive=false; chapterPulse=0;
        chapterRestUntil=nextChapterPulse=0;
        StopAllCoroutines();
        courtPulses.Clear();courtTargets.Clear();
        StopFiring();
        if (dizzy) EndDizzy();
    }
    private void LateUpdate()
    {
        if(special==Chapter1TowerSpecial.Penguin) { TickChapterBeam(Time.time); return; }
        if (dizzy)
        {
            if (Time.time >= dizzyUntil) EndDizzy();
            else if (dizzyModels != null)
            {
                spinDegrees += dizzySpinDegreesPerSecond * Time.deltaTime;
                for (int i = 0; i < dizzyModels.Length; i++)
                    if (dizzyModels[i] != null)
                        dizzyModels[i].localRotation = baseRotations[i] * Quaternion.AngleAxis(spinDegrees, Vector3.up);
            }
            return;
        }
        if (visibleTarget == null || visibleAnimals == null) return;
        Vector3 up = TabletopLevel.Instance != null ? TabletopLevel.Instance.transform.up : Vector3.up;
        foreach (var animal in visibleAnimals)
        {
            if (animal == null) continue;
            Vector3 direction = Vector3.ProjectOnPlane(visibleTarget.position - animal.position, up);
            if (direction.sqrMagnitude < .000001f) continue;
            Vector3 localDirection = animal.parent.InverseTransformDirection(direction);
            localDirection.y = 0f;
            if (localDirection.sqrMagnitude < .000001f) continue;
            animal.localRotation = Quaternion.RotateTowards(animal.localRotation,
                Quaternion.LookRotation(localDirection, Vector3.up), 240f * Time.deltaTime);
        }
    }
    public void TickChapterBeam(float now)
    {
        bool configuredTiming = LevelContext.Current != null && LevelContext.Current.definition.id == "level4.original.level";
        float pulseSeconds = configuredTiming ? checkingRate : .2f;
        float restSeconds = configuredTiming ? dizzySeconds : 2.4f;
        if(now<chapterRestUntil) return;
        if(dizzy) EndDizzy();
        if(!chapterRoundActive)
        {
            chapterStart=TabletopLevel.Local(beacon_0.position);
            chapterFloor=floorId;
            var direction=TabletopLevel.Local(beacon_1.position)-chapterStart;
            chapterEnd=chapterStart+direction.normalized*(Level4DemoProfile.Active?direction.magnitude:Mathf.Min(4f,direction.magnitude));
            bool found=false;
            foreach(var enemy in LevelStatus.EnemyBaseList)
            {
                if(!Chapter1Combat.CanHit(enemy) || enemy.FloorId!=chapterFloor) continue;
                if(Chapter1Combat.BeamContains(Chapter1Combat.SurfaceLocalPosition(enemy),chapterStart,chapterEnd,.6f)) { visibleTarget=enemy.transform; found=true; break; }
            }
            if(!found) { StopFiring(); return; }
            chapterRound.Reset(); chapterRoundActive=true; chapterPulse=0; nextChapterPulse=now+pulseSeconds;
            if(myAnim!=null) myAnim.SetBool("IsAttacking",true);
            inAnimation=true;
            if(LazerVFX!=null) LazerVFX.SetActive(true);
            if(!playingLoop && AudioManager.Instance!=null)
            {
                playingLoop=true;
                sfxID=AudioManager.Instance.PlaySFXLoop(lazerSFX);
            }
        }
        if(now+.00001f<nextChapterPulse) return;
        int skipped=Mathf.Max(0,Mathf.FloorToInt((now-nextChapterPulse+.00001f)/pulseSeconds));
        if(skipped>0) chapterRound.Reset();
        skipped=Mathf.Min(skipped,8-chapterPulse);
        chapterPulse+=skipped; nextChapterPulse+=skipped*pulseSeconds;
        if(chapterPulse<8)
        {
            chapterRound.Pulse(chapterStart,chapterEnd,.6f,chapterDamage,element,now,chapterFloor,this);
            chapterPulse++; nextChapterPulse+=pulseSeconds;
        }
        if(chapterPulse==8)
        {
            chapterRound.Reset(); chapterRoundActive=false;
            chapterRestUntil=nextChapterPulse-pulseSeconds+restSeconds;
            BeginDizzy();
            dizzyUntil=chapterRestUntil;
        }
    }

    private void UpdateBeacon(int id)
    {
        if (id == this.id)
        {
            StartCoroutine(BeaconMovement());
        }
    }
    IEnumerator BeaconMovement()
    {
        float time = 0;
        while (time < 1.1)
        {
            time += Time.deltaTime;
            detectDirection = beacon_1.position - beacon_0.position;
            maxDistance = Vector3.Magnitude(beacon_1.position - beacon_0.position);
            //lazerLine.SetPosition(0, beacon_0.position);
            //lazerLine.SetPosition(1, beacon_1.position);

            yield return null;
        }
    }

    void CallBurn()
    {
        if(courtBeam){TickCourtBeam();return;}
        if (CuteDefense.Runtime.LevelContext.Current != null) { TickLevel4Attack(); return; }
        StartCoroutine(BurnEnemy());
    }

    void TickCourtBeam()
    {
        var a=courtBeam.FirstEyeCenter;var b=courtBeam.SecondEyeCenter;
        EnemyBase target=null;
        // Court agents travel at road height; their legacy physics colliders range
        // from a tiny sphere at the feet to one centred on the chest.
        var axis=b-a;float span=axis.x*axis.x+axis.z*axis.z;
        courtTargets.Clear();
        foreach(var e in LevelStatus.EnemyBaseList)
        {
            if(!e||e.isdead||!e.isActiveAndEnabled)continue;
            var p=e.transform.position;
            float t=span>1e-6f?Mathf.Clamp01(((p.x-a.x)*axis.x+(p.z-a.z)*axis.z)/span):0;
            var delta=p-(a+t*axis);
            if(delta.x*delta.x+delta.z*delta.z>detectionRadius*detectionRadius ||
                delta.y<-.85f || delta.y>detectionRadius)continue;
            courtTargets.Add(e);
            if(!target||e.remainingDistance<target.remainingDistance)target=e;
        }
        if(!target){StopFiring();return;}
        visibleTarget=target.transform;
        if(!inAnimation)
        {
            inAnimation=true;
            if(myAnim)myAnim.SetBool("IsAttacking",true);
        }
        LazerVFX.SetActive(true);
        if(!playingLoop && AudioManager.Instance){sfxID=AudioManager.Instance.PlaySFXLoop(lazerSFX);playingLoop=true;}
        foreach(var e in courtTargets){
            if(courtPulses.TryGetValue(e,out var pulse)&&pulse.spawn==e.SpawnVersion&&Time.time<pulse.next)continue;
            if(e.TryGetComponent<IBurn>(out var burn)){
                courtPulses[e]=(e.SpawnVersion,Time.time+checkingRate);
                burn.Burn(burnWait,burnDuration,checkingRate,lazerDamage,burnDamage);
            }
        }
    }

    void TickLevel4Attack()
    {
        if (dizzy) return;
        detectDirection = beacon_1.position - beacon_0.position;
        maxDistance = detectDirection.magnitude;
        EnemyBase selected = null;
        foreach (var hit in Physics.SphereCastAll(beacon_0.position, TabletopLevel.Metres(detectionRadius),
                     detectDirection, maxDistance, enemyLayer, QueryTriggerInteraction.Ignore))
        {
            var enemy = hit.transform.GetComponent<EnemyBase>();
            if (enemy == null || enemy.isdead) continue;
            if (selected == null || enemy.remainingDistance < selected.remainingDistance) selected = enemy;
        }
        if (selected == null) { StopFiring(); return; }

        visibleTarget = selected.transform;
        if (!inAnimation)
        {
            inAnimation = true;
            if (myAnim != null) myAnim.SetBool("IsAttacking", true);
            animationReadyAt = Time.time + animationGap;
        }
        if (Time.time < animationReadyAt) return;

        LazerVFX.SetActive(true);
        if (!playingLoop)
        {
            playingLoop = true;
            sfxID = AudioManager.Instance.PlaySFXLoop(lazerSFX);
        }
        if (selected.TryGetComponent<IBurn>(out var burn))
        {
            burn.Burn(burnWait, burnDuration, checkingRate, lazerDamage, burnDamage);
            firingElapsed += checkingRate;
            if (firingElapsed >= Mathf.Max(.01f, attackSeconds)) BeginDizzy();
        }
    }

    void BeginDizzy()
    {
        StopFiring();
        dizzy = true;
        dizzyUntil = Time.time + Mathf.Max(.01f, dizzySeconds);
        spinDegrees = 0f;
        if (dizzyModels != null)
            for (int i = 0; i < dizzyModels.Length; i++)
                if (dizzyModels[i] != null) baseRotations[i] = dizzyModels[i].localRotation;
    }

    void EndDizzy()
    {
        if (dizzyModels != null)
            for (int i = 0; i < dizzyModels.Length; i++)
                if (dizzyModels[i] != null) dizzyModels[i].localRotation = baseRotations[i];
        firingElapsed = 0f;
        dizzy = false;
    }

    void StopFiring()
    {
        visibleTarget = null;
        if (LazerVFX != null) LazerVFX.SetActive(false);
        if (playingLoop)
        {
            playingLoop = false;
            if (AudioManager.Instance != null) AudioManager.Instance.StopSFXLoop(sfxID);
        }
        if (inAnimation)
        {
            inAnimation = false;
            if (myAnim != null) myAnim.SetBool("IsAttacking", false);
        }
    }
    IEnumerator BurnEnemy()
    {
        detectDirection = beacon_1.position - beacon_0.position;
        maxDistance = detectDirection.magnitude;
        RaycastHit[] hitColliders = Physics.SphereCastAll
            (beacon_0.position, TabletopLevel.Metres(detectionRadius), detectDirection, maxDistance, enemyLayer, QueryTriggerInteraction.Ignore);

        EnemyBase selected = null;
        foreach (var hit in hitColliders)
        {
            var enemy = hit.transform.GetComponent<EnemyBase>();
            if (enemy == null || enemy.isdead) continue;
            if (selected == null || enemy.remainingDistance < selected.remainingDistance) selected = enemy;
        }
        if (selected != null)
        {
            visibleTarget = selected.transform;
            print("detected");
            if (!inAnimation)
            {
                inAnimation = true;
                Debug.Log(gameObject.name + ": Start Animation here");
                myAnim.SetBool("IsAttacking", true);

                yield return new WaitForSeconds(animationGap);
            }
            else { yield return null; }


            //lazerLine.enabled = true;
            LazerVFX.SetActive(true);

            if (!playingLoop)
            {
                playingLoop = true;
                sfxID = AudioManager.Instance.PlaySFXLoop(lazerSFX);
            }

            if (selected.TryGetComponent<IBurn>(out IBurn eBurn))
                eBurn.Burn(burnWait, burnDuration, checkingRate, lazerDamage, burnDamage);
        }
        else
        {
            visibleTarget = null;
            //lazerLine.enabled = false;
            LazerVFX.SetActive(false);

            if (playingLoop)
            {
                playingLoop = false;
                AudioManager.Instance.StopSFXLoop(sfxID);
            }
            if (inAnimation)
            {
                inAnimation = false;
                myAnim.SetBool("IsAttacking", false);
            }
            yield return null;
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.blue;
        Gizmos.DrawLine(beacon_0.position, beacon_1.position);
    }
}
