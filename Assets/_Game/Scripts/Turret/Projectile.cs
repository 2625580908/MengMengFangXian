using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CuteDefense.Data;
using CuteDefense.Runtime;
using static UnityEngine.GraphicsBuffer;

public class Projectile : MonoBehaviour, IPooledObject, ISetTarget
{
    [SerializeField]private Transform target;
    [Header("Base parameter")]
    public float speed = 70f;
    public int damage = 50;
    public CombatElement element;
    public Chapter1TowerSpecial special;
    public float chapterDamage;
    public TurretShoot owner;
    Vector3 launchPos;
    int lockedFloor, targetSpawn;
    float flightElapsed;
    bool impacted;
    float afterblastElapsed;
    readonly Dictionary<Renderer,bool> hiddenRenderers = new Dictionary<Renderer,bool>();
    private int actualDamage;
    public string enemyTag = "Enemy";
    [Header("Explosion")]
    public float explosionRadius;
    public int maxTargets;
    public float xRadius = 0.5f;
    [Header("Visual")]
    public GameObject hitEnemyFX;
    public GameObject flyFX;
    [Header("SFX")]
    public string shootSFX = "Buzzer";
    public string hitSFX = "Buzzer";


    [Header("Test parameters, ignore")]
    [SerializeField] private GameObject[] enemies;
    [SerializeField] private Vector3 deadPos;
    [SerializeField] private Vector3 targetPos;

    [SerializeField] bool purpose = true;
    #region Pool
    //Must have, even left blank. Also, put everything in Start() function here
    public void OnObjectSpawn()
    { 
        target = null; purpose = false; targetPos = TabletopLevel.Local(transform.position);
        special=Chapter1TowerSpecial.None; element=CombatElement.Neutral; owner=null;
        chapterDamage=0; flightElapsed=afterblastElapsed=0; impacted=false;
        foreach(var pair in hiddenRenderers) if(pair.Key!=null) pair.Key.enabled=pair.Value;
        hiddenRenderers.Clear();
        AnimalAttackVfx.ResetFlight(this);
        if(!Level4DemoProfile.Active && AudioManager.Instance!=null) AudioManager.Instance.PlaySFX(shootSFX);
    }
    //Must have, even left blank.
    public void OnObjectDespawn()
    {
    }
    private void OnDisable()
    {
        StopAllCoroutines();
        AnimalAttackVfx.ResetFlight(this);
    }
    #endregion
    private void Start()
    {
        if(AnimalAttackVfx.UsesDemoVisuals(this) || flyFX==null || PoolManager.Instance==null) return;
        GameObject go = (CuteDefense.Runtime.LevelContext.Current != null ? PoolManager.Instance.SpawnFromSubPool(flyFX, transform) : PoolManager.Instance.SpawnFromSubPool(flyFX.name.ToString(), transform));
        go.transform.SetParent(transform, TabletopLevel.Instance != null);
        go.transform.SetPositionAndRotation(transform.position, transform.rotation);
    }
    public void SetTarget(Transform target)
    {
        this.target = target;
        deadPos = targetPos = TabletopLevel.Local(target.position);
        launchPos=TabletopLevel.Local(transform.position);
        var enemy=target.GetComponent<EnemyBase>();
        if(special==Chapter1TowerSpecial.Octopus) deadPos=targetPos=Chapter1Combat.SurfaceLocalPosition(enemy);
        lockedFloor=enemy.FloorId; targetSpawn=enemy.SpawnVersion; flightElapsed=0; impacted=false;
        transform.LookAt(target);
        purpose = true;
        AnimalAttackVfx.Begin(this);
    }
    void Update()
    {
        if(special!=Chapter1TowerSpecial.None || element!=CombatElement.Neutral)
        {
            TickChapterShot(Time.deltaTime,Time.time);
            return;
        }
        if (purpose)
        {
            if (target == null || target.GetComponent<EnemyBase>().isdead )
            {
                if (explosionRadius > 0f && TabletopLevel.Instance != null)
                {
                    GetComponent<PooledObjectAttachment>().PutBackToPool();
                    return;
                }
                targetPos = deadPos;

                //Debug.Log("I have no purpose");
                purpose = false;
            }
            else
            {
                targetPos = TabletopLevel.Local(target.position);
                deadPos = TabletopLevel.Local(target.position);
            }
        }
        

        //position
        Vector3 dir = TabletopLevel.World(targetPos) - transform.position;
        float distanceThisFrame = TabletopLevel.Metres(speed) * Time.deltaTime;
        //hit enemy
        if (dir.magnitude <= distanceThisFrame)
        {
            transform.position = TabletopLevel.World(targetPos);
            HitTarget();
            return;
        }
        transform.Translate(dir.normalized * distanceThisFrame, Space.World);
        transform.LookAt(TabletopLevel.World(targetPos));
    }

    // Uses the same path for runtime and batch behavior checks.
    public void TickChapterShot(float delta, float now)
    {
        if(!purpose) return;
        if(impacted)
        {
            if(special==Chapter1TowerSpecial.Octopus)
            {
                afterblastElapsed+=delta;
                if(afterblastElapsed>=.5f)
                {
                    SpawnFX(true);
                    Chapter1Combat.Explode(targetPos,explosionRadius,lockedFloor,chapterDamage*.5f,element,now,owner);
                    ReturnToPool();
                }
            }
            return;
        }
        flightElapsed+=delta;
        bool locked=special==Chapter1TowerSpecial.Octopus;
        var enemy=target!=null?target.GetComponent<EnemyBase>():null;
        if(!locked)
        {
            if(!Chapter1Combat.CanHit(enemy) || enemy.SpawnVersion!=targetSpawn) { ReturnToPool(); return; }
            targetPos=TabletopLevel.Local(enemy.transform.position);
        }
        if(locked)
        {
            float t=Mathf.Clamp01(flightElapsed/.2f);
            Vector3 position=Vector3.Lerp(launchPos,targetPos,t);
            if(Level4DemoProfile.Active) position.y+=Mathf.Sin(t*Mathf.PI)*.4f;
            transform.position=TabletopLevel.World(position);
            if(flightElapsed<.2f) return;
        }
        else
        {
            var goal=TabletopLevel.World(targetPos);
            transform.position=Vector3.MoveTowards(transform.position,goal,TabletopLevel.Metres(speed)*delta);
            if((goal-transform.position).sqrMagnitude>.00000001f) return;
        }
        impacted=true;
        SpawnFX();
        if(locked)
        {
            Chapter1Combat.Explode(targetPos,explosionRadius,lockedFloor,chapterDamage,element,now,owner);
            foreach(var renderer in GetComponentsInChildren<Renderer>())
            {
                hiddenRenderers[renderer]=renderer.enabled; renderer.enabled=false;
            }
            afterblastElapsed=0;
        }
        else
        {
            if(owner!=null) Chapter1CombatQueue.Submit(new[]{new CombatHit(enemy,chapterDamage)},element,now,owner,
                special==Chapter1TowerSpecial.ElectricRabbit,owner,enemy);
            else Chapter1Combat.ResolveHits(new[]{new CombatHit(enemy,chapterDamage)},element,now,
                special==Chapter1TowerSpecial.ElectricRabbit);
            ReturnToPool();
        }
    }
    void ReturnToPool()
    {
        purpose=false;
        var attachment=GetComponent<PooledObjectAttachment>();
        if(attachment!=null) attachment.PutBackToPool();
        else gameObject.SetActive(false);
    }

    private Transform UpdateTarget()
    {
        //GameObject[] enemies = GameObject.FindGameObjectsWithTag(enemyTag);
        enemies = GameObject.FindGameObjectsWithTag(enemyTag);
        float shortestDistance = Mathf.Infinity;
        GameObject nearestEnemy = null;
        foreach (GameObject enemy in enemies)
        {
            if (!enemy.GetComponent<EnemyBase>().isdead)
            {
                float distanceToEnemy = Vector3.Distance(transform.position, enemy.transform.position);
                if (distanceToEnemy < shortestDistance)
                {
                    shortestDistance = distanceToEnemy;
                    nearestEnemy = enemy;
                }
            }
        }

        if (nearestEnemy != null)
        {
            return nearestEnemy.transform;
        }
        else
        {
            return null;
        }
    }

    void HitTarget()
    {
        SpawnFX();

        if (explosionRadius > 0f)
        {
            Explode();
        }
        else
        {
            Damage(target, 1);
        }

        GetComponent<PooledObjectAttachment>().PutBackToPool();
    }

    private void SpawnFX(bool secondary=false)
    {
        if(AnimalAttackVfx.Impact(this,secondary)) return;
        if(AudioManager.Instance!=null) AudioManager.Instance.PlaySFX(hitSFX);
        if(hitEnemyFX==null || PoolManager.Instance==null) return;
        GameObject go = (CuteDefense.Runtime.LevelContext.Current != null ? PoolManager.Instance.SpawnFromSubPool(hitEnemyFX, transform) : PoolManager.Instance.SpawnFromSubPool(hitEnemyFX.name.ToString(), transform));//This line needed for pooling
        if (TabletopLevel.Instance != null && explosionRadius > 0f)
        {
            go.transform.SetParent(TabletopLevel.Instance.poolRoot, true);
            var follower = target != null ? target.GetComponent<EnemyPathFollower>() : null;
            go.transform.position = special==Chapter1TowerSpecial.Octopus ? TabletopLevel.World(targetPos) : (follower != null
                ? TabletopLevel.Instance.Graph.Sample(follower.RoadIndex, follower.Distance)
                : transform.position) + TabletopLevel.Instance.transform.up * TabletopLevel.Metres(.015f);
            go.transform.rotation = TabletopLevel.Instance.transform.rotation * hitEnemyFX.transform.localRotation;
            if (CuteDefense.Runtime.LevelContext.Current != null)
            {
                var splash = go.transform.Find("Root/water")?.GetComponent<ParticleSystem>();
                if (splash != null)
                {
                    var main = splash.main;
                    main.gravityModifier = 0f;
                    main.startSpeed = 9f;
                    splash.Clear(true);
                    splash.Play(true);
                }
            }
        }
        else
        {
            go.transform.SetParent(GameObject.Find("PooledPrefabs").transform, true);
            go.transform.position = transform.position;
        }
        //go.transform.SetPositionAndRotation(transform.position, transform.rotation);
    }

    void Explode()
    {
        Collider[] colliders = Physics.OverlapSphere(transform.position, TabletopLevel.Metres(explosionRadius));
        if (CuteDefense.Runtime.LevelContext.Current != null)
        {
            var enemies = new List<EnemyBase>();
            foreach (var collider in colliders)
                if (collider.CompareTag(enemyTag) && collider.TryGetComponent<EnemyBase>(out var enemy) &&
                    !enemy.isdead && !enemies.Contains(enemy)) enemies.Add(enemy);
            enemies.Sort((a, b) => Vector3.SqrMagnitude(a.transform.position - transform.position)
                .CompareTo(Vector3.SqrMagnitude(b.transform.position - transform.position)));
            int count = maxTargets > 0 ? Mathf.Min(maxTargets, enemies.Count) : enemies.Count;
            for (int i = 0; i < count; i++) Damage(enemies[i].transform, 1f);
            return;
        }
        foreach (Collider collider in colliders)
        {
            if (collider.CompareTag(enemyTag))
            {
                float damageRatio = 1 - Vector3.Distance(collider.transform.position, transform.position) / TabletopLevel.Metres(explosionRadius + xRadius);
                //Debug.Log("The damage ratio is: " + damageRatio);
                Damage(collider.transform, damageRatio);
            }
        }
    }

    void Damage(Transform enemy, float damageRatio)
    {
        if (enemy == null || !enemy.gameObject.activeInHierarchy) return;
        ITakeDamage takeDamage = enemy.GetComponent<ITakeDamage>();
        if (takeDamage != null)
        {
            float floatDamage = damage * damageRatio;
            //Debug.Log("The damage taken by AOE Missile is: " + (int)floatDamage);
            if (TabletopLevel.Instance != null && enemy.TryGetComponent<EnemyBase>(out var enemyBase))
                enemyBase.TakeDamage(floatDamage, 0f);
            else
            {
                actualDamage = (int)floatDamage;
                takeDamage.TakeDamage(actualDamage);
            }
        }
        else
        {
            Debug.LogWarning("No component on the enemy found, check if it's the right script");
        }

        //Destroy(enemy.gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, TabletopLevel.Metres(explosionRadius));
    }

    
}
