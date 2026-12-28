// Disposable player only. Copy to Assets, run SettingsPlayerBenchmark.Build
// in batch mode, then run the resulting player twice with -screen-fullscreen 0
// -screen-width 1280 -screen-height 720 and --settings-test / --settings-restart.
using System;
using System.Collections;
using System.Linq;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class SettingsPlayerBenchmark : MonoBehaviour
{
    private double deadline;
    private static bool Restart => Environment.GetCommandLineArgs().Contains("--settings-restart");
    private static bool AudioMatches => Environment.GetCommandLineArgs().Contains("-noaudio")
        ? Mathf.Approximately(MenuSettings.Volume, .37f)
        : Mathf.Approximately(AudioListener.volume, .37f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (!Restart && !Environment.GetCommandLineArgs().Contains("--settings-test")) return;
        if (Application.isBatchMode) AudioListener.pause = true;
        var runner = new GameObject("Settings validation");
        DontDestroyOnLoad(runner);
        runner.AddComponent<SettingsPlayerBenchmark>().deadline = Time.realtimeSinceStartupAsDouble + 180;
        Application.runInBackground = true;
    }

    private void Update()
    {
        if (Time.realtimeSinceStartupAsDouble > deadline) Application.Quit(2);
    }

    private static void Check(bool success, string message)
    {
        Debug.Log($"SETTINGS {success}: {message}");
        if (!success) { Application.Quit(1); throw new InvalidOperationException(message); }
    }

    private IEnumerator Start()
    {
        yield return null;
        if (Restart)
        {
            Check(AudioMatches && MenuSettings.Value(MenuSettings.Option.Overall) == "Custom" &&
                ((UniversalRenderPipelineAsset)QualitySettings.renderPipeline).renderScale == .75f &&
                QualitySettings.vSyncCount == 0 && Application.targetFrameRate == -1 && QualitySettings.globalTextureMipmapLimit == 2,
                "Restarted with saved 75% scale, Low textures, uncapped and SFX 37%");
            MenuSettings.Step(MenuSettings.Option.Scale, -1);
            Check(MenuSettings.Value(MenuSettings.Option.Overall) == "Low", "Restored Low before benchmarking");
            yield return SceneManager.LoadSceneAsync("Alpine Endless");
            var road = FindAnyObjectByType<AlpineEndlessRoad>();
            while (!road.StartupReady) yield return null;
            Check(SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null, "Rendering device active");
            // Alpine Endless has fixed weather. Use its authored daylight for all samples.
            yield return new WaitForSeconds(4);
            yield return Sample("Low");
            MenuSettings.Step(MenuSettings.Option.Overall, -1);
            yield return new WaitForSeconds(4);
            yield return Sample("Ultra");
            for (int i = 0; i < 6; i++) MenuSettings.Step(MenuSettings.Option.Scale, -1);
            Check(((UniversalRenderPipelineAsset)QualitySettings.renderPipeline).renderScale == 1f,
                "Ultra with only render scale changed to 100%");
            yield return new WaitForSeconds(4);
            yield return Sample("Custom");
            MenuSettings.Step(MenuSettings.Option.Overall, 1);
            Application.Quit();
            yield break;
        }
        var menu = FindAnyObjectByType<MainMenuController>();
        menu.OpenSettings();
        Button Button(string title) => menu.settingsPanel.GetComponentsInChildren<Button>().Single(b => b.name == title);
        if (!Application.isBatchMode) yield return DisplayTest(Button);
        Button("Audio").onClick.Invoke();
        menu.settingsPanel.GetComponentInChildren<Slider>().value = .37f;
        Check(AudioMatches, "SFX 37%");
        if (MenuSettings.Sync) MenuSettings.Step(MenuSettings.Option.Sync, 1);
        for (int i = 0; i < 9 && Application.targetFrameRate != -1; i++) MenuSettings.Step(MenuSettings.Option.Limit, 1);
        for (int i = 0; i < 4 && MenuSettings.Value(MenuSettings.Option.Overall) != "Low"; i++)
            MenuSettings.Step(MenuSettings.Option.Overall, 1);
        Button("Graphics").onClick.Invoke();
        Button("Render Scale").onClick.Invoke();
        Check(MenuSettings.Value(MenuSettings.Option.Scale) == "75%", "Custom render scale before closing");
        menu.Back();
        yield return null;
        Application.Quit();
    }

    private static IEnumerator DisplayTest(Func<string, Button> button)
    {
        var before = MenuSettings.DisplayMode.Current;
        Debug.Log($"SETTINGS initial: {before.mode} {before.size}");
        button("Display Mode").onClick.Invoke();
        yield return new WaitForSecondsRealtime(1);
        Check(Screen.fullScreenMode != before.mode, "Display mode changed to " + Screen.fullScreenMode);
        button("Revert").onClick.Invoke();
        yield return new WaitForSecondsRealtime(1);
        Check(Screen.fullScreenMode == before.mode, "Mode restored");
        button("Resolution").onClick.Invoke();
        yield return new WaitForSecondsRealtime(1);
        Check(MenuSettings.DisplayMode.Current.size != before.size, "Resolution changed to " + MenuSettings.DisplayMode.Current.size);
        yield return new WaitForSecondsRealtime(15);
        Check(MenuSettings.DisplayMode.Current.size == before.size, "Timed rollback");
    }

    private IEnumerator Sample(string preset)
    {
        var asset = (UniversalRenderPipelineAsset)QualitySettings.renderPipeline;
        Check(MenuSettings.Value(MenuSettings.Option.Overall) == preset && QualitySettings.vSyncCount == 0 &&
            Application.targetFrameRate == -1, $"{preset}, {Screen.width}x{Screen.height}, {SystemInfo.graphicsDeviceName}, " +
            $"scale {asset.renderScale}, shadow {asset.mainLightShadowmapResolution}/{asset.shadowCascadeCount}/{asset.shadowDistance}");
        // A batch player advances simulation but doesn't present any frames.
        // Render the driving camera explicitly, matching the pipeline's MSAA.
        var camera = Camera.main;
        RenderTexture output = null;
        if (Application.isBatchMode)
        {
            output = new RenderTexture(Screen.width, Screen.height, 24, RenderTextureFormat.ARGB32)
                { antiAliasing = asset.msaaSampleCount };
            camera.targetTexture = output;
        }
        using var draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
        using var triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
        using var textures = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Texture Memory");
        using var shadows = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count");
        var systems = FindObjectsByType<ParticleSystem>();
        var timing = new FrameTiming[1];
        const int frames = 240;
        double gpu = 0, cpu = 0, elapsed = 0;
        long particles = 0, calls = 0, tris = 0, bytes = 0, casters = 0;
        int gpuFrames = 0, cpuFrames = 0;
        for (int n = -60; n < frames; n++)
        {
            FrameTimingManager.CaptureFrameTimings();
            if (output) camera.Render();
            yield return null;
            if (n < 0) continue;
            if (FrameTimingManager.GetLatestTimings(1, timing) > 0)
            {
                if (timing[0].gpuFrameTime > 0) { gpu += timing[0].gpuFrameTime; gpuFrames++; }
                if (timing[0].cpuFrameTime > 0) { cpu += timing[0].cpuFrameTime; cpuFrames++; }
            }
            elapsed += Time.unscaledDeltaTime;
            foreach (var system in systems) if (system) particles += system.particleCount;
            if (draws.Valid) calls += draws.LastValue;
            if (triangles.Valid) tris += triangles.LastValue;
            if (textures.Valid) bytes += textures.LastValue;
            if (shadows.Valid) casters += shadows.LastValue;
        }
        if (output)
        {
            var previous = RenderTexture.active;
            var resolved = RenderTexture.GetTemporary(output.width, output.height, 0);
            Graphics.Blit(output, resolved);
            RenderTexture.active = resolved;
            var image = new Texture2D(output.width, output.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, output.width, output.height), 0, 0);
            image.Apply();
            System.IO.File.WriteAllBytes($"alpine-{preset}.png", image.EncodeToPNG());
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(resolved);
            camera.targetTexture = null;
            Destroy(image);
            Destroy(output);
        }
        Debug.Log($"SETTINGS SAMPLE {preset}: {frames / elapsed:F1} FPS; CPU {cpu / cpuFrames:F2} ms; GPU {gpu / gpuFrames:F2} ms; " +
            $"particles {particles / frames}; draws {calls / frames}; triangles {tris / frames}; casters {casters / frames}; " +
            $"textures {bytes / frames / 1048576f:F2} MiB (zero/NaN = counter unavailable).");
    }

#if UNITY_EDITOR
    public static void Build()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch copy");
        UnityEditor.PlayerSettings.companyName = "Chasing Horizon Settings Benchmark";
        UnityEditor.PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, UnityEditor.ScriptingImplementation.Mono2x);
        UnityEditor.PlayerSettings.enableFrameTimingStats = true;
        var result = UnityEditor.BuildPipeline.BuildPlayer(new UnityEditor.BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Main menu.unity", "Assets/Scenes/Alpine Endless.unity" },
            locationPathName = "SettingsPlayer/Settings.exe",
            options = UnityEditor.BuildOptions.Development | (Environment.GetCommandLineArgs().Contains("--scripts-only")
                ? UnityEditor.BuildOptions.BuildScriptsOnly : UnityEditor.BuildOptions.None),
            target = UnityEditor.BuildTarget.StandaloneWindows64
        });
        UnityEditor.EditorApplication.Exit(result.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }
#endif
}
