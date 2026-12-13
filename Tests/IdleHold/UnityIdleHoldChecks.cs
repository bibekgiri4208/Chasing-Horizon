// Copy into Assets/Editor of the isolated Alpine validation project.
using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class UnityIdleHoldChecks
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    private const float Dt = .02f;
    private static readonly StringBuilder Report = new StringBuilder();
    private static void Set(object obj, string field, object value) => obj.GetType().GetField(field, Flags).SetValue(obj, value);
    private static void Call(object obj, string method, params object[] args) => obj.GetType().GetMethod(method, Flags).Invoke(obj, args);
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        Report.AppendLine("PASS: " + message);
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use an isolated batch-mode project.");
        var oldMode = Physics.simulationMode;
        float oldDt = Time.fixedDeltaTime;
        int exit = 0;
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Physics.simulationMode = SimulationMode.Script;
            Time.fixedDeltaTime = Dt;
            // Reproduce creep first with exactly the same controller/geometry.
            float before = IdleCase("Red Coupe", new Vector3(8, 0, 6), false);
            float after = IdleCase("Red Coupe", new Vector3(8, 0, 6), true);
            Check(before > .1f && after < .03f, $"Compound-slope creep: {before:F3}m before, {after:F3}m after over 10s");
            foreach (string name in new[] { "Red Coupe", "Tofu86", "BMW M3", "Roadster", "Lancer_Evo", "Skyline" })
            {
                Check(IdleCase(name, Vector3.zero, true) < .03f, name + " rests on flat ground");
                Check(IdleCase(name, new Vector3(-8, 0, -6), true) < .03f, name + " rests on opposite compound slope");
            }
            GuardsAndRelease();
            AlpineRoad();
            Report.AppendLine("All checks used explicit physics ticks and neutral reflected inputs; no OS input or editor-window interaction.");
        }
        catch (Exception error) { Report.AppendLine("FAIL: " + error); Debug.LogException(error); exit = 1; }
        finally
        {
            Physics.simulationMode = oldMode;
            Time.fixedDeltaTime = oldDt;
            File.WriteAllText("IdleHoldResult.txt", Report.ToString());
        }
        EditorApplication.Exit(exit);
    }

    private static GameObject Floor(Vector3 angles)
    {
        var floor = new GameObject("Slope", typeof(BoxCollider));
        floor.transform.rotation = Quaternion.Euler(angles);
        floor.transform.position = -floor.transform.up * .5f;
        floor.GetComponent<BoxCollider>().size = new Vector3(100, 1, 100);
        return floor;
    }

    private static ArcadeCarController Car(string name, Quaternion rotation)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/" + name + ".prefab");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetPositionAndRotation(rotation * Vector3.up * .4f, rotation);
        var car = go.GetComponent<ArcadeCarController>();
        car.enabled = false; // Never read keyboard/gamepad state.
        Call(car, "Awake");
        car.Body.interpolation = RigidbodyInterpolation.None;
        Physics.SyncTransforms();
        return car;
    }

    private static void Advance(ArcadeCarController car, int ticks, float pedal = 0)
    {
        for (int i = 0; i < ticks; i++)
        {
            Set(car, "accelerator", Mathf.Max(0, pedal));
            Set(car, "serviceBrake", Mathf.Max(0, -pedal));
            Set(car, "throttle", pedal);
            Call(car, "FixedUpdate");
            Physics.Simulate(Dt);
            Physics.SyncTransforms();
        }
    }

    private static float IdleCase(string name, Vector3 angles, bool hold)
    {
        var floor = Floor(angles);
        var car = Car(name, floor.transform.rotation);
        try
        {
            if (!hold) Set(car, "idleHoldAcceleration", 0f);
            Advance(car, 150);
            Check(car.GroundedFraction >= .75f, name + " settled with tire support");
            Vector3 start = car.Body.position;
            Advance(car, 500);
            return Vector3.ProjectOnPlane(car.Body.position - start, floor.transform.up).magnitude;
        }
        finally { UnityEngine.Object.DestroyImmediate(car.gameObject); UnityEngine.Object.DestroyImmediate(floor); }
    }

    private static void GuardsAndRelease()
    {
        var floor = Floor(Vector3.zero);
        var car = Car("Red Coupe", Quaternion.identity);
        try
        {
            Advance(car, 150);
            Vector3 start = car.Body.position;
            Advance(car, 100, 1);
            Check(car.Body.position.z - start.z > 1, "Accelerator releases stationary grip");
            Set(car, "accelerator", 0f); Set(car, "serviceBrake", 0f); Set(car, "throttle", 0f);
            car.Body.linearVelocity = Vector3.forward * 5;
            Advance(car, 50);
            Check(car.Body.linearVelocity.z > 2, "Normal coasting is not snapped to a stop");

            NoHold(car, 2, Vector3.zero, Vector3.up, "Partial tire support");
            NoHold(car, 0, Vector3.zero, Vector3.up, "Airborne");
            NoHold(car, 4, Vector3.right, Vector3.up, "Sideways slide");
            NoHold(car, 4, Vector3.down, Vector3.up, "Landing");
            NoHold(car, 4, Vector3.zero, Quaternion.Euler(50, 0, 0) * Vector3.up, "Steep slope");
            Set(car, "accelerator", .1f);
            NoHold(car, 4, Vector3.zero, Vector3.up, "Accelerator pedal");
            Set(car, "accelerator", 0f); Set(car, "serviceBrake", .1f);
            NoHold(car, 4, Vector3.zero, Vector3.up, "Brake/reverse pedal");
            Set(car, "serviceBrake", 0f); Set(car, "driftBlend", 1f);
            NoHold(car, 4, Vector3.zero, Vector3.up, "Active drift");
            Set(car, "driftBlend", 0f);

            car.Body.linearVelocity = Vector3.zero;
            car.Body.angularVelocity = Vector3.zero;
            car.Body.AddForce(-Physics.gravity, ForceMode.Acceleration);
            Vector3 before = car.Body.GetAccumulatedForce(Dt);
            Call(car, "ApplyIdleHold", Quaternion.Euler(0, 0, 6) * Vector3.up, Vector3.zero, 4, Dt);
            Check((before - car.Body.GetAccumulatedForce(Dt)).magnitude < .01f,
                "Existing suspension support is accounted for; no artificial uphill force");
            Physics.Simulate(Dt);
            car.Body.useGravity = false;
            car.Body.linearVelocity = Vector3.forward * 3 + Vector3.right * .1f;
            car.Body.angularVelocity = Vector3.zero;
            Call(car, "ApplyIdleHold", Vector3.up, Vector3.forward * 3, 4, Dt);
            float lateral = car.Body.GetAccumulatedForce(Dt).x / car.Body.mass;
            Check(Mathf.Abs(lateral + 5) < .01f, "Moving-ground hold uses relative speed, not world speed");
        }
        finally { UnityEngine.Object.DestroyImmediate(car.gameObject); UnityEngine.Object.DestroyImmediate(floor); }

        floor = Floor(Vector3.zero);
        car = Car("Red Coupe", Quaternion.identity);
        try
        {
            Advance(car, 150);
            Vector3 start = car.Body.position;
            Advance(car, 100, -1);
            Check(car.Body.position.z - start.z < -1, "Reverse releases stationary grip");
        }
        finally { UnityEngine.Object.DestroyImmediate(car.gameObject); UnityEngine.Object.DestroyImmediate(floor); }
    }

    private static void NoHold(ArcadeCarController car, int grounded, Vector3 velocity, Vector3 normal, string label)
    {
        car.Body.linearVelocity = velocity;
        car.Body.angularVelocity = Vector3.zero;
        Vector3 before = car.Body.GetAccumulatedForce(Dt);
        Call(car, "ApplyIdleHold", normal, Vector3.zero, grounded, Dt);
        Check((before - car.Body.GetAccumulatedForce(Dt)).magnitude < .01f, label + " bypasses idle hold");
    }

    private static void AlpineRoad()
    {
        EditorSceneManager.OpenScene(AlpineEndlessBuilder.ScenePath);
        foreach (var parked in UnityEngine.Object.FindObjectsByType<ArcadeCarController>(FindObjectsInactive.Include))
            parked.gameObject.SetActive(false);
        var path = new AlpineRoadPath(61423);
        path.EnsureAhead(300);
        foreach (float distance in new[] { 7f, 82f, 240f })
        {
            var sample = path.Samples.Find(s => s.distance >= distance);
            var car = Car("Red Coupe", Quaternion.LookRotation(sample.forward));
            try
            {
                car.Body.position = sample.position + Vector3.up * .4f;
                car.transform.position = car.Body.position;
                Physics.SyncTransforms();
                Set(car, "handbrake", distance == 82);
                Advance(car, 150);
                Check(car.GroundedFraction >= .75f, "Alpine tire contact at " + distance + "m");
                Vector3 start = car.Body.position;
                Advance(car, 500);
                float creep = Vector3.ProjectOnPlane(car.Body.position - start, Vector3.up).magnitude;
                Check(creep < .03f, $"Actual Alpine idle at {distance}m: {creep:F4}m over 10s" +
                    (distance == 82 ? " (handbrake)" : ""));
            }
            finally { UnityEngine.Object.DestroyImmediate(car.gameObject); }
        }
    }
}
