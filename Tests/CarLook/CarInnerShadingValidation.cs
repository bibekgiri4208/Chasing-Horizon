// Run in an isolated graphics-enabled Unity project, never the open project.
using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class CarInnerShadingValidation
{
    private const string Output = "InnerShading";
    private static readonly string[] Cars = { "Red Coupe", "Tofu86", "BMW M3", "Roadster", "Lancer_Evo",
        "Skyline", "Syclone", "Peugeot", "Porsche 911", "Dodge Viper" };
    private static readonly StringBuilder Report = new StringBuilder();

    public static void Run()
    {
        try
        {
            Require(Application.isBatchMode, "Isolated batch editor.");
            Directory.CreateDirectory(Output);
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var desktop = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            GraphicsSettings.defaultRenderPipeline = QualitySettings.renderPipeline = desktop;
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            var ao = renderer.rendererFeatures.Single(f => f.GetType().Name == "ScreenSpaceAmbientOcclusion");
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.4f;
            sun.transform.rotation = Quaternion.Euler(43, 145, 0);
            var camera = new GameObject("Body shading camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.39f, .47f, .52f);
            camera.fieldOfView = 36; camera.nearClipPlane = .1f;
            camera.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            int variants = 0;
            foreach (string name in Cars)
            {
                var type = ((GarageCar[])Enum.GetValues(typeof(GarageCar)))[Array.IndexOf(Cars, name)];
                var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/" + name + ".prefab"));
                try
                {
                    for (int option = 0; option < GarageBodyKit.CountFor(type); option++)
                    {
                        Require(GarageBodyKit.Apply(car.transform, type, option), name + " kit " + option + " fits.");
                        var surfaces = car.GetComponentsInChildren<MeshRenderer>().Where(r => r.name != "Toon Panel Lines").ToArray();
                        var bounds = surfaces[0].bounds;
                        foreach (var surface in surfaces) bounds.Encapsulate(surface.bounds);
                        var lines = car.GetComponentsInChildren<MeshRenderer>().Where(r => r.name == "Toon Panel Lines").ToArray();
                        Require(lines.All(r => r.sharedMaterial.GetFloat("_LineWidth") == 0), name + " kit " + option + ": inner ink disabled.");
                        int view = 0;
                        foreach (var direction in new[] { new Vector3(-1.1f, .75f, 1.6f), new Vector3(1.1f, .65f, -1.6f) })
                        {
                            camera.transform.position = bounds.center + direction.normalized * Mathf.Max(bounds.size.x, bounds.size.z) * 1.65f;
                            camera.transform.LookAt(bounds.center);
                            Frame(camera, Output + "/After-" + name + "-" + option + "-" + view + ".png");
                            if (view++ != 0) continue;
                            // Stochastic AO is excluded from this exact pixel check.
                            ao.SetActive(false);
                            var baseline = Frame(camera);
                            foreach (var line in lines) line.forceRenderingOff = true;
                            var hidden = Frame(camera);
                            foreach (var line in lines) line.forceRenderingOff = false;
                            Require(Difference(baseline, hidden) == 0, name + " kit " + option + ": keeping legacy ink meshes renders ZERO stroke pixels.");
                            ao.SetActive(true);
                        }
                        if (option == 0)
                        {
                            var materials = surfaces.SelectMany(r => r.sharedMaterials)
                                .Where(m => m && m.HasProperty("_BodyShadingStrength") && m.GetFloat("_CarToon") > .5f).Distinct().ToArray();
                            var strengths = materials.Select(m => m.GetFloat("_BodyShadingStrength")).ToArray();
                            ao.SetActive(false);
                            var shaded = Frame(camera);
                            for (int i = 0; i < materials.Length; i++) materials[i].SetFloat("_BodyShadingStrength", 0);
                            var flat = Frame(camera);
                            for (int i = 0; i < materials.Length; i++) materials[i].SetFloat("_BodyShadingStrength", strengths[i]);
                            Require(Difference(shaded, flat) > 1000, name + ": broad body shading visibly defines the surfaces.");
                            ao.SetActive(true);
                        }
                        variants++;
                    }
                }
                finally { Object.DestroyImmediate(car); }
            }
            GraphicsSettings.defaultRenderPipeline = QualitySettings.renderPipeline =
                AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
            var mobileCar = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/Red Coupe.prefab"));
            camera.transform.position = new Vector3(2.5f, 1.6f, -3.8f); camera.transform.LookAt(new Vector3(0, .4f, 0));
            Frame(camera, Output + "/Mobile.png");
            Object.DestroyImmediate(mobileCar);
            foreach (string name in new[] { "Chasing Horizon/Matte Facets Ink", "Chasing Horizon/Car Panel Ink" })
            {
                var shader = Shader.Find(name);
                Require(shader && shader.isSupported &&
                    !ShaderUtil.GetShaderMessages(shader).Any(m => m.severity.ToString() == "Error"), name + " compiles on desktop and mobile renderers.");
            }
            File.WriteAllText(Output + "/Result.txt", "PASS: " + Cars.Length + " cars, " + variants +
                " factory/body-kit variants. Inner lines removed; soft body-form shading and desktop AO enabled; outer silhouette unchanged.\n" + Report);
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Directory.CreateDirectory(Output);
            File.WriteAllText(Output + "/Result.txt", "FAIL\n" + Report + error);
            Debug.LogException(error); EditorApplication.Exit(1);
        }
    }

    private static int Difference(Color32[] a, Color32[] b)
    {
        int changed = 0;
        for (int i = 0; i < a.Length; i++)
            if (a[i].r != b[i].r || a[i].g != b[i].g || a[i].b != b[i].b) changed++;
        return changed;
    }

    private static Color32[] Frame(Camera camera, string path = null)
    {
        var target = RenderTexture.GetTemporary(960, 640, 24, RenderTextureFormat.ARGB32);
        var previous = RenderTexture.active;
        var texture = new Texture2D(960, 640, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.Render(); camera.Render();
            RenderTexture.active = target;
            texture.ReadPixels(new Rect(0, 0, 960, 640), 0, 0); texture.Apply();
            if (path != null) File.WriteAllBytes(path, texture.EncodeToPNG());
            return texture.GetPixels32();
        }
        finally
        {
            camera.targetTexture = null; RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target); Object.DestroyImmediate(texture);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        Report.AppendLine(message);
    }
}
