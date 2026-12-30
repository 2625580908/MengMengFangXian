using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SwitchPathTrigger : MonoBehaviour
{
    [Header("ID")]
    public int id;

    private void OnEnable()
    {
        VRPointerInput.WorldClicked += OnWorldPointerClicked;
    }

    private void OnDisable()
    {
        VRPointerInput.WorldClicked -= OnWorldPointerClicked;
    }

    private void SwitchPath(int id)
    {
        //Debug.Log("Button is pressed, the path should be switched");
        GameEvents.Instance.SwitchPath(id);
    }

    private void OnWorldPointerClicked(RaycastHit hit)
    {
        if (hit.collider == null)
            return;

        var proxy = hit.collider.GetComponent<TabletopHitProxy>();
        if (proxy == null && (LayerMask.GetMask("Lu") & (1 << hit.collider.gameObject.layer)) == 0)
            return;
        SwitchPathTrigger clickedTrigger = proxy != null && proxy.target != null
            ? proxy.target.GetComponent<SwitchPathTrigger>() : hit.collider.GetComponentInParent<SwitchPathTrigger>();
        if (clickedTrigger == this)
            SwitchPath(id);
    }
}
