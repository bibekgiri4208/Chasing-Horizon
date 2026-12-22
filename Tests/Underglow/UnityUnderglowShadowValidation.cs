using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Copy into Assets/Editor of a silent disposable project; never run in the working editor.
public static class UnityUnderglowShadowValidation
{
    private const int Size = 256;
    private static readonly List<string> Results = new();

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch-mode project.");
        try
        {
            ValidateShadowSpill();
            CaptureMenu();
            Results.Add("PASS: all nine colors preserve cast shadows while retaining visible ground spill.");
            File.WriteAllLines("UnderglowShadows.result", Results);
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Results.Add("FAIL: " + error);
            File.WriteAllLines("UnderglowShadows.result", Results);
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    private static void ValidateShadowSpill()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.gray * .15f;
        RenderSettings.fog = false;
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.position = new Vector3(0, -.1f, 0);
        floor.transform.localScale = new Vector3(30, .2f, 30);
        var pavement = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        pavement.SetColor("_BaseColor", Color.gray * .5f);
        pavement.SetFloat("_Smoothness", 0);
        floor.GetComponent<Renderer>().sharedMaterial = pavement;
        floor.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

        var car = new GameObject("Test car");
        var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.transform.SetParent(car.transform);
        body.transform.localPosition = new Vector3(0, .8f, 0);
        body.transform.localScale = new Vector3(1.8f, .6f, 3.6f);
        var caster = body.GetComponent<Renderer>();
        caster.sharedMaterial = pavement;

        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(50, -35, 0);
        sun.intensity = 1.8f;
        sun.shadows = LightShadows.Hard;
        sun.shadowStrength = 1;
        sun.shadowBias = .005f;
        sun.shadowNormalBias = .03f;
        sun.GetUniversalAdditionalLightData().usePipelineSettings = false;
        RenderSettings.sun = sun;

        var camera = new GameObject("Test camera").AddComponent<Camera>();
        camera.enabled = false;
        camera.transform.SetPositionAndRotation(new Vector3(0, 12, 0), Quaternion.Euler(90, 0, 0));
        camera.orthographic = true;
        camera.orthographicSize = 5.5f;
        camera.nearClipPlane = .1f;
        camera.farClipPlane = 30;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
        Physics.SyncTransforms();
        Require(GarageUnderglow.Apply(car.transform, 2), "Create the real underglow effect.");
        var pool = car.transform.Find("Underglow light pool").GetComponent<Renderer>();
        Require(pool.receiveShadows, "The pool receives shadows.");
        Require(!ShaderUtil.ShaderHasError(pool.sharedMaterial.shader), "Underglow shader compiles.");

        pool.enabled = false;
        caster.shadowCastingMode = ShadowCastingMode.Off;
        Color[] clear = Render(camera);
        caster.shadowCastingMode = ShadowCastingMode.On;
        Color[] shaded = Render(camera);
        float deepest = 0;
        for (int i = 0; i < clear.Length; i++)
            deepest = Mathf.Max(deepest, Luma(clear[i] - shaded[i]));
        Require(deepest > .02f, "Test scene has a measurable cast shadow.");

        for (int option = 1; option < GarageUnderglow.Count; option++)
        {
            GarageUnderglow.Apply(car.transform, option);
            caster.shadowCastingMode = ShadowCastingMode.Off;
            Color[] brightGlow = Render(camera);
            caster.shadowCastingMode = ShadowCastingMode.On;
            Color[] shadowGlow = Render(camera);
            int shadowPixels = 0, litPixels = 0;
            double shadowEnergy = 0, unshadowedEnergy = 0;
            for (int i = 0; i < clear.Length; i++)
            {
                float bright = Luma(brightGlow[i] - clear[i]);
                float dark = Luma(shadowGlow[i] - shaded[i]);
                if (bright < .004f) continue;
                float shadowDepth = Luma(clear[i] - shaded[i]);
                if (shadowDepth > deepest * .97f)
                {
                    shadowPixels++;
                    shadowEnergy += dark;
                    unshadowedEnergy += bright;
                }
                else if (shadowDepth < .001f && dark > .004f) litPixels++;
            }
            double ratio = shadowEnergy / Math.Max(.00001, unshadowedEnergy);
            Require(shadowPixels > 30, "Enough fully shadowed ground pixels: " + shadowPixels);
            Require(litPixels > 100, "The unshadowed halo remains visible.");
            Require(ratio >= -.01 && ratio <= .20, "Shadow spill must remain below 20%, got " + ratio);
            Results.Add(GarageUnderglow.Name(option) + ": shadow spill " + ratio.ToString("P1") +
                ", " + shadowPixels + " shadow pixels, " + litPixels + " visible halo pixels.");
        }
        Object.DestroyImmediate(pavement);
    }

    private static Color[] Render(Camera camera)
    {
        var target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        var texture = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true);
        var active = RenderTexture.active;
        try
        {
            camera.targetTexture = target;
            camera.aspect = 1;
            camera.Render();
            camera.Render();
            RenderTexture.active = target;
            texture.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            texture.Apply();
            return texture.GetPixels();
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = active;
            target.Release();
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(texture);
        }
    }

    private static void CaptureMenu()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        var menu = Object.FindAnyObjectByType<MainMenuController>();
        Require(menu && menu.displayCar, "Existing menu and display car load.");
        Physics.SyncTransforms();
        foreach (var option in new[] { 0, 2 })
        {
            Require(GarageUnderglow.Apply(menu.displayCar, option), "Apply menu glow.");
            MainMenuBuilder.CapturePreview();
            File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"),
                option == 0 ? "UnderglowShadows-Off.png" : "UnderglowShadows-Cyan.png", true);
        }
        Results.Add("Captured actual main menu Off/Cyan previews without changing scene assets.");
    }

    private static float Luma(Color color) => color.r * .2126f + color.g * .7152f + color.b * .0722f;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
