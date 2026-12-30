using System.Collections;
using UnityEngine;

public class GetBurned : MonoBehaviour, IBurn
{
    [Header("Burn")]
    [SerializeField] private float burnStep = 0;
    [SerializeField] private float burnCount = 0;
    private float burningCount = 0;
    [SerializeField] bool isBurning = false;

    private EnemyBase enemyBase;

    [Header("Visual")]
    public GameObject burnVFX;
    private GameObject activeFlame;

    private void Awake()
    {
        enemyBase= GetComponent<EnemyBase>();
    }
    private void OnDisable()
    {
        burnCount = 0;
        burnStep = 0;
        burningCount = 0;
        CancelInvoke();
        StopAllCoroutines();
        isBurning = false;
        ReleaseFlame();
    }

    private void ReleaseFlame()
    {
        var flame = activeFlame;
        activeFlame = null;
        // The particle can already have returned to its pool and been reused
        // by another enemy before this enemy is disabled.
        if (flame && flame.activeSelf && flame.transform.parent == transform)
            flame.GetComponent<PooledObjectAttachment>().PutBackToPool();
    }

    public void Burn(float burnWait, float burnDuration, float timePassed, int lazerDamage, int burnDamage)
    {
        if (!isActiveAndEnabled || enemyBase.isdead) return;
        burnCount += timePassed;
        if (burnCount > burnStep)
        {
            enemyBase.TakeDamage(lazerDamage, TabletopLevel.Instance != null ? .5f : 0f);
            if (!isActiveAndEnabled || enemyBase.isdead) return;
            burnStep += 1;
        }
        if (burnCount > burnWait)
        {
            if (!isBurning)
            {
                burnCount = 0;
                burnStep = 0;

                isBurning = true;
                burningCount = 0;

                GameObject go = (CuteDefense.Runtime.LevelContext.Current != null ? PoolManager.Instance.SpawnFromSubPool(burnVFX, transform) : PoolManager.Instance.SpawnFromSubPool(burnVFX.name.ToString(), transform));//This line needed for pooling
                go.transform.SetParent(transform, TabletopLevel.Instance != null);
                go.transform.SetPositionAndRotation(transform.position, transform.rotation);
                activeFlame = go;

                StartCoroutine(SufferBurn(burnDuration, burnDamage));
            }
        }
    }
    private IEnumerator SufferBurn(float burnDuration, int burnDamage)
    {
        while(burningCount < burnDuration)
        {
            enemyBase.TakeDamage(burnDamage, TabletopLevel.Instance != null ? .5f : 0f);
            burningCount++;
            //Debug.Log("Taken flame damage " + burningCount);
            yield return new WaitForSeconds(1);
        }

        burningCount = 0;
        isBurning = false;
        ReleaseFlame();


    }
}
