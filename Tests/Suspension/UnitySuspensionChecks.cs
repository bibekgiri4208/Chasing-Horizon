// Copy to Assets/Editor in an isolated project; see README.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class UnitySuspensionChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly StringBuilder Report = new StringBuilder();
    private static readonly string[] Cars = { "Red Coupe", "Tofu86", "BMW M3", "Roadster", "Lancer_Evo", "Skyline" };
    private static object Get(object obj, string field) => obj.GetType().GetField(field, Private | BindingFlags.Public).GetValue(obj);
    private static float Number(object obj, string field) => (float)Get(obj, field);
    private static void Set(object obj, string field, object value) =>
        obj.GetType().GetField(field, Private | BindingFlags.Public).SetValue(obj, value);
    private static object Call(object obj, string method, params object[] args) =>
        obj.GetType().GetMethod(method, Private).Invoke(obj, args);
    private static void Check(bool success, string message)
    {
        if (!success) throw new Exception(message);
        Report.AppendLine("PASS: " + message);
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use an isolated batch-mode project.");
        var mode = Physics.simulationMode;
        float dt = Time.fixedDeltaTime;
        int exit = 0;
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Physics.simulationMode = SimulationMode.Script;
            foreach (string name in Cars)
            {
                RestAndLanding(name, .02f, Quaternion.identity);
                RestAndLanding(name, .01f, Quaternion.Euler(9f, 0f, -7f));
                FenderSweep(name);
            }
            IndependentTravel();
            Presentation();
            ContactAlignment();
            MovingGround();
            BodyWeight();
            BumpStop();
            ResetAndOrigin();
        }
        catch (Exception error) { Report.AppendLine("FAIL: " + error); Debug.LogException(error); exit = 1; }
        finally
        {
            Physics.simulationMode = mode;
            Time.fixedDeltaTime = dt;
            File.WriteAllText("SuspensionResult.txt", Report.ToString());
        }
        EditorApplication.Exit(exit);
    }

    private static GameObject Floor(Quaternion rotation)
    {
        var floor = new GameObject("Suspension test road", typeof(BoxCollider));
        floor.transform.SetPositionAndRotation(-(rotation * Vector3.up) * .5f, rotation);
        floor.GetComponent<BoxCollider>().size = new Vector3(100f, 1f, 100f);
        return floor;
    }

    private static ArcadeCarController Car(string name, Quaternion rotation)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/" + name + ".prefab");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetPositionAndRotation(rotation * Vector3.up * .5f, rotation);
        var car = go.GetComponent<ArcadeCarController>();
        car.enabled = false;
        Call(car, "Awake");
        car.Body.interpolation = RigidbodyInterpolation.None;
        Physics.SyncTransforms();
        return car;
    }

    private static void Tick(ArcadeCarController car, float dt)
    {
        Time.fixedDeltaTime = dt;
        Call(car, "FixedUpdate");
        Physics.Simulate(dt);
        Physics.SyncTransforms();
    }

    private static void RestAndLanding(string name, float dt, Quaternion rotation)
    {
        var floor = Floor(rotation);
        var car = Car(name, rotation);
        try
        {
            float peakVelocity = 0f;
            for (int i = 0; i < Mathf.RoundToInt(5f / dt); i++)
            {
                Tick(car, dt);
                peakVelocity = Mathf.Max(peakVelocity, car.Body.linearVelocity.magnitude);
            }
            Check(car.GroundedFraction == 1f, name + " four contacts after landing at dt=" + dt);
            Check(car.Body.linearVelocity.magnitude < .02f && car.Body.angularVelocity.magnitude < .02f,
                name + " settles without bouncing on " + (rotation == Quaternion.identity ? "flat" : "banked") + " road");
            Vector3 start = car.Body.position;
            for (int i = 0; i < Mathf.RoundToInt(2f / dt); i++) Tick(car, dt);
            Check((car.Body.position - start).magnitude < .003f, name + " stable ride height / no idle jitter");
            foreach (object wheel in (IEnumerable)Get(car, "wheels"))
            {
                float length = Number(wheel, "suspensionLength");
                Check(length >= Number(wheel, "minimumLength") && length <= Number(wheel, "maximumLength"),
                    name + " wheel travel is bounded");
            }
            Report.AppendLine($"INFO: {name}, dt={dt}, landing peak={peakVelocity:F3}m/s, settled y={car.Body.position.y:F4}");
        }
        finally { Object.DestroyImmediate(car.gameObject); Object.DestroyImmediate(floor); }
    }

    private static void IndependentTravel()
    {
        var floor = Floor(Quaternion.identity);
        var car = Car("Red Coupe", Quaternion.identity);
        var bump = new GameObject("Single wheel bump", typeof(BoxCollider));
        try
        {
            for (int i = 0; i < 200; i++) Tick(car, .02f);
            Array wheels = (Array)Get(car, "wheels");
            Vector3 mount = (Vector3)Call(car, "PhysicsMount", wheels.GetValue(0));
            bump.transform.position = new Vector3(mount.x, .025f, mount.z);
            bump.GetComponent<BoxCollider>().size = new Vector3(.35f, .05f, .4f);
            Physics.SyncTransforms();
            Call(car, "FixedUpdate");
            float left = Number(wheels.GetValue(0), "suspensionLength");
            float right = Number(wheels.GetValue(1), "suspensionLength");
            Check(left < right - .015f, "A one-wheel bump compresses that strut independently");
            float peakRoll = 0f;
            for (int i = 0; i < 200; i++)
            {
                Tick(car, .02f);
                peakRoll = Mathf.Max(peakRoll, Vector3.Angle(car.transform.up, Vector3.up));
            }
            Check(peakRoll < 8f && car.Body.linearVelocity.magnitude < .05f,
                "Asymmetric support settles without excessive chassis roll");
        }
        finally { Object.DestroyImmediate(car.gameObject); Object.DestroyImmediate(floor); Object.DestroyImmediate(bump); }
    }

    private static void Presentation()
    {
        var car = Car("Red Coupe", Quaternion.identity);
        try
        {
            object wheel = ((Array)Get(car, "wheels")).GetValue(0);
            float target = Number(wheel, "minimumLength") + .015f;
            Set(car, "maximumVisualSuspensionError", .02f);
            var results = new List<float>();
            foreach (int fps in new[] { 30, 60, 144 })
            {
                Set(wheel, "grounded", false);
                Set(wheel, "suspensionLength", target);
                Set(wheel, "previousLength", target);
                Set(wheel, "visualLength", target + .015f);
                for (int i = 0; i < fps / 2; i++) Call(car, "UpdateWheelVisuals", 1f / fps, .5f);
                results.Add(Number(wheel, "visualLength"));
            }
            Check(Mathf.Abs(results[0] - results[1]) < .00001f && Mathf.Abs(results[1] - results[2]) < .00001f,
                "Visual smoothing matches at 30/60/144fps");
            Set(car, "maximumVisualSuspensionError", .006f);
            Set(wheel, "previousLength", Number(wheel, "maximumLength"));
            Set(wheel, "visualLength", Number(wheel, "maximumLength"));
            Call(car, "UpdateWheelVisuals", 1f / 144f, .5f);
            float interpolated = Mathf.Lerp(Number(wheel, "previousLength"), target, .5f);
            Check(Mathf.Abs(Number(wheel, "visualLength") - interpolated) <= .00601f,
                "Smoothing error is bounded, including after an abrupt contact change");
            Set(car, "suspensionSmoothingTime", 0f);
            Call(car, "UpdateWheelVisuals", .016f, .25f);
            Check(Mathf.Abs(Number(wheel, "visualLength") - Mathf.Lerp(Number(wheel, "previousLength"), target, .25f)) < .00001f,
                "Interpolation uses the same previous/current fraction as the Rigidbody");
        }
        finally { Object.DestroyImmediate(car.gameObject); }
    }

    private static void BumpStop()
    {
        var floor = Floor(Quaternion.identity);
        var car = Car("Red Coupe", Quaternion.identity);
        try
        {
            car.Body.useGravity = false;
            object wheel = ((Array)Get(car, "wheels")).GetValue(0);
            float min = Number(wheel, "minimumLength"), range = Number(car, "bumpStopRange");
            float radius = Number(wheel, "radius");
            Vector3 localMount = (Vector3)Get(wheel, "localMount");
            float Measure(float length)
            {
                car.Body.position = Vector3.up * (length + radius - localMount.y);
                car.transform.position = car.Body.position;
                car.Body.linearVelocity = car.Body.angularVelocity = Vector3.zero;
                Physics.SyncTransforms();
                Call(car, "UpdateSuspension", wheel);
                float force = Number(wheel, "suspensionForce");
                Physics.Simulate(.02f);
                return force;
            }
            Time.fixedDeltaTime = .02f;
            float a = Measure(min + range), b = Measure(min + range * .5f), c = Measure(min);
            Check(c - b > b - a && a > 0f, "Bump spring increases progressively toward maximum compression");
            car.Body.position = Vector3.up * (min + radius - localMount.y - .01f);
            car.transform.position = car.Body.position;
            car.Body.linearVelocity = Vector3.down * 1f;
            Physics.SyncTransforms();
            Call(car, "UpdateSuspension", wheel);
            Check(Number(wheel, "suspensionForce") > 1000f, "Overtravel generates a real chassis recovery force");
            Check(Number(wheel, "suspensionForce") <= car.Body.mass * Physics.gravity.magnitude * Number(car, "maximumSuspensionLoad"),
                "End-stop force is bounded");
        }
        finally { Object.DestroyImmediate(car.gameObject); Object.DestroyImmediate(floor); }
    }

    private static void ContactAlignment()
    {
        var floor = Floor(Quaternion.Euler(8f, 0, 6f));
        var car = Car("Red Coupe", floor.transform.rotation);
        try
        {
            for (int i = 0; i < 200; i++) Tick(car, .02f);
            // Mimic an interpolated chassis pose between two physics samples.
            car.transform.position -= floor.transform.up * .004f;
            Call(car, "UpdateWheelVisuals", 1f / 144f, .4f);
            foreach (object wheel in (IEnumerable)Get(car, "wheels"))
            {
                var visual = (Transform)Get(wheel, "visual");
                Vector3 center = visual.position + visual.rotation * (Vector3)Get(wheel, "centerOffset");
                var hit = (RaycastHit)Get(wheel, "hit");
                float gap = Vector3.Dot(center - hit.point, hit.normal) - Number(wheel, "radius");
                Check(Mathf.Abs(gap) <= .0061f, "Rendered tire follows actual banked contact within 6mm");
            }
        }
        finally { Object.DestroyImmediate(car.gameObject); Object.DestroyImmediate(floor); }
    }

    private static void MovingGround()
    {
        var floor = Floor(Quaternion.identity);
        var car = Car("Red Coupe", Quaternion.identity);
        try
        {
            var platform = floor.AddComponent<Rigidbody>();
            platform.useGravity = false;
            platform.constraints = RigidbodyConstraints.FreezeRotation;
            platform.mass = 1000000f;
            for (int i = 0; i < 200; i++) Tick(car, .02f);
            object wheel = ((Array)Get(car, "wheels")).GetValue(0);
            platform.linearVelocity = car.Body.linearVelocity = Vector3.up * .7f + Vector3.forward * 2f;
            car.Body.angularVelocity = Vector3.zero;
            Call(car, "UpdateSuspension", wheel);
            float movingForce = Number(wheel, "suspensionForce");
            platform.linearVelocity = car.Body.linearVelocity = Vector3.zero;
            Call(car, "UpdateSuspension", wheel);
            Check(Mathf.Abs(Number(wheel, "suspensionForce") - movingForce) < .01f,
                "Matching platform/chassis motion produces no spurious damper force");
        }
        finally { Object.DestroyImmediate(car.gameObject); Object.DestroyImmediate(floor); }
    }

    private static void BodyWeight()
    {
        var car = Car("Red Coupe", Quaternion.identity);
        try
        {
            Set(car, "<GroundedFraction>k__BackingField", 1f);
            Set(car, "<LocalAcceleration>k__BackingField", new Vector3(4f, 0, 3f));
            Call(car, "UpdateBodyMotion", .1f);
            Vector3 motion = (Vector3)Get(car, "bodyMotion");
            Check(motion.x < 0f && motion.z > 0f, "Real acceleration/cornering drives subtle squat and outward roll");
            Call(car, "ResetBodyMotion");
            Set(car, "<LocalAcceleration>k__BackingField", new Vector3(0, 0, -6f));
            Call(car, "UpdateBodyMotion", .1f);
            Check(((Vector3)Get(car, "bodyMotion")).x > 0f, "Measured braking acceleration drives dive");
            var shell = (Transform)Get(car, "carBody");
            Check(Quaternion.Angle(shell.localRotation, (Quaternion)Get(car, "bodyRestRotation")) < 1.3f,
                "Body presentation stays subtle");
        }
        finally { Object.DestroyImmediate(car.gameObject); }
    }

    private static void ResetAndOrigin()
    {
        var car = Car("Red Coupe", Quaternion.identity);
        try
        {
            car.ResetCar();
            foreach (object wheel in (IEnumerable)Get(car, "wheels"))
                Check(Number(wheel, "visualLength") == Number(wheel, "previousLength") &&
                    Number(wheel, "previousLength") == Number(wheel, "suspensionLength"),
                    "Reset clears each wheel's visual history");
            car.ShiftWorldOrigin(new Vector3(1000f, 0, 1000f));
            foreach (object wheel in (IEnumerable)Get(car, "wheels"))
                Check(!(bool)Get(wheel, "grounded"), "Origin shift invalidates stale world-space contacts");
        }
        finally { Object.DestroyImmediate(car.gameObject); }
    }

    private static void FenderSweep(string name)
    {
        var car = Car(name, Quaternion.identity);
        var colliders = new List<GameObject>();
        var probe = new GameObject("Tire envelope", typeof(MeshCollider));
        Mesh tire = null;
        try
        {
            Transform shell = (Transform)Get(car, "carBody");
            foreach (var filter in shell.GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.sharedMesh || filter.name.Contains("Ink") || filter.name.Contains("Lines")) continue;
                var go = new GameObject("Fender clearance query", typeof(MeshCollider));
                go.transform.SetPositionAndRotation(filter.transform.position, filter.transform.rotation);
                go.transform.localScale = filter.transform.lossyScale;
                go.GetComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
                go.GetComponent<MeshCollider>().enabled = false;
                colliders.Add(go);
            }
            Array wheels = (Array)Get(car, "wheels");
            for (int i = 0; i < wheels.Length; i++)
            {
                object wheel = wheels.GetValue(i);
                float radius = Number(wheel, "radius"), width = Number(wheel, "width");
                tire = TireEnvelope(radius + .003f, width * .5f + .003f);
                var collider = probe.GetComponent<MeshCollider>();
                collider.sharedMesh = tire;
                collider.convex = true;
                collider.enabled = false;
                Vector3 mount = car.transform.TransformPoint((Vector3)Get(wheel, "localMount"));
                Quaternion pose = (Quaternion)Get(wheel, "modelRotation") *
                    Quaternion.FromToRotation(Vector3.right, (Vector3)Get(wheel, "localSpinAxis"));
                float worst = 0f;
                // The worst body-lean corner is conservatively represented by
                // another 12mm of upward tire travel, matching the controller.
                float lockAngle = Number(car, "steeringAngle");
                float sweep = i < 2 ? Mathf.Max(lockAngle,
                    Mathf.Abs((float)Call(car, "GetAckermannAngle", lockAngle, false))) : 0f;
                for (int sample = 0; sample <= 48; sample++)
                {
                    float steer = Mathf.Lerp(-sweep, sweep, sample / 48f);
                    Vector3 center = mount - Vector3.up * (Number(wheel, "minimumLength") - .012f);
                    foreach (var shellCollider in colliders)
                        if (Physics.ComputePenetration(collider, center, Quaternion.Euler(0, steer, 0) * pose,
                            shellCollider.GetComponent<MeshCollider>(), shellCollider.transform.position,
                            shellCollider.transform.rotation, out _, out float depth))
                            worst = Mathf.Max(worst, depth);
                }
                Report.AppendLine($"FENDER: {name} wheel {i}, envelope penetration={worst:F4}m");
                Object.DestroyImmediate(tire);
                tire = null;
            }
        }
        finally
        {
            if (tire) Object.DestroyImmediate(tire);
            Object.DestroyImmediate(probe);
            foreach (var collider in colliders) Object.DestroyImmediate(collider);
            Object.DestroyImmediate(car.gameObject);
        }
    }

    private static Mesh TireEnvelope(float radius, float halfWidth)
    {
        const int segments = 32;
        var vertices = new Vector3[segments * 2];
        var triangles = new List<int>();
        for (int i = 0; i < segments; i++)
        {
            float angle = 2f * Mathf.PI * i / segments;
            float r = radius / Mathf.Cos(Mathf.PI / segments);
            vertices[i] = new Vector3(-halfWidth, Mathf.Cos(angle) * r, Mathf.Sin(angle) * r);
            vertices[i + segments] = vertices[i] + Vector3.right * (halfWidth * 2f);
            int j = (i + 1) % segments;
            triangles.AddRange(new[] { i, j, i + segments, j, j + segments, i + segments });
            if (i > 0 && i < segments - 1)
                triangles.AddRange(new[] { 0, i + 1, i, segments, segments + i, segments + i + 1 });
        }
        var mesh = new Mesh { name = "Conservative full-spin tire envelope" };
        mesh.vertices = vertices;
        mesh.triangles = triangles.ToArray();
        mesh.RecalculateBounds();
        return mesh;
    }
}
