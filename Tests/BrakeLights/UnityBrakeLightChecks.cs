#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Batch-only integration/visual checks. Copy into an isolated validation project's
// Assets/Editor alongside the game's assets; never exit the user's open editor.
public static class UnityBrakeLightChecks
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static IEnumerator frames;
    private static T Get<T>(object obj, string field) => (T)obj.GetType().GetField(field, Flags).GetValue(obj);
    private static void Set(object obj, string field, object value) => obj.GetType().GetField(field, Flags).SetValue(obj, value);
    private static void Call(object obj, string method, params object[] args) => obj.GetType().GetMethod(method, Flags).Invoke(obj, args);
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        Debug.Log("PASS: " + message);
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use an isolated batch-mode validation project.");
        frames = Validate();
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        try
        {
            EditorApplication.QueuePlayerLoopUpdate();
            if (frames.MoveNext()) return;
            EditorApplication.update -= Tick;
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(1);
        }
    }

    private static void Advance(CarBrakeLights lights, float duration, float dt = 1f / 60f)
    {
        while (duration > 0.00001f)
        {
            float step = Mathf.Min(duration, dt);
            Call(lights, "UpdateLights", step);
            duration -= step;
        }
    }

    private static void Pedal(ArcadeCarController car, float pedal, Vector3 velocity, bool handbrake = false)
    {
        car.Body.linearVelocity = velocity;
        Set(car, "throttle", pedal);
        Set(car, "handbrake", handbrake);
        Call(car, "UpdatePowertrain", 1f / 60f, Vector3.up, Vector3.zero);
    }

    private static IEnumerator Validate()
    {
        Directory.CreateDirectory("UnityBrakeLightRenders");
        ShaderUtil.allowAsyncCompilation = false;
        Check(QualitySettings.activeColorSpace == ColorSpace.Linear, "Game's Linear color space is used");
        GraphicsSettings.defaultRenderPipeline = QualitySettings.renderPipeline =
            AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
        var volume = new GameObject("Track lighting").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Scenes/Track/Global Volume Profile.asset");
        Check(volume.sharedProfile != null, "Actual Track volume profile is used");
        volume.profile.TryGet<Bloom>(out Bloom bloom);
        bloom.intensity.value = 0f; // Prove lighting/source glow do not depend on bloom.
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.3f, 0.33f, 0.4f);
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 0.5f;
        sun.transform.rotation = Quaternion.Euler(45f, 145f, 0f);
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.SetColor("_BaseColor", new Color(0.25f, 0.25f, 0.25f));
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.transform.position = Vector3.down * 0.05f;
        ground.transform.localScale = new Vector3(100f, 0.1f, 100f);
        ground.GetComponent<Renderer>().sharedMaterial = material;
        var camera = new GameObject("Validation camera").AddComponent<Camera>();
        camera.fieldOfView = 45f;
        camera.nearClipPlane = 0.1f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.08f, 0.11f, 0.16f);
        camera.transform.position = new Vector3(2.3f, 1.25f, -3.8f);
        camera.transform.LookAt(new Vector3(0f, 0.4f, -0.8f));
        var chase = camera.gameObject.AddComponent<RacingChaseCamera>();
        Call(chase, "Awake");
        var target = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGBHalf);
        target.Create();
        foreach (string name in new[] { "Tofu86", "Drift car red" })
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/" + name + ".prefab");
            Check(prefab.GetComponentsInChildren<Light>(true).Length == 2, name + " has two actual Unity Lights BEFORE entering Play Mode");
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            root.transform.SetPositionAndRotation(Vector3.up * 0.22f, Quaternion.identity);
            var car = root.GetComponent<ArcadeCarController>();
            Call(car, "Awake");
            car.Body.useGravity = false;
            var controller = root.GetComponent<CarBrakeLights>();
            int childrenBefore = root.GetComponentsInChildren<Transform>(true).Length;
            Call(controller, "Awake");
            Call(controller, "OnEnable");
            Check(root.GetComponentsInChildren<Transform>(true).Length == childrenBefore, name + " uses authored fixtures, not runtime-created replacement objects");
            Light[] lights = Get<Light[]>(controller, "brakeLights");
            LensFlareComponentSRP[] glows = Get<LensFlareComponentSRP[]>(controller, "sourceGlows");
            foreach (Light light in lights)
                Check(light != null && light.type == LightType.Spot && light.shadows == LightShadows.Soft
                    && light.lightmapBakeType == LightmapBakeType.Realtime, name + " real-time Unity spotlights have shadows");
            foreach (LensFlareComponentSRP glow in glows)
                Check(glow != null && glow.lensFlareData != null && glow.useOcclusion, name + " uses Unity's occlusion-aware source glow");

            foreach (int fps in new[] { 30, 60, 144 })
            {
                Call(controller, "OnDisable");
                Call(controller, "OnEnable");
                Pedal(car, -1f, Vector3.forward * 12f);
                Advance(controller, 0.07f, 1f / fps);
                Check(Mathf.Abs(controller.Brightness - 0.5f) < 0.002f, name + " halfway ON fade is 50% at " + fps + " FPS");
                Check(Mathf.Abs(lights[0].intensity - 0.325f) < 0.003f && Mathf.Abs(glows[0].intensity - 0.175f) < 0.003f,
                    name + " actual light and source glow use the same smooth fade");
                Advance(controller, 0.07f, 1f / fps);
                Check(controller.Brightness > 0.999f, name + " reaches full intensity in 0.14s");
                Pedal(car, 0f, Vector3.forward * 12f);
                Advance(controller, 0.14f, 1f / fps);
                Check(Mathf.Abs(controller.Brightness - 0.5f) < 0.002f && lights[0].enabled,
                    name + " release fades instead of switching off at " + fps + " FPS");
                Advance(controller, 0.14f, 1f / fps);
                Check(!controller.IsLit && !lights[0].enabled && !glows[0].enabled, name + " reaches OFF in 0.28s");
            }

            var paint = new Material(material);
            paint.SetColor("_BaseColor", name == "Tofu86" ? new Color(0.8f, 0.82f, 0.8f) : new Color(0.5f, 0.02f, 0.01f));
            var rubber = new Material(material);
            rubber.SetColor("_BaseColor", new Color(0.025f, 0.025f, 0.025f));
            MeshRenderer lenses = Get<MeshRenderer>(controller, "lenses");
            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (renderer == lenses) continue;
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++) materials[i] = renderer.name == "Car body" ? paint : rubber;
                renderer.sharedMaterials = materials;
            }
            Capture(camera, target, name + "-off");
            Pedal(car, -1f, Vector3.forward * 12f);
            Advance(controller, 0.07f);
            for (int i = 0; i < 8; i++) { Render(camera, target); yield return null; }
            Capture(camera, target, name + "-half-on");
            Advance(controller, 0.07f);
            for (int i = 0; i < 8; i++) { Render(camera, target); yield return null; }
            Color[] withSourceGlow = Capture(camera, target, name + "-on-no-bloom");
            Check(!LensFlareCommonSRP.Instance.IsEmpty(), name + " Unity source glows are registered with the render pipeline");
            foreach (LensFlareComponentSRP glow in glows) glow.enabled = false;
            Color[] withoutSourceGlow = Capture(camera, target, name + "-source-glow-disabled");
            int glowPixels = 0;
            float peakGlow = 0f;
            for (int p = 0; p < withSourceGlow.Length; p++)
            {
                float red = withSourceGlow[p].r - withoutSourceGlow[p].r;
                peakGlow = Mathf.Max(peakGlow, red);
                if (red > 0.003f) glowPixels++;
            }
            Check(glowPixels > 8, name + " Unity source glow renders without bloom (" + glowPixels + " pixels; peak=" + peakGlow + ")");
            Call(controller, "UpdateLights", 0.001f);
            Pedal(car, 0f, Vector3.forward * 12f);
            Advance(controller, 0.14f);
            Capture(camera, target, name + "-half-release");
            Advance(controller, 0.14f);
            Capture(camera, target, name + "-released");

            // Isolate actual surface illumination: no lens emission, no flares,
            // no bloom. Pixel differences can ONLY come from Unity's Lights.
            Pedal(car, -1f, Vector3.forward * 12f);
            Advance(controller, 0.14f);
            float emission = Get<float>(controller, "brakeEmission");
            Set(controller, "brakeEmission", 0f);
            Call(controller, "UpdateLights", 0.001f);
            foreach (LensFlareComponentSRP glow in glows) glow.enabled = false;
            Color[] physicalOn = Capture(camera, target, name + "-unity-lights-only");
            foreach (Light light in lights) light.enabled = false;
            Color[] physicalOff = Capture(camera, target, name + "-unity-lights-disabled");
            float illumination = GroundRedGain(camera, target, physicalOff, physicalOn);
            Check(illumination > 0.003f, name + " Unity Lights actually illuminate the road with bloom/emission/flares disabled (" + illumination + ")");
            Set(controller, "brakeEmission", emission);
            Call(controller, "UpdateLights", 0.001f);

            Pedal(car, -1f, Vector3.back * 5f);
            Advance(controller, 0.3f);
            Check(!controller.IsLit, name + " powered reverse leaves brake lights off");
            Pedal(car, 0f, Vector3.zero, true);
            Advance(controller, 0.14f);
            Check(controller.IsLit, name + " handbrake activates actual lights");
            car.ResetCar();
            Call(controller, "UpdateLights", 1f / 60f);
            Check(!controller.IsLit && !lights[0].enabled, name + " reset clears lighting immediately");
            Call(controller, "OnDisable");
            UnityEngine.Object.DestroyImmediate(root);
            UnityEngine.Object.DestroyImmediate(paint);
            UnityEngine.Object.DestroyImmediate(rubber);
            yield return null;
        }
        Debug.Log("UNITY_LIGHT_AND_FADE_CHECKS_PASSED");
    }

    private static float GroundRedGain(Camera camera, RenderTexture target, Color[] off, Color[] on)
    {
        float gain = 0f;
        int count = 0;
        for (float z = -2.65f; z <= -1.65f; z += 0.05f)
        for (float x = -0.8f; x <= 0.8f; x += 0.05f)
        {
            Vector3 uv = camera.WorldToViewportPoint(new Vector3(x, 0.002f, z));
            int px = Mathf.FloorToInt(uv.x * target.width), py = Mathf.FloorToInt(uv.y * target.height);
            if (uv.z <= 0f || px < 0 || py < 0 || px >= target.width || py >= target.height) continue;
            int index = py * target.width + px;
            gain += Mathf.Max(0f, on[index].r - off[index].r);
            count++;
        }
        return gain / Mathf.Max(1, count);
    }

    private static void Render(Camera camera, RenderTexture target)
    {
        RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
    }

    private static Color[] Capture(Camera camera, RenderTexture target, string name)
    {
        Render(camera, target);
        RenderTexture.active = target;
        var hdr = new Texture2D(target.width, target.height, TextureFormat.RGBAHalf, false, true);
        hdr.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
        hdr.Apply();
        Color[] pixels = hdr.GetPixels();
        for (int i = 0; i < pixels.Length; i++)
        {
            Color color = pixels[i].gamma;
            pixels[i] = new Color(Mathf.Clamp01(color.r), Mathf.Clamp01(color.g), Mathf.Clamp01(color.b), 1f);
        }
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false, true);
        image.SetPixels(pixels);
        image.Apply();
        File.WriteAllBytes("UnityBrakeLightRenders/" + name + ".png", image.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(image);
        UnityEngine.Object.DestroyImmediate(hdr);
        RenderTexture.active = null;
        return pixels;
    }
}
#endif
