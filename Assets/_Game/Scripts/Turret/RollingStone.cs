using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using CuteDefense.Data;
using CuteDefense.Runtime;

public class RollingStone : MonoBehaviour, IPooledObject
{
    public int stoneDamage = 20;
    public int maxTargets;
    public float lifeTime = 5f;
    readonly HashSet<EnemyBase> hitEnemies = new HashSet<EnemyBase>();
    readonly Dictionary<EnemyBase,int> chapterHits=new Dictionary<EnemyBase,int>();
    bool chapterShot;
    Vector3 chapterOrigin,chapterDirection;
    float chapterDistance,chapterSpeed,chapterDamage;
    int chapterFloor,chapterLevel,chapterHitCount;
    Component chapterOwner;
    TabletopLocalBody.StraightRollPath chapterPath;
    public bool IsChapterShot => chapterShot;

    [Header("SFX")]
    public string spawnSFX = "Buzzer";
    public string rollSFX = "Phasor";
    [SerializeField] private int sfxID;
    private bool playingLoop = false;
    [Header("VFX")]
    public GameObject rollVFX;

    private void Start()
    {
        if(rollVFX==null || PoolManager.Instance==null) return;
        GameObject go = PoolManager.Instance.SpawnFromSubPool(rollVFX.name.ToString(), transform);
        go.transform.SetParent(transform, TabletopLevel.Instance != null);
        go.transform.SetPositionAndRotation(transform.position, transform.rotation);
        if (go.TryGetComponent<HandleRotation>(out HandleRotation hR))
            hR.SetStone(GetComponent<Rigidbody>());
    }
    #region Pool
    //using pool start
    //Must have, even left blank. Also, put everything in Start() function here
    public void OnObjectSpawn()
    {
        hitEnemies.Clear(); chapterHits.Clear(); chapterShot=false;
        chapterDistance=0; chapterHitCount=0; chapterOwner=null;
        var body=GetComponent<TabletopLocalBody>(); if(body!=null) body.enabled=true;
        Invoke(nameof(DestroyStone), lifeTime);
        if(AudioManager.Instance!=null) AudioManager.Instance.PlaySFX(spawnSFX);
        
        playingLoop = false;
        if (!playingLoop)
        {
            playingLoop = true;
            if(AudioManager.Instance!=null) sfxID = AudioManager.Instance.PlaySFXLoop(rollSFX);
        }
    }
    //Must have, even left blank.
    public void OnObjectDespawn()
    {
    }
    //specifically for restoring some values, like health
    public void RestoreValues()
    {
        
    }
    //using pool end
    #endregion

    private void DestroyStone()
    {
        chapterShot=false;
        if (playingLoop)
        {
            playingLoop = false;
            if(AudioManager.Instance!=null) AudioManager.Instance.StopSFXLoop(sfxID);
        }
        var attachment=GetComponent<PooledObjectAttachment>();
        if(attachment!=null) attachment.PutBackToPool(); else gameObject.SetActive(false);
    }

    public void LaunchChapter(Vector3 start,Vector3 direction,int floor,float damage,float speed,int level,Component owner)
    {
        chapterOrigin=start; chapterDirection=new Vector3(direction.x,0,direction.z).normalized; chapterFloor=floor;
        chapterDamage=damage; chapterSpeed=speed; chapterLevel=Mathf.Clamp(level,1,3); chapterOwner=owner;
        chapterDistance=0; chapterHitCount=0; chapterHits.Clear(); chapterShot=true;
        var localBody=GetComponent<TabletopLocalBody>(); if(localBody!=null) localBody.enabled=false;
        var body=GetComponent<Rigidbody>(); if(body!=null && !body.isKinematic) body.linearVelocity=Vector3.zero;
        float range=owner is TurretThrowStone chicken?chicken.ChapterRollRange:3.5f;
        chapterPath=new TabletopLocalBody.StraightRollPath(start,chapterDirection,range);
        if(chapterPath.EndDistance<=0 || !chapterPath.TryHeight(0,out float ground)) { DestroyStone(); return; }
        if(chapterPath.Grounded) start.y=ground+.12f;
        transform.position=TabletopLevel.World(start);
        // Collider events must not duplicate the deterministic swept hit path.
    }
    void Update() { if(chapterShot) TickChapterStone(Time.deltaTime,Time.time); }
    public void TickChapterStone(float delta,float now)
    {
        if(!chapterShot) return;
        float next=Mathf.Min(chapterPath.EndDistance,chapterDistance+Mathf.Max(0,delta)*chapterSpeed);
        if(!chapterPath.CanAdvance(chapterDistance,next) || !chapterPath.TryHeight(next,out float ground)) { DestroyStone(); return; }
        var candidates=new List<EnemyBase>();
        foreach(var enemy in LevelStatus.EnemyBaseList)
        {
            if(!Chapter1Combat.CanHit(enemy) || enemy.FloorId!=chapterFloor ||
                chapterHits.TryGetValue(enemy,out int version) && version==enemy.SpawnVersion) continue;
            Vector3 position=Chapter1Combat.SurfaceLocalPosition(enemy);
            float along=Vector3.Dot(position-chapterOrigin,chapterDirection);
            if(along<chapterDistance-.0001f || along>next+.0001f) continue;
            if(chapterPath.Contains(chapterOrigin,chapterDirection,position,chapterDistance,next)) candidates.Add(enemy);
        }
        candidates.Sort((a,b)=>
        {
            float aa=Vector3.Dot(Chapter1Combat.SurfaceLocalPosition(a)-chapterOrigin,chapterDirection);
            float bb=Vector3.Dot(Chapter1Combat.SurfaceLocalPosition(b)-chapterOrigin,chapterDirection);
            return aa!=bb?aa.CompareTo(bb):a.GetEntityId().CompareTo(b.GetEntityId());
        });
        var hits=new List<CombatHit>();
        foreach(var enemy in candidates)
        {
            chapterHits[enemy]=enemy.SpawnVersion;
            float multiplier=1f+Mathf.Min(chapterHitCount,5)*.1f;
            hits.Add(new CombatHit(enemy,chapterDamage*multiplier,chapterLevel)); chapterHitCount++;
        }
        if(hits.Count>0)
        {
            if(chapterOwner!=null) Chapter1CombatQueue.Submit(hits,CombatElement.Fire,now,chapterOwner);
            else Chapter1Combat.ResolveHits(hits,CombatElement.Fire,now);
        }
        Vector3 previous=transform.position;
        chapterDistance=next;
        Vector3 point=chapterOrigin+chapterDirection*next;
        if(chapterPath.Grounded) point.y=ground+.12f;
        transform.position=TabletopLevel.World(point);
        float travelled=Vector3.Distance(previous,transform.position)/TabletopLevel.UnitScale;
        Vector3 axis=TabletopLevel.Instance!=null?TabletopLevel.Instance.transform.TransformDirection(Vector3.Cross(Vector3.up,chapterDirection)):Vector3.Cross(Vector3.up,chapterDirection);
        transform.Rotate(axis,travelled/.12f*Mathf.Rad2Deg,Space.World);
        if(chapterDistance>=chapterPath.EndDistance) DestroyStone();
    }
    void OnDisable()
    {
        CancelInvoke(); chapterShot=false;
        if(playingLoop)
        {
            playingLoop=false;
            if(AudioManager.Instance!=null) AudioManager.Instance.StopSFXLoop(sfxID);
        }
    }
    private void OnTriggerEnter(Collider other)
    {
        if(chapterShot) return;
        if (other.CompareTag("Enemy"))
        {
            if (TabletopLevel.Instance == null && other.TryGetComponent<KnockedOff>(out KnockedOff minion))
            {
                minion.KnockOff();
            }
            else
            {
                if (TabletopLevel.Instance != null && other.TryGetComponent<EnemyBase>(out var enemy))
                {
                    if (hitEnemies.Contains(enemy) || maxTargets > 0 && hitEnemies.Count >= maxTargets) return;
                    hitEnemies.Add(enemy);
                }
                ITakeDamage e = other.GetComponent<ITakeDamage>();
                e.TakeDamage(stoneDamage);
            }
        }
    }
}
