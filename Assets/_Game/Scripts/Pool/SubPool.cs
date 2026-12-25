using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SubPool
{
    List<GameObject> m_objects = new List<GameObject>();

    GameObject m_prefab;

    public string Name
    {
        get { return m_prefab.name;}
    }

    Transform m_parent;

    public SubPool(Transform parent, GameObject go)
    {
        m_prefab = go;
        m_parent = parent;
    }

    public GameObject Spawn(Transform spawnAt, System.Action<GameObject> prepare = null)
    {
        GameObject go = null;

        foreach (var obj in m_objects)
        {
            if (!obj.activeSelf)
            {
                go = obj;
            }
        }

        if(go == null)
        {
            if (TabletopLevel.Instance != null)
            {
                var staging = new GameObject("Pool staging");
                staging.SetActive(false);
                go = GameObject.Instantiate(m_prefab, staging.transform, false);
                go.SetActive(false);
                if (CuteDefense.Runtime.LevelContext.Current != null
                    ? CuteDefense.Runtime.LevelContext.Current.Config.MakeSpawnedUnlit
                    : TabletopLevel.Instance.gameObject.scene.name == "Level_4") TabletopVisualTone.MakeUnlit(go);
                var agent = go.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (agent != null) agent.enabled = false;
                if (go.GetComponent<EnemyBase>() != null && go.GetComponent<EnemyPathFollower>() == null) go.AddComponent<EnemyPathFollower>();
                if (go.GetComponent<RollingStone>() != null) { var body = go.AddComponent<TabletopLocalBody>(); body.gravity = true; }
                var rb = go.GetComponent<Rigidbody>();
                if (rb != null) { rb.isKinematic = true; rb.useGravity = false; }
                go.transform.SetParent(TabletopLevel.Instance.poolRoot, false);
                GameObject.Destroy(staging);
            }
            else
            {
                go = GameObject.Instantiate<GameObject>(m_prefab);
                go.transform.parent = m_parent;
            }
            m_objects.Add(go);
        }

        if (TabletopLevel.Instance != null)
        {
            go.transform.SetParent(TabletopLevel.Instance.poolRoot, false);
            go.transform.localScale = m_prefab.transform.localScale;
            var context = CuteDefense.Runtime.LevelContext.Current;
            if (context != null) go.transform.localScale *= context.Config.EffectScale(m_prefab);
            go.transform.SetPositionAndRotation(spawnAt.position, spawnAt.rotation);
            foreach (var particle in go.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = particle.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                particle.Clear(true);
            }
        }

        //option two, functional, but need to change this
        
        PooledObjectAttachment attachment = go.GetComponent<PooledObjectAttachment>();
        if (attachment == null) 
            attachment = go.AddComponent<PooledObjectAttachment>();
        attachment.SetPool(this);
        prepare?.Invoke(go);
        go.SetActive(true);
        go.SendMessage("OnObjectSpawn", SendMessageOptions.DontRequireReceiver);

        return go;
    }

    public void Despawn(GameObject go)
    {
        if (Contain(go))
        {
            //go.SendMessage("OnObjectDespawn", SendMessageOptions.DontRequireReceiver);
            go.SetActive(false);
        }
    }
    public void Despawn(GameObject go, int id)
    {
        if (Contain(go))
        {
            m_objects[id].SetActive(false);
        }
    }

    public void ClearAll()
    {
        foreach (var obj in m_objects)
        {
            if (obj.activeSelf)
            {
                Despawn(obj);
            }
        }
    }

    

    //Judge if in the list or not
    public bool Contain(GameObject go)
    {
        return m_objects.Contains(go);
    }

    public int GetSubPoolIndex(GameObject go)
    {
        return m_objects.IndexOf(go);
    }
}
