using System.Collections;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;

public class DynamicSwitchPathMovement : MonoBehaviour
{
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
    private Coroutine activeTween;
    [Header("SFX")]
    public string moveSFX = "Buzzer";

    [Header("Navmesh stuff")]
    [SerializeField] private NavMeshSurface surface;

    private void Start()
    {
        //Initializaiton
        surface = GameObject.Find("Road").GetComponent<NavMeshSurface>();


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

    private void OnDisable()
    {
        GameEvents.Instance.OnSwitchPath -= SwitchPath;
    }

    public void SwitchPath(int id)
    {
        if (id == this.id)
        {
            //StartCoroutine(RecalculateNavMesh());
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
            //else if (isChangeMat)
            //{
            //    if (alt)
            //        this.GetComponent<MeshRenderer>().material = mat2;
            //    else
            //        this.GetComponent<MeshRenderer>().material = mat1;
            //}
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
        surface.UpdateNavMesh(surface.navMeshData);
    }
}
