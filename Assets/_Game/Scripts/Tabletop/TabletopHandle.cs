using UnityEngine;

public sealed class TabletopHandle : MonoBehaviour
{
    public Renderer surface;
    int hoveredFrame = -10;
    LineRenderer edge;
    Material edgeMaterial;

    void Awake()
    {
        var hitArea = GetComponent<BoxCollider>();
        if (hitArea == null) return;
        var marker = new GameObject("Ground hover edge");
        marker.transform.SetParent(transform, false);
        edge = marker.AddComponent<LineRenderer>();
        edge.useWorldSpace = false;
        edge.loop = true;
        edge.positionCount = 4;
        edge.startWidth = edge.endWidth = .006f;
        edge.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        edge.receiveShadows = false;
        edgeMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        edgeMaterial.SetColor("_BaseColor", new Color(.18f, 1f, .85f));
        edge.material = edgeMaterial;
        var center = hitArea.center;
        var half = hitArea.size * .5f;
        float y = center.y + half.y + .012f;
        edge.SetPosition(0, new Vector3(center.x - half.x, y, center.z - half.z));
        edge.SetPosition(1, new Vector3(center.x + half.x, y, center.z - half.z));
        edge.SetPosition(2, new Vector3(center.x + half.x, y, center.z + half.z));
        edge.SetPosition(3, new Vector3(center.x - half.x, y, center.z + half.z));
        edge.enabled = false;
    }

    public void Hover() { hoveredFrame = Time.frameCount; }

    void LateUpdate()
    {
        if (edge == null) return;
        edge.enabled = hoveredFrame >= Time.frameCount - 1;
        if (edge.enabled)
        {
            float pulse = .75f + .25f * Mathf.Sin(Time.unscaledTime * 6f);
            edge.startColor = edge.endColor = new Color(pulse, pulse, pulse);
        }
    }

    void OnDestroy()
    {
        if (edgeMaterial != null) Destroy(edgeMaterial);
    }
}
