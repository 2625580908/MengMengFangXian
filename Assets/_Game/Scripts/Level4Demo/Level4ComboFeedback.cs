using System.Collections.Generic;
using CuteDefense.Data;
using CuteDefense.Runtime;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

// Short world-space results, emitted only after the real combat effect succeeds.
public sealed class Level4ComboFeedback : MonoBehaviour
{
    sealed class Result
    {
        public Transform root;
        public TextMeshPro text;
        public Transform[] shards;
        public Vector3 origin;
        public float began, duration;
        public Color color;
        public bool thermal;
        public EnemyBase enemy;
        public int spawn;
        public string kind;
    }
    readonly List<Result> results = new List<Result>();
    Material cool, warm;
    Mesh crystal;
    Level4DemoUI ui;
    public int FreezeBursts { get; private set; }
    public int ThermalBursts { get; private set; }
    public int ConductionBursts { get; private set; }
    public int ThreeTargetBursts { get; private set; }

    void OnEnable()
    {
        Chapter1Combat.ThermalHit += OnThermal;
        Chapter1Combat.ConductionResolved += OnConduction;
    }
    void OnDisable()
    {
        Chapter1Combat.ThermalHit -= OnThermal;
        Chapter1Combat.ConductionResolved -= OnConduction;
        foreach (var result in results) if (result.root != null) result.root.gameObject.SetActive(false);
    }
    void Start()
    {
        ui = GetComponent<Level4DemoUI>();
        cool = new Material(Shader.Find("Sprites/Default")) { color = new Color(.35f,.8f,1f) };
        warm = new Material(Shader.Find("Sprites/Default")) { color = new Color(1f,.43f,.25f) };
        crystal = new Mesh { name = "Reaction fragments" };
        crystal.vertices = new[] { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        crystal.triangles = new[] { 0,4,2, 0,3,4, 0,5,3, 0,2,5, 1,2,4, 1,4,3, 1,3,5, 1,5,2 };
        crystal.colors = new[] { Color.white, Color.white, Color.white, Color.white, Color.white, Color.white };
        crystal.RecalculateNormals();
    }
    public void ShowFreeze(EnemyBase enemy)
    {
        FreezeBursts++;
        Show(enemy,"冻结",new Color(.18f,.55f,.75f),false,"freeze");
    }
    void OnThermal(EnemyBase enemy, float damage)
    {
        if (!Level4DemoProfile.Active || damage <= 0 || enemy == null) return;
        ThermalBursts++;
        Show(enemy,enemy.element == CombatElement.Ice ? "热裂 · 破壳" : "热裂",new Color(.83f,.32f,.22f),true,"thermal");
    }
    void OnConduction(EnemyBase enemy, int targets, CombatElement attackElement)
    {
        if (!Level4DemoProfile.Active || enemy == null || targets < 1) return;
        ConductionBursts++;
        if (targets >= 3) ThreeTargetBursts++;
        Show(enemy,"传导 ×" + targets,new Color(.5f,.3f,.72f),false,"conduction");
    }
    void Show(EnemyBase enemy,string message,Color color,bool thermal,string kind)
    {
        if (enemy == null || crystal == null || ui == null || ui.Font == null) return;
        Result result = null;
        foreach (var item in results)
            if (item.root.gameObject.activeSelf && item.enemy == enemy && item.spawn == enemy.SpawnVersion && item.kind == kind) { result=item; break; }
        if (result == null) foreach (var item in results) if (!item.root.gameObject.activeSelf) { result=item; break; }
        if (result == null && results.Count < 20)
        {
            result = new Result { root = new GameObject("Actual combo result").transform, shards = new Transform[6] };
            result.root.SetParent(transform,false);
            var label = new GameObject("Result label"); label.transform.SetParent(result.root,false);
            result.text = label.AddComponent<TextMeshPro>(); result.text.font=ui.Font;
            result.text.fontSize=3; result.text.alignment=TextAlignmentOptions.Center;
            result.text.textWrappingMode=TextWrappingModes.NoWrap;
            result.text.rectTransform.sizeDelta=new Vector2(4,1);
            for(int i=0;i<result.shards.Length;i++)
            {
                var go=new GameObject("Ice and fire fragment",typeof(MeshFilter),typeof(MeshRenderer));
                go.transform.SetParent(result.root,false); result.shards[i]=go.transform;
                go.GetComponent<MeshFilter>().sharedMesh=crystal;
                var renderer=go.GetComponent<MeshRenderer>(); renderer.sharedMaterial=(i&1)==0?cool:warm;
                renderer.shadowCastingMode=ShadowCastingMode.Off; renderer.receiveShadows=false;
            }
            results.Add(result);
        }
        if (result == null) result=results[0];
        result.enemy=enemy; result.spawn=enemy.SpawnVersion; result.kind=kind;
        result.origin=enemy.transform.position+Vector3.up*TabletopLevel.Metres(1.35f);
        result.root.position=result.origin;
        result.root.localScale=Vector3.one*(TabletopLevel.UnitScale/Mathf.Max(.0001f,transform.lossyScale.x));
        result.began=Time.time; result.duration=1.1f; result.thermal=thermal; result.color=color;
        result.text.text=message; result.text.color=color; result.root.gameObject.SetActive(true);
        foreach(var shard in result.shards) shard.gameObject.SetActive(thermal);
    }
    void LateUpdate()
    {
        var head=Camera.main;
        foreach(var result in results)
        {
            if(!result.root.gameObject.activeSelf) continue;
            float t=(Time.time-result.began)/result.duration;
            if(t>=1) { result.root.gameObject.SetActive(false); continue; }
            result.root.position=result.origin+Vector3.up*TabletopLevel.Metres(t*.45f);
            if(head!=null) result.root.rotation=Quaternion.LookRotation(result.root.position-head.transform.position,Vector3.up);
            var color=result.color; color.a=1-Mathf.Clamp01((t-.65f)/.35f); result.text.color=color;
            if(!result.thermal) continue;
            for(int i=0;i<result.shards.Length;i++)
            {
                float angle=i*Mathf.PI*2/result.shards.Length;
                result.shards[i].localPosition=new Vector3(Mathf.Cos(angle),Mathf.Sin(angle)-.2f,0)*(.15f+t*.6f);
                result.shards[i].localScale=Vector3.one*(.07f*(1-t));
                result.shards[i].localRotation=Quaternion.Euler(t*120,i*60,t*90);
            }
        }
    }
    void OnDestroy()
    {
        if(cool!=null) Destroy(cool);
        if(warm!=null) Destroy(warm);
        if(crystal!=null) Destroy(crystal);
    }
}
