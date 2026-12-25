using System.Collections;
using System.Collections.Generic;
using Unity.AI.Navigation;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SwitchPathMovement : MonoBehaviour
{
    public NavMeshSurface surface;

    [Header("ID")]
    public int id;
    [Header("Movement")]
    public bool isRotate;
    public bool isChangeMat;

    public Vector3 altTrans;
    public Material mat1;
    public Material mat2;

    private Material iniMat;
    private Vector3 iniTrans;
    private bool alt;
    [Header("SFX")]
    public string moveSFX = "Buzzer";

    [Header("UI")]
    public Canvas cooldownUI;

    private Dictionary<int, float> cooldowns = new();
    private float cooldownTime = 3f;
    private string enemyTag = "Enemy";
    private bool isIntro = false;
    private Coroutine activeTween;

    private void Start()
    {
        GameEvents.Instance.OnSwitchPath += SwitchPath;

        alt = true;
        if (isRotate)
        {
            iniTrans = transform.rotation.eulerAngles;
        }
        //else if (isChangeMat)
        //{
        //    iniMat = mat1;
        //}
        else
        {
            //iniTrans = transform.position;
            iniTrans = transform.localPosition;
        }
    }

    private void Update() {
        List<int> keys = new(cooldowns.Keys);
        foreach (int key in keys)
        {
            cooldowns[key] -= Time.deltaTime;
            if (cooldowns[key] <= 0f)
            {
                cooldowns.Remove(key);
            }
        }

        if (cooldownUI)
        {
            cooldownUI.enabled = cooldowns.ContainsKey(id);
        }
    }

    private void OnDisable()
    {
        GameEvents.Instance.OnSwitchPath -= SwitchPath;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(enemyTag) && !isIntro && SceneManager.GetActiveScene().name == "Level_1_3")
        {
            GameEvents.Instance.UpdateIntro("machineIntro");
            isIntro = true;
        }
    }

    public void SwitchPath(int id)
    {
        if (id == this.id && !cooldowns.ContainsKey(id))
        {
            cooldowns.Add(id, cooldownTime);

            InvokeRepeating(nameof(SwitchNavMesh), 0f, 0.02f);
            Invoke(nameof(CancelInvoke), 1f);
            AudioManager.Instance.PlaySFX(moveSFX);
            if (isRotate)
            {
                if (alt)
                    StartTween(TransformTween.RotateWorld(transform, altTrans, 1f));
                else
                    StartTween(TransformTween.RotateWorld(transform, iniTrans, 1f));
            }
            else if (isChangeMat)
            {
                if (alt)
                    this.GetComponent<MeshRenderer>().material = mat2;
                else
                    this.GetComponent<MeshRenderer>().material = mat1;
            }
            else
            {
                if (alt)
                    StartTween(TransformTween.MoveLocal(transform, altTrans, 1f));
                else
                    StartTween(TransformTween.MoveLocal(transform, iniTrans, 1f));
            }

            alt = !alt;
        }
    }

    private void StartTween(IEnumerator tween)
    {
        if (activeTween != null)
        {
            StopCoroutine(activeTween);
        }

        activeTween = StartCoroutine(tween);
    }

    void SwitchNavMesh()
    {
        surface = transform.parent.GetComponent<NavMeshSurface>();
        surface.UpdateNavMesh(surface.navMeshData);
    }
}
