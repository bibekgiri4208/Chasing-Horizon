// Isolated graphical batch project only. Never install this in the live Editor.
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class UnityTireSurfacePreview
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static void Set(object target, string field, object value)
        => target.GetType().GetField(field, Private | BindingFlags.Public).SetValue(target, value);
    private static T Get<T>(object target, string field)
        => (T)target.GetType().GetField(field, Private | BindingFlags.Public).GetValue(target);
    private static object Call(object target, string method, params object[] args)
        => target.GetType().GetMethod(method, Private).Invoke(target, args);

    public static void Capture()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use an isolated graphical batch project.");
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var pipeline = UniversalRenderPipelineAsset.Create();
            pipeline.supportsCameraDepthTexture = true;
            pipeline.msaaSampleCount = 4;
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            typeof(UniversalRenderPipelineAsset).Assembly
                .GetType("UnityEngine.Rendering.Universal.UniversalRenderPipelineGlobalSettings")
                .GetMethod("Ensure", BindingFlags.NonPublic | BindingFlags.Static)
                .Invoke(null, new object[] { true });
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.73f, .77f, .82f);
            RenderSettings.fog = false;
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.25f;
            sun.transform.rotation = Quaternion.Euler(45, -32, 0);
            RenderSettings.sun = sun;
            var ground = new GameObject("Grass preview ground");
            var collider = ground.AddComponent<BoxCollider>();
            collider.size = new Vector3(120, .5f, 120);
            collider.center = Vector3.down * .25f;
            ground.AddComponent<TireEffectSurface>().surface = TireEffectSurface.Kind.Grass;
            var geometry = new AlpineMesh();
            geometry.Quad(new Vector3(-60, 0, -60), new Vector3(-60, 0, 60),
                new Vector3(60, 0, 60), new Vector3(60, 0, -60), new Color(.56f, .64f, .31f));
            var meadow = AssetDatabase.LoadAssetAtPath<Material>("Assets/Alpine/Alpine Meadow.mat");
            if (!meadow)
            {
                meadow = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                meadow.color = new Color(.46f, .54f, .24f);
            }
            geometry.Bake("Meadow", ground.transform, meadow);

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/Red Coupe.prefab");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            model.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0, -28, 0));
            var car = model.GetComponent<ArcadeCarController>();
            Call(car, "Awake");
            var smoke = model.GetComponent<TireSmoke>();
            Call(smoke, "Awake");
            var body = model.GetComponent<Rigidbody>();
            body.useGravity = false;
            Array wheels = Get<Array>(car, "wheels");
            object rear = wheels.GetValue(2);
            Transform visual = Get<Transform>(rear, "visual");
            float height = Get<float>(rear, "radius")
                - (visual.position + visual.rotation * Get<Vector3>(rear, "centerOffset")).y + .008f;
            var camera = new GameObject("Preview Camera").AddComponent<Camera>();
            camera.nearClipPlane = .08f;
            camera.farClipPlane = 140f;
            camera.fieldOfView = 60f;
            camera.backgroundColor = new Color(.64f, .76f, .84f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.GetUniversalAdditionalCameraData().requiresDepthTexture = true;
            UnityEngine.Random.InitState(1701);
            const float dt = 1f / 60f;
            for (int step = 0; step < 96; step++)
            {
                model.transform.position = new Vector3(0, height, (step - 95) * dt * 11f);
                body.linearVelocity = Vector3.forward * 11f;
                Physics.SyncTransforms();
                for (int index = 2; index < 4; index++)
                {
                    object wheel = wheels.GetValue(index);
                    Transform tire = Get<Transform>(wheel, "visual");
                    Vector3 centre = tire.position + tire.rotation * Get<Vector3>(wheel, "centerOffset");
                    if (!collider.Raycast(new Ray(centre + Vector3.up, Vector3.down), out var hit, 4f))
                        throw new Exception("Preview tire missed the meadow.");
                    Set(wheel, "hit", hit);
                    Set(wheel, "grounded", true);
                    Set(wheel, "suspensionForce", 1800f);
                }
                Call(smoke, "UpdateSmoke", dt);
                foreach (string name in new[] { "dust", "grass" })
                {
                    var particles = Get<ParticleSystem>(smoke, name);
                    if (particles) particles.Simulate(dt, false, false, false);
                }
            }
            string label = Environment.GetEnvironmentVariable("TIRE_PREVIEW_LABEL") ?? "Current";
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../ParticlePreviews", label));
            Directory.CreateDirectory(folder);
            void Shot(string name, Vector3 position, Vector3 target)
            {
                camera.transform.position = position;
                camera.transform.LookAt(target);
                var texture = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
                camera.targetTexture = texture;
                camera.Render(); camera.Render();
                RenderTexture.active = texture;
                var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG());
                RenderTexture.active = null;
                camera.targetTexture = null;
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(texture);
            }
            Shot("Chase", new Vector3(0, 1.8f, -5.6f), new Vector3(-.1f, .35f, 1));
            Shot("Rear quarter", new Vector3(4.7f, 2.1f, -6f), new Vector3(0, .35f, -2.1f));
            // Same camera/scene with particles hidden: makes visibility changes
            // inspectable instead of treating an emission count as visual proof.
            foreach (var particles in Get<GameObject>(smoke, "smokeObject").GetComponentsInChildren<ParticleSystemRenderer>())
                particles.enabled = false;
            Shot("Rear quarter without particles", new Vector3(4.7f, 2.1f, -6f), new Vector3(0, .35f, -2.1f));
            var dust = Get<ParticleSystem>(smoke, "dust");
            var samples = new ParticleSystem.Particle[dust.main.maxParticles];
            int count = dust.GetParticles(samples);
            float oldest = 0f;
            for (int i = 0; i < count; i++)
                oldest = Mathf.Max(oldest, samples[i].startLifetime - samples[i].remainingLifetime);
            if (oldest < .2f) throw new Exception("Preview particles did not age; do not use these renders.");
            File.WriteAllText(Path.Combine(folder, "Result.txt"),
                $"Rendered car-scale grass-drift previews. Dust count: {count}, oldest age: {oldest:F2}s.\n");
            EditorApplication.Exit(0);
        }
        catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
    }
}
