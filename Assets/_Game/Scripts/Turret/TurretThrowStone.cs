using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CuteDefense.Data;
using CuteDefense.Runtime;

public class TurretThrowStone : MonoBehaviour
{
    [Header("Rolling Stone Baby")]
    public GameObject stonePrefab;
    private Transform throwPosition;
    public float rollingSpeed = 8f;
    public int stoneDamage = 20;
    public int stoneMaxTargets;
    public CombatElement element;
    public Chapter1TowerSpecial special;
    float chapterReadyAt;
    public bool IsChapterChicken => special==Chapter1TowerSpecial.Chicken;
    public float ChapterRollRange
    {
        get
        {
            if (!Level4DemoProfile.Active) return 3.5f;
            var trigger = GetComponent<BoxCollider>();
            var muzzle = throwPosition != null ? throwPosition : transform.Find("ThrowPosition");
            if (trigger == null || muzzle == null) return 3.5f;
            // Level4 already authors its reach in this trigger. Do not replace it with Chapter1's shorter range.
            Vector3 end = trigger.transform.TransformPoint(trigger.center + Vector3.forward * trigger.size.z * .5f);
            Vector3 direction = TabletopLevel.Instance != null
                ? TabletopLevel.Instance.transform.InverseTransformDirection(transform.forward) : transform.forward;
            direction.y = 0; direction.Normalize();
            return Mathf.Max(0, Vector3.Dot(TabletopLevel.Local(end) - TabletopLevel.Local(muzzle.position), direction));
        }
    }

    public float coolDown = 1f;
    private float timer = 0f;
    private bool readyToThrow;
    public float animationGap = 0.4f;
    public Animator myAnim;
    //private BoxCollider col;
    //private float colCenter;


    private void Start()
    {
        timer = 0f;
        readyToThrow = true;
        throwPosition = transform.Find("ThrowPosition");
        //col = GetComponent<BoxCollider>();
        //colCenter = rollingSpeed / 2f + 0.5f;
        //col.center = new Vector3(0, 0, colCenter);
    }

    IEnumerator ThrowStone()
    {
        Debug.Log(gameObject.name + ": Start Animation here");
        if(myAnim!=null) myAnim.SetTrigger("Attack");
        // Attack values are captured before animation; later upgrades do not rewrite this shot.
        bool chicken=IsChapterChicken;
        int damage=stoneDamage;
        float speed=rollingSpeed;
        int level=GetComponent<TurretLevel>()!=null?GetComponent<TurretLevel>().currentLevel:1;
        var candidate=chicken?ChapterTarget():null;
        int floor=candidate!=null?candidate.FloorId:0;
        Vector3 direction=TabletopLevel.Instance!=null
            ? TabletopLevel.Instance.transform.InverseTransformDirection(transform.forward):transform.forward;
        direction.y=0; direction.Normalize();
        yield return new WaitForSeconds(animationGap);

        GameObject go = (CuteDefense.Runtime.LevelContext.Current != null ? PoolManager.Instance.SpawnFromSubPool(stonePrefab, throwPosition) : PoolManager.Instance.SpawnFromSubPool(stonePrefab.name.ToString(), throwPosition));
        var stone = go.GetComponent<RollingStone>();
        stone.stoneDamage = chicken?damage:stoneDamage;
        stone.maxTargets = stoneMaxTargets;
        go.transform.SetParent(GameObject.Find("PooledPrefabs").transform, true);
        go.transform.position = throwPosition.position;

        if(chicken)
        {
            stone.LaunchChapter(TabletopLevel.Local(throwPosition.position),direction,floor,damage,speed,level,this);
            yield break;
        }
        float zForce = Random.Range(rollingSpeed - 1f, rollingSpeed + 1f);
        if (TabletopLevel.Instance != null)
        {
            var body = go.GetComponent<TabletopLocalBody>();
            body.followRouteSurface = true;
            body.velocity = TabletopLevel.Instance.transform.InverseTransformDirection(transform.forward) * zForce;
        }
        else go.GetComponent<Rigidbody>().linearVelocity = transform.forward * zForce;
    }

    EnemyBase ChapterTarget()
    {
        if(throwPosition==null) return null;
        Vector3 start=TabletopLevel.Local(throwPosition.position);
        Vector3 direction=TabletopLevel.Instance!=null
            ? TabletopLevel.Instance.transform.InverseTransformDirection(transform.forward):transform.forward;
        direction.y=0; direction.Normalize();
        var path=new TabletopLocalBody.StraightRollPath(start,direction,ChapterRollRange);
        var candidates=new List<EnemyBase>();
        foreach(var enemy in LevelStatus.EnemyBaseList)
            if(Chapter1Combat.CanHit(enemy) && path.Contains(start,direction,
                Chapter1Combat.SurfaceLocalPosition(enemy),0,path.EndDistance)) candidates.Add(enemy);
        return Chapter1Combat.SelectTarget(candidates,false);
    }
    void OnDisable() { StopAllCoroutines(); chapterReadyAt=0; }
    private void Update()
    {
        if(IsChapterChicken)
        {
            if(Time.time>=chapterReadyAt && ChapterTarget()!=null)
            {
                chapterReadyAt=Time.time+coolDown;
                StartCoroutine(ThrowStone());
            }
            return;
        }
        #region Timer
        if (timer < coolDown && !readyToThrow)
        {
            timer += Time.deltaTime;
        }
        else
        {
            readyToThrow = true;
            timer = 0f;
        }
        #endregion
    }

    private void OnTriggerStay(Collider other)
    {
        if (!IsChapterChicken && other.CompareTag("Enemy") && readyToThrow)
        {
            readyToThrow = false;
            StartCoroutine(ThrowStone());
        }
    }
}
