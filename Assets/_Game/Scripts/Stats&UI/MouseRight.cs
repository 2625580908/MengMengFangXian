using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class MouseRight : MonoBehaviour
{
    private RaycastHit hit;
    private Ray ray;
    Vector3 target;
    GameObject _curGameObject;

    [SerializeField] private GameObject UI;
    private void OnEnable()
    {
        VRPointerInput.WorldClicked += OnWorldPointerClicked;
    }

    private void OnDisable()
    {
        VRPointerInput.WorldClicked -= OnWorldPointerClicked;
    }

    private void OnWorldPointerClicked(RaycastHit pointerHit)
    {
        if (pointerHit.collider == null)
            return;

        if (!pointerHit.transform.CompareTag("Player"))
            return;

        hit = pointerHit;
        target = hit.point;
        _curGameObject = hit.transform.gameObject;
        UI.SetActive(true);
    }
}
