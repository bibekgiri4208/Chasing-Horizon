// Run in the isolated project with a graphics device, never the user's editor.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class AlpineAtmosphereValidation
{
    public static void Capture()
    {
        try
        {
            EditorSceneManager.OpenScene(AlpineEndlessBuilder.ScenePath);
            var course = UnityEngine.Object.FindAnyObjectByType<AlpineEndlessRoad>();
            var air = course.GetComponent<AlpineAtmosphere>();
            if (!air || RenderSettings.fog) throw new Exception("Expected custom air with Unity fog disabled.");
            foreach (string renderer in new[] { "PC_Renderer", "Mobile_Renderer" })
                if (!AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/" + renderer + ".asset")
                    .rendererFeatures.OfType<AlpineAtmosphereFeature>().Any(f => f.isActive))
                    throw new Exception("Missing atmosphere feature: " + renderer);
            Camera camera = Camera.main;
            if (AlpineAtmosphere.ForCamera(camera) != air) throw new Exception("Scene atmosphere was not selected.");
            var unrelated = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            var other = new GameObject("Unrelated camera").AddComponent<Camera>();
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(other.gameObject, unrelated);
            if (AlpineAtmosphere.ForCamera(other)) throw new Exception("Atmosphere leaked into another scene.");
            EditorSceneManager.CloseScene(unrelated, true);
            UnityEngine.SceneManagement.SceneManager.SetActiveScene(camera.gameObject.scene);
            camera.GetComponent<RacingChaseCamera>().enabled = false;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            Directory.CreateDirectory("AtmosphereCaptures");
            var path = new AlpineRoadPath(course.seed);
            path.EnsureAhead(300);
            foreach (float distance in new[] { 7f, 82f, 240f })
            {
                var sample = path.Samples.First(s => s.distance >= distance);
                Vector3 position = sample.position - sample.forward * 5 + Vector3.up * 2.4f;
                camera.transform.SetPositionAndRotation(position,
                    Quaternion.LookRotation(sample.forward + Vector3.down * .06f));
                air.enabled = false;
                RenderSettings.fog = true;
                var before = Frame(camera, "AtmosphereCaptures/" + distance + "-before.png");
                air.enabled = true;
                RenderSettings.fog = false;
                var after = Frame(camera, "AtmosphereCaptures/" + distance + "-after.png");
                double difference = before.Zip(after, (a, b) => (Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b)) / 3.0).Average();
                if (difference < .2) throw new Exception("Fog pass produced no visible change at " + distance);
                if (distance == 7)
                {
                    double foreground = before.Take(1280 * 160).Zip(after,
                        (a, b) => (Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b)) / 3.0).Average();
                    if (foreground > 3) throw new Exception("Fog washed out the clear foreground: " + foreground);
                }
                Debug.Log("Atmosphere image difference at " + distance + "m: " + difference.ToString("F2") + "/255");
            }
            // Rebase invariance of the exact periodic coordinates sent to the shader.
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var ox = typeof(AlpineEndlessRoad).GetField("originX", flags);
            var oz = typeof(AlpineEndlessRoad).GetField("originZ", flags);
            Vector3 p = new Vector3(23, 5, 1670);
            Vector3 old = (p + air.NoiseOrigin) / air.noiseRepeatDistance;
            ox.SetValue(course, 128.0); oz.SetValue(course, 1664.0);
            Vector3 shifted = (p - new Vector3(128, 0, 1664) + air.NoiseOrigin) / air.noiseRepeatDistance;
            if ((old - shifted).sqrMagnitude > .000001f) throw new Exception("Fog moved during an origin shift.");
            ox.SetValue(course, 0.0); oz.SetValue(course, 0.0);

            var shader = Shader.Find("Hidden/Chasing Horizon/Alpine Atmosphere");
            var errors = ShaderUtil.GetShaderMessages(shader).Where(m => m.severity.ToString() == "Error").ToArray();
            if (!shader.isSupported || errors.Length > 0)
                throw new Exception("Atmosphere shader failed: " + string.Join("; ", errors.Select(m => m.message)));
            File.WriteAllText("AtmosphereResult.txt", "PASS: shader compiled; PC/mobile features; three before/after offscreen captures; floating-origin noise continuity; Unity fog disabled.");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            File.WriteAllText("AtmosphereResult.txt", "FAIL: " + error);
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    private static Color32[] Frame(Camera camera, string path)
    {
        var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        var previous = RenderTexture.active;
        try
        {
            camera.targetTexture = target;
            camera.Render(); // Warm shader variants, pipeline resources and shadows.
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
            return image.GetPixels32();
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(image);
            target.Release(); UnityEngine.Object.DestroyImmediate(target);
        }
    }
}
