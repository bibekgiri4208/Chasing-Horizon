using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Copy into Assets/Editor of a disposable project, never the working editor.
public static class UnityBodyMomentumChecks
{
    private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static readonly string[] WheelNames = { "FL", "FR", "RL", "RR" };
    private static readonly List<string> Results = new();
    private static object Get(object target, string field) => target.GetType().GetField(field, Fields).GetValue(target);
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, Fields).SetValue(target, value);
    private static void Call(object target, string method, params object[] args) =>
        target.GetType().GetMethod(method, Fields).Invoke(target, args);

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable batch-mode project.");
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int combinations = 0, cars = 0;
            foreach (string path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefab/Cars" })
                .Select(AssetDatabase.GUIDToAssetPath))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!prefab.GetComponent<ArcadeCarController>()) continue;
                Require(Enum.TryParse<GarageCar>(prefab.name.Replace(" ", "").Replace("_", ""), true, out var type),
                    "Recognized car: " + prefab.name);
                for (int kit = 0; kit < GarageBodyKit.CountFor(type); kit++)
                {
                    CheckCar(prefab, type, kit);
                    combinations++;
                }
                cars++;
            }
            Require(cars == Enum.GetValues(typeof(GarageCar)).Length, "All selectable cars checked.");
            Results.Add($"{cars} cars / {combinations} body-kit combinations: sustained squat/dive, drift lean and transfers, neutral recovery, airborne fade, pause/reset/disable, frame-rate consistency, body/lamp alignment.");
            Results.Add("Pitch <= 1.6 degrees, roll <= 2.5 degrees, axle sway <= 7 mm. Checked front/rear arch allowances and tire shoulder travel under combined load, steering lock, camber and full compression. Wheel poses, chassis, colliders and handling settings unchanged.");
            File.WriteAllText("BodyMomentumResult.txt", "PASS\n" + string.Join("\n", Results));
        }
        catch (Exception error)
        {
            File.WriteAllText("BodyMomentumResult.txt", "FAIL\n" + string.Join("\n", Results) + "\n" + error);
            EditorApplication.Exit(1);
            return;
        }
        // Existing physical suspension tests also exercise body weight, landings,
        // original collider fitting, wheel contacts, travel, reset and origin shifts.
        UnitySuspensionChecks.Run();
    }

    private static void CheckCar(GameObject prefab, GarageCar type, int kit)
    {
        var go = Object.Instantiate(prefab);
        try
        {
            go.transform.SetPositionAndRotation(new Vector3(2, .5f, -3), Quaternion.Euler(0, 27, 0));
            var car = go.GetComponent<ArcadeCarController>();
            car.enabled = false;
            Require(GarageBodyKit.Apply(go.transform, type, kit), "Body kit fits.");
            GarageTunes.Apply(go.transform, GarageTunes.Drift);
            Call(car, "Awake");
            var shell = (Transform)Get(car, "carBody");
            Vector3 rest = shell.localPosition;
            Quaternion rotation = shell.localRotation;
            var lenses = go.transform.Find("Inset rally lenses");
            Vector3 lensInBody = lenses ? shell.InverseTransformPoint(lenses.position) : Vector3.zero;
            string handling = EditorJsonUtility.ToJson(car);
            var collider = go.GetComponent<BoxCollider>();
            Vector3 colliderCenter = collider.center, colliderSize = collider.size;
            Vector3 rootPosition = go.transform.position;
            Quaternion rootRotation = go.transform.rotation;
            var wheelPositions = WheelNames.Select(n => go.transform.Find(n).localPosition).ToArray();
            var wheelRotations = WheelNames.Select(n => go.transform.Find(n).localRotation).ToArray();
            var wheelScales = WheelNames.Select(n => go.transform.Find(n).localScale).ToArray();
            string label = type + " / kit " + kit;

            var samples = new List<Vector3>();
            foreach (int fps in new[] { 30, 60, 144 })
            {
                Call(car, "ResetBodyMotion");
                Set(car, "driftBlend", 0f);
                car.Body.linearVelocity = Vector3.zero;
                Feed(car, new Vector3(0, 0, 3.2f), 1, 4, fps);
                Vector3 angles = Angles(shell, rotation);
                Require(angles.x < -.12f && angles.x > -1.21f, label + ": gentle sustained acceleration squat.");
                samples.Add(angles);
            }
            Require(Vector3.Distance(samples[0], samples[1]) < .02f &&
                Vector3.Distance(samples[1], samples[2]) < .02f, label + ": 30/60/144 fps consistency.");

            Call(car, "ResetBodyMotion");
            Feed(car, new Vector3(0, 0, -8f), 1, 3);
            Require(Angles(shell, rotation).x > .9f, label + ": sustained braking dive.");
            CheckLimits(car, shell, rotation, rest, label);

            Call(car, "ResetBodyMotion");
            // Velocity and acceleration are perpendicular: a constant-speed
            // slide, not real deceleration despite negative body-local Z.
            Set(car, "driftBlend", 1f);
            car.Body.linearVelocity = go.transform.TransformDirection(new Vector3(6, 0, 10));
            Feed(car, new Vector3(6, 0, -3.6f), 1, 4);
            Vector3 drift = Angles(shell, rotation);
            Require(drift.z > 1.25f && Mathf.Abs(drift.x) < .03f && PivotShift(car, shell, rotation, rest).x < -.003f,
                label + ": outward drift lean without a permanently dipped nose.");
            float previousRoll = drift.z;
            Set(car, "<LocalAcceleration>k__BackingField", new Vector3(-6, 0, -3.6f));
            car.Body.linearVelocity = go.transform.TransformDirection(new Vector3(-6, 0, 10));
            for (int frame = 0; frame < 120; frame++)
            {
                Call(car, "UpdateBodyMotion", 1f / 60);
                float roll = Angles(shell, rotation).z;
                Require(Mathf.Abs(roll - previousRoll) < .4f, label + ": no snap in a drift transfer.");
                previousRoll = roll;
                CheckLimits(car, shell, rotation, rest, label);
            }
            Require(previousRoll < -1.25f && PivotShift(car, shell, rotation, rest).x > .003f,
                label + ": opposite drift leans and sways the other way.");
            if (lenses)
                Require(Vector3.Distance(lensInBody, shell.InverseTransformPoint(lenses.position)) < .00001f,
                    "Inset lamps remain attached to the tilted body.");

            Feed(car, Vector3.zero, 1, 3);
            Require(Angles(shell, rotation).magnitude < .01f, label + ": smooth neutral recovery.");
            Set(car, "driftBlend", 0f);
            foreach (Vector3 acceleration in new[] {
                new Vector3(15, 20, -20), new Vector3(-15, 0, 20), new Vector3(8, 3, -8)
            })
            {
                Feed(car, acceleration, 1, 1);
                CheckLimits(car, shell, rotation, rest, label);
            }
            Vector3 pausedPosition = shell.localPosition;
            Quaternion pausedRotation = shell.localRotation;
            Call(car, "UpdateBodyMotion", 0f);
            Require(shell.localPosition == pausedPosition && shell.localRotation == pausedRotation, "Pause freezes presentation.");
            // Long frames must not cause runaway spring motion.
            Call(car, "UpdateBodyMotion", .25f);
            CheckLimits(car, shell, rotation, rest, label);
            Feed(car, new Vector3(15, 20, -20), 0, 3);
            Require(Angles(shell, rotation).magnitude < .01f &&
                Vector3.Distance(shell.localPosition, rest) < .00001f, label + ": airborne presentation settles.");

            Feed(car, new Vector3(6, 0, -6), 1, .5f);
            Call(car, "ResetBodyMotion");
            Require(shell.localPosition == rest && shell.localRotation == rotation, "Reset restores the authored pose.");
            Feed(car, new Vector3(-6, 0, 6), 1, .5f);
            Call(car, "OnDisable");
            Require(shell.localPosition == rest && shell.localRotation == rotation, "Disable removes stale lean.");
            Require(!lenses || Vector3.Distance(lensInBody, shell.InverseTransformPoint(lenses.position)) < .00001f,
                "Reset also restores lamps.");
            Require(go.transform.position == rootPosition && go.transform.rotation == rootRotation &&
                collider.center == colliderCenter && collider.size == colliderSize, "No chassis/collider changes.");
            Require(handling == EditorJsonUtility.ToJson(car) && car.VisualTune == GarageTunes.Drift,
                "No handling or equipped wheel-tune changes.");
            for (int i = 0; i < 4; i++)
            {
                var wheel = go.transform.Find(WheelNames[i]);
                Require(wheel.localPosition == wheelPositions[i] && wheel.localRotation == wheelRotations[i] &&
                    wheel.localScale == wheelScales[i], "Body motion does not animate the wheels.");
            }
            CheckCompression(car, shell, rotation, rest, label);
        }
        finally { Object.DestroyImmediate(go); }
    }

    private static void Feed(ArcadeCarController car, Vector3 acceleration, float support, float seconds, int fps = 60)
    {
        Set(car, "<LocalAcceleration>k__BackingField", acceleration);
        Set(car, "<GroundedFraction>k__BackingField", support);
        for (int i = 0; i < Mathf.CeilToInt(seconds * fps); i++) Call(car, "UpdateBodyMotion", 1f / fps);
    }

    private static Vector3 Angles(Transform shell, Quaternion rest)
    {
        Vector3 angles = (shell.localRotation * Quaternion.Inverse(rest)).eulerAngles;
        return new Vector3(Mathf.DeltaAngle(0, angles.x), Mathf.DeltaAngle(0, angles.y), Mathf.DeltaAngle(0, angles.z));
    }

    private static Vector3 PivotShift(ArcadeCarController car, Transform shell, Quaternion rotation, Vector3 rest)
    {
        Vector3 pivot = (Vector3)Get(car, "bodyPivot");
        return shell.localPosition + shell.localRotation * Quaternion.Inverse(rotation) * (pivot - rest) - pivot;
    }

    private static void CheckLimits(ArcadeCarController car, Transform shell, Quaternion rotation, Vector3 rest, string label)
    {
        Vector3 angles = Angles(shell, rotation);
        Require(Mathf.Abs(angles.x) <= 1.601f && Mathf.Abs(angles.z) <= 2.501f && Mathf.Abs(angles.y) < .01f,
            label + ": restrained pitch/roll, no added yaw.");
        Vector3 shift = PivotShift(car, shell, rotation, rest);
        Require(Mathf.Abs(shift.x) <= .00701f && Mathf.Abs(shift.z) < .00001f, label + ": bounded lateral sway.");
        foreach (object wheel in (Array)Get(car, "wheels"))
        {
            Vector3 center = (Vector3)Get(wheel, "localRestCenter");
            Vector3 moved = shell.localPosition + shell.localRotation * Quaternion.Inverse(rotation) * (center - rest);
            Require(center.y - moved.y <= .0321f, label + ": combined arch drop within budget.");
        }
    }

    private static void CheckCompression(ArcadeCarController car, Transform shell, Quaternion rotation, Vector3 rest, string label)
    {
        var wheels = (Array)Get(car, "wheels");
        float restLength = (float)Get(car, "suspensionTravel") * .5f;
        Vector2 allowance = (Vector2)Get(car, "bodyArchAllowance");
        float steeringLock = (float)Get(car, "steeringAngle");
        var ackermann = typeof(ArcadeCarController).GetMethod("GetAckermannAngle", Fields);
        foreach (int tune in new[] { GarageTunes.Default, GarageTunes.Drift })
        for (int loaded = 0; loaded < 4; loaded++)
        foreach (float bump in new[] { 0f, .65f, 1f })
        {
            car.VisualTune = tune;
            float sign = loaded % 2 == 0 ? 1f : -1f;
            for (int i = 0; i < wheels.Length; i++)
            {
                object wheel = wheels.GetValue(i);
                float length = Mathf.Lerp(restLength, (float)Get(wheel, "minimumLength"), i == loaded ? bump : 0f);
                Set(wheel, "suspensionLength", length);
                Set(wheel, "visualLength", length);
                Set(wheel, "steer", i < 2 ? (float)ackermann.Invoke(car, new object[] { -sign * steeringLock, i == 0 }) : 0f);
            }
            Call(car, "UpdateWheelVisuals", .02f, 1f);
            Feed(car, new Vector3(sign * 14, 12, loaded < 2 ? -12 : 12), 1, .75f);
            CheckLimits(car, shell, rotation, rest, label);
            Require(Mathf.Abs(Angles(shell, rotation).z) > .2f, label + ": a single bump does not snap the car level.");
            for (int i = 0; i < wheels.Length; i++)
            {
                object wheel = wheels.GetValue(i);
                var tire = (Transform)Get(wheel, "visual");
                Vector3 axle = tire.localRotation * (Vector3)Get(wheel, "localSpinAxis");
                Vector3 center = (Vector3)Get(wheel, "localRestCenter");
                Vector3 radial = Vector3.Cross(axle, Vector3.forward).normalized * (float)Get(wheel, "radius");
                float archLimit = i < 2 ? allowance.x : allowance.y;
                float compression = restLength - (float)Get(wheel, "visualLength");
                float width = (float)Get(wheel, "width");
                // Sample both shoulder rings against the actual rendered shell transform.
                for (int side = -1; side <= 1; side += 2)
                for (int angle = 0; angle < 360; angle += 15)
                {
                    Vector3 point = center + axle * (side * .5f * width)
                        + Quaternion.AngleAxis(angle, axle) * radial;
                    Vector3 moved = shell.localPosition + shell.localRotation * Quaternion.Inverse(rotation) * (point - rest);
                    // At full bump even the neutral shell can overlap: the lean
                    // must reduce that intrusion instead of adding to it.
                    float closure = compression + point.y - moved.y;
                    Require(closure <= Mathf.Max(archLimit, compression - .006f) + .0005f,
                        label + ": excessive closure over " + tire.name + " at " + bump + " compression.");
                }
            }
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
