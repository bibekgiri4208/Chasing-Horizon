// Isolated graphics project only. Checks actual opaque/water triangles, not
// just the analytic river plan which can be hidden by a second terrain mesh.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;

public static class AlpineBridgeRiverValidation
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private sealed class Surface
    {
        public string name;
        public Vector3[] points;
        public Color[] colors;
        public int[] indices;
        public Bounds bounds;
    }
    public static void Baseline() => Run(false);
    public static void Validate() => Run(true);

    private static void Run(bool fixedVersion)
    {
        string label = fixedVersion ? "Fixed" : "Baseline";
        try
        {
            EditorSceneManager.OpenScene(AlpineEndlessBuilder.ScenePath);
            var course = UnityEngine.Object.FindAnyObjectByType<AlpineEndlessRoad>();
            var path = (AlpineRoadPath)typeof(AlpineEndlessRoad).GetField("path", Private).GetValue(course);
            var report = new StringBuilder();
            var filters = course.GetComponentsInChildren<MeshFilter>();
            var surfaces = filters.Where(f => f.name == "Faceted Meadow" || f.name == "Distant Ground Continuation" ||
                f.name.StartsWith("Alpine Mountain Range") || f.name == "Turquoise Alpine Water" ||
                f.name == "Distant Water Continuation").Select(f => new Surface {
                    name = f.name, points = f.sharedMesh.vertices.Select(f.transform.TransformPoint).ToArray(),
                    indices = f.sharedMesh.triangles, colors = f.sharedMesh.colors,
                    bounds = f.GetComponent<MeshRenderer>().bounds
                }).ToArray();
            var region = (AlpineLandscape.Region)typeof(AlpineLandscape).GetMethod("RiverPlan",
                BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, new object[] { course.seed, 0 });
            Vector4 window = Shader.GetGlobalVector("_AlpineWaterBounds");
            int absent = 0, blocked = 0, shallow = 0, checkedPoints = 0;
            for (int x = -1600; x <= 1600; x += 8)
            {
                double z = region.RiverCenter(x);
                var water = AlpineLandscape.SampleWater(x, z, course.seed);
                if (!water.river) continue;
                float terrain = float.NegativeInfinity, surface = float.NegativeInfinity, depth = 0;
                foreach (var item in surfaces)
                {
                    bool inside = x >= window.x && x <= window.z && z >= window.y && z <= window.w;
                    if ((item.name == "Faceted Meadow" || item.name == "Turquoise Alpine Water") && !inside) continue;
                    if ((item.name == "Distant Ground Continuation" || item.name == "Distant Water Continuation") && inside) continue;
                    if (!Height(item, x, (float)z, out float h, out float d)) continue;
                    if (item.name.Contains("Water"))
                    { if (h > surface) { surface = h; depth = d; } }
                    else terrain = Mathf.Max(terrain, h);
                }
                checkedPoints++;
                if (float.IsNegativeInfinity(surface)) absent++;
                if (terrain >= water.level - .1f) blocked++;
                if (!float.IsNegativeInfinity(surface) && water.level - terrain < .8f) shallow++;
                if (x % 128 == 0 || (terrain >= water.level - .1f && x % 32 == 0))
                    report.AppendLine($"River x={x}, z={z:F2}: level {water.level:F3}, opaque {terrain:F3}, water {surface:F3}, baked depth {depth:F3}.");
            }
            report.AppendLine($"River: {checkedPoints} centre samples; {absent} missing water; {blocked} blocked by opaque terrain; {shallow} shallow/foam-prone centres.");
            int first = path.Samples.FindIndex(s => s.bridge), last = first;
            while (last + 1 < path.Samples.Count && path.Samples[last + 1].bridge) last++;
            var entry = path.SmoothSample(first - 1, 0);
            var exit = path.SmoothSample(last, 1);
            Physics.SyncTransforms();
            int holes = 0, probes = 0;
            foreach (var end in new[] { (entry, 1f), (exit, -1f) })
                foreach (float side in new[] { -1f, 1f })
                    foreach (float across in new[] { 2.96f, 3.1f, 3.6f, 4.1f })
                        foreach (float along in new[] { -.01f, -.002f, .001f, .002f, .01f, .1f })
                        {
                            Vector3 p = end.Item1.position + end.Item1.Right * (side * across) +
                                end.Item1.forward * (along * end.Item2);
                            probes++;
                            var hits = Physics.RaycastAll(p + Vector3.up * 2, Vector3.down, 4, ~0, QueryTriggerInteraction.Ignore);
                            if (hits.Any(h => h.collider is MeshCollider)) continue;
                            holes++;
                            report.AppendLine("Abutment hole at " + p.ToString("F5") + $" across {side*across:F2}, bridgeward {along:F3}.");
                        }
            report.AppendLine($"Abutments: {holes}/{probes} uncovered shoulder/terrain probes. Entry {entry.position}, exit {exit.position}.");
            AlpineRenderedSurfaceValidation.Check(course, path);
            if (fixedVersion)
            {
                var sampler = typeof(AlpineEndlessRoad).GetMethod("ForestGroundHeight", Private);
                var random = new System.Random(61423);
                float maximum = 0;
                for (int sample = 0; sample < 320; sample++)
                {
                    float x = (sample % 2 == 0 ? -1 : 1) * (360 + (float)random.NextDouble() * 1200);
                    float z = sample < 160 ? (float)region.RiverCenter(x) + (float)random.NextDouble() * 300 - 150 :
                        -480 + (float)random.NextDouble() * 1440;
                    float actual = float.NegativeInfinity;
                    foreach (var item in surfaces)
                        if (!item.name.Contains("Water") && item.name != "Faceted Meadow" &&
                            Height(item, x, z, out float h, out _)) actual = Mathf.Max(actual, h);
                    float expected = (float)sampler.Invoke(course, new object[] { (double)x, (double)z });
                    maximum = Mathf.Max(maximum, Mathf.Abs(expected - actual));
                }
                report.AppendLine($"Forest anchoring: 320 actual adaptive-terrain comparisons; maximum height error {maximum:F6}m.");
                if (maximum > .012f) throw new Exception("Forest sampler no longer matches the rendered river valley.");
                AlpineTerrainSeamValidation.Check(course);
                AlpineTerrainSeamValidation.Write();
                foreach (var infill in course.GetComponentsInChildren<MeshFilter>().Where(f => f.name == "Bridge Abutment Infill"))
                    if (infill.GetComponent<Collider>()) throw new Exception("Visual abutment seal added a vertical physics wall.");
            }
            Capture(course, region, entry, exit, label);
            File.WriteAllText("BridgeRiver" + label + ".txt", report.ToString());
            if (fixedVersion && (absent != 0 || blocked != 0 || shallow != 0 || holes != 0))
                throw new Exception("River/abutment coverage still fails; see BridgeRiverFixed.txt.");
            Debug.Log(report.ToString());
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            File.AppendAllText("BridgeRiver" + label + ".txt", "\nFAIL: " + error);
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    private static bool Height(Surface surface, float x, float z, out float height, out float depth)
    {
        height = float.NegativeInfinity; depth = 0;
        if (x < surface.bounds.min.x || x > surface.bounds.max.x || z < surface.bounds.min.z || z > surface.bounds.max.z) return false;
        var v = surface.points; var indices = surface.indices;
        for (int i = 0; i < indices.Length; i += 3)
        {
            int ia = indices[i], ib = indices[i + 1], ic = indices[i + 2];
            Vector3 a = v[ia], b = v[ib], c = v[ic];
            float area = Cross(b - a, c - a);
            if (Mathf.Abs(area) < .0000001f) continue;
            var p = new Vector3(x, 0, z) - a;
            float u = Cross(p, c - a) / area, w = Cross(b - a, p) / area;
            if (u < -.00001f || w < -.00001f || u + w > 1.00001f) continue;
            float h = a.y * (1 - u - w) + b.y * u + c.y * w;
            if (h < height) continue;
            height = h;
            depth = (surface.colors[ia].r * (1 - u - w) + surface.colors[ib].r * u + surface.colors[ic].r * w) * 8;
        }
        return !float.IsNegativeInfinity(height);
        float Cross(Vector3 a, Vector3 b) => a.x * b.z - a.z * b.x;
    }

    private static void Capture(AlpineEndlessRoad course, AlpineLandscape.Region river,
        AlpineRoadPath.Sample entry, AlpineRoadPath.Sample exit, string label)
    {
        var camera = Camera.main;
        camera.GetComponent<RacingChaseCamera>().enabled = false;
        foreach (var car in UnityEngine.Object.FindObjectsByType<ArcadeCarController>()) car.gameObject.SetActive(false);
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        string folder = "BridgeRiverCaptures/" + label;
        Directory.CreateDirectory(folder);
        Frame("Entry", entry.position + entry.forward * 5 + entry.Right * 4 + Vector3.up * 2,
            entry.position + entry.Right * 2);
        Frame("Exit", exit.position - exit.forward * 5 - exit.Right * 4 + Vector3.up * 2,
            exit.position - exit.Right * 2);
        Vector3 center = (entry.position + exit.position) * .5f;
        foreach (int side in new[] { -1, 1 })
        {
            double x = center.x + side * 180;
            Vector3 aim = new Vector3((float)x, AlpineLandscape.SampleWater(x, river.RiverCenter(x), course.seed).level,
                (float)river.RiverCenter(x));
            Frame(side < 0 ? "RiverLeft" : "RiverRight", center + Vector3.up * 1.8f, aim);
        }
        Frame("RiverOverview", new Vector3(0, center.y + 110, center.z - 160),
            new Vector3(0, center.y, (float)river.riverZ));
        if (ShaderUtil.ShaderHasError(course.waterMaterial.shader)) throw new Exception("Water shader compile error.");
        void Frame(string name, Vector3 position, Vector3 target)
        {
            camera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
            var texture = new RenderTexture(1200, 800, 24);
            camera.targetTexture = texture;
            camera.Render(); camera.Render();
            var previous = RenderTexture.active; RenderTexture.active = texture;
            var image = new Texture2D(1200, 800, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1200, 800), 0, 0); image.Apply();
            File.WriteAllBytes(folder + "/" + name + ".png", image.EncodeToPNG());
            RenderTexture.active = previous; camera.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(image); texture.Release(); UnityEngine.Object.DestroyImmediate(texture);
        }
    }
}
