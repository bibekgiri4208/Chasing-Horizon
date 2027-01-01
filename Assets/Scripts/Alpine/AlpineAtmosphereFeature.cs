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
    private IslandSharpenPass islandSharpen;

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
        islandSharpen = new IslandSharpenPass(material);
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
    {
        if (pass == null || data.cameraData.renderType == CameraRenderType.Overlay) return;
        var atmosphere = AlpineAtmosphere.ForCamera(data.cameraData.camera);
        if (!atmosphere) return;
        pass.settings = atmosphere;
        pass.waterView = atmosphere.WaterView(data.cameraData.camera);
        pass.requiresIntermediateTexture = atmosphere.farBlurRadius > 0 && MenuSettings.Post;
        renderer.EnqueuePass(pass);
        // Free Roam integrates the near shafts and marine layer together.
        if (pass.waterView.x>0 || (!atmosphere.IsIsland && atmosphere.localFogDensity > 0 && MenuSettings.Effects > 0))
            renderer.EnqueuePass(localAir);
        if (atmosphere.IsIsland && data.cameraData.cameraType == CameraType.Game &&
            data.cameraData.postProcessEnabled && data.cameraData.resolveFinalTarget)
        {
            bool sharpen = data.cameraData.antialiasing == AntialiasingMode.TemporalAntiAliasing &&
                data.cameraData.renderScale > 1f;
            var exposure = pass.waterView.x <= 0 && data.cameraData.camera.TryGetComponent<RacingChaseCamera>(out var chase)
                ? chase.SpeedExposure : Vector4.zero;
            if (sharpen || exposure.w > 0)
            {
                islandSharpen.sharpen = sharpen;
                islandSharpen.exposure = exposure;
                renderer.EnqueuePass(islandSharpen);
            }
        }
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(material);
        CoreUtils.Destroy(noise);
        pass?.Dispose();
    }

    // URP disables its final TAA sharpening when downsampling. Run the same
    // filter at full internal resolution, before the final linear resize.
    private sealed class IslandSharpenPass : ScriptableRenderPass
    {
        private readonly Material material;
        internal bool sharpen;
        internal Vector4 exposure;
        private sealed class PassData
        {
            internal TextureHandle source, depth;
            internal Material material;
            internal Vector4 exposure;
            internal bool sharpen;
        }

        internal IslandSharpenPass(Material material)
        {
            this.material = material;
            renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var resources = frame.Get<UniversalResourceData>();
            if (resources.isActiveTargetBackBuffer) return;
            var source = resources.activeColorTexture;
            var descriptor = graph.GetTextureDesc(source);
            descriptor.name = "Island camera finish";
            descriptor.clearBuffer = false;
            var output = graph.CreateTexture(descriptor);
            using (var builder = graph.AddRasterRenderPass<PassData>("Island camera finish", out var data))
            {
                data.material = material;
                data.source = source;
                data.sharpen = sharpen;
                data.depth = frame.GetOrCreate<AirFrame>().depth;
                data.exposure = data.depth.IsValid() ? exposure : Vector4.zero;
                if (data.exposure.w > 0) builder.UseTexture(data.depth);
                builder.UseTexture(source);
                builder.SetRenderAttachment(output, 0, AccessFlags.Write);
                builder.AllowGlobalStateModification(true);
                builder.SetRenderFunc(static (PassData d, RasterGraphContext ctx) =>
                {
                    if (d.sharpen) FSRUtils.SetRcasConstantsLinear(ctx.cmd, .86f);
                    d.material.SetFloat("_IslandSharpen", d.sharpen ? 1 : 0);
                    d.material.SetVector("_SpeedExposure", d.exposure);
                    if (d.exposure.w > 0)
                    {
                        RTHandle depth = d.depth;
                        d.material.SetTexture("_AirSceneDepth", depth.rt);
                    }
                    Blitter.BlitTexture(ctx.cmd, d.source, new Vector4(1, 1, 0, 0), d.material, 7);
                });
            }
            resources.cameraColor = output;
        }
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
            if (atmosphere.waterView.x>0)
            {
                atmosphere.RenderUnderwater(graph,resources,depth);
                return;
            }
            var descriptor = graph.GetTextureDesc(depth);
            descriptor.width = (descriptor.width + 1) / 2;
            descriptor.height = (descriptor.height + 1) / 2;
            atmosphere.RenderAir(graph, resources, depth, descriptor, true);
        }
    }

    private sealed class AtmospherePass : ScriptableRenderPass
    {
        public AlpineAtmosphere settings;
        public Vector4 waterView;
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
            int stepLimit = MenuSettings.Effects switch { 0 => 12, 1 => 16, 2 => 24, _ => 40 };
            air.SetInt("_RaySteps", Mathf.Clamp(s.raySteps, 12, stepLimit));
            air.SetFloat("_SunShadows", s.sunShadows ? 1 : 0);
            air.SetFloat("_ValleySunShafts", s.valleySunShafts);
            air.SetFloat("_RidgeMist", s.ridgeMist);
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

            // URP can generate camera motion from the SSAO normals prepass.
            // Our road, rail ink and terrain aren't in that prepass. Reuse the
            // fog depth rather than submitting every scenery mesh a second time.
            if (s.HasRoad && frame.Get<UniversalCameraData>().antialiasing == AntialiasingMode.TemporalAntiAliasing &&
                resources.motionVectorColor.IsValid() && resources.motionVectorDepth.IsValid())
            {
                using var builder = graph.AddRasterRenderPass<PassData>("Complete road motion", out var data);
                data.material = air;
                data.source = data.depth = depth;
                data.pass = 6;
                builder.UseTexture(depth);
                builder.SetRenderAttachment(resources.motionVectorColor, 0, AccessFlags.ReadWrite);
                builder.SetRenderAttachmentDepth(resources.motionVectorDepth, AccessFlags.Read);
                builder.SetRenderFunc(static (PassData d, RasterGraphContext ctx) => Draw(d, ctx));
            }

            if (s.IsIsland)
            {
                frame.GetOrCreate<AirFrame>().depth=depth;
                air.SetVector("_LocalAir",new Vector4(s.localFogDensity,s.shaftStrength,
                    s.transform.position.y+s.localGroundOffset,54));
                air.SetColor("_ShaftColor",WorkingColor(s.shaftColor));
            }
            else if (s.localFogDensity > 0)
            {
                frame.GetOrCreate<AirFrame>().depth = depth;
                air.SetVector("_LocalAir", new Vector4(s.localFogDensity, s.shaftStrength,
                    s.transform.position.y + s.localGroundOffset, 18));
                air.SetColor("_ShaftColor", WorkingColor(s.shaftColor));
                air.SetVector("_ShaftSlope", new Vector4(s.shaftSlope.x, s.shaftSlope.y, 0, 0));
                int count = Mathf.Min(s.sunOpenings.Length, openings.Length);
                System.Array.Copy(s.sunOpenings, openings, count);
                air.SetVectorArray("_SunOpenings", openings);
                air.SetInt("_OpeningCount", count);
            }

            int divisor = Mathf.Clamp(s.downsample, Mathf.Max(2, 4 - MenuSettings.Effects), 4);
            descriptor.width = Mathf.Max(1, (descriptor.width + divisor - 1) / divisor);
            descriptor.height = Mathf.Max(1, (descriptor.height + divisor - 1) / divisor);
            RenderAir(graph, resources, depth, descriptor, false);
            if (!requiresIntermediateTexture) return;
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

        public void RenderUnderwater(RenderGraph graph,UniversalResourceData resources,TextureHandle depth)
        {
            // Tint transparent spray and windows as well as the opaque scene.
            // Reuse the existing resolved depth; no colour copy is needed.
            air.SetVector("_WaterView",waterView);
            using var builder=graph.AddRasterRenderPass<PassData>("Island underwater visibility",out var data);
            data.material=air;
            data.source=data.depth=depth;
            data.pass=9;
            builder.UseTexture(depth);
            builder.SetRenderAttachment(resources.activeColorTexture,0,AccessFlags.ReadWrite);
            builder.SetRenderFunc(static (PassData d,RasterGraphContext ctx)=>Draw(d,ctx));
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
                data.material = air; data.source = depth; data.depth = depth;
                data.pass = local ? 4 : settings.IsIsland ? 8 : 0;
                if (!local)
                {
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
