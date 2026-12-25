using System.Collections.Generic;
using UnityEngine.Rendering.RenderGraphModule;

// TODO: Remove for URP 13.
// https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@13.1/manual/upgrade-guide-2022-1.html
#pragma warning disable CS0618

namespace UnityEngine.Rendering.Universal.PostProcessing {
/// <summary>
/// A render pass for executing custom post processing renderers.
/// </summary>
public class CompoundPass : ScriptableRenderPass {
    /// <summary>
    /// The injection point of the pass.
    /// </summary>
    private readonly InjectionPoint _injectionPoint;

    /// <summary>
    /// The pass name which will be displayed on the command buffer in the frame debugger.
    /// </summary>
    private string m_PassName;

    /// <summary>
    /// List of all post process renderer instances.
    /// </summary>
    private List<CompoundRenderer> m_PostProcessRenderers;

    /// <summary>
    /// List of all post process renderer instances that are active for the current camera.
    /// </summary>
    private List<int> m_ActivePostProcessRenderers;

    private RenderingData _renderingData;

    /// <summary>
    /// A list of profiling samplers, one for each post process renderer
    /// </summary>
    private List<ProfilingSampler> m_ProfilingSamplers;

    /// <summary>
    /// Gets whether this render pass has any post process renderers to execute
    /// </summary>
    public bool HasPostProcessRenderers => m_PostProcessRenderers.Count != 0;

    /// <summary>
    /// Construct the custom post-processing render pass
    /// </summary>
    /// <param name="injectionPoint">The post processing injection point</param>
    /// <param name="renderers">The list of classes for the renderers to be executed by this render pass</param>
    public CompoundPass(InjectionPoint injectionPoint, List<CompoundRenderer> renderers) {
        _injectionPoint = injectionPoint;
        m_ProfilingSamplers = new List<ProfilingSampler>(renderers.Count);
        m_PostProcessRenderers = renderers;
        foreach (var renderer in renderers) {
            // Get renderer name and add it to the names list
            var attribute = CompoundRendererFeatureAttribute.GetAttribute(renderer.GetType());
            m_ProfilingSamplers.Add(new ProfilingSampler(attribute?.Name));
        }

        // Pre-allocate a list for active renderers
        this.m_ActivePostProcessRenderers = new List<int>(renderers.Count);
        // Set render pass event and name based on the injection point.
        switch (injectionPoint) {
            case InjectionPoint.AfterOpaqueAndSky:
                renderPassEvent = RenderPassEvent.AfterRenderingSkybox;
                m_PassName = "[Dustyroom] PostProcess after Opaque & Sky";
                break;
            case InjectionPoint.BeforePostProcess:
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
                m_PassName = "[Dustyroom] PostProcess before PostProcess";
                break;
            case InjectionPoint.AfterPostProcess:
#if UNITY_2021_2_OR_NEWER
                renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
#else
                // NOTE: This was initially "AfterRenderingPostProcessing" but it made the builtin post-processing
                // to blit directly to the camera target.
                renderPassEvent = RenderPassEvent.AfterRendering;
#endif
                m_PassName = "[Dustyroom] PostProcess after PostProcess";
                break;
        }

        requiresIntermediateTexture = true;
    }

    /// <summary>
    /// Prepares the renderer for executing on this frame and checks if any of them actually requires rendering
    /// </summary>
    /// <returns>True if any renderer will be executed for the given camera. False Otherwise.</returns>
    public bool PrepareRenderers(in RenderingData renderingData) {
        if (renderingData.cameraData.cameraType == CameraType.Preview) return false;

        // See if current camera is a scene view camera to skip renderers with "visibleInSceneView" = false.
        bool isSceneView = renderingData.cameraData.cameraType == CameraType.SceneView;

        // Here, we will collect the inputs needed by all the custom post processing effects.
        ScriptableRenderPassInput passInput = ScriptableRenderPassInput.None;

        // Collect the active renderers
        m_ActivePostProcessRenderers.Clear();
        for (int index = 0; index < m_PostProcessRenderers.Count; index++) {
            var ppRenderer = m_PostProcessRenderers[index];
            // Skips current renderer if "visibleInSceneView" = false and the current camera is a scene view camera.
            if ((isSceneView && !ppRenderer.visibleInSceneView) || renderingData.cameraData.isPreviewCamera) continue;
            // Setup the camera for the renderer and if it will render anything, add to active renderers and get
            // its required inputs.
            if (ppRenderer.Setup(in renderingData, _injectionPoint)) {
                m_ActivePostProcessRenderers.Add(index);
                passInput |= ppRenderer.input;
            }
        }

        // Configure the pass to tell the renderer what inputs we need
        ConfigureInput(passInput);
        _renderingData = renderingData;

        // return if no renderers are active
        return m_ActivePostProcessRenderers.Count != 0;
    }

    private class PassData {
        internal TextureHandle source;
        internal TextureHandle ping;
        internal TextureHandle pong;
        internal List<int> activeRenderers;
        internal List<CompoundRenderer> renderers;
        internal List<ProfilingSampler> profilingSamplers;
        internal RenderingData renderingData;
        internal InjectionPoint injectionPoint;
        internal int width;
        internal int height;
    }

    public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData) {
        if (m_ActivePostProcessRenderers.Count == 0) return;

        var resourceData = frameData.Get<UniversalResourceData>();
        if (resourceData.isActiveTargetBackBuffer) {
            Debug.LogWarning($"Skipping {m_PassName}: the active camera target cannot be sampled.");
            return;
        }

        TextureHandle source = resourceData.activeColorTexture;
        var descriptor = renderGraph.GetTextureDesc(source);
        descriptor.clearBuffer = false;
        descriptor.msaaSamples = MSAASamples.None;
        descriptor.depthBufferBits = DepthBits.None;
        descriptor.name = $"{m_PassName} Ping";
        TextureHandle ping = renderGraph.CreateTexture(descriptor);
        descriptor.name = $"{m_PassName} Pong";
        TextureHandle pong = renderGraph.CreateTexture(descriptor);

        using (var builder = renderGraph.AddUnsafePass<PassData>(m_PassName, out var passData)) {
            passData.source = source;
            passData.ping = ping;
            passData.pong = pong;
            passData.activeRenderers = m_ActivePostProcessRenderers;
            passData.renderers = m_PostProcessRenderers;
            passData.profilingSamplers = m_ProfilingSamplers;
            passData.renderingData = _renderingData;
            passData.injectionPoint = _injectionPoint;
            passData.width = descriptor.width;
            passData.height = descriptor.height;

            builder.UseTexture(source, AccessFlags.Read);
            builder.UseTexture(ping, AccessFlags.ReadWrite);
            builder.UseTexture(pong, AccessFlags.ReadWrite);
            builder.AllowGlobalStateModification(true);
            builder.AllowPassCulling(false);
            builder.SetRenderFunc(static (PassData data, UnsafeGraphContext context) => {
                CommandBuffer cmd = CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);
                cmd.SetGlobalVector("_ScreenSize", new Vector4(data.width, data.height,
                                                               1.0f / data.width, 1.0f / data.height));

                for (int index = 0; index < data.activeRenderers.Count; ++index) {
                    int rendererIndex = data.activeRenderers[index];
                    CompoundRenderer renderer = data.renderers[rendererIndex];
                    RenderTargetIdentifier effectSource = index == 0
                        ? data.source
                        : (index % 2 == 1 ? data.ping : data.pong);
                    RenderTargetIdentifier effectDestination = index % 2 == 0 ? data.ping : data.pong;

                    using (new ProfilingScope(cmd, data.profilingSamplers[rendererIndex])) {
                        if (!renderer.Initialized) renderer.InitializeInternal();
                        renderer.Render(cmd, effectSource, effectDestination,
                                        ref data.renderingData, data.injectionPoint);
                    }
                }
            });
        }

        resourceData.cameraColor = m_ActivePostProcessRenderers.Count % 2 == 1 ? ping : pong;
    }
}
}
