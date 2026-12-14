// Copy to Assets/Editor in an isolated project; see README.md.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class UnitySuspensionChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly StringBuilder Report = new StringBuilder();
    private static int failures;
    private static readonly string[] Cars = { "Red Coupe", "Tofu86", "BMW M3", "Roadster", "Lancer_Evo", "Skyline" };
    private static object Get(object obj, string field) => obj.GetType().GetField(field, Private | BindingFlags.Public).GetValue(obj);
    private static float Number(object obj, string field) => (float)Get(obj, field);
    private static void Set(object obj, string field, object value) =>
        obj.GetType().GetField(field, Private | BindingFlags.Public).SetValue(obj, value);
    private static object Call(object obj, string method, params object[] args) =>
        obj.GetType().GetMethod(method, Private).Invoke(obj, args);
    private static void Check(bool success, string message)
    {
        if (!success) failures++;
        Report.AppendLine((success ? "PASS: " : "FAIL: ") + message);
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
                RestAndLanding(name, .01f, Quaternion.Euler(8f, 0f, -6f));
            }
            IndependentTravel();
            UnevenRoad();
            OriginalGeometry();
            PanelInkEncoding();
            Presentation();
            ContactAlignment();
            MovingGround();
            BodyWeight();
            BumpStop();
            ResetAndOrigin();
            if (failures > 0) exit = 1;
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

    // Optional graphical batch pass, without -nographics. Copy the unmodified
    // prefabs (without their .meta files) into Assets/Editor/SuspensionBefore.
    public static void Capture()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use an isolated batch-mode project.");
        Directory.CreateDirectory("SuspensionPreviews");
        foreach (string name in Cars)
        foreach (bool before in new[] { true, false })
        foreach (bool widebody in new[] { false, true })
        {
            if (widebody && (before || name == "Lancer_Evo")) continue;
            string path = before ? "Assets/Editor/SuspensionBefore/" : "Assets/Prefab/Cars/";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path + name + ".prefab");
            var go = Object.Instantiate(prefab);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var controller = go.GetComponent<ArcadeCarController>();
            controller.enabled = false;
            if (widebody)
            {
                var type = name == "Red Coupe" ? GarageCar.RedCoupe : name == "Tofu86" ? GarageCar.Tofu86 :
                    name == "BMW M3" ? GarageCar.BmwM3 : name == "Roadster" ? GarageCar.Roadster : GarageCar.Skyline;
                GarageBodyKit.Apply(go.transform, type, GarageBodyKit.Widebody);
            }
            Call(controller, "Awake");
            foreach (object wheel in (IEnumerable)Get(controller, "wheels"))
            {
                float min = Number(wheel, "minimumLength");
                Set(wheel, "previousLength", min);
                Set(wheel, "suspensionLength", min);
                Set(wheel, "visualLength", min);
            }
            Call(controller, "UpdateWheelVisuals", .02f, .5f);
            var scripts = go.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = scripts.Length - 1; i >= 0; i--) Object.DestroyImmediate(scripts[i]);
            foreach (var collider in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);
            foreach (var rigidbody in go.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rigidbody);
            var preview = new PreviewRenderUtility();
            try
            {
                preview.AddSingleGO(go);
                preview.cameraFieldOfView = 29;
                preview.camera.nearClipPlane = .02f;
                preview.camera.farClipPlane = 30;
                preview.camera.clearFlags = CameraClearFlags.SolidColor;
                preview.camera.backgroundColor = new Color(.18f, .21f, .25f);
                preview.ambientColor = new Color(.55f, .55f, .55f);
                preview.lights[0].intensity = 1.4f;
                preview.lights[0].transform.rotation = Quaternion.Euler(40, -35, 0);
                preview.lights[1].intensity = .6f;
                preview.lights[1].transform.rotation = Quaternion.Euler(20, 140, 0);
                preview.camera.transform.position = new Vector3(3.3f, 1.25f, 4.5f);
                preview.camera.transform.LookAt(new Vector3(0, .3f, 0));
                preview.BeginStaticPreview(new Rect(0, 0, 1000, 700));
                preview.Render(true);
                var image = preview.EndStaticPreview();
                File.WriteAllBytes("SuspensionPreviews/" + name + (widebody ? " Widebody" : "") + (before ? " Before" : " After") + ".png", image.EncodeToPNG());
                Object.DestroyImmediate(image);
            }
            finally { preview.Cleanup(); }
        }
        EditorApplication.Exit(0);
    }

    private static GameObject Floor(Quaternion rotation)
    {
        var floor = new GameObject("Suspension test road", typeof(BoxCollider));
        floor.transform.SetPositionAndRotation(-(rotation * Vector3.up) * .5f, rotation);
        floor.GetComponent<BoxCollider>().size = new Vector3(100f, 1f, 100f);
        return floor;
    }

    private static ArcadeCarController Car(string name, Quaternion rotation, bool widebody = false)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/" + name + ".prefab");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetPositionAndRotation(rotation * Vector3.up * .5f, rotation);
        var car = go.GetComponent<ArcadeCarController>();
        car.enabled = false;
        if (widebody)
        {
            var type = name == "Red Coupe" ? GarageCar.RedCoupe : name == "Tofu86" ? GarageCar.Tofu86 :
                name == "BMW M3" ? GarageCar.BmwM3 : name == "Roadster" ? GarageCar.Roadster : GarageCar.Skyline;
            Check(GarageBodyKit.Apply(go.transform, type, GarageBodyKit.Widebody), name + " kit fits before suspension initialization");
        }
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
                name + " settles without bouncing on " + (rotation == Quaternion.identity ? "flat" : "banked") +
                $" road (v={car.Body.linearVelocity}, angular={car.Body.angularVelocity})");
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
            bump.SetActive(false);
            for (int i = 0; i < 200; i++) Tick(car, .02f);
            Array wheels = (Array)Get(car, "wheels");
            Vector3 mount = (Vector3)Call(car, "PhysicsMount", wheels.GetValue(0));
            bump.transform.position = new Vector3(mount.x, .025f, mount.z);
            bump.GetComponent<BoxCollider>().size = new Vector3(.35f, .05f, .4f);
            bump.SetActive(true);
            Physics.SyncTransforms();
            Call(car, "FixedUpdate");
            float left = Number(wheels.GetValue(0), "suspensionLength");
            float right = Number(wheels.GetValue(1), "suspensionLength");
            Check(left < right - .015f, $"A one-wheel bump compresses that strut independently (L={left:F4}, R={right:F4}, mount={mount})");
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

    private static void UnevenRoad()
    {
        const int rows = 1751;
        var points = new Vector3[rows * 2];
        var indices = new int[(rows - 1) * 6];
        for (int i = 0; i < rows; i++)
        {
            float z = -10f + i * .08f;
            float y = .025f * (1 - Mathf.Cos(z * Mathf.PI * 2 / 2.8f)) + .015f * Mathf.Sin(z * .6f);
            points[i * 2] = new Vector3(-6, y, z);
            points[i * 2 + 1] = new Vector3(6, y, z);
            if (i == rows - 1) continue;
            int v = i * 2, t = i * 6;
            indices[t] = v; indices[t + 1] = v + 2; indices[t + 2] = v + 1;
            indices[t + 3] = v + 1; indices[t + 4] = v + 2; indices[t + 5] = v + 3;
        }
        var mesh = new Mesh { vertices = points, triangles = indices };
        mesh.RecalculateNormals();
        var road = new GameObject("Repeated uneven road", typeof(MeshCollider));
        road.GetComponent<MeshCollider>().sharedMesh = mesh;
        var car = Car("Red Coupe", Quaternion.identity);
        try
        {
            for (int i = 0; i < 150; i++) Tick(car, .02f);
            float support = 0f, roll = 0f, verticalSpeed = 0f;
            for (int i = 0; i < 400; i++)
            {
                Set(car, "accelerator", 1f); Set(car, "throttle", 1f);
                Tick(car, .02f);
                support += car.GroundedFraction;
                roll = Mathf.Max(roll, Vector3.Angle(car.transform.up, Vector3.up));
                verticalSpeed = Mathf.Max(verticalSpeed, Mathf.Abs(car.Body.linearVelocity.y));
            }
            Check(car.Body.position.z > 20f, "Vehicle drives across repeated physical road bumps");
            Check(support / 400 > .65f && roll < 8f && verticalSpeed < 2.5f,
                $"Uneven-road suspension remains controlled (support={support / 400:F2}, tilt={roll:F2}deg, vertical={verticalSpeed:F2}m/s)");
        }
        finally { Object.DestroyImmediate(car.gameObject); Object.DestroyImmediate(road); Object.DestroyImmediate(mesh); }
    }

    private static void OriginalGeometry()
    {
        foreach (string name in Cars)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Editor/SuspensionBefore/" + name + ".prefab");
            if (!prefab) { Report.AppendLine("INFO: no original-prefab snapshot; chassis fit comparison skipped."); return; }
            var before = Object.Instantiate(prefab);
            before.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var original = before.GetComponent<ArcadeCarController>();
            original.enabled = false;
            Call(original, "Awake");
            var after = Car(name, Quaternion.identity);
            try
            {
                var a = before.GetComponent<BoxCollider>();
                var b = after.GetComponent<BoxCollider>();
                Check((a.center - b.center).sqrMagnitude < 1e-10f && (a.size - b.size).sqrMagnitude < 1e-10f,
                    name + " original fitted chassis collider is preserved");
                Check((original.Body.inertiaTensor - after.Body.inertiaTensor).sqrMagnitude < .00001f &&
                    original.Body.centerOfMass == after.Body.centerOfMass, name + " original mass properties are preserved");
            }
            finally { Object.DestroyImmediate(before); Object.DestroyImmediate(after.gameObject); }
        }
    }

    private static void PanelInkEncoding()
    {
        foreach (string name in Cars)
        foreach (bool kit in new[] { false, true })
        {
            if (kit && name == "Lancer_Evo") continue;
            var car = Car(name, Quaternion.identity, kit);
            try
            {
                bool valid = true;
                foreach (var filter in car.GetComponentsInChildren<MeshFilter>(true))
                {
                    var renderer = filter.GetComponent<MeshRenderer>();
                    if (!renderer || !renderer.sharedMaterial ||
                        renderer.sharedMaterial.shader.name != "Chasing Horizon/Car Panel Ink") continue;
                    Mesh mesh = filter.sharedMesh;
                    Vector3[] points = mesh.vertices;
                    var others = new List<Vector3>();
                    var sides = new List<Vector2>();
                    mesh.GetUVs(0, others); mesh.GetUVs(3, sides);
                    int[] triangles = mesh.triangles;
                    valid &= triangles.Length % 6 == 0 && others.Count == points.Length && sides.Count == points.Length;
                    for (int edge = 0; edge < triangles.Length && valid; edge += 6)
                    {
                        int a = triangles[edge], b = triangles[edge + 1], c = triangles[edge + 2], d = triangles[edge + 5];
                        valid &= points[a] == points[b] && points[c] == points[d] &&
                            others[a] == points[c] && others[c] == points[a] &&
                            sides[a] == new Vector2(1, -1) && sides[b] == new Vector2(1, 1) &&
                            sides[c] == new Vector2(-1, -1) && sides[d] == new Vector2(-1, 1);
                    }
                }
                Check(valid, name + (kit ? " Widebody" : " Factory") + " preserves panel-ink endpoint/side encoding");
            }
            finally { Object.DestroyImmediate(car.gameObject); }
        }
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

    private static void FenderSweep(string name, bool widebody = false)
    {
        var car = Car(name, Quaternion.identity, widebody);
        name += widebody ? " Widebody" : " Factory";
        var colliders = new List<GameObject>();
        var meshes = new List<Mesh>();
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
                // Queries against one-sided bodywork otherwise ignore the back
                // face encountered by a tire rising from underneath the fender.
                Mesh twoSided = DoubleSided(filter.sharedMesh);
                meshes.Add(twoSided);
                go.GetComponent<MeshCollider>().cookingOptions = MeshColliderCookingOptions.CookForFasterSimulation |
                    MeshColliderCookingOptions.UseFastMidphase;
                go.GetComponent<MeshCollider>().sharedMesh = twoSided;
                colliders.Add(go);
            }
            Array wheels = (Array)Get(car, "wheels");
            for (int i = 0; i < wheels.Length; i++)
            {
                object wheel = wheels.GetValue(i);
                tire = ConservativeTireEnvelope(car, wheel);
                var collider = probe.GetComponent<MeshCollider>();
                collider.sharedMesh = tire;
                collider.convex = true;
                var control = new GameObject("Penetration positive control", typeof(BoxCollider));
                try
                {
                    Check(Physics.ComputePenetration(collider, Vector3.zero, Quaternion.identity,
                        control.GetComponent<BoxCollider>(), Vector3.zero, Quaternion.identity, out _, out _),
                        name + " tire-envelope query positive control");
                }
                finally { Object.DestroyImmediate(control); }
                Vector3 mount = car.transform.TransformPoint((Vector3)Get(wheel, "localMount"));
                Vector3 spinAxis = (Quaternion)Get(wheel, "modelRotation") * (Vector3)Get(wheel, "localSpinAxis");
                float worst = 0f;
                // The worst body-lean corner is conservatively represented by
                // another 12mm of upward tire travel, matching the controller.
                float lockAngle = Number(car, "steeringAngle");
                float sweep = i < 2 ? Mathf.Max(lockAngle,
                    Mathf.Abs((float)Call(car, "GetAckermannAngle", lockAngle, false))) : 0f;
                for (int sample = 0; sample <= 48; sample++)
                {
                    float steer = Mathf.Lerp(-sweep, sweep, sample / 48f);
                    for (int spin = 0; spin < 8; spin++)
                    for (int travel = 0; travel < 3; travel++)
                    {
                        float length = Mathf.Lerp(Number(wheel, "minimumLength") - .012f,
                            Number(wheel, "maximumLength") + .012f, travel * .5f);
                        Vector3 center = mount - Vector3.up * length;
                        Quaternion pose = Quaternion.Euler(0, steer, 0) * Quaternion.AngleAxis(spin * 45f, spinAxis);
                        foreach (var shellCollider in colliders)
                            if (Physics.ComputePenetration(collider, center, pose,
                                shellCollider.GetComponent<MeshCollider>(), shellCollider.transform.position,
                                shellCollider.transform.rotation, out _, out float depth))
                                worst = Mathf.Max(worst, depth);
                    }
                }
                Report.AppendLine($"FENDER: {name} wheel {i}, envelope penetration={worst:F4}m");
                Check(worst <= .0005f, name + " wheel " + i + " clears bodywork across full travel, spin and steering sweep");
                Object.DestroyImmediate(tire);
                tire = null;
            }
        }
        finally
        {
            if (tire) Object.DestroyImmediate(tire);
            Object.DestroyImmediate(probe);
            foreach (var collider in colliders) Object.DestroyImmediate(collider);
            foreach (var mesh in meshes) Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(car.gameObject);
        }
    }

    private static Mesh DoubleSided(Mesh source)
    {
        using var data = MeshUtility.AcquireReadOnlyMeshData(source);
        using var vertices = new NativeArray<Vector3>(data[0].vertexCount, Allocator.Temp);
        data[0].GetVertices(vertices);
        var indices = new List<int>();
        for (int submesh = 0; submesh < data[0].subMeshCount; submesh++)
        {
            using var native = new NativeArray<int>(data[0].GetSubMesh(submesh).indexCount, Allocator.Temp);
            data[0].GetIndices(native, submesh);
            for (int j = 0; j < native.Length; j += 3)
                indices.AddRange(new[] { native[j], native[j + 1], native[j + 2], native[j + 2], native[j + 1], native[j] });
        }
        var result = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        result.SetVertices(vertices);
        result.SetTriangles(indices, 0);
        return result;
    }

    private static Mesh ConservativeTireEnvelope(ArcadeCarController car, object wheel)
    {
        var visual = (Transform)Get(wheel, "visual");
        Vector3 center = car.transform.TransformPoint((Vector3)Get(wheel, "localRestCenter"));
        Vector3 axis = ((Quaternion)Get(wheel, "modelRotation") * (Vector3)Get(wheel, "localSpinAxis")).normalized;
        float halfWidth = 0, radius = 0;
        foreach (var filter in visual.GetComponentsInChildren<MeshFilter>())
        {
            using var data = MeshUtility.AcquireReadOnlyMeshData(filter.sharedMesh);
            using var native = new NativeArray<Vector3>(data[0].vertexCount, Allocator.Temp);
            data[0].GetVertices(native);
            foreach (var vertex in native)
            {
                Vector3 point = Quaternion.Inverse(car.transform.rotation) * (filter.transform.TransformPoint(vertex) - center);
                halfWidth = Mathf.Max(halfWidth, Mathf.Abs(Vector3.Dot(point, axis)));
                radius = Mathf.Max(radius, Vector3.ProjectOnPlane(point, axis).magnitude);
            }
        }
        // Circumscribe, never inscribe, the actual tire/rim vertices. A bounded
        // 32-sided cylinder avoids PhysX's 256-face partial-hull fallback on the
        // detailed imported meshes, which could otherwise under-report overlap.
        const int sides = 32;
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        Quaternion rotation = Quaternion.FromToRotation(Vector3.right, axis);
        radius = (radius + .001f) / Mathf.Cos(Mathf.PI / sides);
        halfWidth += .001f;
        for (int i = 0; i < sides; i++)
        {
            float angle = i * Mathf.PI * 2 / sides;
            Vector3 p = new Vector3(-halfWidth, Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
            vertices.Add(rotation * p);
            vertices.Add(rotation * (p + Vector3.right * (halfWidth * 2)));
            int a = i * 2, b = (i + 1) % sides * 2;
            triangles.AddRange(new[] { a, b, a + 1, b, b + 1, a + 1 });
            if (i > 0 && i < sides - 1)
                triangles.AddRange(new[] { 0, a + 2, a, 1, a + 1, a + 3 });
        }
        var result = new Mesh { name = "Conservative full-spin tire envelope" };
        result.SetVertices(vertices);
        result.SetTriangles(triangles, 0);
        return result;
    }

}
