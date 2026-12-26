// Isolated batch-editor test. See Tools/EngineAudio/run_unity_checks.ps1.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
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
    private static readonly HashSet<string> Tested = new HashSet<string>();
    private static void Set(object target, string name, object value)
        => target.GetType().GetField(name, Private).SetValue(target, value);
    private static T Get<T>(object target, string name)
        => (T)target.GetType().GetField(name, Private).GetValue(target);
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
            foreach (var file in Directory.GetFiles("Assets/Cars", "*.prefab"))
                Drive(AssetDatabase.LoadAssetAtPath<GameObject>(file.Replace('\\', '/')));
            Check(Tested.SetEquals(new[] { "BAC_Mono", "Ferr_458", "Procar" }), "All simulator banks exercised");
            Check(Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length == 0,
                "No orphaned emitters");
        }
        catch (Exception error) { Report.AppendLine("FAIL " + error); Debug.LogException(error); exit = 1; }
        finally { Time.timeScale = 1; File.WriteAllText("EngineAudioResult.txt", Report.ToString()); }
        EditorApplication.Exit(exit);
    }

    private static void Reference(EngineSimulationProfile profile)
    {
        // Captured directly from Qg.applySounds using the stock Xg defaults.
        int cases = 0;
        foreach (string row in File.ReadLines("reference.csv").Skip(1))
        {
            string[] fields = row.Split(',');
            if (fields[0] != profile.name) continue;
            float Value(int i) => float.Parse(fields[i], CultureInfo.InvariantCulture);
            var mix = profile.Evaluate(Value(1), Value(2), (int)Value(3), Value(1));
            var voices = new[] { mix.onLow, mix.onHigh, mix.offLow, mix.offHigh, mix.limiter,
                mix.transmissionOn, mix.transmissionOff };
            for (int i = 0; 4 + 2*i < fields.Length; i++)
            {
                if (Mathf.Abs(voices[i].gain - Value(4 + 2*i)) > .00001f ||
                    Mathf.Abs(voices[i].pitch - Value(5 + 2*i)) > .00001f)
                    throw new Exception($"Reference mismatch: voice {i} at {row}");
            }
            cases++;
        }
        Check(cases == 8, profile.name + " matches JS gain and pitch at idle, crossover, coast, shift and limiter");
    }

    private static void Drive(GameObject prefab)
    {
        var original = prefab.GetComponent<CarEngineAudio>();
        var profile = Get<EngineSimulationProfile>(original, "engineProfile");
        string name = prefab.name;
        Check(profile && profile.IsComplete, name + " complete simulator profile");
        if (Tested.Add(profile.name)) Reference(profile);
        var go = new GameObject(name);
        try
        {
            var car = go.AddComponent<ArcadeCarController>();
            var controller = prefab.GetComponent<ArcadeCarController>();
            var settings = Get<ArcadePowertrain.Settings>(controller, "drivetrain");
            var model = new ArcadePowertrain(settings);
            Set(car, "drivetrain", settings);
            Set(car, "powertrain", model);
            Set(car, "body", go.GetComponent<Rigidbody>());
            Set(car, "topSpeed", controller.TopSpeedKmh);
            Set(car, "drivenWheelRadius", .2f);
            var audio = go.AddComponent<CarEngineAudio>();
            EditorUtility.CopySerialized(original, audio);
            Call(audio, "Awake");
            Call(audio, "Update");
            AudioSource Source(string field) => Get<AudioSource>(audio, field);
            var sources = Get<List<AudioSource>>(audio, "sources");
            bool transmission = profile.name != "Procar";
            Check(sources.Count == (transmission ? 12 : 10) && (bool)Source("transmissionOn") == transmission
                && (bool)Source("transmissionOff") == transmission, name + " correct emitter budget, no legacy bank");
            var loops = sources.Where(s => s.loop && !s.name.Contains("tire")).ToArray();
            Check(loops.All(s => s.clip && s.clip.channels == 2 && s.clip.loadType == AudioClipLoadType.DecompressOnLoad
                && s.dopplerLevel == 0f), name + " shared stereo loops, no Doppler detune");
            var roll = Source("rollSource");
            Check(loops.Where(s => !s.name.Contains("Transmission")).All(s => s.spatialBlend > .65f
                && s.minDistance < 3f && s.transform.localPosition.z < 0f)
                && roll.spatialBlend > .7f && roll.clip == Source("scrubSource").clip,
                name + " exhaust attached behind the car, localized tire contact");

            var input = new ArcadePowertrain.Input {
                deltaTime = .02f, topSpeedKmh = controller.TopSpeedKmh, reverseSpeedKmh = controller.ReverseSpeedKmh,
                wheelRadius = .2f, mass = prefab.GetComponent<Rigidbody>().mass,
                accelerationLimit = Get<float>(controller, "acceleration")
            };
            void Tick(float pedal, int count = 1)
            {
                input.throttle = pedal;
                Set(car, "throttle", pedal);
                Set(car, "<ForwardSpeedKmh>k__BackingField", input.forwardSpeedMps * 3.6f);
                for (int i = 0; i < count; i++)
                {
                    model.Step(input);
                    float rpm = model.Rpm, load = model.Load;
                    int gear = model.Gear;
                    Call(audio, "UpdateSound", input.deltaTime);
                    if (model.Rpm != rpm || model.Load != load || model.Gear != gear)
                        throw new Exception(name + " audio modified powertrain");
                    foreach (var source in loops)
                        if (!(source.volume >= 0 && source.volume < 1 && source.pitch > 0 && source.pitch <= 3))
                            throw new Exception(name + " invalid mix at " + rpm);
                }
            }
            Set(car, "<GroundedFraction>k__BackingField", 1f);
            Tick(0f, 25);
            var idle = Source("idle");
            Check(model.Rpm == ArcadePowertrain.IdleRpm && model.Gear == 1 && idle.clip == profile.idle
                && idle.clip != profile.offLow.clip && idle.volume > 0f && idle.pitch == 1f
                && loops.All(s => s == idle || s.volume == 0f) && roll.volume == 0f,
                name + " dedicated idle alone at native pitch");
            var shifts = new List<float>();
            bool high = false, heardLimiter = false, launchBlend = false;
            int audibleShifts = 0;
            bool unloaded = false;
            int lastShift = 0;
            float preShiftRpm = 0f, preShiftPitch = 0f;
            for (int i = 0; i < 750; i++)
            {
                int gear = model.Gear;
                float previousRpm = model.Rpm;
                float previousPitch = Source("onLow").pitch;
                Tick(1f);
                launchBlend |= idle.volume > .01f && Source("onLow").volume > .01f;
                if (gear != model.Gear)
                {
                    if (model.Gear != gear + 1 || (i - lastShift) * input.deltaTime < .8f)
                        throw new Exception(name + " rushed, hunted or skipped gears");
                    lastShift = i;
                    preShiftRpm = previousRpm;
                    preShiftPitch = previousPitch;
                    unloaded = false;
                    shifts.Add(input.forwardSpeedMps * 3.6f);
                }
                if (model.IsShifting && model.ShiftTorque < .45f && Get<float>(audio, "throttle") < .55f
                    && Source("offLow").volume + Source("offHigh").volume > .01f)
                    unloaded = true;
                if (!model.IsShifting && preShiftRpm > 0f)
                {
                    if (model.Rpm > preShiftRpm - 500f) throw new Exception(name + " missing RPM drop");
                    if (unloaded && Mathf.Abs(Source("onLow").pitch / preShiftPitch - model.Rpm / preShiftRpm) < .04f)
                        audibleShifts++;
                    preShiftRpm = 0f;
                }
                high |= Source("onHigh").volume > .05f;
                heardLimiter |= Source("limiter").volume > 0f;
                input.forwardSpeedMps += model.DriveAcceleration * input.deltaTime;
            }
            Check(launchBlend && idle.volume == 0f, name + " idle blends into power and releases its voice");
            Check(controller.TopSpeedKmh == 54f && input.accelerationLimit == 3f && shifts.Count == 3
                && shifts[0] > 21f && shifts[0] < 25f && model.Gear == 4 && !model.IsShifting && !model.ClutchSlipping
                && model.Rpm < 5300f && Mathf.Abs(input.forwardSpeedMps * 3.6f - 54f) < .1f,
                $"{name} upshifts (km/h): {string.Join(", ", shifts.Select(v => v.ToString("F1")))}; cap {input.forwardSpeedMps * 3.6f:F1}, {model.Rpm:F0} RPM");
            Check(high && audibleShifts == shifts.Count && !heardLimiter,
                name + " torque dips and pitch follows shaft speed on all three upshifts without limiter");
            Check(Source("offHigh").volume > .01f && Source("onHigh").volume > .01f
                && model.Load < .01f && (!transmission || Source("transmissionOn").volume > .01f),
                name + " held pedal settles to a lighter load at the governor");
            float roadLevel = roll.volume;
            Tick(0f, 30);
            Check(Source("offHigh").volume > .001f && Source("onHigh").volume == 0f
                && roadLevel > .01f && Mathf.Abs(roll.volume - roadLevel) < .001f,
                name + " lift blends to coast while tire contact follows the road");
            Set(car, "<GroundedFraction>k__BackingField", 0f);
            Tick(0f, 20);
            Check(roll.volume == 0f, name + " roll silences when airborne");
            Set(car, "<GroundedFraction>k__BackingField", 1f);
            Tick(.2f, 50);
            Check(model.Gear == 5, name + " light pedal takes fifth before overdrive");
            Tick(.2f, 150);
            Check(model.Gear == 6 && !model.IsShifting, name + " settled cruise permits sixth");
            bool blip = false, coastBlend = false;
            for (int i = 0; i < 550; i++)
            {
                input.forwardSpeedMps = Mathf.Max(0, input.forwardSpeedMps - .1f);
                Tick(0f);
                blip |= model.IsShifting && Get<float>(audio, "throttle") == .8f;
                coastBlend |= model.Rpm > 1900f && idle.volume > .01f && idle.pitch > 1f
                    && Source("offLow").volume > .01f;
            }
            Check(blip, name + " actual downshift triggers throttle blip");
            Tick(0f, 30);
            Check(coastBlend && idle.pitch == 1f && idle.volume > 0f
                && loops.All(s => s == idle || s.volume == 0f), name + " coast blends back to isolated idle");
            model.Reset();
            input.forwardSpeedMps = 30f / 3.6f;
            Tick(1f, 40);
            float entryPitch = Source("onHigh").pitch;
            float entryRpm = model.Rpm;
            float roadPitch = roll.pitch;
            input.drifting = true;
            input.drivenSlipMps = Get<float>(controller, "poweredWheelSlip");
            Tick(1f, 5);
            // Some cars hit clutch slip here: the wheels can spin faster
            // than the crank can follow. Compare with the actual engine.
            float ratio = Source("onHigh").pitch / entryPitch;
            Check(model.Gear == 2 && !model.IsShifting && ratio > 1.05f
                && Mathf.Abs(ratio - model.Rpm / entryRpm) < .025f
                && roll.pitch == roadPitch && Source("limiter").volume == 0f,
                $"{name} wheelspin at 30 km/h: {entryRpm:F0} to {model.Rpm:F0} RPM, {ratio:F3}x pitch, steady road noise");
            input.drivenSlipMps = 0f;
            Tick(.12f, 30);
            input.drifting = false;
            Tick(.12f, 10);
            Check(model.Gear == 2 && !model.IsShifting, name + " holds second through drift lift and link");

            // Exercise the controller's actual handbrake routing. Move the
            // surface under the test body to set its road-relative velocity.
            void BrakeStep(float kmh, bool held)
            {
                Set(car, "handbrake", held);
                Call(car, "UpdatePowertrain", input.deltaTime, Vector3.up, Vector3.back * (kmh / 3.6f));
                Call(audio, "UpdateSound", input.deltaTime);
            }
            Tick(1f, 25);
            Set(car, "smoothThrottle", 1f);
            float approach = model.Rpm;
            for (int i = 0; i < 50; i++)
            {
                BrakeStep(30f - .12f * (i + 1), true);
                if (model.Gear != 2 || model.IsShifting || model.DriveAcceleration != 0f || model.Rpm > approach + 1f
                    || model.IsRevLimiterActive || Source("limiter").volume > 0f)
                    throw new Exception(name + " moving handbrake triggered flare, torque, shift or limiter");
            }
            Check(model.Rpm < approach - 500f && (!transmission || Source("transmissionOn").volume == 0f),
                $"{name} full-pedal handbrake 30 to 24 km/h: {approach:F0} to {model.Rpm:F0} RPM, no cuts");
            for (int i = 0; i < 65; i++) BrakeStep(0f, true);
            Check(model.Rpm < 3000f && !car.IsEngineUnloaded, name + " slide to a stop does not switch to free revs");
            BrakeStep(0f, false);
            BrakeStep(0f, true);
            Check(car.IsEngineUnloaded, name + " fresh stationary handbrake permits free revs");
            BrakeStep(0f, false);
            input.forwardSpeedMps = 0f;
            input.unloaded = true;
            bool hit = false, recovered = false;
            for (int i = 0; i < 160; i++)
            {
                Tick(1f);
                hit |= model.IsRevLimiterActive && Source("limiter").volume > .01f && Source("limiter").pitch == 1f;
                recovered |= hit && !model.IsRevLimiterActive && Get<float>(audio, "throttle") > 0f;
            }
            Check(hit && recovered && (!transmission || Source("transmissionOn").volume == 0f),
                name + " real free-rev cuts, limiter recovery, unloaded transmission mute");
            input.unloaded = false;
            input.forwardSpeedMps = -2f;
            Tick(-1f, 40);
            Check(model.Gear < 0 && Source("onLow").volume > 0f && (!transmission ||
                Source("transmissionOn").volume + Source("transmissionOff").volume == 0f), name + " reverse");
            model.Reset();
            input.forwardSpeedMps = 0;
            Set(car, "<ResetRevision>k__BackingField", 1);
            Tick(0f, 30);
            Check(idle.volume > 0f && Source("limiter").volume == 0f && Source("onLow").volume == 0f,
                name + " reset returns to idle");
            Time.timeScale = 0;
            Call(audio, "Update");
            Check(Get<bool>(audio, "paused"), name + " pause");
            Time.timeScale = 1;
            Call(audio, "Update");
            Check(!Get<bool>(audio, "paused"), name + " resume");
            Call(audio, "OnDisable");
            Check(sources.TrueForAll(s => !s.isPlaying && s.volume == 0), name + " disable releases voices");
            Call(audio, "OnDestroy");
        }
        finally { Object.DestroyImmediate(go); }
    }
}
