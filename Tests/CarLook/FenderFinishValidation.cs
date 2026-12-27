// Copy into Assets/Editor of an isolated graphics-enabled project.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class FenderFinishValidation
{
    private const string Output = "FenderFinish";
    private static readonly StringBuilder Report = new StringBuilder();
    private sealed class Original
    {
        internal Vector3[] points;
        internal int bolts;
        internal string guid;
        internal float width;
    }
    private static readonly Dictionary<string, Original> Originals = new Dictionary<string, Original>();

    public static void Run()
    {
        try
        {
            Require(Application.isBatchMode, "Use an isolated editor.");
            Directory.CreateDirectory(Output);
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GraphicsSettings.defaultRenderPipeline = QualitySettings.renderPipeline =
                AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.4f;
            sun.transform.rotation = Quaternion.Euler(43, 145, 0);
            var camera = new GameObject("Fender detail camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.38f,.44f,.49f);
            camera.fieldOfView = 36; camera.nearClipPlane = .03f;
            camera.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var prefabs = Directory.GetFiles("Assets/Prefab/Cars", "*.prefab")
                .ToDictionary(p => p, File.ReadAllText);
            Capture(camera, "Before", false);
            FenderFinishAuthoring.Apply();
            Capture(camera, "After", true);
            int kits = ((GarageCar[])Enum.GetValues(typeof(GarageCar))).Sum(car => GarageBodyKit.CountFor(car) - 1);
            Require(Originals.Count == kits * 4, "All four fenders of each supported kit covered.");
            foreach (var prefab in prefabs) Require(File.ReadAllText(prefab.Key) == prefab.Value, prefab.Key + ": exact stock prefab preserved.");
            var paths = File.ReadAllLines("Library/FenderFinishMeshes.txt").Concat(File.ReadAllLines("Library/FenderFinishPrefabs.txt")).ToArray();
            var snapshots = paths.ToDictionary(p => p, File.ReadAllText);
            FenderFinishAuthoring.Apply();
            foreach (var path in paths) Require(File.ReadAllText(path) == snapshots[path], path + ": second finish is a no-op.");
            var shader = Shader.Find("Chasing Horizon/Matte Facets Ink");
            Require(shader.isSupported && !ShaderUtil.GetShaderMessages(shader).Any(m => m.severity.ToString() == "Error"), "Body/detail shader compiles.");
            File.WriteAllText(Output + "/Result.txt", "PASS\n" + Report);
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Directory.CreateDirectory(Output);
            File.WriteAllText(Output + "/Result.txt", "FAIL\n" + Report + error);
            Debug.LogException(error); EditorApplication.Exit(1);
        }
    }

    private static void Capture(Camera camera, string stage, bool check)
    {
        var captured = new HashSet<string>();
        FenderFinishAuthoring.Visit((car, part) =>
        {
            var shape = new FenderFinishAuthoring.Shape(part);
            if (!check)
            {
                Originals[part.path] = new Original {
                    points = shape.islands[shape.shell].SelectMany(f => new[] { f.a, f.b, f.c })
                        .Distinct().Select(i => shape.points[i]).ToArray(),
                    bolts = shape.Heads().Count, guid = AssetDatabase.AssetPathToGUID(part.path),
                    width = shape.points.Max(p => p.x * part.sign) };
            }
            else
            {
                FenderFinishAuthoring.Validate(part.mesh);
                Require(AssetDatabase.AssetPathToGUID(part.path) == Originals[part.path].guid, part.path + ": mesh GUID preserved.");
                Require(shape.Heads().Count == Originals[part.path].bolts, part.path + ": original hardware count/style preserved.");
                Require(shape.points.Max(p => p.x * part.sign) < Originals[part.path].width + .016f,
                    part.path + ": fitted skin/hardware stays inside the original flare envelope plus 16 mm.");
                Require(FenderFinishAuthoring.MaximumBodyOverlap(part) < .00015f,
                    part.path + ": exact projected triangle intersections show no chassis poking through the flare.");
                var renderer = part.filter.GetComponent<MeshRenderer>();
                Require(renderer.sharedMaterials.Length == part.mesh.subMeshCount &&
                    renderer.sharedMaterials.Last().name == "Fitted Fender Contact Shade", part.path + ": fitted contact material is bound.");
                if (shape.Heads().Count > 0) Require(renderer.sharedMaterials[2].name == "Bevelled Steel Fasteners", part.path + ": dedicated bright fastener material.");
                var rows = part.mesh.vertices.GroupBy(p => new Vector2Int(Mathf.RoundToInt(p.y * 1000000), Mathf.RoundToInt(p.z * 1000000)))
                    .ToDictionary(g => g.Key, g => g.Select(p => p.x).ToArray());
                foreach (var p in Originals[part.path].points)
                {
                    if (!rows.TryGetValue(new Vector2Int(Mathf.RoundToInt(p.y * 1000000), Mathf.RoundToInt(p.z * 1000000)), out var xs) ||
                        xs.Min(x => Mathf.Abs(x - p.x)) > .12f)
                        throw new InvalidOperationException(part.path + ": wheel-opening/liner profile changed.");
                }
                Report.AppendLine(part.path + ": original wheel-opening/liner Y/Z profile retained; transverse skin fitted outside the chassis.");
            }
            if (part.sign > 0) return;
            string axle = part.filter.name.Contains("Front") ? "Front" : "Rear";
            string key = part.car + "-" + part.option + "-" + axle;
            if (!captured.Add(key)) return;
            var bounds = part.filter.GetComponent<Renderer>().bounds;
            camera.transform.position = bounds.center + new Vector3(-1.2f,.45f,.65f).normalized *
                Mathf.Max(bounds.size.y,bounds.size.z) * 1.65f;
            camera.transform.LookAt(bounds.center + Vector3.up * .025f);
            Frame(camera, Output + "/" + stage + "-" + key + "-Close.png");
            if (axle != "Front") return;
            var all = car.GetComponentsInChildren<MeshRenderer>().Where(r => r.name != "Toon Panel Lines").ToArray();
            var whole = all[0].bounds;
            foreach (var renderer in all) whole.Encapsulate(renderer.bounds);
            camera.transform.position = whole.center + new Vector3(-1.1f,.75f,1.6f).normalized * whole.size.z * 1.65f;
            camera.transform.LookAt(whole.center);
            Frame(camera, Output + "/" + stage + "-" + part.car + "-" + part.option + "-Whole.png");
        });
    }

    private static void Frame(Camera camera, string path)
    {
        var target = RenderTexture.GetTemporary(1120, 760, 24, RenderTextureFormat.ARGB32);
        var previous = RenderTexture.active;
        var texture = new Texture2D(1120, 760, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target; camera.Render(); camera.Render();
            RenderTexture.active = target;
            texture.ReadPixels(new Rect(0,0,1120,760),0,0); texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = null; RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target); Object.DestroyImmediate(texture);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        Report.AppendLine(message);
    }
}
