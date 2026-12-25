using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using CuteDefense.Data;

public class EnemyBase : MonoBehaviour, ITakeDamage, ISlowDown
{
    [Header("Enemy parameters")]
    public float speed = 3;

    public float startHealth = 100f;
    private float health;
    public CombatElement element;
    public bool isBoss;
    public float bodyRadius = .2f;
    public int capacityUnits = 1;
    public int floorId;
    public float CurrentHealth => Mathf.Max(0,health);
    public float HealthRatio => startHealth>0?CurrentHealth/startHealth:0;
    public float BodyRadius => bodyRadius;
    public int CapacityUnits => capacityUnits;
    public int FloorId => floorId;
    public int SpawnVersion { get; private set; }
    public const float ElementDuration = 16f;
    public const float FreezeDuration = 1.6f;
    float wetUntil, frostUntil, electricUntil, fireUntil, nextBurnAt;
    int burnLevel;
    public static event System.Action<EnemyBase,CombatElement> StatusApplied;
    public static event System.Action<EnemyBase,bool> Removed;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetCombatEvents() { StatusApplied=null; Removed=null; }
    float controlUntil, protectionUntil, freezeUntil;
    bool surging, deathProcessed;
    public bool IsCrowdControlled => !isdead && (Time.time<controlUntil || Time.time<freezeUntil);
    public bool IsFrozen => !isdead && Time.time<freezeUntil;
    public float MovementSpeedMultiplier => (surging?1.2f:1f)*
        (element!=CombatElement.Wind && HasElement(CombatElement.Water,Time.time)?.85f:1f);

    public bool HasElement(CombatElement status, float now)
    {
        return status==CombatElement.Water?now<wetUntil:
            status==CombatElement.Ice?now<frostUntil:
            status==CombatElement.Fire?now<fireUntil:status==CombatElement.Electric && now<electricUntil;
    }
    public void AttachElement(CombatElement status, float now, int level=1)
    {
        TickCombat(now);
        if(status==CombatElement.Water) wetUntil=now+ElementDuration;
        if(status==CombatElement.Ice) frostUntil=now+ElementDuration;
        if(status==CombatElement.Electric) electricUntil=now+ElementDuration;
        if(status==CombatElement.Fire)
        {
            bool active=now<fireUntil;
            burnLevel=active?Mathf.Max(burnLevel,Mathf.Clamp(level,1,3)):Mathf.Clamp(level,1,3);
            if(!active) nextBurnAt=now;
            fireUntil=now+ElementDuration;
            CuteDefense.Runtime.Chapter1CombatQueue.EnsureRuntime();
        }
        TickCombat(now);
        if(status==CombatElement.Water || status==CombatElement.Ice || status==CombatElement.Electric || status==CombatElement.Fire)
            StatusApplied?.Invoke(this,status);
    }
    public bool TryControl(float seconds, float now, bool freeze=false)
    {
        if(isdead || now<controlUntil || now<freezeUntil || now<protectionUntil) return false;
        float until=now+seconds*((isBoss || element==CombatElement.Electric)?.5f:1f);
        if(freeze) freezeUntil=until; else controlUntil=until;
        protectionUntil=until+2f;
        return true;
    }
    public bool RefreshFreezeOnHit(float now)
    {
        if(isdead || !HasElement(CombatElement.Water,now) || !HasElement(CombatElement.Ice,now)) return false;
        freezeUntil=Mathf.Max(freezeUntil,now+FreezeDuration*((isBoss || element==CombatElement.Electric)?.5f:1f));
        protectionUntil=Mathf.Max(protectionUntil,freezeUntil+2f);
        return true;
    }
    public void TickCombat(float now)
    {
        bool both=HasElement(CombatElement.Water,now) && HasElement(CombatElement.Ice,now);
        if(now>=freezeUntil || !both) freezeUntil=0;
    }
    void Update()
    {
        TickCombat(Time.time);
        if(TabletopLevel.Instance==null && agent!=null && agent.enabled && agent.isOnNavMesh &&
            (element!=CombatElement.Neutral || wetUntil>0 || frostUntil>0 || electricUntil>0))
        {
            agent.speed=speed*MovementSpeedMultiplier;
            agent.isStopped=IsCrowdControlled;
        }
    }
    public void ResolveBurn(float now)
    {
        if(isdead || burnLevel==0) return;
        // Keep one clock across refreshes; late frames catch up only the still-authored ticks.
        while(nextBurnAt<=now+.00001f && nextBurnAt<fireUntil-.00001f && !isdead)
        {
            float damage=(burnLevel==1?4:burnLevel==2?6:8)*
                CuteDefense.Runtime.Chapter1Combat.Affinity(CombatElement.Fire,element)*(element==CombatElement.Fire?.25f:1f);
            ReceiveCombatDamage(damage,nextBurnAt);
            nextBurnAt+=1f;
        }
        FinishCombatDeath();
    }
    public float ReceiveCombatDamage(float amount, float now=-1f)
    {
        if(isdead) return 0;
        if(now<0) now=Time.time;
        bool thermal=HasElement(CombatElement.Fire,now) && HasElement(CombatElement.Ice,now);
        float actual=Mathf.Min(CurrentHealth,Mathf.Max(0,amount)*(1f-Mathf.Clamp01(armor*.01f))*
            (element==CombatElement.Ice && !thermal?.7f:1f));
        health-=actual;
        if(actual>0 && health>0 && Level4DemoProfile.Active && AudioManager.Instance!=null)
            AudioManager.Instance.PlayEnemyHit();
        if(healthBar!=null) healthBar.fillAmount=HealthRatio;
        if(health<=0) isdead=true;
        else if(element==CombatElement.Water && HealthRatio<=.5f) surging=true;
        return actual;
    }
    public void FinishCombatDeath() { if(isdead && !deathProcessed) Die(); }

    [Tooltip("Actual damage is reduced by armor%")]
    public float armor = 5;

    public int value = 50;
    public int deathCount = 1;

    private Transform start;
    private Transform target;

    [Header("Public accessible parameters")]
    public NavMeshAgent agent;
    public float remainingDistance;

    [Header("Needs assign")]
    public Image healthBar;

    [Header("FX")]
    public string dieSFX = "Buzzer";
    public GameObject dieVFX;

    [Header("Other coding parameters, ignore")]
    public bool isdead = false;

    private NavMeshPath path;
 
    private void Start()
    {
        if (TabletopLevel.Instance != null) return;
        agent = GetComponent<NavMeshAgent>();
        agent.speed = speed;
        start = GameObject.Find("Start").transform;
        agent.Warp(start.position);
        target = GameObject.Find("End").transform;
        agent.SetDestination(target.position);
        path = new NavMeshPath();
    }

    #region Pool
    //Must have, even left blank. Also, put everything in Start() function here
    public void OnObjectSpawn()
    {
        if (TabletopLevel.Instance != null) { RestoreValues(); GetComponent<EnemyPathFollower>().ResetPath(); return; }
        agent = GetComponent<NavMeshAgent>();
        start = GameObject.Find("Start").transform;
        agent.Warp(start.position);
        //agent.enabled = true;
        RestoreValues();
        target = GameObject.Find("End").transform;
        //Debug.Log(target.name);

        agent.SetDestination(target.position);
    }

    //Must have, now have some issues, just leave it blank.
    public void OnObjectDespawn() { }

    //specifically for restoring some values, like health
    public void RestoreValues()
    {
        //reset die only once bool
        isdead = false;
        deathProcessed=false; surging=false;
        wetUntil=frostUntil=electricUntil=fireUntil=nextBurnAt=controlUntil=protectionUntil=freezeUntil=0;
        burnLevel=0;
        SpawnVersion++;

        //reset health
        health = startHealth;
        if(healthBar!=null) healthBar.fillAmount = health / startHealth;
        //healthBar.fillAmount = health / startHealth;


    }
    private void OnDisable()
    {
        //reset movement status (recommended for every pooled object)
        //transform.localPosition = Vector3.zero;
        //transform.localRotation = Quaternion.identity;
        var body=GetComponent<Rigidbody>();
        if (body!=null && !body.isKinematic) body.linearVelocity = Vector3.zero;
        CancelInvoke();
        StopAllCoroutines();
    }
    #endregion

    public void TakeDamage(int amount)
    {
        TakeDamage((float)amount, 0f);
    }

    public void TakeDamage(float amount, float armorIgnore)
    {
        if(isdead) return;
        // Retain the armor-ignore path used by legacy laser/burn scripts.
        float effectiveArmor=armor;
        armor*=1f-Mathf.Clamp01(armorIgnore);
        ReceiveCombatDamage(amount);
        armor=effectiveArmor;
        FinishCombatDeath();
    }

    public void SlowDown(int time)
    {
        if (!isdead)
        {
            if (TabletopLevel.Instance != null) GetComponent<EnemyPathFollower>().Slow(time);
            else StartCoroutine(SlowSlow(time));
        }
    }
    IEnumerator SlowSlow(int time)
    {
        float originalSpeed = agent.speed;
        agent.speed = agent.speed / 2;
        yield return new WaitForSeconds(time);
        agent.speed = originalSpeed;
    }


    public void Die()
    {
        if(deathProcessed) return;
        deathProcessed=true;
        isdead=true;
        LevelStatus.MoneyInit = false;
        LevelStatus.Money += value;
        LevelStatus.EnemyBaseList.Remove(this);
        if(GameEvents.Instance!=null) GameEvents.Instance.UpdateDisplay();

        Removed?.Invoke(this,false);

        if(dieVFX!=null && PoolManager.Instance!=null)
        {
            GameObject go = CuteDefense.Runtime.LevelContext.Current != null
                ? PoolManager.Instance.SpawnFromSubPool(dieVFX,transform)
                : PoolManager.Instance.SpawnFromSubPool(dieVFX.name,transform);
            var root=GameObject.Find("PooledPrefabs");
            if(root!=null) go.transform.SetParent(root.transform,true);
            go.transform.SetPositionAndRotation(transform.position,transform.rotation);
        }
        if(AudioManager.Instance!=null) AudioManager.Instance.PlaySFX(dieSFX);
        var attachment=GetComponent<PooledObjectAttachment>();
        if(attachment!=null) attachment.PutBackToPool();
        else gameObject.SetActive(false);
    }

    public void RecalculatePath()
    {
        if (TabletopLevel.Instance != null) return;
        if (!isdead)
        {
            agent.SetDestination(target.position);
        }
    }

    public float GetPathRemainingDistance(bool performant)
    {
        if (TabletopLevel.Instance != null) return GetComponent<EnemyPathFollower>().RemainingDistance;
        if(performant)
        {
            return Vector3.Distance(transform.position, target.position);
        }
        else
        {
            if (agent.pathPending ||
            agent.pathStatus == NavMeshPathStatus.PathInvalid ||
            agent.path.corners.Length == 0)
                return -1f;

            float distance = 0.0f;
            for (int i = 0; i < agent.path.corners.Length - 1; ++i)
            {
                distance += Vector3.Distance(agent.path.corners[i], agent.path.corners[i + 1]);
            }

            return distance;
        }
    }

    public void EndPath()
    {
        if (isdead) return;
        isdead = true;
        LevelStatus.Lives -= deathCount;
        if(Level4DemoProfile.Active && AudioManager.Instance!=null) AudioManager.Instance.PlaySFX("GetHit");
        LevelStatus.EnemyBaseList.Remove(this);
        if(GameEvents.Instance!=null) GameEvents.Instance.UpdateDisplay();
        Removed?.Invoke(this,true);
        GetComponent<PooledObjectAttachment>().PutBackToPool();
    }
}
