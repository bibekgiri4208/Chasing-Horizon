using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Copy into a disposable project's Assets/Editor. Inspect never rebuilds assets.
public static class UnityDriftWheelDepthValidation
{
    public static void Inspect() => Capture("WheelDepthBefore");
    public static void CaptureCurrent() => Capture("WheelDepthAfter");
    public static void Run()
    {
        DriftWheelAuthoring.Build();
        Capture("WheelDepthAfter");
    }

    private static void Capture(string folder)
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
        Directory.CreateDirectory(folder);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camera = new GameObject("Depth inspection").AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(27, 30, 37, 255);
        camera.orthographic = true;
        camera.orthographicSize = 1.22f;
        var light = new GameObject("Key").AddComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(30, -40, 0);
        light.intensity = 1.25f;
        var pack = Resources.Load<DriftWheelDefinition>("Garage/DriftWheels");
        var model = new GameObject("Actual rim mesh");
        var filter = model.AddComponent<MeshFilter>();
        var renderer = model.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = pack.materials;
        var wire = new GameObject("Triangle edges");
        var wireFilter = wire.AddComponent<MeshFilter>();
        var wireRenderer = wire.AddComponent<MeshRenderer>();
        var wireMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        wireMaterial.SetColor("_BaseColor", new Color(.25f, .9f, 1, 1));
        wireRenderer.sharedMaterial = wireMaterial;
        var target = new RenderTexture(512, 512, 24);
        camera.targetTexture = target;
        var report = new List<string>();
        int rows = Mathf.CeilToInt(pack.designs.Length / 4f);
        var angledSheet = new Texture2D(2048, rows * 512, TextureFormat.RGB24, false);
        for (int i = 0; i < pack.designs.Length; i++)
        {
            var mesh = pack.designs[i];
            filter.sharedMesh = mesh;
            var positions = mesh.vertices;
            var face = positions.Where((p, n) => mesh.uv2[n].x > .5f).ToArray();
            report.Add($"{mesh.name}: {positions.Length} vertices / {mesh.triangles.Length / 3} triangles; " +
                $"face depth {face.Min(p => p.z):F4} to {face.Max(p => p.z):F4} R; " +
                $"barrel width {mesh.bounds.size.z:F4}; maps: " +
                string.Join(", ", pack.materials.Select(m => m.GetTexture("_BaseMap") ? "TEXTURED" : "solid color")));
            camera.transform.position = new Vector3(3.3f, 1.8f, 4);
            camera.transform.LookAt(Vector3.zero);
            renderer.enabled = true;
            wireRenderer.enabled = false;
            var tile = Render(camera, target);
            angledSheet.SetPixels(i % 4 * 512, (rows - 1 - i / 4) * 512, 512, 512, tile.GetPixels());
            File.WriteAllBytes(Path.Combine(folder, mesh.name + " - angled.png"), tile.EncodeToPNG());
            Object.DestroyImmediate(tile);
            camera.transform.position = new Vector3(4, .55f, .1f);
            camera.transform.LookAt(Vector3.zero);
            tile = Render(camera, target);
            File.WriteAllBytes(Path.Combine(folder, mesh.name + " - side.png"), tile.EncodeToPNG());
            Object.DestroyImmediate(tile);
            var indices = mesh.triangles;
            var edges = new List<int>();
            for (int t = 0; t < indices.Length; t += 3)
                for (int edge = 0; edge < 3; edge++)
                { edges.Add(indices[t + edge]); edges.Add(indices[t + (edge + 1) % 3]); }
            var wireMesh = new Mesh { vertices = positions };
            wireMesh.SetIndices(edges, MeshTopology.Lines, 0);
            wireFilter.sharedMesh = wireMesh;
            renderer.enabled = false;
            wireRenderer.enabled = true;
            camera.transform.position = new Vector3(3.3f, 1.8f, 4);
            camera.transform.LookAt(Vector3.zero);
            tile = Render(camera, target);
            File.WriteAllBytes(Path.Combine(folder, mesh.name + " - wireframe.png"), tile.EncodeToPNG());
            Object.DestroyImmediate(tile);
            Object.DestroyImmediate(wireMesh);
        }
        angledSheet.Apply();
        File.WriteAllBytes(Path.Combine(folder, "All rims - angled.png"), angledSheet.EncodeToPNG());
        Object.DestroyImmediate(angledSheet);
        Object.DestroyImmediate(model);
        Object.DestroyImmediate(wire);
        Object.DestroyImmediate(wireMaterial);
        var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/Red Coupe.prefab"));
        car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        for (int option = 1; option < GarageWheels.Count; option++)
        {
            GarageWheels.Apply(car.transform, option);
            var mount = car.transform.Find("FR");
            var fitted = mount.GetComponentsInChildren<MeshFilter>().First(f => f.name == "Equipped drift rim");
            Vector3 center = fitted.transform.TransformPoint(new Vector3(0, 0, .1f));
            Vector3 axle = fitted.transform.TransformDirection(Vector3.forward).normalized;
            float radius = fitted.transform.TransformVector(Vector3.up).magnitude;
            camera.orthographicSize = radius * 1.5f;
            camera.transform.position = center + axle * radius * 5 + car.transform.forward * radius * 3 +
                Vector3.up * radius * .9f;
            camera.transform.LookAt(center);
            var tile = Render(camera, target);
            File.WriteAllBytes(Path.Combine(folder, GarageWheels.Name(option) + " - fitted.png"), tile.EncodeToPNG());
            Object.DestroyImmediate(tile);
            var original = fitted.transform.parent.GetComponent<MeshFilter>().sharedMesh.bounds;
            report.Add($"{GarageWheels.Name(option)} fitted: original local rim {original.size}; " +
                $"world R {radius:F4}, width {fitted.transform.TransformVector(Vector3.forward).magnitude:F4}");
        }
        File.WriteAllLines(Path.Combine(folder, "Geometry.txt"), report);
        RenderTexture.active = null;
        camera.targetTexture = null;
        target.Release();
        Object.DestroyImmediate(target);
        Object.DestroyImmediate(car);
    }

    private static Texture2D Render(Camera camera, RenderTexture target)
    {
        camera.Render();
        camera.Render();
        RenderTexture.active = target;
        var tile = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        tile.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
        tile.Apply();
        return tile;
    }
}
