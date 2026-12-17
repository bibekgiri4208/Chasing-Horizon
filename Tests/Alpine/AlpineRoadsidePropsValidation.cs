// Runs only after copying to an isolated project's Assets/Editor.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;

[InitializeOnLoad]
public static class AlpineRoadsidePropsValidation
{
    private const string Running = "AlpineRoadsidePropsValidation.Running";
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static AlpineEndlessRoad course;
    private static AlpineRoadsidePost target;
    private static Rigidbody car, debris;
    private static Mesh sharedMesh;
    private static Vector3 startPosition, direction;
    private static Quaternion startRotation;
    private static int stage, frames;
    private static float expiresAt, impactTime;
    private static double deadline;

    static AlpineRoadsidePropsValidation() { EditorApplication.update += Update; }

    public static void Begin()
    {
        try
        {
            File.WriteAllText("RoadsidePropsValidation.txt", "");
            EditorSceneManager.OpenScene(AlpineEndlessBuilder.ScenePath);
            course = UnityEngine.Object.FindAnyObjectByType<AlpineEndlessRoad>();
            var posts = course.GetComponentsInChildren<AlpineRoadsidePost>();
            Require(posts.Length > 20, "Missing streamed roadside posts.");
            sharedMesh = posts[0].GetComponent<MeshFilter>().sharedMesh;
            Require(posts.All(p => p.GetComponent<MeshFilter>().sharedMesh == sharedMesh),
                "Posts do not share their lightweight mesh.");
            Require(sharedMesh.vertexCount == 84, "Post contains extra edge-strip/internal-cap geometry.");
            CheckShell(sharedMesh);
            var properties = new MaterialPropertyBlock();
            posts[0].GetComponent<MeshRenderer>().GetPropertyBlock(properties);
            Require(properties.GetColor("_OutlineColor") == Color.black &&
                properties.GetFloat("_OutlinePixels") > 1, "Missing black post silhouette.");

            var decks = course.GetComponentsInChildren<MeshFilter>().Where(f => f.name == "Wooden Bridge Deck").ToArray();
            var supports = course.GetComponentsInChildren<MeshFilter>()
                .Where(f => f.name == "Timber Bridge Underside Supports").ToArray();
            Require(decks.Length > 0 && supports.Length > 0, "No bridge in the startup road window.");
            foreach (var deck in decks)
                Require(deck.GetComponent<MeshCollider>().sharedMesh == deck.sharedMesh,
                    "Bridge driving/rendered mesh diverged.");
            foreach (var support in supports) CheckShell(support.sharedMesh);
            Require(course.bridgeMaterial.GetFloat("_ToonStrength") == 1 &&
                course.bridgeMaterial.GetFloat("_OutlinePixels") > 1 &&
                course.bridgeMaterial.GetColor("_OutlineColor") == Color.black,
                "Bridge material has no toon/black silhouette treatment.");
            var path = (AlpineRoadPath)typeof(AlpineEndlessRoad).GetField("path", Private).GetValue(course);
            AlpineRenderedSurfaceValidation.Check(course, path);
            Capture(posts[0], decks[0]);

            // Releasing a single streamed chunk must not destroy the geometry
            // used by every surviving post.
            Transform firstChunk = posts[0].transform.parent;
            AlpineMesh.Release(firstChunk.gameObject);
            Require(sharedMesh && posts.Any(p => p && p.transform.parent != firstChunk &&
                p.GetComponent<MeshFilter>().sharedMesh == sharedMesh), "Chunk retirement destroyed the shared post mesh.");
            File.WriteAllText("RoadsidePropsValidation.txt",
                $"Editor: {posts.Length} posts / one 84-vertex mesh; no internal edge geometry; " +
                $"{decks.Length} bridge decks preserve original collision; welded silhouette normals; " +
                "post/bridge captures and exterior-only post pixel check passed; shared-mesh retirement safe.\n");
            SessionState.SetBool(Running, true);
            EditorApplication.isPlaying = true;
        }
        catch (Exception error) { Fail(error); }
    }

    private static void Update()
    {
        if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying || EditorApplication.isCompiling) return;
        try
        {
            if (deadline == 0) deadline = EditorApplication.timeSinceStartup + 180;
            Require(EditorApplication.timeSinceStartup < deadline, "Physics test timed out.");
            course = UnityEngine.Object.FindAnyObjectByType<AlpineEndlessRoad>();
            if (!course || (stage < 4 && !course.StartupReady)) return;
            if (stage == 0)
            {
                if (++frames < 15) return;
                var posts = course.GetComponentsInChildren<AlpineRoadsidePost>();
                Require(posts.All(p => !p.IsKnockedOver && p.GetComponent<Rigidbody>().isKinematic &&
                    p.GetComponent<BoxCollider>().isTrigger), "Untouched posts entered dynamic physics.");
                target = posts[0];
                sharedMesh = target.GetComponent<MeshFilter>().sharedMesh;
                debris = target.GetComponent<Rigidbody>();
                direction = target.transform.forward;
                course.driver.enabled = false;
                car = course.driver.Body;
                car.useGravity = false;
                car.rotation = Quaternion.LookRotation(direction);
                var shape = course.driver.GetComponent<BoxCollider>();
                Vector3 colliderOffset = car.rotation * Vector3.Scale(shape.center, car.transform.lossyScale);
                float nose = shape.size.z * car.transform.lossyScale.z * .5f;
                car.position = target.transform.position + Vector3.up * .55f - direction * (nose + .8f) - colliderOffset;
                car.transform.SetPositionAndRotation(car.position, car.rotation);
                Physics.SyncTransforms();
                car.linearVelocity = direction * 12;
                startPosition = target.transform.position;
                startRotation = target.transform.rotation;
                impactTime = Time.time;
                frames = 0; stage = 1;
                return;
            }
            if (stage == 1)
            {
                Require(Time.time < impactTime + 2, "Real car overlap failed to knock the post away.");
                if (!target.IsKnockedOver) return;
                Require(!debris.isKinematic && debris.useGravity && !target.GetComponent<BoxCollider>().isTrigger,
                    "Struck post did not become collidable gravity-driven debris.");
                Require(debris.linearVelocity.magnitude > 1 && debris.angularVelocity.magnitude > 1,
                    "Struck post did not receive launch/spin.");
                expiresAt = Time.time + 8.5f;
                impactTime = Time.time;
                stage = 2; frames = 0;
                return;
            }
            if (stage == 2)
            {
                // Editor update callbacks are not physics steps. Wait for
                // simulated time, not an arbitrary number of editor callbacks.
                if (Time.time < impactTime + .25f) return;
                float moved = Vector3.Distance(target.transform.position, startPosition);
                float turned = Quaternion.Angle(target.transform.rotation, startRotation);
                Require(moved > .15f && turned > 5,
                    $"Post did not visibly move/tumble: {moved:F3}m / {turned:F1}deg after {Time.time-impactTime:F3}s; " +
                    $"velocity {debris.linearVelocity}, angular {debris.angularVelocity}, kinematic {debris.isKinematic}.");
                Require(Vector3.Dot(car.linearVelocity, direction) > 5, "Breakaway post stopped the car like a barrier.");
                Vector3 before = debris.position;
                typeof(AlpineEndlessRoad).GetMethod("Rebase", Private).Invoke(course, new object[] { new Vector3(128, 0, 128) });
                Require(Vector3.Distance(debris.position, before - new Vector3(128, 0, 128)) < .01f,
                    "Dynamic debris did not follow the floating-origin shift.");
                car.isKinematic = true;
                Time.timeScale = 4;
                stage = 3;
                return;
            }
            if (stage == 3)
            {
                if (Time.time < expiresAt) return;
                Require(!target, "Debris did not expire.");
                Require(sharedMesh && course.GetComponentsInChildren<AlpineRoadsidePost>().Any(),
                    "Debris expiry destroyed shared geometry or unrelated posts.");
                course.enabled = false;
                expiresAt = Time.time + .05f;
                stage = 4; frames = 0;
                return;
            }
            if (Time.time < expiresAt) return;
            Require(!sharedMesh, "Course teardown leaked its shared post mesh.");
            File.AppendAllText("RoadsidePropsValidation.txt",
                "PASS: real moving-car trigger knocks posts into tumbling, collidable debris without blocking the car; " +
                "untouched posts stay planted; floating-origin shift, timed debris expiry, shared-mesh lifetime and course cleanup pass.\n");
            SessionState.SetBool(Running, false);
            Debug.Log(File.ReadAllText("RoadsidePropsValidation.txt"));
            EditorApplication.Exit(0);
        }
        catch (Exception error) { Fail(error); }
    }

    private static void CheckShell(Mesh mesh)
    {
        var shell = new List<Vector3>();
        mesh.GetUVs(1, shell);
        Require(shell.Count == mesh.vertexCount && shell.All(n => n.sqrMagnitude > .9f),
            "Missing independent silhouette normals.");
        var positions = mesh.vertices;
        var welded = new Dictionary<Vector3, Vector3>();
        for (int i = 0; i < positions.Length; i++)
        {
            if (welded.TryGetValue(positions[i], out var normal))
                Require(Vector3.Angle(normal, shell[i]) < .1f, "Outline splits at a colour/triangle boundary.");
            else welded.Add(positions[i], shell[i]);
        }
    }

    private static void Capture(AlpineRoadsidePost post, MeshFilter deck)
    {
        Directory.CreateDirectory("RoadsidePropsCaptures");
        var cameraObject = new GameObject("Props validation camera", typeof(Camera));
        var camera = cameraObject.GetComponent<Camera>();
        camera.CopyFrom(Camera.main);
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
        var model = new GameObject("Isolated post silhouette");
        model.layer = 31;
        model.AddComponent<MeshFilter>().sharedMesh = sharedMesh;
        var renderer = model.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = course.propMaterial;
        var properties = new MaterialPropertyBlock();
        properties.SetColor("_OutlineColor", Color.black);
        properties.SetFloat("_OutlinePixels", 2.25f);
        renderer.SetPropertyBlock(properties);
        model.transform.position = post.transform.position;
        camera.cullingMask = 1 << 31;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.43f, .62f, .78f);
        Aim(model.transform.position + new Vector3(.8f, .55f, -1.8f),
            model.transform.position + Vector3.up * .41f);
        var image = Frame("PostExteriorOnly");
        // Use the render target dimensions (WorldToScreenPoint after readback
        // otherwise uses the Editor game-view size).
        Vector3 viewport = camera.WorldToViewportPoint(model.transform.position + Vector3.up * .32f);
        int y = Mathf.Clamp(Mathf.RoundToInt(viewport.y * image.height), 0, image.height - 1);
        int clusters = 0, inkPixels = 0;
        bool previous = false;
        for (int x = 0; x < image.width; x++)
        {
            Color pixel = image.GetPixel(x, y);
            bool ink = pixel.maxColorComponent < .16f;
            if (ink && !previous) clusters++;
            if (ink) inkPixels++;
            previous = ink;
        }
        Require(clusters == 2 && inkPixels >= 2 && inkPixels <= 12,
            $"Expected only two exterior ink edges across a plain post face; got {clusters} clusters / {inkPixels} pixels.");
        UnityEngine.Object.DestroyImmediate(image);
        UnityEngine.Object.DestroyImmediate(model);
        camera.cullingMask = -1;
        camera.clearFlags = CameraClearFlags.Skybox;
        Vector3 center = deck.GetComponent<MeshRenderer>().bounds.center;
        Aim(center + new Vector3(8, 5, -10), center);
        UnityEngine.Object.DestroyImmediate(Frame("ToonBridgeDeck"));
        Aim(center + new Vector3(10, -1, -6), center - Vector3.up);
        UnityEngine.Object.DestroyImmediate(Frame("ToonBridgeSupports"));
        Require(!ShaderUtil.ShaderHasError(course.bridgeMaterial.shader), "Alpine shader failed compilation.");
        UnityEngine.Object.DestroyImmediate(cameraObject);

        void Aim(Vector3 position, Vector3 target) =>
            camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
        Texture2D Frame(string name)
        {
            var target = new RenderTexture(800, 800, 24);
            camera.targetTexture = target;
            camera.Render(); camera.Render();
            RenderTexture previousTarget = RenderTexture.active;
            RenderTexture.active = target;
            var result = new Texture2D(800, 800, TextureFormat.RGB24, false);
            result.ReadPixels(new Rect(0, 0, 800, 800), 0, 0); result.Apply();
            File.WriteAllBytes("RoadsidePropsCaptures/" + name + ".png", result.EncodeToPNG());
            RenderTexture.active = previousTarget;
            camera.targetTexture = null;
            target.Release(); UnityEngine.Object.DestroyImmediate(target);
            return result;
        }
    }

    private static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
    private static void Fail(Exception error)
    {
        SessionState.SetBool(Running, false);
        File.AppendAllText("RoadsidePropsValidation.txt", "FAIL: " + error);
        Debug.LogException(error);
        EditorApplication.Exit(1);
    }
}
