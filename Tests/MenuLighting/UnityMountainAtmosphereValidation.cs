using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Copy into an isolated project's Assets/Editor folder, then run with
// -batchmode -executeMethod UnityMountainAtmosphereValidation.Run -quit.
// Does not save scenes or materials. Captures go to Temp/opencode.
public static class UnityMountainAtmosphereValidation
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
        var lot = GameObject.Find("Sakura Parking Lot");
        var card = GameObject.Find("Machapuchare - Annapurna mountain billboard");
        Require(menu && lot && card, "Menu, landscape and mountain card exist");
        var air = lot.GetComponent<AlpineAtmosphere>();
        var terrain = lot.transform.Find("Highlands/Blue ridges").GetComponent<MeshRenderer>().sharedMaterial;
        var mountain = card.GetComponent<MeshRenderer>().sharedMaterial;
        // Blue ridges can be 3D terrain or the scene's painted hill cards.
        Require(terrain.HasProperty("_LandscapeDepth")
            ? terrain.GetFloat("_LandscapeDepth") > .5f
            : terrain.HasProperty("_AtmosphereStrength") && terrain.GetFloat("_AtmosphereStrength") > 0,
            "Menu terrain or hill cards opt into depth lighting/atmosphere");
        Require(mountain.GetFloat("_AtmosphereStrength") > 0, "Transparent mountains receive their own air");
        Require(air.mistHeight > 40 && air.mistHeight < 100 && air.mistDistance >= 1400,
            "Mist reaches valleys without burying the summit");
        Require(air.clearDistance >= 70 && air.clearDistance < air.farBlurStart,
            "Foreground remains clear");
        Require(air.patchiness > .6f && air.wind.magnitude > .3f, "Broad mist drifts through the valley");
        Require(air.raySteps <= 24 && air.downsample >= 2, "Bounded volumetric rendering cost");
        Require(menu.menuCamera.GetUniversalAdditionalCameraData().renderPostProcessing,
            "Post-processing stays enabled");
        Require(Mathf.Abs(new SerializedObject(menu).FindProperty("showcaseSway").floatValue) < .0001f,
            "Menu camera sway is disabled");

        Vector3 cardPosition = card.transform.position;
        Vector3 cardScale = card.transform.localScale;
        Quaternion sunRotation = RenderSettings.sun.transform.rotation;
        Texture texture = mountain.GetTexture("_BaseMap");
        Vector2 wind = air.wind;
        string folder = Path.Combine(Path.GetTempPath(), "opencode");
        string preview = Path.Combine(folder, "chasing-horizon-main-menu.png");
        try
        {
            // Freeze only the separate opaque-mist clock while comparing the
            // shared cloud/transparent-mist override. No persistent edits.
            air.wind = Vector2.zero;
            terrain.SetFloat("_WeatherTime", 0);
            mountain.SetFloat("_WeatherTime", 0);
            MainMenuBuilder.CapturePreview();
            string first = Path.Combine(folder, "mountain-atmosphere-00.png");
            File.Copy(preview, first, true);
            terrain.SetFloat("_WeatherTime", 30);
            mountain.SetFloat("_WeatherTime", 30);
            MainMenuBuilder.CapturePreview();
            string second = Path.Combine(folder, "mountain-atmosphere-30.png");
            File.Copy(preview, second, true);
            Require(DifferentPixels(first, second) > 1000, "Weather evolves without moving scenery");
            foreach (Shader shader in new[] { terrain.shader, mountain.shader,
                Shader.Find("Hidden/Chasing Horizon/Alpine Atmosphere") })
                Require(shader && !ShaderUtil.ShaderHasError(shader), "Landscape shader compiles");
            Require(card.transform.position == cardPosition && card.transform.localScale == cardScale &&
                RenderSettings.sun.transform.rotation == sunRotation && mountain.GetTexture("_BaseMap") == texture,
                "Mountain placement, artwork and scene sun remain unchanged");
        }
        finally
        {
            air.wind = wind;
            terrain.SetFloat("_WeatherTime", -1);
            mountain.SetFloat("_WeatherTime", -1);
        }
        MainMenuBuilder.CapturePreview();
        File.Copy(preview, Path.Combine(folder, "mountain-atmosphere-live.png"), true);
        Debug.Log("MOUNTAIN ATMOSPHERE PASS: working shaders, animated weather, bounded fog, unchanged artwork/camera/sun.");
    }

    private static int DifferentPixels(string first, string second)
    {
        var a = new Texture2D(2, 2);
        var b = new Texture2D(2, 2);
        try
        {
            a.LoadImage(File.ReadAllBytes(first));
            b.LoadImage(File.ReadAllBytes(second));
            Require(a.width == b.width && a.height == b.height, "Matching capture dimensions");
            Color32[] aa = a.GetPixels32(), bb = b.GetPixels32();
            int count = 0;
            for (int i = 0; i < aa.Length; i++)
                if (Mathf.Abs(aa[i].r - bb[i].r) + Mathf.Abs(aa[i].g - bb[i].g) +
                    Mathf.Abs(aa[i].b - bb[i].b) > 3) count++;
            return count;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(a);
            UnityEngine.Object.DestroyImmediate(b);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
