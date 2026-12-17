// Copied into an isolated project's Assets/Editor; never drives the open editor.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

public static class AlpinePostCameraValidation
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly MethodInfo Avoid = typeof(RacingChaseCamera).GetMethod("AvoidObstacles", Private);
    private static readonly MethodInfo Tick = typeof(RacingChaseCamera).GetMethod("UpdateCamera", Private);
    private static readonly MethodInfo FreeLook = typeof(RacingChaseCamera).GetMethod("SetFreeLook", Private);
    private static readonly MethodInfo Orbit = typeof(RacingChaseCamera).GetMethod("ApplyOrbitLook", Private);

    public static void Run()
    {
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/Red Coupe.prefab");
            var car = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var target = car.GetComponent<ArcadeCarController>();
            var camera = new GameObject("Camera regression", typeof(Camera), typeof(RacingChaseCamera))
                .GetComponent<RacingChaseCamera>();
            camera.SetTarget(target);
            Vector3 origin = Vector3.up * .5f;
            Vector3 desired = camera.transform.position;
            float range = Vector3.Distance(origin, desired);
            Vector3 direction = (desired - origin).normalized;
            Require(range > 3, "Invalid chase-camera baseline.");

            var post = new GameObject("Solid knocked reflector", typeof(AlpineRoadsidePost), typeof(Rigidbody));
            var body = post.GetComponent<Rigidbody>();
            body.useGravity = false;
            body.mass = 3;
            var child = new GameObject("Post collider");
            child.transform.SetParent(post.transform, false);
            var shape = child.AddComponent<BoxCollider>();
            shape.size = new Vector3(.12f, .82f, .12f);
            post.transform.position = origin + direction * .75f;
            Physics.SyncTransforms();
            var hits = Physics.SphereCastAll(origin, .25f, direction, range, ~0, QueryTriggerInteraction.Ignore);
            var poleHit = hits.First(h => h.collider == shape);
            float oldRange = Mathf.Max(.05f, poleHit.distance - .1f);
            Require(oldRange < 1, "Fixture did not reproduce the post collapsing the camera into the car.");
            CheckRange(Resolve(desired), range, "Solid post");

            // Newly planted triggers remain ignored as before.
            shape.isTrigger = true;
            Physics.SyncTransforms();
            CheckRange(Resolve(desired), range, "Planted post trigger");
            shape.isTrigger = false;

            // Exercise the actual chase update, with debris crossing the arm
            // near the car, farther away, and in changing tumble orientations.
            for (int frame = 0; frame < 120; frame++)
            {
                float t = frame / 119f;
                post.transform.position = origin + direction * Mathf.Lerp(.45f, 3.3f, t);
                post.transform.rotation = Quaternion.Euler(t * 270, t * 90, t * 120);
                Physics.SyncTransforms();
                Tick.Invoke(camera, new object[] { 1f / 60 });
                CheckRange(camera.transform.position, range, "Moving/tumbling post during chase");
            }

            FreeLook.Invoke(camera, new object[] { true, false });
            Orbit.Invoke(camera, new object[] { new Vector2(110, -15) });
            for (int frame = 0; frame < 120; frame++) Tick.Invoke(camera, new object[] { 1f / 60 });
            desired = camera.transform.position;
            direction = (desired - origin).normalized;
            post.transform.position = origin + direction * .75f;
            Physics.SyncTransforms();
            for (int frame = 0; frame < 60; frame++)
            {
                Tick.Invoke(camera, new object[] { 1f / 60 });
                CheckRange(camera.transform.position, range, "Post during free look");
            }

            // Only reflectors are excluded. Real static and dynamic obstacles
            // must still retract the camera, even with a post in front of them.
            desired = origin + direction * range;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Real camera obstruction";
            wall.transform.SetPositionAndRotation(origin + direction * 2.5f, Quaternion.LookRotation(direction));
            wall.transform.localScale = new Vector3(3, 3, .1f);
            Physics.SyncTransforms();
            float wallRange = Vector3.Distance(origin, Resolve(desired));
            Require(wallRange > 1.7f && wallRange < 2.5f, "Static wall avoidance was disabled or the post still blocked it.");
            var wallBody = wall.AddComponent<Rigidbody>();
            wallBody.useGravity = false;
            Physics.SyncTransforms();
            float dynamicRange = Vector3.Distance(origin, Resolve(desired));
            Require(Mathf.Abs(dynamicRange - wallRange) < .01f, "Unrelated rigidbody obstacles were also excluded.");
            wall.SetActive(false);
            Physics.SyncTransforms();
            for (int frame = 0; frame < 120; frame++) Tick.Invoke(camera, new object[] { 1f / 60 });
            CheckRange(camera.transform.position, range, "Recovery after real obstruction");

            string report = $"PASS: reproduced solid-post obstruction that previously shortened the arm to {oldRange:F3}m; " +
                $"fixed arm stays at {range:F3}m with solid/trigger posts, child colliders, 120 moving/tumbling chase updates " +
                $"and 60 free-look updates. Real static/dynamic walls still retract to {wallRange:F3}m and recover normally. " +
                "Post colliders/rigidbody physics remain enabled.";
            File.WriteAllText("PostCameraValidation.txt", report);
            Debug.Log(report);
            EditorApplication.Exit(0);

            Vector3 Resolve(Vector3 position) => (Vector3)Avoid.Invoke(camera, new object[] { position, 1f / 60, true });
            void CheckRange(Vector3 position, float expected, string label) =>
                Require(Mathf.Abs(Vector3.Distance(origin, position) - expected) < .02f, label + " pulled the camera into the car.");
        }
        catch (Exception error)
        {
            File.WriteAllText("PostCameraValidation.txt", "FAIL: " + error);
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
}
