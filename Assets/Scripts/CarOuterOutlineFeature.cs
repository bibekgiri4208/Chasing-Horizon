using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// Exterior: outline the visible UNION, not expanded individual panels.
// Interior: accent visible surface folds, depth breaks and glass borders.
public sealed class CarOuterOutlineFeature : ScriptableRendererFeature
{
    [SerializeField] private Shader outlineShader;
    [SerializeField, Range(0, 8)] private float widthPixels = 4f;
    [SerializeField] private Color inkColor = new Color(.004f, .006f, .009f, 1);
    [Header("Interior body form accents")]
    [SerializeField, Range(0, 2)] private float bodyDetailWidthPixels = 1.55f;
    [SerializeField, Range(0, 1)] private float bodyDetailStrength = .88f;
    [SerializeField, Range(15, 75)] private float bodyCreaseAngle = 35f;
    [SerializeField, Range(0, .4f)] private float bodyDetailShadeStrength = .20f;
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
        bool bodyDetails = bodyDetailWidthPixels > 0 && (bodyDetailStrength > 0 || bodyDetailShadeStrength > 0);
        if (pass == null || (widthPixels <= 0 && !bodyDetails) || data.cameraData.renderType == CameraRenderType.Overlay ||
            (data.cameraData.cameraType != CameraType.Game && data.cameraData.cameraType != CameraType.SceneView)) return;
        material.SetFloat("_OuterOutlinePixels", widthPixels);
        material.SetColor("_OuterOutlineColor", inkColor);
        material.SetFloat("_BodyDetailPixels", bodyDetailWidthPixels);
        material.SetFloat("_BodyDetailStrength", bodyDetailStrength);
        material.SetFloat("_BodyCreaseThreshold", 1 - Mathf.Cos(bodyCreaseAngle * Mathf.Deg2Rad));
        material.SetFloat("_BodyDetailShadeStrength", bodyDetailShadeStrength);
        pass.bodyDetails = bodyDetails;
        pass.outerOutline = widthPixels > 0;
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(material);
    }

    private sealed class OutlinePass : ScriptableRenderPass
    {
        private static readonly ShaderTagId MaskTag = new ShaderTagId("CarOuterSilhouette");
        private static readonly ShaderTagId BodyFormTag = new ShaderTagId("CarBodyForms");
        private static readonly int BodyFormsId = Shader.PropertyToID("_CarBodyForms");
        private readonly Material ink;
        private sealed class MaskData { public RendererListHandle renderers; }
        private sealed class DetectionData
        {
            public TextureHandle mask, forms;
            public Material material;
            public Rect region;
            public float weight;
        }
        internal bool bodyDetails, outerOutline;
        private sealed class CompositeData
        {
            public TextureHandle mask, details;
            public Material material;
            public bool bodyDetails, outerOutline;
            public Rect region;
        }

        public OutlinePass(Material material)
        {
            ink = material;
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var resources = frame.Get<UniversalResourceData>();
            if (!resources.activeDepthTexture.IsValid()) return;
            var camera = frame.Get<UniversalCameraData>();
            var drawing = RenderingUtils.CreateDrawingSettings(MaskTag, frame.Get<UniversalRenderingData>(),
                camera, frame.Get<UniversalLightData>(), SortingCriteria.CommonOpaque);
            var filtering = new FilteringSettings(RenderQueueRange.opaque, camera.camera.cullingMask);
            var renderers = graph.CreateRendererList(
                new RendererListParams(frame.Get<UniversalRenderingData>().cullResults, drawing, filtering));

            var descriptor = graph.GetTextureDesc(resources.activeColorTexture);
            Rect region = default;
            bool menuInk = camera.camera.TryGetComponent<MenuRenderBudget>(out var menu) && menu.isActiveAndEnabled;
            if (menuInk)
                region = menu.InkRegion(camera.camera, descriptor.width, descriptor.height, ink.GetFloat("_OuterOutlinePixels"));
            bool temporalMenu = menuInk && camera.antialiasing == AntialiasingMode.TemporalAntiAliasing;
            ink.SetFloat("_MenuInk", menuInk ? 1f : 0f);
            descriptor.name = "Combined visible car silhouette";
            descriptor.format = GraphicsFormat.R16G16_SFloat;
            descriptor.msaaSamples = graph.GetTextureDesc(resources.activeDepthTexture).msaaSamples;
            descriptor.bindTextureMS = false;
            descriptor.filterMode = FilterMode.Bilinear;
            descriptor.clearBuffer = true;
            descriptor.clearColor = Color.clear;
            var mask = graph.CreateTexture(descriptor);
            using (var builder = graph.AddRasterRenderPass<MaskData>("Car exterior coverage", out var data))
            {
                data.renderers = renderers;
                builder.UseRendererList(renderers);
                builder.SetRenderAttachment(mask, 0, AccessFlags.Write);
                builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                builder.SetRenderFunc(static (MaskData d, RasterGraphContext ctx) => ctx.cmd.DrawRendererList(d.renderers));
            }
            TextureHandle details = default;
            if (bodyDetails)
            {
                var formDrawing = RenderingUtils.CreateDrawingSettings(BodyFormTag, frame.Get<UniversalRenderingData>(),
                    camera, frame.Get<UniversalLightData>(), SortingCriteria.CommonOpaque);
                var formRenderers = graph.CreateRendererList(new RendererListParams(
                    frame.Get<UniversalRenderingData>().cullResults, formDrawing, filtering));
                descriptor.name = "Visible car body normals and regions";
                descriptor.format = GraphicsFormat.R16G16B16A16_SFloat;
                descriptor.filterMode = FilterMode.Point;
                var forms = graph.CreateTexture(descriptor);
                using (var builder = graph.AddRasterRenderPass<MaskData>("Car authored body forms", out var data))
                {
                    data.renderers = formRenderers;
                    builder.UseRendererList(formRenderers);
                    builder.SetRenderAttachment(forms, 0, AccessFlags.Write);
                    builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                    builder.SetRenderFunc(static (MaskData d, RasterGraphContext ctx) => ctx.cmd.DrawRendererList(d.renderers));
                }
                // Filter the line coverage, not the scene colour. One byte per
                // pixel keeps fine lettering, lenses and fasteners sharp.
                descriptor.name = "Car crease and contact coverage";
                descriptor.format = GraphicsFormat.R8_UNorm;
                descriptor.msaaSamples = MSAASamples.None;
                descriptor.filterMode = FilterMode.Bilinear;
                // Filtered taps at the scissor boundary need zero outside it.
                descriptor.clearBuffer = region.width > 0;
                float weight = 1f;
                var history = temporalMenu && region.width > 0
                    ? menu.AccumulateCreases(camera.camera, descriptor.width, descriptor.height, out weight)
                    : null;
                details = history == null ? graph.CreateTexture(descriptor) :
                    graph.ImportTexture(history, new ImportResourceParams { clearOnFirstUse = weight == 1f, clearColor = Color.clear });
                using (var builder = graph.AddRasterRenderPass<DetectionData>("Car crease detection", out var data))
                {
                    data.weight = weight;
                    data.mask = mask;
                    data.forms = forms;
                    data.region = region;
                    data.material = ink;
                    builder.UseTexture(mask);
                    builder.UseTexture(forms);
                    builder.SetRenderAttachment(details, 0, weight < 1f ? AccessFlags.ReadWrite :
                        region.width > 0 ? AccessFlags.Write : AccessFlags.WriteAll);
                    builder.SetRenderFunc(static (DetectionData d, RasterGraphContext ctx) =>
                    {
                        RTHandle bodyForms = d.forms;
                        d.material.SetTexture(BodyFormsId, bodyForms.rt);
                        d.material.SetFloat("_CreaseWeight", d.weight);
                        if (d.region.width > 0) ctx.cmd.EnableScissorRect(d.region);
                        Blitter.BlitTexture(ctx.cmd, d.mask, new Vector4(1, 1, 0, 0), d.material, 1);
                        if (d.region.width > 0) ctx.cmd.DisableScissorRect();
                    });
                }
            }
            using (var builder = graph.AddRasterRenderPass<CompositeData>("Car body and exterior ink", out var data))
            {
                data.mask = mask;
                data.material = ink;
                data.details = details;
                data.region = region;
                data.bodyDetails = bodyDetails;
                data.outerOutline = outerOutline;
                builder.UseTexture(mask);
                if (bodyDetails) builder.UseTexture(details);
                builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                // Test the exterior stroke against the actual opaque samples.
                // Its depth also keeps later road markings behind the car.
                if (outerOutline) builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.ReadWrite);
                builder.SetRenderFunc(static (CompositeData d, RasterGraphContext ctx) =>
                {
                    if (d.region.width > 0) ctx.cmd.EnableScissorRect(d.region);
                    if (d.bodyDetails)
                        Blitter.BlitTexture(ctx.cmd, d.details, new Vector4(1, 1, 0, 0), d.material, 2);
                    if (d.outerOutline)
                        Blitter.BlitTexture(ctx.cmd, d.mask, new Vector4(1, 1, 0, 0), d.material, 0);
                    if (d.region.width > 0) ctx.cmd.DisableScissorRect();
                });
            }
        }
    }
}
