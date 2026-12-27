using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Copy into Assets/Editor of a silent disposable project.
public static class UnityParkingLeavesValidation
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly List<string> Results = new();
    private static readonly string Output = Path.Combine(Path.GetTempPath(), "opencode");

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use an isolated batch-mode project.");
        try
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
            var menu = Object.FindAnyObjectByType<MainMenuController>();
            var camera = menu.menuCamera;
            var leaves = camera.GetComponent<MenuDriftingLeaves>();
            Require(leaves && leaves.enabled, "Existing Main Camera leaf component is active.");
            camera.aspect = 1672f / 941f;
            menu.FrameShowcase();
            var mist = Object.FindAnyObjectByType<MenuMistClouds>();
            if (mist) mist.PreviewAtTime(0);
            var lot = GameObject.Find("Sakura Parking Lot");
            var atmosphere = lot.GetComponent<AlpineAtmosphere>();
            if (atmosphere) atmosphere.wind = Vector2.zero;
            foreach (var renderer in lot.GetComponentsInChildren<MeshRenderer>())
            {
                var material = renderer.sharedMaterial;
                if (material && material.HasProperty("_WeatherTime")) material.SetFloat("_WeatherTime", 0);
            }

            leaves.enabled = false;
            Capture("parking-leaves-before.png");
            leaves.enabled = true;
            leaves.PreviewAtTime(0);
            Capture("parking-leaves-after.png");
            ValidateFrame(leaves);
            var settled = Field<Mesh>(leaves, "groundMesh");
            Vector3[] initialGround = settled.vertices;
            Vector3[] initialAir = Field<Mesh>(leaves, "mesh").vertices;
            int expected = new SerializedObject(leaves).FindProperty("fallenLeafCount").intValue;
            Require(settled.vertexCount == expected * 6, "All configured fallen leaves fit in the visible lot.");
            Results.Add(expected + " settled green leaves in one cached batch; no colliders or physics simulation.");
            Require(expected <= 90, "Default ground scatter stays sparse.");
            int foreground = 0, parkingBays = 0;
            Transform groundSpace = Field<MeshRenderer>(leaves, "groundRenderer").transform;
            for (int i = 0; i < initialGround.Length; i += 6)
            {
                Vector3 center = (initialGround[i + 1] + initialGround[i + 4]) * .5f;
                float y = camera.WorldToViewportPoint(groundSpace.TransformPoint(center)).y;
                if (y < .18f) foreground++;
                if (y > .28f) parkingBays++;
            }
            Require(foreground < expected * .45f, "Ground leaves are not concentrated in the foreground.");
            Require(parkingBays >= expected * .25f, "Farther parking bays receive a meaningful share of the ground leaves.");
            Results.Add("Sparse depth distribution: " + foreground + " foreground leaves, " +
                parkingBays + " leaves in the farther parking-bay band.");
            int airborne = new SerializedObject(leaves).FindProperty("leafCount").intValue;
            Require(airborne <= 18, "Airborne leaf count stays subtle, not a dense shower.");
            Results.Add(airborne + " airborne leaves; upper-frame coverage is included.");

            leaves.PreviewAtTime(12);
            Capture("parking-leaves-drifting.png");
            ValidateFrame(leaves);
            Vector3[] laterGround = settled.vertices;
            Require(initialGround.Length == laterGround.Length, "Settled leaf count remains unchanged.");
            for (int i = 0; i < initialGround.Length; i++)
                Require(initialGround[i] == laterGround[i], "Already-fallen leaves remain completely still.");
            Vector3[] laterAir = Field<Mesh>(leaves, "mesh").vertices;
            int moved = 0;
            for (int i = 0; i < laterAir.Length; i++)
                if ((laterAir[i] - initialAir[i]).sqrMagnitude > .0001f) moved++;
            Require(moved > laterAir.Length / 2, "Windborne leaves visibly drift and flutter.");
            Results.Add("Drift changes the airborne mesh while the ground mesh stays fixed.");

            var advance = typeof(MenuDriftingLeaves).GetMethod("Advance", Private);
            int upperSamples = 0, samples = 0;
            for (int frame = 0; frame < 3600; frame++)
            {
                advance.Invoke(leaves, new object[] { 1f / 60f });
                if (frame % 60 == 0)
                {
                    ValidateFrame(leaves);
                    samples++;
                    if (UpperLeaves(leaves) > 0) upperSamples++;
                }
            }
            Require(upperSamples >= samples / 2, "Leaves drift through the upper frame regularly, not only near the road.");
            Results.Add("60 simulated seconds: every airborne leaf stays inside the Main Camera frustum.");
            Results.Add("Visible upper-frame leaves in " + upperSamples + "/" + samples + " sampled seconds.");
            ValidateCarChanges(menu, leaves);

            var otherObject = new GameObject("Unrelated camera validation");
            var other = otherObject.AddComponent<Camera>();
            other.CopyFrom(camera);
            other.transform.SetPositionAndRotation(camera.transform.position, camera.transform.rotation);
            other.enabled = false;
            other.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            leaves.enabled = false;
            Color32[] off = Render(other);
            leaves.enabled = true;
            leaves.PreviewAtTime(0);
            Render(camera); // Populate both batches before checking camera isolation.
            Color32[] on = Render(other);
            int different = 0;
            for (int i = 0; i < on.Length; i++)
                if (Mathf.Abs(on[i].r - off[i].r) + Mathf.Abs(on[i].g - off[i].g) + Mathf.Abs(on[i].b - off[i].b) > 6)
                    different++;
            Require(different < 20, "Leaves must not render through another camera: " + different + " changed pixels.");
            Object.DestroyImmediate(otherObject);
            Results.Add("Unrelated-camera render is unchanged; no leaf batches leak into other cameras.");

            float aspect = camera.aspect;
            foreach (float framing in new[] { 16f / 9f, 4f / 3f, 9f / 16f })
            {
                camera.aspect = framing;
                menu.FrameShowcase();
                Render(camera);
                ValidateFrame(leaves);
            }
            camera.aspect = aspect;
            menu.FrameShowcase();
            leaves.PreviewAtTime(0);
            Capture("parking-leaves-after.png");
            var airRenderer = Field<MeshRenderer>(leaves, "leafRenderer");
            var groundRenderer = Field<MeshRenderer>(leaves, "groundRenderer");
            Require(airRenderer && groundRenderer, "Exactly two reusable batches exist.");
            Require(!airRenderer.enabled && !groundRenderer.enabled, "Batches are hidden outside the Main Camera render.");
            Require(!ShaderUtil.ShaderHasError(airRenderer.sharedMaterial.shader), "Leaf shader compiles.");
            Require(leaves.GetComponentsInChildren<Collider>(true).Length == 0, "No airborne physics/colliders.");
            leaves.enabled = false;
            Require(!airRenderer && !groundRenderer, "Disable releases both batches immediately in edit mode.");
            Require(!Field<Mesh>(leaves, "mesh") && !Field<Mesh>(leaves, "groundMesh"), "Disable releases both meshes.");
            Results.Add("Landscape/4:3/portrait framing, camera-only rendering, shader compilation and cleanup pass.");
            Results.Add("PASS: green ground scatter and drifting leaves are limited to the visible parking-lot frame.");
            File.WriteAllLines("ParkingLeavesValidation.result", Results);
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Results.Add("FAIL: " + error);
            File.WriteAllLines("ParkingLeavesValidation.result", Results);
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    private static void ValidateFrame(MenuDriftingLeaves leaves)
    {
        var camera = leaves.GetComponent<Camera>();
        foreach (string name in new[] { "mesh", "groundMesh" })
        {
            Mesh mesh = Field<Mesh>(leaves, name);
            Require(mesh && mesh.vertexCount > 0, name + " is populated.");
            Transform space = name == "mesh" ? leaves.transform : Field<MeshRenderer>(leaves, "groundRenderer").transform;
            foreach (Vector3 vertex in mesh.vertices)
            {
                Vector3 world = space.TransformPoint(vertex);
                Vector3 p = camera.WorldToViewportPoint(world);
                Require(float.IsFinite(p.x) && float.IsFinite(p.y) && float.IsFinite(p.z), "Finite vertices.");
                Require(p.z > camera.nearClipPlane && p.z < camera.farClipPlane &&
                    p.x >= 0 && p.x <= 1 && p.y >= 0 && p.y <= 1, name + " has an off-frame vertex: " + p);
                if (name == "groundMesh" && Field<Transform>(leaves, "clearanceCar"))
                {
                    Vector3 carPoint = Field<Matrix4x4>(leaves, "worldToCar").MultiplyPoint3x4(world);
                    Require(!Field<Rect>(leaves, "carFootprint").Contains(new Vector2(carPoint.x, carPoint.z)),
                        "No part of a ground leaf may lie beneath the car or tires.");
                }
            }
            foreach (Color32 color in mesh.colors32)
                Require(color.g > color.r && color.g > color.b, "Leaves use a green palette.");
        }
    }

    private static int UpperLeaves(MenuDriftingLeaves leaves)
    {
        var mesh = Field<Mesh>(leaves, "mesh");
        Vector3[] vertices = mesh.vertices;
        Color32[] colors = mesh.colors32;
        var camera = leaves.GetComponent<Camera>();
        int count = 0;
        for (int i = 0; i < vertices.Length; i += 6)
        {
            Vector3 center = (vertices[i + 1] + vertices[i + 4]) * .5f;
            float y = camera.WorldToViewportPoint(leaves.transform.TransformPoint(center)).y;
            if (colors[i].a > 35 && y > .76f) count++;
        }
        return count;
    }

    private static void ValidateCarChanges(MainMenuController menu, MenuDriftingLeaves leaves)
    {
        Transform original = menu.displayCar;
        original.gameObject.SetActive(false);
        int checkedCars = 0;
        try
        {
            foreach (var car in new[] { menu.redShowcase, menu.tofuShowcase, menu.bmwShowcase, menu.roadsterShowcase,
                menu.lancerShowcase, menu.skylineShowcase, menu.sycloneShowcase, menu.peugeotShowcase,
                menu.porsche911Showcase, menu.dodgeViperShowcase })
            {
                if (!car) continue;
                bool active = car.gameObject.activeSelf;
                Quaternion rotation = car.rotation;
                try
                {
                    menu.displayCar = car;
                    car.gameObject.SetActive(true);
                    foreach (float yaw in new[] { 0f, 30f })
                    {
                        car.rotation = rotation * Quaternion.Euler(0, yaw, 0);
                        leaves.PreviewAtTime(0);
                        Render(menu.menuCamera);
                        Require(Field<Transform>(leaves, "clearanceCar") == car, "Exclusion follows the selected vehicle.");
                        ValidateFrame(leaves);
                    }
                    checkedCars++;
                }
                finally
                {
                    car.rotation = rotation;
                    car.gameObject.SetActive(active);
                }
            }
        }
        finally
        {
            menu.displayCar = original;
            original.gameObject.SetActive(true);
            leaves.PreviewAtTime(0);
            Render(menu.menuCamera);
        }
        Require(checkedCars == Enum.GetValues(typeof(GarageCar)).Length, "All selectable showcase cars have been checked.");
        Results.Add("No ground leaves beneath any selectable showcase car, including a 30-degree rotation.");
    }

    private static T Field<T>(object target, string name) =>
        (T)typeof(MenuDriftingLeaves).GetField(name, Private).GetValue(target);

    private static void Capture(string name)
    {
        MainMenuBuilder.CapturePreview();
        File.Copy(Path.Combine(Output, "chasing-horizon-main-menu.png"), name, true);
    }

    private static Color32[] Render(Camera camera)
    {
        var target = new RenderTexture(640, 360, 24);
        var texture = new Texture2D(640, 360, TextureFormat.RGB24, false);
        RenderTexture previous = RenderTexture.active;
        RenderTexture previousTarget = camera.targetTexture;
        try
        {
            camera.targetTexture = target;
            camera.Render();
            camera.Render();
            RenderTexture.active = target;
            texture.ReadPixels(new Rect(0, 0, 640, 360), 0, 0);
            texture.Apply();
            return texture.GetPixels32();
        }
        finally
        {
            camera.targetTexture = previousTarget;
            RenderTexture.active = previous;
            target.Release();
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(texture);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
