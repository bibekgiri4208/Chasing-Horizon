using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using static RedCoupeWidebodyAuthoring;
using Object = UnityEngine.Object;

// Editor-only native mesh bake. The factory prefab, physics and existing widebody stay untouched.
public static class SycloneDragSpecAuthoring
{
    public const string Output = "Assets/3D Models/Cars/Syclone Drag Spec";
    public const string KitFolder = Output + "/Reference Kit";
    public const string ResourcePath = "Assets/Resources/Garage/SycloneDragSpec.asset";
    public const int PartCount = 13;
    internal const float FenderLipHalfWidth = .588f;
    private const float Bottom = .055f, Width = .65f;
    private static readonly string[] Wheels = { "FL", "FR", "RL", "RR" };
    private static readonly float[] PipeZ = { -.24f, -.32f, -.40f };
    internal static readonly float[] ScoopStations = { .72f, .75f, .79f, .83f, .88f, .93f, .98f, 1.035f, 1.075f };

    private static List<Bounds> Cuts() => new List<Bounds> {
        Limits(new Vector3(-3, -3, 1.16f), new Vector3(3, .335f, 3)),
        Limits(new Vector3(-3, -3, -3), new Vector3(3, .335f, -1.12f))
    };

    private static Model StockWidthFender(CoupeSurface surface, Vector3 wheel, float radius, int sign)
    {
        // Stock-width arch trim with deep closed inboard returns, not a widebody overfender.
        var m = new Model();
        const int segments = 28, rows = 5;
        var grid = new Vector3[segments + 1, rows];
        var inside = new Vector3[segments + 1, rows];
        float[] offsets = { .060f, .052f, .030f, .008f, .003f };
        float outer = FenderLipHalfWidth;
        for (int i = 0; i <= segments; i++)
        {
            float a = Mathf.Lerp(-22, 202, i / (float)segments) * Mathf.Deg2Rad;
            float sy = Mathf.Sin(a), sz = Mathf.Cos(a), opening = radius + .016f;
            float mountY = wheel.y + sy * (opening + offsets[0]);
            float mountZ = wheel.z + sz * (opening + offsets[0]);
            float drop = 0;
            if (sy > .15f && surface.Ray(new Vector3(sign * .45f, 3, mountZ), Vector3.down, out var shoulder))
                drop = Mathf.Max(0, mountY - Mathf.Max(wheel.y + sy * (opening + .025f), shoulder.y - .005f));
            float stock = surface.Side(sign, mountY - drop, mountZ, .54f);
            float[] x = { stock + .002f, stock + .006f, outer - .006f, outer, outer - .010f };
            for (int j = 0; j < rows; j++)
            {
                grid[i, j] = new Vector3(sign * x[j],
                    wheel.y + sy * (opening + offsets[j]) - drop * (j < 2 ? 1 : j == 2 ? .5f : 0),
                    wheel.z + sz * (opening + offsets[j]));
                inside[i, j] = BodyKitFenderLinerAuthoring.InsidePoint(grid[i, j], wheel, radius, sign, j / (float)(rows - 1));
            }
        }
        for (int i = 0; i < segments; i++)
        {
            for (int j = 0; j < rows - 1; j++)
            {
                var outward = j == 3 ? new Vector3(0, wheel.y - grid[i, j].y, wheel.z - grid[i, j].z) :
                    Vector3.right * sign;
                m.Quad(grid[i, j], grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1],
                    outward, 3);
                m.Quad(inside[i, j], inside[i, j + 1], inside[i + 1, j + 1], inside[i + 1, j],
                    -outward, 3);
            }
            foreach (int j in new[] { 0, rows - 1 })
            {
                var radial = new Vector3(0, grid[i, j].y - wheel.y, grid[i, j].z - wheel.z);
                m.Quad(grid[i, j], inside[i, j], inside[i + 1, j], grid[i + 1, j],
                    radial * (j == 0 ? 1 : -1), j == 0 ? 1 : 3);
            }
        }
        foreach (int i in new[] { 0, segments })
            for (int j = 0; j < rows - 1; j++)
                m.Quad(grid[i, j], grid[i, j + 1], inside[i, j + 1], inside[i, j],
                    new Vector3(0, Mathf.Sin((i == 0 ? -22 : 202) * Mathf.Deg2Rad + Mathf.PI * .5f),
                        Mathf.Cos((i == 0 ? -22 : 202) * Mathf.Deg2Rad + Mathf.PI * .5f)) * (i == 0 ? -1 : 1), 3);
        return m;
    }

    internal static float ScoopWidth(float z) => ScoopValue(z, new[] { .175f, .184f, .192f, .184f });

    private static float ScoopValue(float z, float[] values)
    {
        float[] controls = { .72f, .79f, 1.035f, 1.075f };
        for (int i = 0; i < controls.Length - 1; i++)
            if (z <= controls[i + 1]) return Mathf.Lerp(values[i], values[i + 1], Mathf.InverseLerp(controls[i], controls[i + 1], z));
        return values[values.Length - 1];
    }

    private static Model Scoop(CoupeSurface surface)
    {
        var m = new Model();
        // Low rear ramp, broad raised crown, chamfered rectangular forward-facing mouth.
        Vector2[] section = { new Vector2(-1, 0), new Vector2(1, 0), new Vector2(1, .65f),
            new Vector2(.82f, 1), new Vector2(-.82f, 1), new Vector2(-1, .65f) };
        Vector3 P(int i, int j, bool inner = false)
        {
            var p = section[j];
            float z = ScoopStations[i] + (inner && i == 0 ? .015f : 0);
            float x = p.x * (ScoopWidth(z) - (inner ? .012f : 0));
            float height = ScoopValue(z, new[] { .025f, .125f, .142f, .124f });
            // Each side of the flange is sampled on the actual hood, not its centerline.
            return new Vector3(x, surface.Top(x, z) - .002f + (inner ? .012f : 0) +
                p.y * (height - (inner ? .024f : 0)), z);
        }
        int last = ScoopStations.Length - 1;
        for (int i = 0; i < last; i++)
            for (int j = 0; j < section.Length; j++)
            {
                int k = (j + 1) % section.Length;
                var outward = new Vector3((section[j].x + section[k].x) * .5f,
                    (section[j].y + section[k].y) * .5f - .4f, 0);
                m.Quad(P(i, j), P(i + 1, j), P(i + 1, k), P(i, k), outward, 3);
                m.Quad(P(i, j, true), P(i, k, true), P(i + 1, k, true), P(i + 1, j, true), -outward, 1);
            }
        for (int j = 0; j < section.Length; j++)
        {
            int k = (j + 1) % section.Length;
            m.Quad(P(last, j), P(last, k), P(last, k, true), P(last, j, true), Vector3.forward, 3);
        }
        foreach (bool inner in new[] { false, true })
        {
            var center = Enumerable.Range(0, section.Length).Select(j => P(0, j, inner))
                .Aggregate(Vector3.zero, (sum, point) => sum + point) / section.Length;
            for (int j = 0; j < section.Length; j++)
                m.Triangle(center, P(0, j, inner), P(0, (j + 1) % section.Length, inner),
                    inner ? Vector3.forward : Vector3.back, inner ? 1 : 3);
        }
        foreach (int sign in new[] { -1, 1 })
        {
            float x = sign * .36f, z = 1.12f, y = surface.Top(x, z);
            m.Tube(new Vector3(x, y + .001f, z), new Vector3(x, y + .007f, z), .020f, 0, 16, 2);
            m.Tube(new Vector3(x, y + .006f, z), new Vector3(x, y + .022f, z), .005f, 0, 8, 2);
            m.Tube(new Vector3(x - .013f, y + .015f, z), new Vector3(x + .013f, y + .015f, z), .003f, 0, 8, 2);
        }
        return m;
    }

    private static Model Skirt(int sign, float front, float rear)
    {
        var m = new Model();
        m.Prism(new[] { new Vector2(rear, Bottom), new Vector2(front, Bottom),
            new Vector2(front, Bottom + .082f), new Vector2(rear, Bottom + .082f) },
            new Vector3(sign * .566f, 0, 0), Vector3.forward, Vector3.up, .065f, 3);
        m.Box(new Vector3(sign * .586f, Bottom + .002f, (front + rear) * .5f),
            new Vector3(.10f, .016f, front - rear + .012f), 3);
        // Heat shield under the three polished, hollow side-exit pipes.
        m.Box(new Vector3(sign * .604f, Bottom + .050f, -.32f), new Vector3(.012f, .094f, .282f), 1);
        return m;
    }

    private static Model Pipes(int sign)
    {
        var m = new Model();
        foreach (float z in PipeZ)
        {
            var end = new Vector3(sign * .661f, Bottom + .056f, z);
            var start = end - Vector3.right * sign * .17f + Vector3.forward * .045f;
            m.Tube(start, end, .036f, .028f, 24, 2);
            var axis = (end - start).normalized;
            m.Tube(end - axis * .004f, end + axis * .004f, .038f, .028f, 24, 2);
            m.Tube(start, start + axis * .002f, .0275f, 0, 24, 1);
        }
        return m;
    }

    private static Model CabSpoiler(CoupeSurface surface)
    {
        var m = new Model();
        // Short roof-edge lip, contained within the cab's width, with close-fitting side returns.
        float roof = surface.Top(0, -.145f);
        m.Prism(new[] { new Vector2(-.135f, roof - .008f), new Vector2(-.235f, roof + .004f),
            new Vector2(-.25f, roof + .023f), new Vector2(-.155f, roof + .018f) },
            Vector3.zero, Vector3.forward, Vector3.up, .91f, 0);
        foreach (int sign in new[] { -1, 1 })
            m.Prism(new[] { new Vector2(-.135f, roof - .008f), new Vector2(-.25f, roof + .023f),
                new Vector2(-.235f, roof - .105f), new Vector2(-.205f, roof - .10f) },
                new Vector3(sign * .439f, 0, 0), Vector3.forward, Vector3.up, .026f, 0);
        m.Box(new Vector3(0, roof + .006f, -.249f), new Vector3(.19f, .016f, .006f), 4);
        return m;
    }

    private static Model RearValance()
    {
        var source = AssetDatabase.LoadAssetAtPath<Mesh>(KitFolder + "/Meshes/Syclone Drag Exhaust Stripped Source.asset");
        var skin = CutShell(source, new List<Bounds> {
            Limits(new Vector3(-3, .335f, -3), new Vector3(3, 3, 3)),
            Limits(new Vector3(-3, -3, -1.12f), new Vector3(3, 3, 3)),
            Limits(new Vector3(-3, -3, -3), new Vector3(3, .215f, 3))
        });
        var m = new Model();
        m.AppendMesh(skin); Object.DestroyImmediate(skin);
        m.Box(new Vector3(0, .244f, -1.405f), new Vector3(1.24f, .092f, .062f), 3);
        // Shallow stepped valance: no widebody's long horizontal corner shelves.
        foreach (int sign in new[] { -1, 1 })
        {
            m.Prism(new[] { new Vector2(sign * .48f, .21f), new Vector2(sign * .615f, .21f),
                new Vector2(sign * .637f, .067f), new Vector2(sign * .535f, .067f) },
                new Vector3(0, 0, -1.410f), Vector3.right, Vector3.up, .062f, 3);
            m.Prism(new[] { new Vector2(sign * .155f, .205f), new Vector2(sign * .225f, .205f),
                new Vector2(sign * .26f, .073f), new Vector2(sign * .15f, .073f) },
                new Vector3(0, 0, -1.410f), Vector3.right, Vector3.up, .062f, 3);
            m.Prism(new[] { new Vector2(-1.13f, .19f), new Vector2(-1.42f, .19f),
                new Vector2(-1.44f, .068f), new Vector2(-1.19f, .10f) },
                new Vector3(sign * .606f, 0, 0), Vector3.forward, Vector3.up, .055f, 3);
        }
        foreach (float x in new[] { -.39f, 0, .39f })
        {
            m.Box(new Vector3(x, .142f, -1.390f), new Vector3(.235f, .102f, .016f), 1);
        }
        foreach (int sign in new[] { -1, 1 })
            m.Box(new Vector3(sign * .425f, .267f, -1.441f), new Vector3(.17f, .020f, .008f), 4);
        return m;
    }

    [MenuItem("Tools/Chasing Horizon/Syclone Drag Spec/Refine Saved Rear Valance")]
    public static void RefineSavedRearValance()
    {
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(KitFolder + "/Meshes/Low Drag Rear Bumper.asset");
        if (!saved) throw new InvalidOperationException("Bake the Drag Spec kit first.");
        var report = new StringBuilder();
        var replacement = RearValance().Mesh(saved.name);
        ValidateMesh(replacement, report);
        EditorUtility.CopySerialized(replacement, saved);
        EditorUtility.SetDirty(saved);
        Object.DestroyImmediate(replacement);
        AssetDatabase.SaveAssets();
        var car = PrefabUtility.LoadPrefabContents(KitFolder + "/Syclone Drag Spec - Inspection.prefab");
        try
        {
            var kit = car.transform.Find("Car body/Syclone Reference Drag Spec Kit");
            // Prefab import caches can still hold the pre-refinement mesh snapshot.
            kit.Find("Low Drag Rear Bumper").GetComponent<MeshFilter>().sharedMesh = saved;
            ValidateFit(car, kit, report, PartCount);
            SycloneWidebodyAuthoring.Views(car, KitFolder + "/Previews/Syclone Drag Spec");
            File.AppendAllText(KitFolder + "/README.md", "\nFinal shallow stepped rear-valance refinement:\n" + report);
            AssetDatabase.Refresh();
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
        Debug.Log("SYCLONE DRAG SPEC REAR VALANCE REFINEMENT PASSED");
    }

    // Update native assets in place so existing parts, Garage saves and staged GUIDs remain valid.
    [MenuItem("Tools/Chasing Horizon/Syclone Drag Spec/Repair Reference Fit and Restore Original Wheels")]
    public static void RepairReferenceFit() => RepairReferenceFit(false);

    [MenuItem("Tools/Chasing Horizon/Syclone Drag Spec/Refit Stock Width Wheel Fenders")]
    public static void RefitStockWidthFenders() => RepairReferenceFit(true);

    private static void RepairReferenceFit(bool fendersOnly)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Repair outside Play Mode.");
        var definition = AssetDatabase.LoadAssetAtPath<SycloneBodyKitDefinition>(ResourcePath);
        if (!definition) throw new InvalidOperationException("Bake the Drag Spec kit first.");
        var stock = PrefabUtility.LoadPrefabContents(SycloneWidebodyAuthoring.Source);
        var inspection = PrefabUtility.LoadPrefabContents(KitFolder + "/Syclone Drag Spec - Inspection.prefab");
        var renderedMeshes = new List<(string name, Mesh mesh)>();
        Mesh source = null;
        try
        {
            stock.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            inspection.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            source = SycloneWidebodyAuthoring.VehicleMesh(stock);
            var surface = new CoupeSurface(source, .55f);
            var kit = inspection.transform.Find("Car body/Syclone Reference Drag Spec Kit");
            var report = new StringBuilder("Syclone Drag Spec reference-fit repair\n");
            void Replace(Model model, string name)
            {
                var saved = AssetDatabase.LoadAssetAtPath<Mesh>(KitFolder + "/Meshes/" + name + ".asset");
                if (!saved) throw new InvalidOperationException("Missing persistent mesh: " + name);
                var replacement = model.Mesh(name);
                ValidateMesh(replacement, report);
                SycloneDragSpecValidation.ValidateClosedSolid(replacement);
                EditorUtility.CopySerialized(replacement, saved);
                EditorUtility.SetDirty(saved);
                kit.Find(name).GetComponent<MeshFilter>().sharedMesh = saved;
                renderedMeshes.Add((name, replacement));
            }
            var front = stock.transform.Find("FR").localPosition;
            var rear = stock.transform.Find("RR").localPosition;
            float radius = stock.transform.Find("FR").GetComponent<Renderer>().bounds.extents.y;
            foreach (int sign in new[] { -1, 1 })
            {
                string side = sign < 0 ? "Left" : "Right";
                Replace(StockWidthFender(surface, front, radius, sign), side + " Smooth Front Drag Fender");
                Replace(StockWidthFender(surface, rear, radius, sign), side + " Smooth Rear Drag Fender");
            }
            if (!fendersOnly)
            {
                Replace(Scoop(surface), "High Rise Hood Scoop and Hood Pins");
                Replace(CabSpoiler(surface), "Paintable Cab Hatch Spoiler");
                definition.wheelMeshes = Array.Empty<Mesh>();
                definition.wheelMaterials = Array.Empty<Material>();
                definition.wheelOffsets = new Vector3[4];
                definition.wheelScaleMultipliers = Enumerable.Repeat(Vector3.one, 4).ToArray();
                EditorUtility.SetDirty(definition);
                foreach (string name in Wheels)
                {
                    var original = stock.transform.Find(name);
                    var wheel = inspection.transform.Find(name);
                    wheel.SetLocalPositionAndRotation(original.localPosition, original.localRotation);
                    wheel.localScale = original.localScale;
                    wheel.GetComponent<MeshFilter>().sharedMesh = original.GetComponent<MeshFilter>().sharedMesh;
                    wheel.GetComponent<Renderer>().sharedMaterials = original.GetComponent<Renderer>().sharedMaterials;
                    foreach (var r in wheel.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r.transform == wheel) continue;
                        var sourceRenderer = original.GetComponentsInChildren<Renderer>(true).Single(s => s.name == r.name);
                        r.enabled = sourceRenderer.enabled;
                    }
                }
            }
            ValidateFit(inspection, kit, report, PartCount);
            SycloneDragSpecValidation.ValidateReferenceFit(inspection, surface);
            if (!fendersOnly)
                PrefabUtility.SaveAsPrefabAsset(inspection, KitFolder + "/Syclone Drag Spec - Inspection.prefab");
            AssetDatabase.SaveAssets();
            // Saving native assets can re-import cached prefab snapshots. Render the
            // exact freshly validated geometry, after saving persistent references.
            foreach (var entry in renderedMeshes)
                kit.Find(entry.name).GetComponent<MeshFilter>().sharedMesh = entry.mesh;
            SycloneWidebodyAuthoring.Views(inspection, KitFolder + "/Previews/Syclone Drag Spec", true);
            SycloneDragSpecValidation.RenderSurfaceInspection(inspection);
            File.WriteAllText("Library/SycloneDragSpecReferenceFit.result",
                "PASS: stock-width close-fitting wheel-arch fenders (0.588 half-width); original wheel meshes/materials/rims/stance; four closed wheel-arch fenders; closed hood-conforming intake; compact cab spoiler; low rear and underside inspection views.\n" + report);
            AssetDatabase.Refresh();
            Debug.Log("SYCLONE DRAG SPEC REFERENCE FIT REPAIR PASSED");
        }
        finally
        {
            foreach (var entry in renderedMeshes) Object.DestroyImmediate(entry.mesh);
            if (source) Object.DestroyImmediate(source);
            PrefabUtility.UnloadPrefabContents(stock);
            PrefabUtility.UnloadPrefabContents(inspection);
        }
    }

    [MenuItem("Tools/Chasing Horizon/Syclone Drag Spec/Generate and Connect Complete Kit")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Bake outside Play Mode.");
        if (AssetDatabase.IsValidFolder(Output) || File.Exists(ResourcePath))
            throw new InvalidOperationException("Preserve the existing Drag Spec assets before rebuilding.");
        foreach (string folder in new[] { "Meshes", "Parts", "Previews" }) Directory.CreateDirectory(KitFolder + "/" + folder);
        AssetDatabase.Refresh();
        var car = PrefabUtility.LoadPrefabContents(SycloneWidebodyAuthoring.Source);
        Mesh source = null;
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            car.name = "Syclone Drag Spec - Inspection";
            source = SycloneWidebodyAuthoring.VehicleMesh(car);
            var fit = SycloneWidebodyAuthoring.StripExhaust(source);
            fit.name = "Syclone Drag Exhaust Stripped Source";
            AssetDatabase.CreateAsset(fit, KitFolder + "/Meshes/" + fit.name + ".asset");
            var surface = new CoupeSurface(fit, .55f);
            var pivot = car.transform.Find("Car body");
            var body = pivot.Find("Body").GetComponent<MeshFilter>();
            var front = car.transform.Find("FR").localPosition;
            var rear = car.transform.Find("RR").localPosition;
            float radius = car.transform.Find("FR").GetComponent<Renderer>().bounds.extents.y;
            var report = new StringBuilder("# Syclone — Drag Spec\n\nReference: Syclone Drag Spec Kit.png.\n");
            var shell = CutShell(fit, Cuts());
            shell.name = "Syclone Drag Spec Fitted Shell";
            SaveMesh(shell, KitFolder, report);
            var inkCuts = Cuts();
            inkCuts.Add(Limits(new Vector3(-.20f, .57f, .70f), new Vector3(.20f, .80f, 1.09f)));
            foreach (var axle in new[] { front, rear })
                foreach (int sign in new[] { -1, 1 })
                    inkCuts.Add(Limits(new Vector3(sign < 0 ? -1 : .44f, -.05f, axle.z - radius - .12f),
                        new Vector3(sign < 0 ? -.44f : 1, .54f, axle.z + radius + .12f)));
            RetainOriginalInk(car, inkCuts, KitFolder, report);
            var ink = body.transform.Find("Toon Panel Lines").GetComponent<MeshFilter>().sharedMesh;
            // Inspection assembly uses vehicle-space art; runtime body retains its original transform.
            foreach (Transform child in body.transform.Cast<Transform>().ToArray()) child.SetParent(pivot, true);
            body.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            body.transform.localScale = Vector3.one;
            body.sharedMesh = shell;
            SycloneWidebodyAuthoring.VisualOnly(car);
            const string art = "Assets/UI/MainMenu/Countryside/Faceted/";
            var rubber = AssetDatabase.LoadAssetAtPath<Material>(art + "Charcoal rubber.mat");
            var graphite = GarageAuthoring.PartMaterial(rubber, "Syclone Drag Graphite", CarFinish.Graphite);
            graphite.SetColor("_BaseColor", new Color(.235f, .225f, .25f, 1));
            graphite.SetFloat("_OutlineWidth", .0015f);
            AssetDatabase.CreateAsset(graphite, Output + "/" + graphite.name + ".mat");
            var red = GarageAuthoring.PartMaterial(rubber, "Syclone Drag Reflector");
            red.SetColor("_BaseColor", new Color(.9f, .018f, .012f, 1));
            AssetDatabase.CreateAsset(red, Output + "/" + red.name + ".mat");
            var materials = new[] { body.GetComponent<Renderer>().sharedMaterials[0], rubber,
                AssetDatabase.LoadAssetAtPath<Material>(art + "Cast alloy.mat"), graphite, red };
            var kit = new GameObject("Syclone Reference Drag Spec Kit");
            kit.transform.SetParent(pivot, false);
            foreach (int sign in new[] { -1, 1 })
            {
                string side = sign < 0 ? "Left" : "Right";
                SavePart(StockWidthFender(surface, front, radius, sign), side + " Smooth Front Drag Fender", KitFolder, kit.transform, materials, report);
                SavePart(StockWidthFender(surface, rear, radius, sign), side + " Smooth Rear Drag Fender", KitFolder, kit.transform, materials, report);
                SavePart(Skirt(sign, front.z - radius - .10f, rear.z + radius + .10f),
                    side + " Drag Side Skirt", KitFolder, kit.transform, materials, report);
                SavePart(Pipes(sign), side + " Triple Side Exit Exhaust", KitFolder, kit.transform, materials, report);
            }
            SavePart(SycloneWidebodyAuthoring.Bumper(fit, false), "Drag Square Lamp Front Bumper", KitFolder, kit.transform, materials, report);
            var splitter = FrontSplitter(Width + .018f, 1.385f, Bottom);
            // Rods and splitter form a single reusable front aero assembly.
            var rods = SycloneWidebodyAuthoring.SplitterRods().Mesh("temporary rods");
            splitter.AppendMesh(rods, 2); Object.DestroyImmediate(rods);
            SavePart(splitter, "Drag Front Splitter and Alloy Rods", KitFolder, kit.transform, materials, report);
            SavePart(Scoop(surface), "High Rise Hood Scoop and Hood Pins", KitFolder, kit.transform, materials, report);
            SavePart(RearValance(), "Low Drag Rear Bumper", KitFolder, kit.transform, materials, report);
            SavePart(CabSpoiler(surface), "Paintable Cab Hatch Spoiler", KitFolder, kit.transform, materials, report);
            var definition = ScriptableObject.CreateInstance<SycloneBodyKitDefinition>();
            definition.wheelMeshes = Array.Empty<Mesh>();
            definition.wheelOffsets = new Vector3[4];
            definition.wheelScaleMultipliers = Enumerable.Repeat(Vector3.one, 4).ToArray();
            definition.wheelMaterials = Array.Empty<Material>();
            definition.exhaustOutlets = (from sign in new[] { -1, 1 } from z in PipeZ
                select new Vector3(sign * .661f, Bottom + .056f, z) +
                    new Vector3(sign * .17f, 0, -.045f).normalized * .004f).ToArray();
            definition.exhaustDirections = (from sign in new[] { -1, 1 } from z in PipeZ
                select new Vector3(sign * .17f, 0, -.045f).normalized).ToArray();
            ValidateFit(car, kit.transform, report, PartCount);
            PrefabUtility.SaveAsPrefabAsset(kit, KitFolder + "/Syclone Drag Spec Kit.prefab");
            PrefabUtility.SaveAsPrefabAsset(car, KitFolder + "/Syclone Drag Spec - Inspection.prefab");
            var stock = AssetDatabase.LoadAssetAtPath<GameObject>(SycloneWidebodyAuthoring.Source);
            var matrix = stock.transform.Find("Car body/Body").worldToLocalMatrix * stock.transform.localToWorldMatrix;
            var runtime = Object.Instantiate(shell);
            runtime.name = "Syclone Drag Spec Garage Body";
            runtime.vertices = runtime.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
            runtime.normals = runtime.normals.Select(n => matrix.inverse.transpose.MultiplyVector(n).normalized).ToArray();
            runtime.RecalculateBounds(); runtime.RecalculateTangents();
            AssetDatabase.CreateAsset(runtime, Output + "/" + runtime.name + ".asset");
            definition.body = runtime;
            definition.bodyInk = ink;
            definition.kitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder + "/Syclone Drag Spec Kit.prefab");
            AssetDatabase.CreateAsset(definition, ResourcePath);
            AssetDatabase.SaveAssets();
            SycloneWidebodyAuthoring.Views(car, KitFolder + "/Previews/Syclone Drag Spec");
            report.AppendLine("\n13 persistent body-kit parts. Original wheel meshes, rims, materials and stance retained. Closed graphite flares, hood-conforming hollow scoop/pins, square-lamp front bumper, splitter/two alloy rods, skirts with three hollow side-exit pipes per side, low rear valance and compact paintable cab spoiler.\n\nGarage > Syclone > Customize > Body Kit > Drag Spec. Eight paints, preview/cancel/apply, independent saved selection, Track and Alpine Endless. Factory restores exact meshes and afterfire directions. No source-prefab, scene, collision or handling edits; no runtime mesh generation.");
            File.WriteAllText(KitFolder + "/README.md", report.ToString());
            AssetDatabase.Refresh(); AssetDatabase.SaveAssets();
            Debug.Log("SYCLONE DRAG SPEC BAKE PASSED");
        }
        finally
        {
            if (source) Object.DestroyImmediate(source);
            PrefabUtility.UnloadPrefabContents(car);
        }
    }
}
