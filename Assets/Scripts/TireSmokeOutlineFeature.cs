using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

public sealed class TireSmokeOutlineFeature : ScriptableRendererFeature
{
    internal static readonly System.Collections.Generic.List<Renderer> Scenery = new();
    private readonly Plane[] planes = new Plane[6];
    [SerializeField] private Shader outlineShader;
    private Material material;
    private OutlinePass pass;

    public override void Create()
    {
        CoreUtils.Destroy(material);
        material = outlineShader ? CoreUtils.CreateEngineMaterial(outlineShader) : null;
        pass = material ? new OutlinePass(material) : null;
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
    {
        Camera camera = data.cameraData.camera;
        if (pass == null || data.cameraData.cameraType != CameraType.Game ||
            !(TireSmoke.HasVisibleParticles || SeesWoodsmoke(camera))) return;

        // Leave enough solid ink around the moving plume to survive temporal
        // filtering on the island. Other courses and woodsmoke keep their width.
        bool island = camera.TryGetComponent<RacingChaseCamera>(out var chase) && chase.Target && chase.Target.FreeRoam;
        material.SetFloat("_InkScale", island ? 2f : 1f);
        renderer.EnqueuePass(pass);
    }

    private bool SeesWoodsmoke(Camera camera)
    {
        if (Scenery.Count == 0) return false;
        GeometryUtility.CalculateFrustumPlanes(camera,planes);
        foreach (var plume in Scenery)
            if (plume && plume.enabled && plume.gameObject.activeInHierarchy &&
                (plume.bounds.center-camera.transform.position).sqrMagnitude < 90*90 &&
                GeometryUtility.TestPlanesAABB(planes,plume.bounds)) return true;
        return false;
    }

    protected override void Dispose(bool disposing) => CoreUtils.Destroy(material);

    private sealed class OutlinePass : ScriptableRenderPass
    {
        private static readonly ShaderTagId CoverageTag = new ShaderTagId("TireSmokeSilhouette");
        private readonly Material ink;

        private sealed class CoverageData { public RendererListHandle renderers; }
        private sealed class CompositeData { public TextureHandle mask; public Material material; }

        public OutlinePass(Material ink)
        {
            this.ink = ink;
            // Draw ink behind the transparent fill. Both passes see the same
            // opaque depth, while other transparent effects can still cover it.
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var resources = frame.Get<UniversalResourceData>();
            if (!resources.cameraDepthTexture.IsValid() || !resources.activeDepthTexture.IsValid()) return;
            var camera = frame.Get<UniversalCameraData>();
            var drawing = RenderingUtils.CreateDrawingSettings(CoverageTag, frame.Get<UniversalRenderingData>(),
                camera, frame.Get<UniversalLightData>(), SortingCriteria.None);
            var filtering = new FilteringSettings(RenderQueueRange.transparent, camera.camera.cullingMask);
            var renderers = graph.CreateRendererList(
                new RendererListParams(frame.Get<UniversalRenderingData>().cullResults, drawing, filtering));

            var descriptor = graph.GetTextureDesc(resources.activeColorTexture);
            descriptor.name = "Tire smoke union";
            descriptor.format = GraphicsFormat.R16G16_SFloat;
            descriptor.msaaSamples = graph.GetTextureDesc(resources.activeDepthTexture).msaaSamples;
            descriptor.bindTextureMS = false;
            descriptor.clearBuffer = true;
            descriptor.clearColor = Color.clear;
            var mask = graph.CreateTexture(descriptor);

            using (var builder = graph.AddRasterRenderPass<CoverageData>("Tire smoke coverage", out var data))
            {
                data.renderers = renderers;
                builder.UseRendererList(renderers);
                builder.UseTexture(resources.cameraDepthTexture);
                builder.SetRenderAttachment(mask, 0, AccessFlags.Write);
                builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                builder.SetRenderFunc(static (CoverageData d, RasterGraphContext ctx) => ctx.cmd.DrawRendererList(d.renderers));
            }

            using (var builder = graph.AddRasterRenderPass<CompositeData>("Tire smoke outer ink", out var data))
            {
                data.mask = mask;
                data.material = ink;
                builder.UseTexture(mask);
                builder.UseTexture(resources.cameraDepthTexture);
                builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.Write);
                builder.SetRenderFunc(static (CompositeData d, RasterGraphContext ctx) =>
                    Blitter.BlitTexture(ctx.cmd, d.mask, new Vector4(1, 1, 0, 0), d.material, 0));
            }
        }
    }
}
