using UnityEngine;
using System.Collections.Generic;

[ExecuteAlways]
public sealed class TabletopVisualTone : MonoBehaviour
{
    [Range(.5f, 1f)] public float brightness = .88f;
    static readonly int[] colors = {
        Shader.PropertyToID("_TopColor"), Shader.PropertyToID("_WarmColor"),
        Shader.PropertyToID("_CoolColor"), Shader.PropertyToID("_BottomColor"),
        Shader.PropertyToID("_GradientColor")
    };
    MaterialPropertyBlock block;
    static readonly Dictionary<Material, Material> unlitMaterials = new Dictionary<Material, Material>();

    public static void MakeUnlit(GameObject root)
    {
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
        if (unlit == null) return;
        foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer is ParticleSystemRenderer || renderer is LineRenderer || renderer is TrailRenderer) continue;
            var materials = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < materials.Length; i++)
            {
                Material source = materials[i];
                if (source == null || source.shader.name != "Universal Render Pipeline/Lit") continue;
                if (!unlitMaterials.TryGetValue(source, out Material replacement))
                {
                    replacement = new Material(unlit) { name = source.name + " Level4 Unlit" };
                    replacement.SetColor("_BaseColor", source.GetColor("_BaseColor"));
                    replacement.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
                    replacement.SetTextureScale("_BaseMap", source.GetTextureScale("_BaseMap"));
                    replacement.SetTextureOffset("_BaseMap", source.GetTextureOffset("_BaseMap"));
                    if (source.HasProperty("_Cull")) replacement.SetFloat("_Cull", source.GetFloat("_Cull"));
                    if (source.HasProperty("_AlphaClip") && source.GetFloat("_AlphaClip") > .5f)
                    {
                        replacement.SetFloat("_AlphaClip", 1f);
                        replacement.SetFloat("_Cutoff", source.GetFloat("_Cutoff"));
                        replacement.EnableKeyword("_ALPHATEST_ON");
                    }
                    if (source.HasProperty("_Surface") && source.GetFloat("_Surface") > .5f)
                    {
                        replacement.SetFloat("_Surface", 1f);
                        replacement.SetFloat("_SrcBlend", source.GetFloat("_SrcBlend"));
                        replacement.SetFloat("_DstBlend", source.GetFloat("_DstBlend"));
                        replacement.SetFloat("_ZWrite", 0f);
                        replacement.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                        replacement.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    }
                    unlitMaterials.Add(source, replacement);
                }
                materials[i] = replacement;
                changed = true;
            }
            if (changed) renderer.sharedMaterials = materials;
        }
    }

    void OnEnable() { Apply(); }
    void OnValidate() { Apply(); }

    void Apply()
    {
        if (block == null) block = new MaterialPropertyBlock();
        foreach (var renderer in GetComponentsInChildren<Renderer>(true))
        {
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                var material = materials[i];
                if (material == null || material.shader.name != "CuteDefense/Monument Court/Architectural Color") continue;
                renderer.GetPropertyBlock(block, i);
                foreach (int color in colors) block.SetColor(color, material.GetColor(color) * brightness);
                renderer.SetPropertyBlock(block, i);
            }
        }
    }
}
