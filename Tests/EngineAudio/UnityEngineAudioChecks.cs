// Copy to Assets/Editor in an isolated Unity validation project, not the live project.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class UnityEngineAudioChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly StringBuilder Report = new StringBuilder();
    private static readonly string[] Names = { "BmwM3", "Skyline", "LancerEvo", "Peugeot", "Syclone", "Tofu86", "RedCoupe", "Roadster" };
    private static void Set(object target, string name, object value)
        => target.GetType().GetField(name, Private).SetValue(target, value);
    private static T Get<T>(object target, string name)
        => (T)target.GetType().GetField(name, Private).GetValue(target);
    private static void Property(object target, string name, object value)
        => Set(target, "<" + name + ">k__BackingField", value);
    private static void Call(object target, string name, params object[] args)
        => target.GetType().GetMethod(name, Private).Invoke(target, args);
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        Report.AppendLine("PASS " + message);
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use an isolated batch project.");
        int exit = 0;
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (string name in Names) Profile(name);
            LoopSeam();
            Legacy();
            Check(Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length == 0,
                "All owned emitters released after destruction");
        }
        catch (Exception error) { Report.AppendLine("FAIL " + error); Debug.LogException(error); exit = 1; }
        finally { Time.timeScale = 1; File.WriteAllText("EngineAudioResult.txt", Report.ToString()); }
        EditorApplication.Exit(exit);
    }

    private static void Profile(string name)
    {
        var profile = AssetDatabase.LoadAssetAtPath<EngineAudioProfile>("Assets/Audio/VehicleEngines/" + name + ".asset");
        Check(profile != null, name + " profile imported");
        foreach (var clip in new[] { profile.low, profile.mid, profile.high, profile.idle,
            profile.coastLow, profile.coastMid, profile.coastHigh })
        {
            Check(clip != null && clip.channels == 1 && clip.frequency == 44100, name + " clip imported as mono PCM");
            var data = new float[clip.samples];
            Check(clip.GetData(data, 0) && data.Length > 4000, name + " clip decompressed/readable");
        }
        var go = new GameObject(name);
        try
        {
            // Edit-mode test: inject read-only controller telemetry. No controller
            // Awake/FixedUpdate, OS input, physics ticks or live scene manipulation.
            var car = go.AddComponent<ArcadeCarController>();
            var powertrain = new ArcadePowertrain(new ArcadePowertrain.Settings());
            Set(car, "powertrain", powertrain);
            Set(car, "body", go.GetComponent<Rigidbody>());
            var audio = go.AddComponent<CarEngineAudio>();
            Set(audio, "engineProfile", profile);
            Call(audio, "Awake");
            Call(audio, "StartEngine");
            Check(Get<bool>(audio, "profiled"), name + " profile applied");
            Check(Get<AudioSource>(audio, "tailpipeSource") == null, name + " old four-cylinder overlay removed");
            var voices = Get<List<AudioSource>>(audio, "sources");
            var engines = Get<AudioSource[]>(audio, "engine");
            var coasts = Get<AudioSource[]>(audio, "coast");
            var idle = Get<AudioSource>(audio, "idleSource");
            var spool = Get<AudioSource>(audio, "spoolSource");
            Check(Mathf.Abs(engines[0].pitch * profile.recordingRpm.x
                - idle.pitch * profile.idleRpm) < .1f, name + " scheduled sources start pitch-calibrated");
            var recordings = new[] { profile.low, profile.mid, profile.high, profile.coastLow,
                profile.coastMid, profile.coastHigh, profile.idle };
            var playback = new[] { engines[0].clip, engines[1].clip, engines[2].clip,
                coasts[0].clip, coasts[1].clip, coasts[2].clip, idle.clip };
            for (int i = 0; i < recordings.Length; i++)
            {
                Check(playback[i].samples == recordings[i].samples
                    && playback[i].frequency == recordings[i].frequency,
                    name + " seam repair preserves recording length/pitch " + i);
                var original = new float[recordings[i].samples];
                var repaired = new float[playback[i].samples];
                recordings[i].GetData(original, 0);
                playback[i].GetData(repaired, 0);
                int edge = Mathf.CeilToInt(recordings[i].frequency * .003f);
                bool untouched = true;
                for (int j = edge; j < original.Length - edge; j++)
                    if (original[j] != repaired[j]) { untouched = false; break; }
                Check(untouched, name + " recording body unchanged outside seam " + i);
            }
            // Idle, stationary free rev, progressive launch, gear drop, coast.
            Sample(car, powertrain, 1800, 0, 0, false);
            Tick(audio, 100);
            Check(idle.volume > .1f && engines[0].volume < .001f, name + " settled idle has no driving-bank leak");
            Check(audio.Boost < .001f && Get<int>(audio, "popSequence") == 0, name + " no idle boost/pops");
            Sample(car, powertrain, 6100, 1, 0, true);
            Tick(audio, 100);
            Check(audio.Boost < .001f && Get<int>(audio, "popSequence") == 0, name + " no stationary free-rev boost/pops");
            Check(!Get<bool>(audio, "releaseArmed"), name + " free rev cannot arm lift events");
            Call(audio, "ResetSoundState");
            for (int i = 0; i <= 150; i++)
            {
                float rpm = Mathf.Lerp(1800, 6200, i / 150f);
                Sample(car, powertrain, rpm, 1, Mathf.Lerp(0, 65, i/150f), false);
                string before = JsonUtility.ToJson(powertrain);
                float readRpm = powertrain.Rpm, readLoad = powertrain.Load;
                Vector3 velocity = car.Body.linearVelocity;
                Call(audio, "UpdateSound", .02f);
                Check(voices.TrueForAll(s => !float.IsNaN(s.volume) && s.volume >= 0 && s.volume <= 1
                    && s.pitch >= .15f && s.pitch <= 3), name + " finite sweep mix at " + (int)rpm);
                if (i > 20)
                    Check(Mathf.Abs(engines[0].pitch * profile.recordingRpm.x
                        - coasts[2].pitch * profile.recordingRpm.z) < .1f, name + " all bands share RPM");
                Check(readRpm == powertrain.Rpm && readLoad == powertrain.Load && before == JsonUtility.ToJson(powertrain)
                    && velocity == car.Body.linearVelocity, name + " audio does not write drivetrain/velocity");
            }
            Check(profile.turbocharged ? audio.Boost > .5f : audio.Boost < .001f, name + " correct induction type");
            if (spool != null)
            {
                Check(spool.volume > .0001f, name + " accelerating engine has a quiet spool accent");
                Sample(car, powertrain, 6200, 1, 65, false);
                Tick(audio, 250);
                Check(audio.Boost > .9f && spool.volume < .00001f,
                    name + " held boost/RPM does not drone a looping compressor");
                Sample(car, powertrain, 6200, 0, 65, false);
                Tick(audio, 100);
                Check(spool.volume < .00001f, name + " lift silences spool");
                Sample(car, powertrain, 6200, 1, 65, false);
                Tick(audio, 10);
                Check(spool.volume > .0001f, name + " pressure rebuild rearms spool");
                // Reset before the existing shift/lift scenarios.
                Call(audio, "ResetSoundState");
                Tick(audio, 100);
            }
            float[] weights = Get<float[]>(audio, "bandWeights");
            Check(Mathf.Abs(weights[0]*weights[0] + weights[1]*weights[1]
                + weights[2]*weights[2] - 1f) < .0001f,
                name + " recorded RPM bands retain equal-power blending");
            float pitchBefore = engines[2].pitch;
            Sample(car, powertrain, 4200, 1, 65, false);
            Call(audio, "UpdateSound", .02f);
            Check(engines[2].pitch < pitchBefore && engines[2].pitch > 4200f/6000f,
                name + " RPM drop follows controller smoothly");
            Sample(car, powertrain, 5600, 1, 60, false);
            Tick(audio, 100);
            Property(powertrain, "Gear", 2);
            Property(powertrain, "IsShifting", true);
            Call(audio, "UpdateSound", .02f);
            Check(Get<float>(audio, "shiftCut") > 0f, name + " controller shift cuts combustion gain");
            Check(profile.turbocharged ? Get<float>(audio, "chatterCooldown") > 0f
                : Get<float>(audio, "chatterCooldown") == 0f, name + " pressure release only on turbo upshift");
            Property(powertrain, "IsShifting", false);
            Tick(audio, 100);
            Sample(car, powertrain, 5600, 0, 60, false);
            Tick(audio, 45);
            Check(Get<int>(audio, "popSequence") == (profile.antiLag ? profile.liftPopCount : 1), name + " bounded loaded-lift exhaust packet");
            Check(Get<float>(audio, "coastBlend") > .95f && coasts[2].volume > engines[2].volume, name + " audible matched-RPM coast");
            int count = Get<int>(audio, "popSequence");
            Tick(audio, 150);
            Check(Get<int>(audio, "popSequence") == count, name + " no repeated coast timer pops");
            Sample(car, powertrain, 5600, 1, 60, false);
            Tick(audio, 100);
            Sample(car, powertrain, 5600, 0, 60, false);
            Call(audio, "UpdateSound", .02f);
            Check(Get<int>(audio, "pendingPops") > 0, name + " lift queues a short packet");
            Sample(car, powertrain, 5600, 1, 60, false);
            Call(audio, "UpdateSound", .02f);
            Check(Get<int>(audio, "pendingPops") == 0, name + " throttle cancels queued overrun");
            Sample(car, powertrain, 1800, 0, 0, false);
            Call(audio, "ResetSoundState");
            Check(audio.Boost == 0 && Get<float>(audio, "spoolActivity") == 0
                && Get<int>(audio, "pendingPops") == 0 && voices.TrueForAll(s => s.volume == 0),
                name + " reset clears state/volumes");
            Time.timeScale = 0;
            Call(audio, "Update");
            Check(Get<bool>(audio, "paused"), name + " pause applied to audio");
            Time.timeScale = 1;
            Call(audio, "Update");
            Check(!Get<bool>(audio, "paused"), name + " resume applied");
            Call(audio, "StopEngine");
            Check(!Get<bool>(audio, "started") && voices.TrueForAll(s => !s.isPlaying), name + " stop halts every source");
            Call(audio, "StartEngine");
            Check(Get<bool>(audio, "started") && audio.Boost == 0, name + " restart has no stale pressure");
            Check(profile.turbocharged == (Get<AudioSource>(audio, "spoolSource") != null), name + " NA has no turbo emitter");
        }
        finally
        {
            Time.timeScale = 1;
            // OnDestroy runs for components even outside play mode in this test.
            var audio = go.GetComponent<CarEngineAudio>();
            Call(audio, "OnDestroy");
            Object.DestroyImmediate(go);
        }
    }

    private static void Sample(ArcadeCarController car, ArcadePowertrain powertrain,
        float rpm, float demand, float speed, bool unloaded)
    {
        Property(powertrain, "Rpm", rpm);
        Property(powertrain, "Load", demand);
        Property(powertrain, "IsUnloaded", unloaded);
        Property(car, "ForwardSpeedKmh", speed);
        Property(car, "GroundedFraction", unloaded ? 0f : 1f);
        Set(car, "throttle", demand);
    }

    private static void Tick(CarEngineAudio audio, int ticks)
    {
        for (int i = 0; i < ticks; i++) Call(audio, "UpdateSound", .02f);
    }

    private static void LoopSeam()
    {
        var go = new GameObject("Seam repair");
        var clip = AudioClip.Create("Recorded seam fixture", 1024, 2, 44100, false);
        try
        {
            go.AddComponent<ArcadeCarController>();
            var audio = go.AddComponent<CarEngineAudio>();
            Call(audio, "Awake");
            var original = new float[2048];
            for (int i = 0; i < 1024; i++)
            {
                original[i*2] = i < 512 ? -.5f : .5f;
                original[i*2+1] = -original[i*2];
            }
            clip.SetData(original, 0);
            var repairedClip = (AudioClip)typeof(CarEngineAudio).GetMethod("PrepareLoop", Private)
                .Invoke(audio, new object[] { clip });
            var repaired = new float[2048];
            repairedClip.GetData(repaired, 0);
            Check(repairedClip.samples == clip.samples && repairedClip.channels == 2,
                "Boundary smoothing retains frame count and stereo channels");
            float before = Mathf.Abs(original[2046] - 2*original[0] + original[2]);
            float after = Mathf.Abs(repaired[2046] - 2*repaired[0] + repaired[2]);
            Check(after < before * .2f, "Boundary smoothing reduces abrupt seam curvature");
            bool bounded = true;
            for (int i = 0; i < repaired.Length; i += 2)
                if (Mathf.Abs(repaired[i]) > .5f || repaired[i] != -repaired[i+1]) bounded = false;
            Check(bounded, "Seam repair does not overshoot or mix stereo channels");
            Check(repaired[400] == original[400] && repaired[1600] == original[1600],
                "Seam repair leaves the recording interior untouched");
            Call(audio, "OnDestroy");
        }
        finally { Object.DestroyImmediate(go); Object.DestroyImmediate(clip); }
    }

    private static void Legacy()
    {
        var go = new GameObject("Legacy");
        try
        {
            go.AddComponent<ArcadeCarController>();
            var audio = go.AddComponent<CarEngineAudio>();
            Call(audio, "Awake");
            Call(audio, "ResetSoundState");
            Call(audio, "UpdateSound", .02f);
            Check(!Get<bool>(audio, "profiled"), "No-profile legacy path remains valid");
            Call(audio, "OnDestroy");
        }
        finally { Object.DestroyImmediate(go); }
    }
}
