using UnityEngine;
using CuteDefense.Data;
using CuteDefense.Runtime;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using System;
using UnityEngine.AI;

public class TurretShoot : MonoBehaviour
{

    [SerializeField] private Transform target;

    [Header("General")]
    public float range = 15f;
    public float verticalRange;
    public bool scanApproach;
    public Animator myAnim;

    [Header("Use Bullets (default)")]
    public GameObject bulletPrefab;
    public int projectileDamage;
    public CombatElement element;
    public Chapter1TowerSpecial special;
    public float chapterDamage;
    float stunReadyAt;
    public bool TryCrocodileStun(EnemyBase enemy, float now)
    {
        if(special!=Chapter1TowerSpecial.Crocodile || enemy==null || now<stunReadyAt || !enemy.TryControl(.25f,now)) return false;
        stunReadyAt=now+2f;
        AnimalAttackVfx.CrocodileStun(enemy);
        return true;
    }
    void OnDisable() { stunReadyAt=0; target=null; fireCountdown=0; }
    public float projectileExplosionRadius;
    public int projectileMaxTargets;
    public float coolDown = 1f;
    public float turnSpeed = 1f;

    [Header("Unity Setup Fields")]
    public Transform partToRotate;
    public Transform firePoint;
    public string enemyTag = "Enemy";
    public LayerMask enemyLayer;
    public LayerMask layerToBlock;
    public float animationGap = 0.4f;
    public bool isIntro = true;

    //rotate
    //find enemy closest to target
    private SphereCollider rangeCollider;
    [SerializeField] private List<EnemyBase> enemiesInRange = new List<EnemyBase>();
    [SerializeField] private List<EnemyBase> enemySelction = new List<EnemyBase>();
    [SerializeField] private List<float> higherSpeed = new List<float>();

    //private bool useRotate;

    void Start()
    {
        rangeCollider = GetComponent<SphereCollider>();
        rangeCollider.radius = range;
        if (TabletopLevel.Instance != null || scanApproach) InvokeRepeating(nameof(GetEnemyTarget), 0f, .2f);
        // InvokeRepeating(nameof(GetEnemyTarget), 0f, coolDown);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(enemyTag))
        {
            if (enemiesInRange.Count == 0 && TabletopLevel.Instance == null && !scanApproach)
            {
                InvokeRepeating(nameof(GetEnemyTarget), 0f, coolDown);
            }

            if (enemiesInRange.Count == 1 && !isIntro && SceneManager.GetActiveScene().name == "Level_1_3")
            {
                GameEvents.Instance.UpdateIntro("soldierIntro");
                //if (LevelStatus.Money >= 200 && !isIntro && SceneManager.GetActiveScene().name == "Level_1_3")
                //{
                //    GameEvents.Instance.UpdateIntro("upgradeIntro");
                //    isIntro = true;
                //}
                isIntro = true;
            }
        }
    }

    void GetEnemyQualified()
    {
        Collider[] hitColliders = Physics.OverlapSphere(transform.position, TabletopLevel.Metres(range), enemyLayer);
        foreach (Collider col in hitColliders)
        {
            EnemyBase enemy = col.GetComponent<EnemyBase>();

            if (!Chapter1Combat.CanHit(enemy) || enemiesInRange.Contains(enemy))
            { continue; }
            else if (Physics.Raycast(transform.position,
                enemy.transform.position + Vector3.up * TabletopLevel.Metres(0.5f) - transform.position,
                Vector3.Distance(transform.position, enemy.transform.position + Vector3.up * TabletopLevel.Metres(0.5f)), layerToBlock))
            { continue; }
            else if (TabletopLevel.Instance != null)
            {
                Vector3 delta = TabletopLevel.Local(enemy.transform.position) - TabletopLevel.Local(transform.position);
                float yRadius = verticalRange > 0f ? verticalRange : range;
                if ((delta.x * delta.x + delta.z * delta.z) / (range * range) +
                    delta.y * delta.y / (yRadius * yRadius) > 1f) continue;
            }
            else if (Vector3.Distance(transform.position, enemy.transform.position) > range + 0.5f)
            { continue; }

            enemiesInRange.Add(enemy);
        }
    }
    private void GetEnemyTarget()
    {
        target = null;
        enemiesInRange.Clear();
        enemySelction.Clear();
        higherSpeed.Clear();

        GetEnemyQualified();

        //if (enemiesInRange.Count == 0 && TabletopLevel.Instance == null)
        //{
        //    CancelInvoke(nameof(GetEnemyTarget));
        //}
        var selected=Chapter1Combat.SelectTarget(enemiesInRange,special==Chapter1TowerSpecial.ElectricRabbit);
        if(selected!=null) target=selected.transform;
    }

    private void Update()
    {
        if (target == null || !target.gameObject.activeInHierarchy || partToRotate == null) return;
        Vector3 up = TabletopLevel.Instance != null ? TabletopLevel.Instance.transform.up : Vector3.up;
        Vector3 direction = target.position - partToRotate.position;
        if (TabletopLevel.Instance != null) direction = Vector3.ProjectOnPlane(direction, up);
        if (direction.sqrMagnitude < .000001f) return;
        Quaternion lookRotation = Quaternion.LookRotation(direction, up);
        partToRotate.rotation = Quaternion.RotateTowards(partToRotate.rotation, lookRotation,
            turnSpeed * 180f * Time.deltaTime);
    }
    void Shoot()
    {
        //Debug.Log(gameObject.name + ": Start Animation here");
        if (myAnim)
            myAnim.SetTrigger("Attack");
        GameObject projectile = CuteDefense.Runtime.LevelContext.Current != null
            ? PoolManager.Instance.SpawnFromSubPool(bulletPrefab, firePoint)
            : PoolManager.Instance.SpawnFromSubPool(bulletPrefab.name.ToString(), firePoint);
        var shot = projectile.GetComponent<Projectile>();
        bool configured = GetComponent<CuteDefense.Runtime.TowerSlotBinding>() != null;
        shot.damage = configured || projectileDamage > 0 ? projectileDamage : bulletPrefab.GetComponent<Projectile>().damage;
        shot.explosionRadius = configured || projectileExplosionRadius > 0f ? projectileExplosionRadius : bulletPrefab.GetComponent<Projectile>().explosionRadius;
        shot.maxTargets = projectileMaxTargets;
        shot.element=element; shot.special=special; shot.chapterDamage=chapterDamage; shot.owner=this;
        projectile.GetComponent<ISetTarget>().SetTarget(target);
        projectile.transform.SetParent(GameObject.Find("PooledPrefabs").transform, true);
        projectile.transform.SetPositionAndRotation(firePoint.position, partToRotate.rotation);
    }

    private float fireCountdown = 0f;
    private void FixedUpdate()
    {
        fireCountdown += Time.deltaTime;

        if(fireCountdown>=coolDown && (special!=Chapter1TowerSpecial.None || element!=CombatElement.Neutral))
            GetEnemyTarget();
        if (fireCountdown >= coolDown && target != null && target.gameObject.activeSelf && !target.GetComponent<EnemyBase>().isdead)
        {
            fireCountdown = 0;
            Shoot();
        }
    }
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        var level = GetComponentInParent<TabletopLevel>();
        float scale = level != null ? level.transform.lossyScale.x : 1f;
        float shownRange = range, shownVertical = verticalRange;
        var slot = GetComponent<CuteDefense.Runtime.TowerSlotBinding>();
        var preview = slot != null ? slot.Preview() : null;
        if (preview != null) { shownRange = preview.Range; shownVertical = preview.VerticalRange; }
        Gizmos.matrix = Matrix4x4.TRS(transform.position, level != null ? level.transform.rotation : Quaternion.identity,
            new Vector3(shownRange, shownVertical > 0f ? shownVertical : shownRange, shownRange) * scale);
        Gizmos.DrawWireSphere(Vector3.zero, 1f);
        Gizmos.matrix = Matrix4x4.identity;

        if (target != null)
        {
            // Draws a blue line from this transform to the target
            Gizmos.color = Color.blue;
            Gizmos.DrawLine(firePoint.transform.position, target.position);
        }
    }
}
