using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Copy to an isolated project's Assets/Editor folder. Run validates the saved
// menu; Review also captures a supplied Menu Budget Baseline.unity first.
public static class UnityMenuRenderBudgetValidation
{
    private static readonly string Output = Path.Combine(Path.GetTempPath(),"opencode");

    public static void Review()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Menu Budget Baseline.unity");
        var mountain = GameObject.Find("Machapuchare - Annapurna mountain billboard").GetComponent<MeshRenderer>().sharedMaterial;
        bool lowMist = mountain.IsKeywordEnabled("_MOUNTAIN_MIST_LOW");
        try
        {
            mountain.DisableKeyword("_MOUNTAIN_MIST_LOW");
            Capture("menu-budget-before.png");
        }
        finally
        {
            if (lowMist) mountain.EnableKeyword("_MOUNTAIN_MIST_LOW");
        }
        Run();
    }

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
        var budget = menu.menuCamera.GetComponent<MenuRenderBudget>();
        var lot = GameObject.Find("Sakura Parking Lot");
        var air = lot.GetComponent<AlpineAtmosphere>();
        var card = GameObject.Find("Machapuchare - Annapurna mountain billboard");
        var mountain = card.GetComponent<MeshRenderer>().sharedMaterial;
        var clouds = UnityEngine.Object.FindAnyObjectByType<MenuMistClouds>();
        Require(budget && clouds && clouds.enabled, "Menu budget and visible clouds exist");
        Require(air.lightweightMist && air.raySteps == 12 && air.downsample == 3,
            "Underlying mist uses six lightweight samples at one-third resolution");
        Require(mountain.IsKeywordEnabled("_MOUNTAIN_MIST_LOW") && mountain.GetFloat("_LowCostMist") == 1,
            "Mountain underlying mist uses its four-sample variant");
        var cloudSettings = new SerializedObject(clouds);
        int cloudCount = cloudSettings.FindProperty("cloudCount").intValue;
        float cloudOpacity = cloudSettings.FindProperty("opacity").floatValue;
        float cloudDrift = cloudSettings.FindProperty("driftSpeed").floatValue;
        Require(cloudCount >= 12 && cloudOpacity > 0 && cloudDrift > 0,
            "Existing visible cloud configuration is populated");
        Require(menu.menuCamera.GetUniversalAdditionalCameraData().renderPostProcessing &&
            Mathf.Abs(new SerializedObject(menu).FindProperty("showcaseSway").floatValue)<.0001f,
            "Post-processing stays enabled and camera remains still");

        var previous = QualitySettings.renderPipeline;
        var source = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        Require(source, "URP source pipeline exists");
        float oldDistance = source.shadowDistance, oldScale = source.renderScale;
        int oldCascades = source.shadowCascadeCount, oldAA = source.msaaSampleCount;
        int oldResolution = source.mainLightShadowmapResolution;
        try
        {
            budget.Apply();
            var optimized = budget.ActivePipeline;
            Require(optimized && optimized != source && QualitySettings.renderPipeline == optimized,
                "Only a private temporary menu asset is selected");
            Require(Mathf.Abs(optimized.shadowDistance-Mathf.Min(oldDistance,45))<.0001f &&
                optimized.shadowCascadeCount == Mathf.Min(oldCascades,2),
                "Shadow coverage is capped at 45 metres and two cascades");
            Require(optimized.renderScale == oldScale && optimized.msaaSampleCount == oldAA &&
                optimized.mainLightShadowmapResolution == oldResolution &&
                new SerializedObject(optimized).FindProperty("m_SoftShadowQuality").intValue ==
                    new SerializedObject(source).FindProperty("m_SoftShadowQuality").intValue &&
                optimized.supportsHDR == source.supportsHDR,
                "Resolution, AA, shadow definition/filtering and HDR are preserved");
            budget.Apply();
            Require(budget.ActivePipeline == optimized, "Repeated apply does not allocate another pipeline");
            Capture("menu-budget-after.png");
            Require(!ShaderUtil.ShaderHasError(mountain.shader), "Optimized mountain variant compiles");
            Require(clouds.GetComponentInChildren<MeshFilter>().sharedMesh.vertexCount == cloudCount*4,
                "All visible cloud particles still render");
            cloudSettings.Update();
            Require(cloudSettings.FindProperty("cloudCount").intValue == cloudCount &&
                cloudSettings.FindProperty("opacity").floatValue == cloudOpacity &&
                cloudSettings.FindProperty("driftSpeed").floatValue == cloudDrift,
                "User-authored cloud count, opacity and drift are unchanged");
            Require(source.shadowDistance == oldDistance && source.shadowCascadeCount == oldCascades &&
                source.renderScale == oldScale && source.msaaSampleCount == oldAA,
                "Shared quality asset remains unchanged");
        }
        finally
        {
            budget.Restore();
        }
        Require(QualitySettings.renderPipeline == previous && !budget.ActivePipeline,
            "Exact previous quality override is restored");
        budget.Restore();
        Require(QualitySettings.renderPipeline == previous, "Repeated restore is harmless");
        Capture("menu-budget-restored.png");
        Debug.Log("MENU RENDER BUDGET PASS: lightweight fog, four-step backdrop, unchanged visible clouds/AA, " +
            "45m/two-cascade private shadows and clean pipeline restoration.");
    }

    private static void Capture(string name)
    {
        var lot = GameObject.Find("Sakura Parking Lot");
        var air = lot.GetComponent<AlpineAtmosphere>();
        var hills = lot.transform.Find("Highlands/Blue ridges").GetComponent<MeshRenderer>().sharedMaterial;
        var mountain = GameObject.Find("Machapuchare - Annapurna mountain billboard").GetComponent<MeshRenderer>().sharedMaterial;
        var clouds = UnityEngine.Object.FindAnyObjectByType<MenuMistClouds>();
        Vector2 wind = air.wind;
        float hillTime = hills.GetFloat("_WeatherTime"), mountainTime = mountain.GetFloat("_WeatherTime");
        try
        {
            air.wind = Vector2.zero;
            hills.SetFloat("_WeatherTime",0);
            mountain.SetFloat("_WeatherTime",0);
            clouds.PreviewAtTime(0);
            MainMenuBuilder.CapturePreview();
            File.Copy(Path.Combine(Output,"chasing-horizon-main-menu.png"),Path.Combine(Output,name),true);
        }
        finally
        {
            air.wind = wind;
            hills.SetFloat("_WeatherTime",hillTime);
            mountain.SetFloat("_WeatherTime",mountainTime);
            clouds.PreviewAtTime(-1);
        }
    }

    private static void Require(bool condition,string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
