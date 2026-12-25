using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class Wave
{
    [System.NonSerialized] public CuteDefense.Runtime.ResolvedEnemy configuredEnemy;
    [System.NonSerialized] public string spawnPointId;
    public string enemyPrefabName;
    public int count;
    public float rate;
    public float interval;
    public float startAt;
}
