using UnityEngine;

public sealed class TabletopHandle : MonoBehaviour
{
    public Renderer surface;
    int hoveredFrame = -10;
    LineRenderer edge;
    Material edgeMaterial;
    bool showBaseEdge;
    public float WidthScale {get;set;}=1;

    void Awake()
    {
        var hitArea = GetComponent<BoxCollider>();
        if (hitArea == null) return;
        ConfigureEdge(new Bounds(hitArea.center,hitArea.size),.012f,GetComponentInParent<TabletopLevel>()?.ChapterBoardControls == true);
    }

    public void ConfigureEdge(Bounds localBounds,float clearance,bool idleEdge)
    {
        if(edge!=null)return;
        var marker = new GameObject("Ground hover edge");
        marker.transform.SetParent(transform, false);
        edge = marker.AddComponent<LineRenderer>();
        edge.useWorldSpace = false;
        edge.loop = true;
        edge.positionCount = 4;
        edge.widthCurve = AnimationCurve.Constant(0, 1, 1);
        edge.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        edge.receiveShadows = false;
        edgeMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        edge.material = edgeMaterial;
        showBaseEdge = idleEdge;
        var center = localBounds.center;
        var half = localBounds.extents;
        float y = center.y + half.y + clearance;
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
        bool highlighted = hoveredFrame >= Time.frameCount - 1;
        edge.enabled = highlighted || showBaseEdge;
        if (edge.enabled)
        {
            float pulse = .75f + .25f * Mathf.Sin(Time.unscaledTime * 6f);
            edgeMaterial.SetColor("_BaseColor", new Color(.18f, 1f, .85f, highlighted ? 1f : .55f));
            edge.widthMultiplier = (highlighted ? .006f : .002f)*WidthScale;
            edge.startColor = edge.endColor = highlighted ? new Color(pulse, pulse, pulse) : Color.white;
        }
    }

    void OnDestroy()
    {
        if (edgeMaterial != null) Destroy(edgeMaterial);
    }
}
