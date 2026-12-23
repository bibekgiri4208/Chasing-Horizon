using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.Universal.Internal;

public sealed class AlpineAtmosphereFeature : ScriptableRendererFeature
{
    [SerializeField] private Shader atmosphereShader = null;
    [SerializeField] private Shader depthCopyShader = null;
    [SerializeField] private Shader foregroundDepthCopyShader = null;
    private Material material;
    private Texture3D noise;
    private AtmospherePass pass;
    private LocalAirPass localAir;

    public override void Create()
    {
        CoreUtils.Destroy(material);
        CoreUtils.Destroy(noise);
        pass?.Dispose();
        material = atmosphereShader ? CoreUtils.CreateEngineMaterial(atmosphereShader) : null;
        if (!material) { pass = null; return; }
        // Small, repeatable volume, built once, never regenerated while driving.
        const int size = 32;
        var values = new byte[size * size * size];
        uint state = 61423;
        for (int i = 0; i < values.Length; i++)
        {
            state ^= state << 13; state ^= state >> 17; state ^= state << 5;
            values[i] = (byte)(state >> 24);
        }
        noise = new Texture3D(size, size, size, TextureFormat.R8, false)
        {
            name = "Alpine air density", wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave
        };
        noise.SetPixelData(values, 0);
        noise.Apply(false, true);
        material.SetTexture("_AirNoise", noise);
        pass = new AtmospherePass(material, depthCopyShader, foregroundDepthCopyShader);
        localAir = new LocalAirPass(pass);
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
    {
        if (pass == null || data.cameraData.renderType == CameraRenderType.Overlay) return;
        var atmosphere = AlpineAtmosphere.ForCamera(data.cameraData.camera);
        if (!atmosphere) return;
        pass.settings = atmosphere;
        pass.requiresIntermediateTexture = atmosphere.farBlurRadius > 0;
        renderer.EnqueuePass(pass);
        if (atmosphere.localFogDensity > 0) renderer.EnqueuePass(localAir);
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(material);
        CoreUtils.Destroy(noise);
        pass?.Dispose();
    }

    // Carry the opaque depth across transparent scenery in this camera's graph.
    // Shafts must be in front of the mountain cards but stop at the car and town.
    private sealed class AirFrame : ContextItem
    {
        public TextureHandle depth;
        public override void Reset() => depth = TextureHandle.nullHandle;
    }

    private sealed class LocalAirPass : ScriptableRenderPass
    {
        private readonly AtmospherePass atmosphere;
        public LocalAirPass(AtmospherePass atmosphere)
        {
            this.atmosphere = atmosphere;
            renderPassEvent = RenderPassEvent.AfterRenderingTransparents;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var depth = frame.GetOrCreate<AirFrame>().depth;
            if (!depth.IsValid()) return;
            var resources = frame.Get<UniversalResourceData>();
            var descriptor = graph.GetTextureDesc(depth);
            descriptor.width = (descriptor.width + 1) / 2;
            descriptor.height = (descriptor.height + 1) / 2;
            atmosphere.RenderAir(graph, resources, depth, descriptor, true);
        }
    }

    private sealed class AtmospherePass : ScriptableRenderPass
    {
        public AlpineAtmosphere settings;
        private readonly Material air;
        private readonly CopyDepthPass depthCopy;
        private readonly CopyDepthPass foregroundDepthCopy;
        private readonly Vector4[] openings = new Vector4[8];
        private static readonly int AirDepthId = Shader.PropertyToID("_AirSceneDepth");
        private static readonly int WaterDepthId = Shader.PropertyToID("_AlpineWaterSceneDepth");
        private sealed class PassData
        {
            public Material material;
            public TextureHandle source, depth;
            public int pass;
            public Vector4 waterHaze, waterMist;
            public Color waterAirColor;
        }

        public AtmospherePass(Material material, Shader copyShader, Shader foregroundShader)
        {
            air = material;
            depthCopy = new CopyDepthPass(RenderPassEvent.BeforeRenderingTransparents, copyShader,
                customPassName: "Alpine opaque depth resolve");
            if (foregroundShader)
                foregroundDepthCopy = new CopyDepthPass(RenderPassEvent.BeforeRenderingTransparents, foregroundShader,
                    customPassName: "Atmosphere foreground depth resolve");
            // Fog opaque geometry and sky together; leave tire smoke/transparent
            // FX to render afterwards, rather than fogging them at terrain depth.
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        public void Dispose()
        {
            depthCopy.Dispose();
            foregroundDepthCopy?.Dispose();
        }

        private static void Draw(PassData data, RasterGraphContext context)
        {
            // Bind our own complete opaque depth, not an SSAO normals prepass
            // that can omit stylized materials without DepthNormals passes.
            RTHandle depth = data.depth;
            data.material.SetTexture(AirDepthId, depth.rt);
            if (data.pass == 0)
            {
                context.cmd.SetGlobalVector("_AlpineOpenWaterHaze", data.waterHaze);
                context.cmd.SetGlobalVector("_AlpineOpenWaterMist", data.waterMist);
                context.cmd.SetGlobalVector("_AlpineOpenWaterAirColor", data.waterAirColor);
            }
            Blitter.BlitTexture(context.cmd, data.source, new Vector4(1, 1, 0, 0), data.material, data.pass);
        }

        private static Color WorkingColor(Color color) => QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear : color;

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var resources = frame.Get<UniversalResourceData>();
            if (!settings || !resources.activeDepthTexture.IsValid()) return;
            var s = settings;
            float repeat = Mathf.Max(100, s.noiseRepeatDistance);
            double time = Application.isPlaying ? Time.timeSinceLevelLoadAsDouble : Time.realtimeSinceStartupAsDouble;
            Vector3 origin = s.NoiseOrigin;
            air.SetColor("_HazeColor", WorkingColor(s.hazeColor));
            air.SetColor("_MistColor", WorkingColor(s.mistColor));
            air.SetVector("_Haze", new Vector4(s.hazeDensity, Mathf.Max(20, s.hazeHeight), Mathf.Max(100, s.maximumDistance), s.sunScattering));
            air.SetVector("_Mist", new Vector4(s.mistDensity, s.mistBaseHeight, Mathf.Max(1, s.mistHeight), Mathf.Max(50, s.mistDistance)));
            air.SetVector("_AirShape", new Vector4(1f / repeat, s.patchiness, s.clearDistance, Mathf.Max(1, s.nearFadeDistance)));
            air.SetVector("_AirOffset", new Vector4(origin.x / repeat - (float)(time * s.wind.x / repeat % 1),
                0, origin.z / repeat - (float)(time * s.wind.y / repeat % 1), 0));
            air.SetInt("_RaySteps", Mathf.Clamp(s.raySteps, 12, 40));
            air.SetFloat("_SunShadows", s.sunShadows ? 1 : 0);
            air.SetFloat("_LightweightMist",s.lightweightMist?1:0);
            air.SetVector("_FarBlur",new Vector4(s.farBlurStart,
                Mathf.Max(s.farBlurStart+1,s.farBlurEnd),s.farBlurRadius,0));

            var descriptor = graph.GetTextureDesc(resources.activeDepthTexture);
            descriptor.name = "Alpine complete opaque depth";
            descriptor.format = GraphicsFormat.R32_SFloat;
            descriptor.msaaSamples = MSAASamples.None;
            descriptor.bindTextureMS = false;
            descriptor.clearBuffer = false;
            descriptor.filterMode = FilterMode.Point;
            var depth = graph.CreateTexture(descriptor);
            // The menu's thin cables must occlude distant fog even when they
            // cover just one MSAA sample. Driving scenes keep their old resolve.
            var copy = s.protectForegroundEdges && foregroundDepthCopy != null ? foregroundDepthCopy : depthCopy;
            copy.Render(graph, frame, depth, resources.activeDepthTexture, false, "Alpine opaque depth resolve");

            if (s.localFogDensity > 0)
            {
                frame.GetOrCreate<AirFrame>().depth = depth;
                air.SetVector("_LocalAir", new Vector4(s.localFogDensity, s.shaftStrength, s.transform.position.y, 18));
                air.SetColor("_ShaftColor", WorkingColor(s.shaftColor));
                air.SetVector("_ShaftSlope", new Vector4(s.shaftSlope.x, s.shaftSlope.y, 0, 0));
                int count = Mathf.Min(s.sunOpenings.Length, openings.Length);
                System.Array.Copy(s.sunOpenings, openings, count);
                air.SetVectorArray("_SunOpenings", openings);
                air.SetInt("_OpeningCount", count);
            }

            int divisor = Mathf.Clamp(s.downsample, 2, 4);
            descriptor.width = Mathf.Max(1, (descriptor.width + divisor - 1) / divisor);
            descriptor.height = Mathf.Max(1, (descriptor.height + divisor - 1) / divisor);
            RenderAir(graph, resources, depth, descriptor, false);
            if (s.farBlurRadius <= 0) return;
            descriptor=graph.GetTextureDesc(resources.activeColorTexture);
            descriptor.name="Distant atmosphere softening";
            descriptor.depthBufferBits=DepthBits.None;
            descriptor.msaaSamples=MSAASamples.None;
            descriptor.bindTextureMS=false;
            descriptor.clearBuffer=false;
            descriptor.filterMode=FilterMode.Bilinear;
            var softened=graph.CreateTexture(descriptor);
            for(int axis=0;axis<2;axis++)
            {
                using var builder=graph.AddRasterRenderPass<PassData>(
                    axis==0 ? "Distant air blur horizontal" : "Distant air blur vertical",out var data);
                data.material=air;
                data.source=axis==0 ? resources.activeColorTexture : softened;
                data.depth=depth;
                data.pass=2+axis;
                builder.UseTexture(data.source);
                builder.UseTexture(depth);
                builder.SetRenderAttachment(axis==0 ? softened : resources.activeColorTexture,0,AccessFlags.Write);
                builder.SetRenderFunc(static (PassData d,RasterGraphContext ctx)=>Draw(d,ctx));
            }
        }

        public void RenderAir(RenderGraph graph, UniversalResourceData resources,
            TextureHandle depth, TextureDesc descriptor, bool local)
        {
            descriptor.name = local ? "Local sunlit mist" : "Alpine integrated air (low resolution)";
            descriptor.colorFormat = GraphicsFormat.R16G16B16A16_SFloat;
            descriptor.depthBufferBits = DepthBits.None;
            descriptor.msaaSamples = MSAASamples.None;
            descriptor.clearBuffer = false;
            descriptor.filterMode = FilterMode.Point;
            var fog = graph.CreateTexture(descriptor);
            air.SetVector(local ? "_LocalBufferSize" : "_AirBufferSize",
                new Vector4(descriptor.width, descriptor.height, 1f / descriptor.width, 1f / descriptor.height));

            using (var builder = graph.AddRasterRenderPass<PassData>(local ? "Local volumetric lighting" : "Alpine volumetric integration", out var data))
            {
                data.material = air; data.source = depth; data.depth = depth; data.pass = local ? 4 : 0;
                if (!local)
                {
                    var s = settings;
                    data.waterHaze = new Vector4(s.hazeDensity, s.hazeHeight, s.maximumDistance, s.clearDistance);
                    data.waterMist = new Vector4(s.mistDensity, s.mistBaseHeight, s.mistHeight, s.mistDistance);
                    data.waterAirColor = WorkingColor(s.hazeColor);
                    builder.AllowGlobalStateModification(true);
                    builder.SetGlobalTextureAfterPass(depth, WaterDepthId);
                }
                builder.UseTexture(data.source);
                if (resources.mainShadowsTexture.IsValid()) builder.UseTexture(resources.mainShadowsTexture);
                builder.SetRenderAttachment(fog, 0, AccessFlags.Write);
                builder.SetRenderFunc(static (PassData d, RasterGraphContext ctx) => Draw(d, ctx));
            }
            using (var builder = graph.AddRasterRenderPass<PassData>(local ? "Local mist composite" : "Alpine depth-aware air composite", out var data))
            {
                data.material = air; data.source = fog; data.depth = depth; data.pass = local ? 5 : 1;
                builder.UseTexture(fog);
                builder.UseTexture(depth);
                // Hardware blending: scattering + existing scene * transmittance.
                // No temporal history/ghost trails.
                builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.ReadWrite);
                builder.SetRenderFunc(static (PassData d, RasterGraphContext ctx) => Draw(d, ctx));
            }
        }
    }
}
