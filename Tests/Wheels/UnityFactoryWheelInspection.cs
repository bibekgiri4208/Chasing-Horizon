using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Read-only inspection of the original wheel geometry, in a disposable project.
public static class UnityFactoryWheelInspection
{
    private const string Output = "FactoryWheelComparison";
    public static void Run()
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
        Directory.CreateDirectory(Output);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camera = new GameObject("Factory comparison").AddComponent<Camera>();
        camera.orthographic = true;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(27, 30, 37, 255);
        var light = new GameObject("Key").AddComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(30, -40, 0);
        light.intensity = 1.25f;
        var target = new RenderTexture(768, 768, 24);
        camera.targetTexture = target;
        var report = new List<string>();
        string[] names = { "Red Coupe", "Tofu86", "BMW M3", "Roadster", "Lancer_Evo", "Skyline", "Syclone", "Peugeot" };
        foreach (string name in names)
        {
            var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/" + name + ".prefab"));
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            GarageWheels.Apply(car.transform, 1);
            var wheel = car.transform.Find("FR");
            var fitted = wheel.GetComponentsInChildren<MeshFilter>().First(f => f.name == "Equipped drift rim");
            var original = fitted.transform.parent.GetComponent<MeshFilter>();
            var originalMaterial = original.GetComponent<MeshRenderer>().sharedMaterial;
            report.Add("\n" + name + ": " + AssetDatabase.GetAssetPath(original.sharedMesh) + " / " + original.sharedMesh.name);
            report.Add("Material: " + AssetDatabase.GetAssetPath(originalMaterial) + " | shader " + originalMaterial.shader.name +
                " | tint " + originalMaterial.GetColor("_BaseColor") + " | palette " +
                AssetDatabase.GetAssetPath(originalMaterial.GetTexture("_BaseMap")));
            Dump(report, original, fitted.transform, "RIM");
            foreach (var filter in wheel.GetComponentsInChildren<MeshFilter>())
                if (filter.name == "FR" || filter.name == "TireBase")
                    Dump(report, filter, fitted.transform, "TIRE");
            if (name != "Red Coupe" && name != "Tofu86") { Object.DestroyImmediate(car); continue; }
            Vector3 center = fitted.transform.TransformPoint(new Vector3(0, 0, .1f));
            Vector3 axle = fitted.transform.TransformDirection(Vector3.forward).normalized;
            float radius = fitted.transform.TransformVector(Vector3.up).magnitude;
            camera.orthographicSize = radius * 1.5f;
            foreach (float angle in new[] { 0f, 35f, 65f })
            {
                var comparison = new Texture2D(2304, 768, TextureFormat.RGB24, false);
                float a = angle * Mathf.Deg2Rad;
                camera.transform.position = center + axle * radius * (5 * Mathf.Cos(a)) +
                    car.transform.forward * radius * (5 * Mathf.Sin(a)) + Vector3.up * radius * .45f;
                camera.transform.LookAt(center);
                foreach (int option in new[] { 0, 1, 2 })
                {
                    GarageWheels.Apply(car.transform, option);
                    camera.Render(); camera.Render();
                    RenderTexture.active = target;
                    var image = new Texture2D(768, 768, TextureFormat.RGB24, false);
                    image.ReadPixels(new Rect(0, 0, 768, 768), 0, 0);
                    image.Apply();
                    comparison.SetPixels(option * 768, 0, 768, 768, image.GetPixels());
                    Object.DestroyImmediate(image);
                }
                comparison.Apply();
                File.WriteAllBytes(Output + "/" + name + " - Factory vs Six Spoke vs Deep - " + angle + ".png",
                    comparison.EncodeToPNG());
                Object.DestroyImmediate(comparison);
            }
            Object.DestroyImmediate(car);
        }
        File.WriteAllLines(Output + "/Profile.txt", report);
        camera.targetTexture = null;
        RenderTexture.active = null;
        target.Release();
        Object.DestroyImmediate(target);
    }

    private static void Dump(List<string> report, MeshFilter filter, Transform reference, string label)
    {
        var vertices = filter.sharedMesh.vertices;
        var points = vertices.Select(v => reference.InverseTransformPoint(filter.transform.TransformPoint(v))).ToArray();
        report.Add(label + " " + filter.name + " bounds " + filter.sharedMesh.bounds + " vertices " + vertices.Length);
        foreach (var group in points.GroupBy(p => Mathf.RoundToInt(p.z * 1000)).OrderBy(g => g.Key))
            report.Add(string.Format(CultureInfo.InvariantCulture, "  z/W={0:F3}: r/R={1:F4}..{2:F4}, count={3}",
                group.Key / 1000f, group.Min(p => new Vector2(p.x, p.y).magnitude),
                group.Max(p => new Vector2(p.x, p.y).magnitude), group.Count()));
    }
}
