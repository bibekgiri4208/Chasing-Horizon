using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Asset/scene authoring only. No quality changes or texture generation during Play.
public static class TrackVisualQuality
{
    private const string ScenePath = "Assets/Scenes/Track.unity";
    private const string Folder = "Assets/Track Test Area";
    private const string ProbeName = "Track Environment Reflection";
    private const int TextureSize = 1024;
    public const float AsphaltSmoothness = 0.24f;

    [MenuItem("Tools/Chasing Horizon/Upgrade Track Visual Quality")]
    public static void Apply()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        ConfigureDesktopRendering();
        ConfigureCarTextures();
        ConfigureSurfaceMaterials();
        GenerateAsphaltSurface();
        var scene = EditorSceneManager.OpenScene(ScenePath);
        ConfigureLightingAndReflections();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Track visual quality upgraded. Sky artwork, car handling and course geometry unchanged.");
    }

    private static void ConfigureDesktopRendering()
    {
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
        var settings = new SerializedObject(pipeline);
        settings.FindProperty("m_RenderScale").floatValue = 1.5f;
        settings.FindProperty("m_MSAA").intValue = 4;
        settings.FindProperty("m_HDRColorBufferPrecision").intValue = 1;
        settings.FindProperty("m_ColorGradingMode").intValue = 1;
        settings.FindProperty("m_ColorGradingLutSize").intValue = 64;
        // Keep four 4096px cascades, allocating more texels to the driving view.
        settings.FindProperty("m_Cascade4Split").vector3Value = new Vector3(0.08f, 0.22f, 0.5f);
        settings.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(pipeline);
    }

    private static void ConfigureCarTextures()
    {
        foreach (string path in new[]
        {
            "Assets/HellaFlush_DriftStyleCars_Free_2/Textures/VehiclesTex/Car_Tofu86.png",
            "Assets/HellaFlush_DriftStyleCars_Free_2/Textures/WheelsTex/WheelsTexture_001.png",
            "Assets/HellaFlush_DriftStyleCars_Free_2/Textures/TiresTex/TireTexture_001.png"
        })
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 16;
            importer.mipmapEnabled = true;
            // Preserve native 1080px/720px atlases and their small decals. Do not
            // upscale source art or compress it into low-quality 4x4 blocks.
            var desktop = importer.GetPlatformTextureSettings("Standalone");
            desktop.overridden = true;
            desktop.maxTextureSize = 2048;
            desktop.format = TextureImporterFormat.RGBA32;
            desktop.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SetPlatformTextureSettings(desktop);
            importer.SaveAndReimport();
        }
    }

    [MenuItem("Tools/Chasing Horizon/Refresh Asphalt Surface Only")]
    public static void RefreshAsphaltSurface()
    {
        GenerateAsphaltSurface();
        AssetDatabase.SaveAssets();
        Debug.Log("Asphalt aggregate, wear and material maps refreshed. Scene, sky and driving physics unchanged.");
    }

    public static void GenerateAsphaltSurface()
    {
        var albedo = new Color[TextureSize * TextureSize];
        var height = new float[albedo.Length];
        var mask = new Color[albedo.Length];
        var wear = new Color[albedo.Length];
        for (int y = 0; y < TextureSize; y++)
            for (int x = 0; x < TextureSize; x++)
            {
                float u = x / (float)TextureSize, v = y / (float)TextureSize;
                float broad = TileNoise(u, v, 8, 17);
                float aggregate = TileNoise(u, v, 64, 29);
                float fine = TileNoise(u, v, 256, 41);
                Vector2 stone = AsphaltAggregate(u, v);
                int index = y * TextureSize + x;
                // Distinct centimetre-scale stones in a darker bitumen binder,
                // not more single-pixel noise or soft, cloudy value noise.
                float variation = (broad - 0.5f) * 0.08f + (aggregate - 0.5f) * 0.025f;
                float binder = 0.87f + variation;
                float chip = 0.74f + stone.y * 0.32f + variation;
                float value = Mathf.Lerp(binder, chip, stone.x) + (fine - 0.5f) * 0.018f;
                float warmth = (stone.y - 0.5f) * stone.x * 0.025f;
                albedo[index] = new Color(value + warmth, value, value - warmth, 1f);
                height[index] = stone.x * 0.08f + fine * 0.015f + aggregate * 0.01f;
                // Rough stone and slightly smoother binder, still a dry road.
                mask[index] = new Color(0f, 0f, 0f,
                    Mathf.Lerp(0.48f + broad * 0.15f, 0.25f + stone.y * 0.12f, stone.x));

                // A second UV scale spans 32 metres rather than stamping large
                // stains every four metres with the aggregate tile. Linear 0.5
                // is neutral for URP's scaled detail-albedo blend.
                float patch = SmoothRange(0.6f, 0.82f, TileNoise(u, v, 12, 71));
                float scuff = SmoothRange(0.69f, 0.88f, TileNoise(u, v, 64, 6, 83))
                    * SmoothRange(0.25f, 0.6f, TileNoise(u, v, 4, 89));
                // Sparse, broken tar-repair seams, not a repeated crack grid.
                float seal = (1f - SmoothRange(0.0015f, 0.004f,
                    Mathf.Abs(TileNoise(u, v, 5, 97) - 0.5f)))
                    * SmoothRange(0.45f, 0.67f, TileNoise(u, v, 12, 107));
                float weathering = Mathf.Clamp(0.5f + (broad - 0.5f) * 0.055f
                    - patch * 0.055f - scuff * 0.1f - seal * 0.22f, 0.24f, 0.55f);
                wear[index] = new Color(weathering, weathering, weathering, 1f);
            }
        var normals = new Color[height.Length];
        for (int y = 0; y < TextureSize; y++)
            for (int x = 0; x < TextureSize; x++)
            {
                float dx = height[y * TextureSize + (x + TextureSize - 1) % TextureSize]
                    - height[y * TextureSize + (x + 1) % TextureSize];
                float dy = height[((y + TextureSize - 1) % TextureSize) * TextureSize + x]
                    - height[((y + 1) % TextureSize) * TextureSize + x];
                Vector3 normal = new Vector3(dx * 3f, dy * 3f, 1f).normalized;
                normals[y * TextureSize + x] = new Color(normal.x * 0.5f + 0.5f,
                    normal.y * 0.5f + 0.5f, normal.z * 0.5f + 0.5f, 1f);
            }
        Texture2D colorMap = StoreTexture("Asphalt Surface Albedo", albedo, false, false);
        Texture2D normalMap = StoreTexture("Asphalt Surface Normal", normals, true, true);
        Texture2D maskMap = StoreTexture("Asphalt Surface Mask", mask, true, false);
        Texture2D wearMap = StoreTexture("Asphalt Surface Wear", wear, true, false);
        var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Test Asphalt.mat");
        material.SetTexture("_BaseMap", colorMap);
        material.SetTexture("_MainTex", colorMap);
        material.SetTexture("_BumpMap", normalMap);
        material.SetFloat("_BumpScale", 0.9f);
        material.SetTexture("_MetallicGlossMap", maskMap);
        material.SetFloat("_Smoothness", AsphaltSmoothness);
        material.SetFloat("_Metallic", 0f);
        material.SetTexture("_DetailAlbedoMap", wearMap);
        material.SetTextureScale("_DetailAlbedoMap", Vector2.one * 0.125f);
        material.SetFloat("_DetailAlbedoMapScale", 0.6f);
        material.SetFloat("_DetailNormalMapScale", 0f);
        material.DisableKeyword("_DETAIL_MULX2");
        material.EnableKeyword("_DETAIL_SCALED");
        material.EnableKeyword("_NORMALMAP");
        material.EnableKeyword("_METALLICSPECGLOSSMAP");
        EditorUtility.SetDirty(material);
        // The existing paving has no tangents. Add this shading attribute only;
        // positions, UVs, indices, bounds and the collider geometry stay intact.
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "/Paved Test Ground.asset");
        mesh.RecalculateTangents();
        EditorUtility.SetDirty(mesh);
    }

    private static void ConfigureSurfaceMaterials()
    {
        var paint = AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/HellaFlush_DriftStyleCars_Free_2/Textures/VehiclesTex/Materials/Car_Tofu86.mat");
        paint.SetFloat("_Smoothness", 0.6f);
        EditorUtility.SetDirty(paint);
        var rims = AssetDatabase.LoadAssetAtPath<Material>(
            "Assets/HellaFlush_DriftStyleCars_Free_2/Textures/WheelsTex/Materials/WheelsTexture_001.mat");
        rims.SetFloat("_Metallic", 0.65f);
        rims.SetFloat("_Smoothness", 0.6f);
        EditorUtility.SetDirty(rims);
    }

    private static Texture2D StoreTexture(string name, Color[] pixels, bool linear, bool normal)
    {
        string path = Folder + "/" + name + ".png";
        var texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false, linear);
        texture.SetPixels(pixels);
        texture.Apply();
        File.WriteAllBytes(path, texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        importer.sRGBTexture = !linear;
        importer.convertToNormalmap = false;
        importer.mipmapEnabled = true;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.filterMode = FilterMode.Trilinear;
        importer.anisoLevel = 16;
        importer.maxTextureSize = TextureSize;
        // Normals use Unity's normal-map packing; smoothness alpha is never
        // treated as transparency. Mobile compression defaults are unchanged.
        importer.alphaIsTransparency = false;
        var desktop = importer.GetPlatformTextureSettings("Standalone");
        desktop.overridden = true;
        desktop.maxTextureSize = TextureSize;
        desktop.format = normal ? TextureImporterFormat.Automatic : TextureImporterFormat.RGBA32;
        desktop.textureCompression = normal ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
        desktop.compressionQuality = 100;
        importer.SetPlatformTextureSettings(desktop);
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static float TileNoise(float u, float v, int cells, int seed)
    {
        return TileNoise(u, v, cells, cells, seed);
    }

    private static float TileNoise(float u, float v, int cellsX, int cellsY, int seed)
    {
        float x = u * cellsX, y = v * cellsY;
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
        float tx = x - ix, ty = y - iy;
        tx = tx * tx * (3f - 2f * tx);
        ty = ty * ty * (3f - 2f * ty);
        return Mathf.Lerp(Mathf.Lerp(Hash(ix % cellsX, iy % cellsY, seed), Hash((ix + 1) % cellsX, iy % cellsY, seed), tx),
            Mathf.Lerp(Hash(ix % cellsX, (iy + 1) % cellsY, seed), Hash((ix + 1) % cellsX, (iy + 1) % cellsY, seed), tx), ty);
    }

    private static Vector2 AsphaltAggregate(float u, float v)
    {
        const int cells = 160;
        float x = u * cells, y = v * cells;
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
        float nearest = float.PositiveInfinity, shade = 0f;
        for (int oy = -1; oy <= 1; oy++)
            for (int ox = -1; ox <= 1; ox++)
            {
                int cx = (ix + ox + cells) % cells, cy = (iy + oy + cells) % cells;
                float dx = ix + ox + 0.15f + Hash(cx, cy, 101) * 0.7f - x;
                float dy = iy + oy + 0.15f + Hash(cx, cy, 103) * 0.7f - y;
                float radius = 0.2f + Hash(cx, cy, 107) * 0.23f;
                float stretch = 0.75f + Hash(cx, cy, 109) * 0.5f;
                float distance = (dx * dx * stretch + dy * dy / stretch) / (radius * radius);
                if (distance >= nearest) continue;
                nearest = distance;
                shade = Hash(cx, cy, 113);
            }
        return new Vector2(1f - SmoothRange(0.55f, 1f, Mathf.Sqrt(nearest)), shade);
    }

    private static float SmoothRange(float minimum, float maximum, float value)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(minimum, maximum, value));
    }

    private static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            uint value = (uint)(x * 374761393 + y * 668265263 + seed * 144269);
            value = (value ^ (value >> 13)) * 1274126177u;
            return ((value ^ (value >> 16)) & 0x00ffffffu) / 16777215f;
        }
    }

    private static void ConfigureLightingAndReflections()
    {
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.42f, 0.52f, 0.68f);
        RenderSettings.ambientEquatorColor = new Color(0.28f, 0.32f, 0.38f);
        RenderSettings.ambientGroundColor = new Color(0.17f, 0.16f, 0.15f);
        RenderSettings.defaultReflectionResolution = 512;
        var camera = Camera.main;
        camera.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        camera.GetUniversalAdditionalCameraData().antialiasingQuality = AntialiasingQuality.High;
        var ground = GameObject.Find("Track Test Area");
        var existing = GameObject.Find(ProbeName);
        var probeObject = existing != null ? existing : new GameObject(ProbeName);
        var probe = probeObject.GetComponent<ReflectionProbe>();
        if (probe == null) probe = probeObject.AddComponent<ReflectionProbe>();
        probe.transform.position = ground.transform.TransformPoint(new Vector3(48f, 3f, 85f));
        probe.mode = ReflectionProbeMode.Baked;
        probe.resolution = 512;
        probe.hdr = true;
        probe.size = new Vector3(200f, 30f, 240f);
        probe.center = Vector3.zero;
        probe.blendDistance = 12f;
        probe.boxProjection = false;
        probe.intensity = 1f;
        probe.nearClipPlane = 0.3f;
        probe.farClipPlane = 400f;
        probe.clearFlags = ReflectionProbeClearFlags.Skybox;
        probe.renderDynamicObjects = false;
        string path = Folder + "/Track Environment Reflection.exr";
        AssetDatabase.SaveAssets();
        if (!Lightmapping.BakeReflectionProbe(probe, path))
            throw new InvalidOperationException("Track reflection probe bake failed.");
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.sRGBTexture = false;
        importer.filterMode = FilterMode.Trilinear;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.compressionQuality = 100;
        importer.SaveAndReimport();
        Texture reflection = AssetDatabase.LoadAssetAtPath<Texture>(path);
        if (reflection == null)
            throw new InvalidOperationException("Baked Track reflection texture is missing.");
        // A custom reference serializes directly into the scene. bakedTexture
        // alone depends on external LightingData bookkeeping and can disappear
        // when opening the scene on another machine or in a fresh Library.
        probe.customBakedTexture = reflection;
        probe.mode = ReflectionProbeMode.Custom;
    }
}
