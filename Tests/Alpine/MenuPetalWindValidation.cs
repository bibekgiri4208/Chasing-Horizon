// Run in an isolated Unity project: -executeMethod MenuPetalWindValidation.Run
// Replaces the old landing/contact regression: this effect must stay physics-free.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class MenuPetalWindValidation
{
    private const string Running = "MenuPetalWindValidation.Running";
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static int stage;
    private static MenuDriftingLeaves leaves;
    private static Mesh oldMesh;
    private static GameObject oldBatch;
    private static readonly MethodInfo Advance = typeof(MenuDriftingLeaves).GetMethod("Advance", Private);
    private static readonly FieldInfo MeshField = typeof(MenuDriftingLeaves).GetField("mesh", Private);

    static MenuPetalWindValidation() { EditorApplication.update += Tick; }

    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camera = new GameObject("Wind validation camera", typeof(Camera)).GetComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.15f, .22f, .25f);
        camera.nearClipPlane = .1f;
        camera.farClipPlane = 40f;
        leaves = camera.gameObject.AddComponent<MenuDriftingLeaves>();
        var serialized = new SerializedObject(leaves);
        serialized.FindProperty("leafMaterial").objectReferenceValue =
            AssetDatabase.LoadAssetAtPath<Material>("Assets/Effects/Menu Leaves.mat");
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), "Assets/Petal Wind Validation.unity");
        SessionState.SetBool(Running, true);
        EditorApplication.isPlaying = true;
    }

    private static void Tick()
    {
        if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying ||
            EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        try
        {
            if (stage == 0)
            {
                leaves = UnityEngine.Object.FindAnyObjectByType<MenuDriftingLeaves>();
                int scenes = SceneManager.sceneCount;
                var camera = leaves.GetComponent<Camera>();
                Advance.Invoke(leaves, new object[] { 1f / 60f });
                Capture(camera, "PetalWind-Initial.png");
                CheckParallax(camera);
                int minimumVisible = 64;
                // More than four complete lifetimes, including pause and portrait framing.
                Time.timeScale = 0f;
                for (int frame = 0; frame < 7200; frame++)
                {
                    camera.aspect = frame < 3600 ? 16f / 9f : 9f / 16f;
                    Advance.Invoke(leaves, new object[] { 1f / 60f });
                    if (frame % 120 == 0)
                    {
                        var mesh = (Mesh)MeshField.GetValue(leaves);
                        Require(mesh.vertexCount == 384 && mesh.triangles.Length == 768, "Unexpected mesh budget.");
                        Require(mesh.vertices.All(v => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z)), "Invalid vertex.");
                        int visible = mesh.colors32.Where((c, i) => i % 6 == 0 && c.a > 100).Count();
                        minimumVisible = Mathf.Min(minimumVisible, visible);
                        Require(visible >= 8, "The air volume emptied or all petals faded out.");
                    }
                    if (frame == 600) Capture(camera, "PetalWind-Gust.png");
                }
                Require(SceneManager.sceneCount == scenes, "The effect created another scene.");
                Require(!SceneManager.GetSceneByName("Menu Petal Contacts").IsValid(), "Collision scene was created.");
                Require(leaves.GetComponentsInChildren<Collider>(true).Length == 0, "Petal colliders were created.");
                Require(leaves.GetComponentsInChildren<Renderer>(true).Length == 1, "Expected one batched renderer.");
                CaptureLanterns(camera);
                // Also exercise orthographic sizing and runtime material removal.
                camera.orthographic = true;
                Advance.Invoke(leaves, new object[] { 1f / 60f });
                var materialField = typeof(MenuDriftingLeaves).GetField("leafMaterial", Private);
                var material = materialField.GetValue(leaves);
                materialField.SetValue(leaves, null);
                Advance.Invoke(leaves, new object[] { 1f / 60f });
                Require(!leaves.GetComponentInChildren<MeshRenderer>().enabled, "Missing material left the renderer active.");
                materialField.SetValue(leaves, material);
                oldMesh = (Mesh)MeshField.GetValue(leaves);
                oldBatch = leaves.GetComponentInChildren<MeshRenderer>().gameObject;
                leaves.enabled = false;
                Require(MeshField.GetValue(leaves) == null, "Disable retained the mesh.");
                File.WriteAllText("PetalWindResult.txt", "PASS: 120 simulated seconds while paused; landscape/portrait; " +
                    "orthographic; minimum " + minimumVisible + " visible petals; 64 petals / 256 triangles / one renderer; " +
                    "no colliders or contact scene; near/far parallax; light pink palette; lantern ink shader; material removal; ");
                stage = 1;
                return;
            }
            if (stage == 1)
            {
                Require(!oldMesh && !oldBatch, "Disabled batch was not destroyed.");
                leaves.enabled = true;
                Advance.Invoke(leaves, new object[] { 1f / 60f });
                Require(MeshField.GetValue(leaves) != null, "Re-enable failed to rebuild.");
                Require(leaves.GetComponentsInChildren<MeshRenderer>().Length == 1, "Re-enable duplicated the batch.");
                File.AppendAllText("PetalWindResult.txt", "disable/re-enable cleanup passed.");
                Time.timeScale = 1f;
                SessionState.SetBool(Running, false);
                EditorApplication.Exit(0);
            }
        }
        catch (Exception error)
        {
            File.WriteAllText("PetalWindResult.txt", "FAIL: " + error);
            Debug.LogException(error);
            SessionState.SetBool(Running, false);
            EditorApplication.Exit(1);
        }
    }

    private static void CheckParallax(Camera camera)
    {
        var mesh = (Mesh)MeshField.GetValue(leaves);
        var before = mesh.vertices;
        var matrix = camera.transform.localToWorldMatrix;
        var firstWorld = matrix.MultiplyPoint3x4(before[0]);
        var lastWorld = matrix.MultiplyPoint3x4(before[before.Length - 1]);
        float farX = camera.WorldToViewportPoint(firstWorld).x;
        float nearX = camera.WorldToViewportPoint(lastWorld).x;
        camera.transform.position += Vector3.right * .12f;
        Advance.Invoke(leaves, new object[] { 0f });
        var after = mesh.vertices;
        Require(Vector3.Distance(firstWorld, camera.transform.TransformPoint(after[0])) < .0001f &&
            Vector3.Distance(lastWorld, camera.transform.TransformPoint(after[after.Length - 1])) < .0001f,
            "Leaves followed the camera instead of staying in the air.");
        float farShift = Mathf.Abs(camera.WorldToViewportPoint(firstWorld).x - farX);
        float nearShift = Mathf.Abs(camera.WorldToViewportPoint(lastWorld).x - nearX);
        Require(nearShift > farShift * 4f, "Near and far layers have insufficient parallax.");
        camera.transform.position -= Vector3.right * .12f;
        Advance.Invoke(leaves, new object[] { 0f });
        var colors = mesh.colors32.Where((c, i) => i % 6 == 0).ToArray();
        Require(colors.All(c =>
        {
            Color color = c;
            if (QualitySettings.activeColorSpace == ColorSpace.Linear) color = color.gamma;
            return color.r > .98f && color.g > .76f && color.b > .85f;
        }), "Leaf fill is too dark or saturated.");
    }

    private static void CaptureLanterns(Camera camera)
    {
        var renderer = leaves.GetComponentInChildren<MeshRenderer>();
        renderer.enabled = false;
        camera.aspect = 16f / 9f;
        var paper = AssetDatabase.LoadAssetAtPath<Mesh>("Assets/UI/MainMenu/Shrine/Paper lantern.asset");
        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/UI/MainMenu/Shrine/Outlined lantern paper.mat");
        Require(paper && material, "Missing lantern mesh or ink material.");
        var samples = new GameObject[3];
        for (int i = 0; i < samples.Length; i++)
        {
            samples[i] = new GameObject("Lantern ink sample", typeof(MeshFilter), typeof(MeshRenderer));
            samples[i].GetComponent<MeshFilter>().sharedMesh = paper;
            samples[i].GetComponent<MeshRenderer>().sharedMaterial = material;
            samples[i].transform.position = camera.ViewportToWorldPoint(new Vector3(.22f + i * .29f, .22f, 6f));
            float height = 2f * 6f * Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad);
            samples[i].transform.localScale = Vector3.one * height * (.52f / (1f + i * 2.5f));
            samples[i].transform.rotation = Quaternion.Euler(i * 9f, 13f + i * 39f, i * 7f);
        }
        Capture(camera, "LanternToon-Ink.png");
        Require(!ShaderUtil.ShaderHasError(material.shader), "Lantern ink shader compilation failed.");
        foreach (var sample in samples) UnityEngine.Object.Destroy(sample);
        renderer.enabled = true;
    }

    private static void Capture(Camera camera, string path)
    {
        var target = new RenderTexture(1600, 900, 24);
        var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        camera.targetTexture = target;
        camera.Render();
        var previous = RenderTexture.active;
        RenderTexture.active = target;
        image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
        image.Apply();
        File.WriteAllBytes(path, image.EncodeToPNG());
        RenderTexture.active = previous;
        camera.targetTexture = null;
        target.Release();
        UnityEngine.Object.Destroy(target);
        UnityEngine.Object.Destroy(image);
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Effects/Menu Leaves.shader");
        Require(!ShaderUtil.ShaderHasError(shader), "Petal shader compilation failed.");
    }

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
