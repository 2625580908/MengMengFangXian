using UnityEngine;
public sealed class TabletopTarget : MonoBehaviour
{
    public int id = -1;
    public Renderer[] renderers;
    public Mesh[] outlineMeshes;
    public Transform aimAnchor;
    [System.NonSerialized] public float outlineUnitsPerMetre = 1;
    MaterialPropertyBlock outlineBlock;
    Material outlineMaterial;
    Material maskMaterial;
    Renderer[] outlines;
    Renderer[] masks;
    bool shown;
    public bool Selected { get; set; }
    int hoveredFrame = -10;
    TextMesh label;
    float Remaining
    {
        get
        {
            if (id < 0 || TabletopLevel.Instance == null) return 0;
            float value = 0;
            foreach (var m in TabletopLevel.Instance.GetComponentsInChildren<TabletopMechanism>())
                if (m.id == id) value = Mathf.Max(value, m.RemainingCooldown);
            return value;
        }
    }
    public bool CoolingDown => Remaining > 0;
    public Color Color => CoolingDown ? new Color(1f,.55f,.12f) : new Color(.15f,1f,.85f);
    public void Hover(bool active) { if (active) hoveredFrame = Time.frameCount; }
    void Awake()
    {
        var shader = Resources.Load<Shader>("TabletopOutline");
        var maskShader = Resources.Load<Shader>("TabletopOutlineMask");
        if (shader == null || maskShader == null || renderers == null) return;
        outlineMaterial = new Material(shader);
        maskMaterial = new Material(maskShader);
        var result = new System.Collections.Generic.List<Renderer>();
        var maskResult = new System.Collections.Generic.List<Renderer>();
        for (int index = 0; index < renderers.Length; index++)
        {
            var source = renderers[index];
            if (source == null || source.GetComponent<MeshFilter>()?.sharedMesh == null) continue;
            var maskObject = new GameObject("Hover stencil");
            maskObject.transform.SetParent(source.transform, false);
            maskObject.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
            var mask = maskObject.AddComponent<MeshRenderer>();
            var maskMaterials = new Material[source.sharedMaterials.Length];
            for (int i = 0; i < maskMaterials.Length; i++) maskMaterials[i] = maskMaterial;
            mask.sharedMaterials = maskMaterials;
            mask.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            maskResult.Add(mask);
            maskObject.SetActive(false);
            var go = new GameObject("Hover outline");
            go.transform.SetParent(source.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = outlineMeshes != null && index < outlineMeshes.Length && outlineMeshes[index] != null
                ? outlineMeshes[index] : source.GetComponent<MeshFilter>().sharedMesh;
            var outline = go.AddComponent<MeshRenderer>();
            var materials = new Material[source.sharedMaterials.Length];
            for (int i = 0; i < materials.Length; i++) materials[i] = outlineMaterial;
            outline.sharedMaterials = materials;
            outline.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            outline.receiveShadows = false;
            result.Add(outline);
            go.SetActive(false);
        }
        outlines = result.ToArray();
        masks = maskResult.ToArray();
    }
    void OnDestroy()
    {
        if (outlineMaterial != null) Destroy(outlineMaterial);
        if (maskMaterial != null) Destroy(maskMaterial);
    }
    void LateUpdate()
    {
        float remaining = Remaining;
        bool hovered = Selected || hoveredFrame >= Time.frameCount - 1;
        if (outlines != null)
        {
            if (hovered != shown)
            {
                foreach (var outline in outlines) if (outline != null) outline.gameObject.SetActive(hovered);
                foreach (var mask in masks) if (mask != null) mask.gameObject.SetActive(hovered);
                shown = hovered;
            }
            if (hovered)
            {
                if (outlineBlock == null) outlineBlock = new MaterialPropertyBlock();
                outlineBlock.SetColor("_OutlineColor", Selected ? new Color(1f, .82f, .32f) : Color);
                outlineBlock.SetFloat("_OutlineWidth", outlineUnitsPerMetre*(.0023f + .00025f * Mathf.Sin(Time.unscaledTime * 8f)));
                foreach (var outline in outlines) if (outline != null) outline.SetPropertyBlock(outlineBlock);
            }
        }
        if (remaining > 0)
        {
            if (label == null)
            {
                var go = new GameObject("Cooldown"); go.transform.SetParent(transform, false); label = go.AddComponent<TextMesh>();
                label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); label.GetComponent<Renderer>().sharedMaterial = label.font.material;
                label.fontSize = 48; label.characterSize = .018f; label.anchor = TextAnchor.LowerCenter; label.color = new Color(1f,.75f,.2f);
                var scale = transform.lossyScale; go.transform.localScale = new Vector3(1/scale.x,1/scale.y,1/scale.z);
            }
            var currentScale = transform.lossyScale; label.transform.localScale = new Vector3(1/currentScale.x, 1/currentScale.y, 1/currentScale.z);
            label.gameObject.SetActive(true); label.text = remaining.ToString("0.0") + "s";
            var hit = aimAnchor != null ? aimAnchor : transform.Find("MR 3cm hit target"); label.transform.position = (hit != null ? hit.position : transform.position) + Vector3.up*.025f;
            if (Camera.main != null) label.transform.rotation = Camera.main.transform.rotation;
        }
        else if (label != null) label.gameObject.SetActive(false);
    }
}
