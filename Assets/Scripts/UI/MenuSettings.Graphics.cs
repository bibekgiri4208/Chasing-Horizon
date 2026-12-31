using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

internal static partial class MenuSettings
{
    internal enum Option { Mode, Resolution, Sync, Limit, Overall, Scale, Shadows, Textures, Effects, AA, Post }
    private enum AA { Off, FXAA, SMAA, TAA, MSAA2, MSAA4, MSAA8, MSAA4SMAA }
    private static readonly int[] Limits = { 30, 60, 75, 90, 120, 144, 165, 240, -1 };
    private static readonly int[] Scales = { 50, 60, 70, 75, 80, 85, 90, 95, 100, 110, 120, 125, 130, 140, 150, 175, 200 };
    private static readonly int[] PresetScales = { 70, 85, 100, 110 };
    private static readonly string[] Levels = { "Low", "Medium", "High", "Ultra", "Custom" };
    private static readonly string[] Methods = { "Off", "FXAA", "SMAA", "TAA", "MSAA 2x", "MSAA 4x", "MSAA 8x", "MSAA 4x + SMAA" };
    private const string GraphicsKey = "Graphics.v3";

    [Serializable]
    private sealed class Preferences
    {
        public int fps = -1;
        public bool sync;
        public int baseLevel = 3, shadows = 4, textures = 3, effects = 3;
        public int renderPercent;
        public AA aa = AA.TAA;
        public bool post = true;

        public bool IsPreviousDefault => fps == 144 && sync && baseLevel == 2 && shadows == 3 &&
            textures == 2 && effects == 2 && aa == AA.TAA && post;
    }

    private static Preferences settings;
    private static readonly List<AA> available = new();
    private static UniversalRenderPipelineAsset pipeline;
    private static Vector3 defaultCascadeSplits;
    private static float defaultTwoCascadeSplit;
    private static float defaultCascadeBorder;
    private static RenderPipelineAsset original;
    private static MenuRenderBudget menuBudget;
    private static Camera view;
    private static ScreenSpaceAmbientOcclusionVolumeOverride occlusion;
    private static Bloom bloom;
    private static readonly List<(Light light, LightShadows authored)> lights = new();

    public static bool Sync => settings.sync;
    public static bool Post => settings == null || settings.post;
    public static int Effects => settings?.effects ?? 3;
    public static float Emission => Effects switch { 0 => .32f, 1 => .58f, 2 => .85f, _ => 1f };
    private static int Samples(AA aa) => aa switch { AA.MSAA2 => 2, AA.MSAA4 or AA.MSAA4SMAA => 4, AA.MSAA8 => 8, _ => 1 };
    internal static int Cycle(int current, int delta, int count) => (current + count + delta) % count;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Launch()
    {
        original = QualitySettings.renderPipeline;
        var source = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (!source) return;
        pipeline = Object.Instantiate(source);
        defaultCascadeSplits = source.cascade4Split;
        defaultTwoCascadeSplit = source.cascade2Split;
        defaultCascadeBorder = source.cascadeBorder;
        pipeline.name = source.name + " (player settings)";
        pipeline.hideFlags = HideFlags.HideAndDontSave;
        settings = new Preferences();
        // Migrate the old stock profiles once. The former Ultra combination
        // remains available as a custom setting, including after a restart.
        string key = PlayerPrefs.HasKey(GraphicsKey) ? GraphicsKey :
            PlayerPrefs.HasKey("Graphics.v2") ? "Graphics.v2" : "Graphics.v1";
        if (PlayerPrefs.HasKey(key))
        {
            try { JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(key), settings); }
            catch (ArgumentException) { settings = new Preferences(); }
            if (key == "Graphics.v1" && settings.IsPreviousDefault) settings = new Preferences();
            if (key != GraphicsKey && settings.baseLevel == 3 && settings.shadows == 4 &&
                settings.textures == 3 && settings.effects == 3 && settings.post &&
                settings.aa == AA.MSAA4SMAA && settings.renderPercent is 0 or 150)
            {
                settings.renderPercent = PresetScales[3];
                settings.aa = AA.TAA;
            }
        }
        if (!Array.Exists(Limits, limit => limit == settings.fps)) settings.fps = -1;
        settings.baseLevel = Mathf.Clamp(settings.baseLevel, 0, 3);
        // Profiles saved before the independent selector inherit their preset.
        if (Array.IndexOf(Scales, settings.renderPercent) < 0)
            settings.renderPercent = PresetScales[settings.baseLevel];
        settings.shadows = Mathf.Clamp(settings.shadows, 0, 4);
        settings.textures = Mathf.Clamp(settings.textures, 0, 3);
        settings.effects = Mathf.Clamp(settings.effects, 0, 3);
        ValidateAA();
        Configure(pipeline);
        RenderPipelineManager.activeRenderPipelineCreated += ConfigureUpscaling;
        QualitySettings.renderPipeline = pipeline;
        Textures();
        Timing();
        Apply();
        DisplayMode.Restore();
        SceneManager.sceneLoaded += BindScene;
        Application.quitting += Release;
    }

    private static void ConfigureUpscaling()
    {
        // URP Auto picks nearest-neighbour at exactly 50% scale.
        var active = GraphicsSettings.currentRenderPipeline;
        if ((active == pipeline || (menuBudget && active == menuBudget.ActivePipeline)) &&
            RenderPipelineManager.currentPipeline is UniversalRenderPipeline urp)
            urp.SetUpscaler("unity.bilinear");
    }

    // A cut has no valid previous surface to reproject. URP increments a
    // counter per request, so coalesce multiple changes within one frame.
    internal static void ResetCameraHistory(Camera camera)
    {
        if (camera && camera.TryGetComponent<UniversalAdditionalCameraData>(out var data) &&
            data.antialiasing == AntialiasingMode.TemporalAntiAliasing)
        {
            data.history?.GetHistoryForRead<CarOuterOutlineFeature.CreaseHistory>()?.Invalidate();
            if (!data.resetHistory) data.resetHistory = true;
        }
    }

    private static void Release()
    {
        RenderPipelineManager.activeRenderPipelineCreated -= ConfigureUpscaling;
        Application.quitting -= Release;
        SceneManager.sceneLoaded -= BindScene;
        if (menuBudget) menuBudget.Restore();
        if (QualitySettings.renderPipeline == pipeline) QualitySettings.renderPipeline = original;
        if (pipeline) Object.Destroy(pipeline);
        lights.Clear();
        settings = null;
    }

    private static void BindScene(Scene scene, LoadSceneMode mode)
    {
        var camera = Camera.main;
        if (!camera || camera == view) return;
        view = camera;
        menuBudget = camera.GetComponent<MenuRenderBudget>();
        // Smoke, water and the drag shutter use depth or their own scene
        // resolve. None of the play modes sample URP's extra opaque copy.
        camera.GetUniversalAdditionalCameraData().requiresColorTexture = false;
        lights.Clear();
        foreach (var light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            if (light.shadows != LightShadows.None) lights.Add((light, light.shadows));

        // A scene-local volume overrides only the optional passes. The source
        // profile, renderer features and materials remain shared and untouched.
        var go = new GameObject("Graphics quality");
        go.transform.SetParent(camera.transform, false);
        var volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10000;
        occlusion = volume.profile.Add<ScreenSpaceAmbientOcclusionVolumeOverride>(true);
        bloom = volume.profile.Add<Bloom>();
        ValidateAA();
        ApplyQuality();
    }

    private static void ValidateAA()
    {
        available.Clear();
        available.Add(AA.Off);
        if (pipeline.rendererDataList[0] is UniversalRendererData renderer)
        {
            if (Post && renderer.postProcessData)
            {
                available.Add(AA.FXAA);
                if (SystemInfo.graphicsShaderLevel >= 35) available.Add(AA.SMAA);
                if (SystemInfo.supportsMotionVectors && SystemInfo.graphicsShaderLevel >= 45 &&
                    (!view || (!view.allowDynamicResolution && !view.stereoEnabled && !view.targetTexture &&
                        view.GetUniversalAdditionalCameraData().cameraStack.Count == 0)))
                    available.Add(AA.TAA);
            }
            if (!renderer.usesDeferredLighting && SystemInfo.supportsMultisampledTextures != 0)
            {
                var desc = new RenderTextureDescriptor(128, 128, RenderTextureFormat.ARGBHalf, 24);
                for (AA method = AA.MSAA2; method <= AA.MSAA8; method++)
                {
                    desc.msaaSamples = Samples(method);
                    if (SystemInfo.GetRenderTextureSupportedMSAASampleCount(desc) == desc.msaaSamples)
                        available.Add(method);
                }
            }
        }
        if (available.Contains(AA.MSAA4) && available.Contains(AA.SMAA)) available.Add(AA.MSAA4SMAA);
        if (!available.Contains(settings.aa))
            settings.aa = settings.aa == AA.MSAA4SMAA || (settings.aa == AA.TAA && settings.baseLevel == 3)
                ? PresetAA(3) : AA.Off;
    }

    private static AA PresetAA(int level)
    {
        var preferred = level switch { 1 => AA.FXAA, 2 or 3 => AA.TAA, _ => AA.Off };
        if (available.Contains(preferred)) return preferred;
        if (level == 3 && available.Contains(AA.MSAA4SMAA)) return AA.MSAA4SMAA;
        if (level == 3 && available.Contains(AA.MSAA4)) return AA.MSAA4;
        return available.Contains(AA.SMAA) ? AA.SMAA : AA.Off;
    }

    private static int Overall
    {
        get
        {
            int level = settings.baseLevel;
            return settings.renderPercent == PresetScales[level] &&
                settings.shadows == level + 1 && settings.textures == level && Effects == level &&
                Post == (level > 0) && settings.aa == PresetAA(level) ? level : 4;
        }
    }

    public static string Value(Option option) => option switch
    {
        Option.Limit => settings.fps < 0 ? "Unlimited" : settings.fps + " FPS",
        Option.Overall => Levels[Overall],
        Option.Scale => settings.renderPercent + "%",
        Option.Shadows => settings.shadows == 0 ? "Off" : Levels[settings.shadows - 1],
        Option.Textures => Levels[settings.textures],
        Option.Effects => Levels[Effects],
        Option.AA => Methods[(int)settings.aa],
        _ => ""
    };

    public static void Step(Option option, int delta)
    {
        switch (option)
        {
            case Option.Sync: settings.sync = !Sync; break;
            case Option.Limit: settings.fps = Limits[Cycle(Array.IndexOf(Limits, settings.fps), delta, Limits.Length)]; break;
            case Option.Overall:
                // Custom is a derived status, never a fifth, inert preset.
                int level = Overall == 4 ? (delta > 0 ? 0 : 3) : Cycle(Overall, delta, 4);
                settings.baseLevel = settings.textures = settings.effects = level;
                settings.renderPercent = PresetScales[level];
                settings.shadows = level + 1;
                settings.post = level > 0;
                ValidateAA();
                settings.aa = PresetAA(level);
                break;
            case Option.Scale:
                int scaleIndex = Array.IndexOf(Scales, settings.renderPercent);
                settings.renderPercent = Scales[Cycle(scaleIndex, delta, Scales.Length)];
                break;
            case Option.Shadows: settings.shadows = Cycle(settings.shadows, delta, 5); break;
            case Option.Textures: settings.textures = Cycle(settings.textures, delta, 4); break;
            case Option.Effects: settings.effects = Cycle(Effects, delta, 4); break;
            case Option.AA: settings.aa = available[Cycle(available.IndexOf(settings.aa), delta, available.Count)]; break;
            case Option.Post:
                settings.post = !Post;
                ValidateAA();
                break;
            default: return;
        }
        if (option == Option.Limit || option == Option.Sync) Timing();
        else
        {
            if (option == Option.Textures || option == Option.Overall) Textures();
            ApplyQuality();
        }
        PlayerPrefs.SetString(GraphicsKey, JsonUtility.ToJson(settings));
    }

    private static void Timing()
    {
        QualitySettings.vSyncCount = Sync ? 1 : 0;
        Application.targetFrameRate = Sync ? -1 : settings.fps;
    }

    private static void Textures()
    {
        int level = settings.textures;
        QualitySettings.globalTextureMipmapLimit = Mathf.Max(0, 2 - level);
        QualitySettings.anisotropicFiltering = level == 0 ? AnisotropicFiltering.Disable :
            level == 3 ? AnisotropicFiltering.ForceEnable : AnisotropicFiltering.Enable;
        QualitySettings.streamingMipmapsMemoryBudget = 128 << level;
        QualitySettings.streamingMipmapsActive = level < 3;
    }

    private static void Configure(UniversalRenderPipelineAsset asset, bool island = false)
    {
        int shadow = settings.shadows;
        asset.renderScale = settings.renderPercent / 100f;
        asset.msaaSampleCount = Samples(settings.aa);
        asset.shadowDistance = shadow switch { 0 => 0, 1 => 24, 2 => 45, 3 => 75, _ => 100 };
        asset.shadowCascadeCount = Mathf.Max(1, shadow);
        asset.mainLightShadowmapResolution = 512 << Mathf.Max(0, shadow - 1);
        // This runtime pipeline survives scene changes. Restore the authored
        // splits when leaving the island, including on return to the garage.
        asset.cascade4Split = defaultCascadeSplits;
        asset.cascade2Split = island ? .21f : defaultTwoCascadeSplit;
        asset.cascadeBorder = defaultCascadeBorder;
        if (island && shadow >= 2)
        {
            asset.cascadeBorder = .16f;
            if (shadow >= 3)
            {
                // Four equal tiles. 1536 per cascade on High is a 50%
                // resolution gain over its previous 1024-pixel tiles.
                asset.mainLightShadowmapResolution = Mathf.Min(SystemInfo.maxTextureSize, shadow == 3 ? 3072 : 4096);
                asset.shadowCascadeCount = 4;
                asset.cascade4Split = shadow == 3 ? new Vector3(.10f,.24f,.50f) : new Vector3(.075f,.205f,.46f);
            }
        }
        asset.additionalLightsShadowmapResolution = shadow >= 4 ? 2048 : 1024;
        asset.maxAdditionalLightsCount = Mathf.Min(4, 1 << Effects);
    }

    private static void ApplyQuality()
    {
        bool island = view && view.gameObject.scene.name == "Free Roam";
        Configure(pipeline, island);
        if (menuBudget && menuBudget.ActivePipeline)
        {
            Configure(menuBudget.ActivePipeline);
            menuBudget.LimitShadows();
        }
        QualitySettings.lodBias = settings.baseLevel switch { 0 => .65f, 1 => 1f, 2 => 1.5f, _ => 2f };
        if (!view) return;
        AA aa = settings.aa;
        view.allowMSAA = Samples(aa) > 1;
        var data = view.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = Post;
        data.antialiasing = aa switch
        {
            AA.FXAA => AntialiasingMode.FastApproximateAntialiasing,
            AA.SMAA or AA.MSAA4SMAA => AntialiasingMode.SubpixelMorphologicalAntiAliasing,
            AA.TAA => AntialiasingMode.TemporalAntiAliasing,
            _ => AntialiasingMode.None
        };
        data.antialiasingQuality = AntialiasingQuality.High;
        if (aa == AA.TAA)
        {
            // A moving view needs faster rejection of the previous frame
            // at the edges of the car, road markings and passing trees.
            ref var taa = ref data.taaSettings;
            taa.quality = TemporalAAQuality.High;
            taa.jitterScale = .75f;
            taa.baseBlendFactor = menuBudget ? .94f : .88f;
            taa.varianceClampScale = menuBudget ? 1.7f : 1.25f;
            taa.mipBias = -.25f;
            // RCAS reads whole texels. When enlarging the image it would
            // replace the final bilinear resolve with stair-stepped edges.
            taa.contrastAdaptiveSharpening = settings.renderPercent < 100 ? 0f : .35f;
            if (island)
            {
                // Fine grass and road paint move quickly across the chase view.
                // Reject stale samples sooner, especially at silhouette edges.
                if (Effects == 3) taa.quality = TemporalAAQuality.VeryHigh;
                taa.baseBlendFactor = .79f;
                taa.varianceClampScale = 1.05f;
                taa.jitterScale = .9f;
                taa.mipBias = -.1f;
                if (settings.renderPercent >= 100) taa.contrastAdaptiveSharpening = .5f;
            }
            ResetCameraHistory(view);
        }
        // URP 17.7 skips SSAO entirely when its volume is inactive.
        occlusion.intensity = 0;
        occlusion.active = !Post || Effects < 2;
        bloom.active = Effects < 3;
        bloom.highQualityFiltering.Override(Effects >= 2);
        bloom.maxIterations.Override(Effects switch { 0 => 2, 1 => 3, 2 => 5, _ => 6 });
        int shadow = settings.shadows;
        data.renderShadows = shadow > 0;
        foreach (var (light, authored) in lights)
        {
            if (!light) continue;
            bool enabled = shadow > 0 && (light.type == LightType.Directional || shadow >= 3);
            light.shadows = !enabled ? LightShadows.None : shadow == 1 ? LightShadows.Hard : authored;
            if (light.shadows == LightShadows.Soft)
                light.GetUniversalAdditionalLightData().softShadowQuality = shadow switch
                {
                    >= 3 when island && light.type == LightType.Directional => SoftShadowQuality.High,
                    2 => SoftShadowQuality.Low, 3 => SoftShadowQuality.Medium, _ => SoftShadowQuality.UsePipelineSettings
                };
        }
    }
}
