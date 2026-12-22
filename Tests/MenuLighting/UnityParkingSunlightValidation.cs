using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Copy into an isolated project's Assets/Editor folder. BuildAndReview bakes
// and saves only that project's menu; Run validates an already-authored scene.
public static class UnityParkingSunlightValidation
{
    private static readonly string Output = Path.Combine(Path.GetTempPath(),"opencode");

    public static void BuildAndReview()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Parking Lighting Baseline.unity");
        using (FreezeWeather()) Capture("parking-sunlight-before.png");
        MenuParkingLightingAuthoring.Build();
        ValidateAndCapture();
    }

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        ValidateAndCapture();
    }

    private static void ValidateAndCapture()
    {
        var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
        var sunlight = menu.menuCamera.GetComponent<MenuParkingLighting>();
        var sun = RenderSettings.sun;
        var data = sun.GetUniversalAdditionalLightData();
        Require(sunlight && sunlight.enabled, "Menu-only reflection/bounce controller");
        Require(sun.intensity >= 2 && sun.color.r > sun.color.b, "Bright warm sunlight");
        Require(sun.shadows == LightShadows.Soft && sun.shadowStrength >= .8f &&
            data.softShadowQuality == SoftShadowQuality.High, "Defined, high-quality soft shadows");
        Require(!data.usePipelineSettings && sun.shadowBias <= .025f && sun.shadowNormalBias <= .15f,
            "Sun uses its tighter scene-local contact bias rather than the pipeline defaults");
        var probe = GameObject.Find("Showcase Sky Reflection").GetComponent<ReflectionProbe>();
        Require(probe.enabled && probe.mode == ReflectionProbeMode.Custom && probe.customBakedTexture &&
            probe.boxProjection && probe.resolution >= 256, "Local baked lot reflection, no recurring capture cost");
        Require(AssetDatabase.GetAssetPath(probe.customBakedTexture) == MenuParkingLightingAuthoring.ReflectionPath,
            "Reflection comes from the parking lot, not the placeholder sky cube");
        Require(menu.menuCamera.GetUniversalAdditionalCameraData().renderPostProcessing &&
            Mathf.Abs(new SerializedObject(menu).FindProperty("showcaseSway").floatValue)<.0001f,
            "Post-processing stays enabled and the menu camera remains still");
        Require(UnityEngine.Object.FindAnyObjectByType<MenuMistClouds>().enabled,
            "Mountain mist remains enabled");
        using var weather = FreezeWeather();
        sunlight.enabled = false;
        Capture("parking-sunlight-without-accents.png");
        sunlight.enabled = true;
        Capture("parking-sunlight-after.png");
        foreach (var shader in new[] { Shader.Find("Chasing Horizon/Sakura Parking"),
            Shader.Find("Chasing Horizon/Matte Facets Ink") })
            Require(shader && !ShaderUtil.ShaderHasError(shader), "Lighting/reflection shader compiles");
        Require(DifferentPixels("parking-sunlight-without-accents.png","parking-sunlight-after.png") > 10000,
            "Menu lighting accents actually reach the rendered scene");
        var controls = new SerializedObject(sunlight);
        var reflectionControl = controls.FindProperty("reflections");
        float reflectionStrength = reflectionControl.floatValue;
        try
        {
            reflectionControl.floatValue = 0;
            controls.ApplyModifiedPropertiesWithoutUndo();
            Capture("parking-sunlight-without-reflections.png");
        }
        finally
        {
            reflectionControl.floatValue = reflectionStrength;
            controls.ApplyModifiedPropertiesWithoutUndo();
        }
        Require(DifferentPixels("parking-sunlight-without-reflections.png","parking-sunlight-after.png") > 1000,
            "The baked environment reflection makes a visible contribution");

        // A different camera must not inherit menu shader globals. This is the
        // same isolation used when entering a driving scene with shared paint.
        var otherObject = new GameObject("Parking lighting isolation test") { hideFlags=HideFlags.HideAndDontSave };
        var other = otherObject.AddComponent<Camera>();
        other.CopyFrom(menu.menuCamera);
        other.transform.SetPositionAndRotation(menu.menuCamera.transform.position,menu.menuCamera.transform.rotation);
        other.enabled = false;
        try
        {
            var on = RenderWorld(other);
            sunlight.enabled = false;
            var off = RenderWorld(other);
            int different = 0;
            for (int i = 0; i < on.Length; i++)
                if (Mathf.Abs(on[i].r-off[i].r)+Mathf.Abs(on[i].g-off[i].g)+Mathf.Abs(on[i].b-off[i].b)>12) different++;
            Require(different < on.Length/200, "Menu reflections do not leak into another camera");
        }
        finally
        {
            sunlight.enabled = true;
            UnityEngine.Object.DestroyImmediate(otherObject);
        }
        Debug.Log("PARKING SUNLIGHT PASS: warm sun, soft shadows, baked reflections, working shader accents and camera isolation.");
    }

    private static IDisposable FreezeWeather() => new FrozenWeather();

    private sealed class FrozenWeather : IDisposable
    {
        private readonly AlpineAtmosphere air;
        private readonly Material hills, mountain;
        private readonly MenuMistClouds mist;
        private readonly Vector2 wind;
        private readonly float hillTime, mountainTime;

        public FrozenWeather()
        {
            var lot = GameObject.Find("Sakura Parking Lot");
            air = lot.GetComponent<AlpineAtmosphere>();
            hills = lot.transform.Find("Highlands/Blue ridges").GetComponent<MeshRenderer>().sharedMaterial;
            mountain = GameObject.Find("Machapuchare - Annapurna mountain billboard").GetComponent<MeshRenderer>().sharedMaterial;
            mist = UnityEngine.Object.FindAnyObjectByType<MenuMistClouds>();
            wind = air.wind; hillTime = hills.GetFloat("_WeatherTime"); mountainTime = mountain.GetFloat("_WeatherTime");
            air.wind = Vector2.zero;
            hills.SetFloat("_WeatherTime",0);
            mountain.SetFloat("_WeatherTime",0);
            mist.PreviewAtTime(0);
        }

        public void Dispose()
        {
            air.wind = wind;
            hills.SetFloat("_WeatherTime",hillTime);
            mountain.SetFloat("_WeatherTime",mountainTime);
            mist.PreviewAtTime(-1);
        }
    }

    private static void Capture(string name)
    {
        MainMenuBuilder.CapturePreview();
        File.Copy(Path.Combine(Output,"chasing-horizon-main-menu.png"),Path.Combine(Output,name),true);
    }

    private static int DifferentPixels(string first, string second)
    {
        var a = new Texture2D(2,2); var b = new Texture2D(2,2);
        try
        {
            a.LoadImage(File.ReadAllBytes(Path.Combine(Output,first)));
            b.LoadImage(File.ReadAllBytes(Path.Combine(Output,second)));
            var aa=a.GetPixels32(); var bb=b.GetPixels32(); int count=0;
            for (int i=0;i<aa.Length;i++)
                if (Mathf.Abs(aa[i].r-bb[i].r)+Mathf.Abs(aa[i].g-bb[i].g)+Mathf.Abs(aa[i].b-bb[i].b)>8) count++;
            return count;
        }
        finally { UnityEngine.Object.DestroyImmediate(a); UnityEngine.Object.DestroyImmediate(b); }
    }

    private static Color32[] RenderWorld(Camera camera)
    {
        var target = new RenderTexture(480,270,24);
        var texture = new Texture2D(480,270,TextureFormat.RGB24,false);
        var active = RenderTexture.active;
        try
        {
            camera.targetTexture=target;
            camera.aspect=480f/270;
            camera.Render(); camera.Render();
            RenderTexture.active=target;
            texture.ReadPixels(new Rect(0,0,480,270),0,0);
            texture.Apply();
            return texture.GetPixels32();
        }
        finally
        {
            camera.targetTexture=null;
            RenderTexture.active=active;
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(texture);
        }
    }

    private static void Require(bool condition,string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
