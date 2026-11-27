using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Bakes ordinary meshes/colliders into the existing prefab; no runtime generator.
public static partial class TrackTestAreaBuilder
{
    private const string Folder = "Assets/Track Test Area";
    private const string PrefabPath = "Assets/Prefab/Track Test Area.prefab";
    private const string GeneratedName = "Proving Ground - Generated";
    private const string DriftName = "Drift Zone - Figure Eight";
    private const string InkShader = "Chasing Horizon/Matte Facets Ink";
    private const string PaintShader = "Chasing Horizon/Filtered Road Paint";
    private const string TypefacePath = "Assets/UI/MainMenu/Fonts/BarlowCondensed-Bold.ttf";
    private const string TrackGlyphs = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789/+.";
    private static readonly Dictionary<char, CharacterInfo> Glyphs = new Dictionary<char, CharacterInfo>();
    private const float SurfaceY = 0.03f;
    private const float PaintY = 0.045f;
    private const float DriftHalfSpacing = 15.5f;
    private const float DriftRadius = 11.5f;
    private const float DriftHalfLane = 4.2f;
    private static readonly Vector2 DriftCenter = new Vector2(60f, 109f);
    private static Material asphalt, white, orange, teal, rubber;
    private static Texture2D glyphAtlas;
    private static float capHeight;

    [MenuItem("Tools/Chasing Horizon/Rebuild Track Test Ground")]
    public static void Rebuild()
    {
        if (!Application.isBatchMode && !EditorUtility.DisplayDialog("Rebuild test ground?",
            "Replaces the generated paving, markings and signs, and resets the original obstacle positions. " +
            "The car, scene and terrain are not changed. Save any prefab edits first.", "Rebuild", "Cancel"))
            return;

        asphalt = MakeMaterial("Test Asphalt", new Color(0.19f, 0.215f, 0.235f), 0.08f);
        PreparePropMaterials();
        BakeTypeface();
        AddAsphaltGrain();

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            Transform previous = root.transform.Find(GeneratedName);
            if (previous != null) UnityEngine.Object.DestroyImmediate(previous.gameObject);
            Transform generated = Group(GeneratedName, root.transform);
            Transform surfaces = Group("Paved Surfaces", generated);
            Transform markings = Group("Paint - No Colliders", generated);
            Transform furniture = Group("Curbs and Signs", generated);
            LayoutOriginalObstacles(root.transform);

            // Non-overlapping rectangles share edges: no coplanar asphalt faces.
            var paving = new Geometry();
            paving.Rect(-27f, 94f, -5f, 145f, SurfaceY);
            paving.Rect(106f, 124f, -5f, 190f, SurfaceY);
            paving.Rect(94f, 106f, -5f, 12f, SurfaceY);
            paving.Rect(94f, 106f, 127f, 145f, SurfaceY);
            Bake("Paved Test Ground", paving, surfaces, asphalt, true);

            var paint = new Geometry(true);
            var safety = new Geometry(true);
            var accents = new Geometry(true);
            ObstacleLanes(paint, safety, accents);
            Skidpad(paint, safety, accents);
            BrakingStraight(paint, safety, accents);
            ApronAndReturn(paint, safety, accents);
            Bake("White Road Paint", paint, markings, MakePaintMaterial("Filtered White Paint", white));
            Bake("Amber Safety Paint", safety, markings, MakePaintMaterial("Filtered Amber Paint", orange));
            Bake("Teal Station Paint", accents, markings, MakePaintMaterial("Filtered Teal Paint", teal));
            AddCurbs(furniture);
            Sign("Welcome", new Vector3(46f, 2.7f, 25f), 11f,
                "HORIZON", "PROVING GROUND", furniture);
            Sign("Handling", new Vector3(-21f, 2.8f, 121f), 9f,
                "01 HANDLING", "SLOW RETURN", furniture);
            Sign("Skidpad", new Vector3(56f, 2.7f, 32f), 10f,
                "02 SKIDPAD", "HOLD THE CIRCLE", furniture);
            Sign("Braking", new Vector3(131f, 2.7f, 119f), 9f,
                "03 BRAKING", "BRAKE AT LINE", furniture);
            BuildDriftZone(generated);
            BuildPracticeCircuit(generated);
            TrackFenceBuilder.Build(generated);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            AssetDatabase.SaveAssets();
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        Debug.Log("Track test ground rebuilt. Scene, car spawn and terrain unchanged.");
    }

    [MenuItem("Tools/Chasing Horizon/Upgrade Track Course and Props")]
    public static void UpgradeCourse()
    {
        PreparePropMaterials();
        EditExistingCourse(true);
    }

    [MenuItem("Tools/Chasing Horizon/Refresh Track Markings and Lettering")]
    public static void UpgradeRoadMarkings()
    {
        white = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Road White.mat");
        orange = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Safety Orange.mat");
        teal = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Station Teal.mat");
        EditExistingCourse(false);
    }

    private static void EditExistingCourse(bool upgradeProps)
    {
        BakeTypeface();
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            Transform generated = root.transform.Find(GeneratedName);
            Transform markings = generated ? generated.Find("Paint - No Colliders") : null;
            if (markings == null) throw new InvalidOperationException("Build the test ground before upgrading its markings.");
            var paint = new Geometry(true);
            var safety = new Geometry(true);
            var accents = new Geometry(true);
            ObstacleLanes(paint, safety, accents);
            Skidpad(paint, safety, accents);
            BrakingStraight(paint, safety, accents);
            ApronAndReturn(paint, safety, accents);
            UpdateMarking("White Road Paint", paint, markings, MakePaintMaterial("Filtered White Paint", white));
            UpdateMarking("Amber Safety Paint", safety, markings, MakePaintMaterial("Filtered Amber Paint", orange));
            UpdateMarking("Teal Station Paint", accents, markings, MakePaintMaterial("Filtered Teal Paint", teal));
            Transform furniture = generated.Find("Curbs and Signs");
            UpdateSign(furniture, "Handling", null, 9f, "01 HANDLING", "SLOW RETURN");
            UpdateSign(furniture, "Braking", null, 9f, "03 BRAKING", "BRAKE AT LINE");
            if (upgradeProps)
            {
                // Keep prefab IDs for the existing paving and obstacles so the scene's
                // asphalt material override and all existing colliders remain intact.
                UpdateSign(furniture, "Welcome", new Vector3(46f, 2.7f, 25f), 11f, "HORIZON", "PROVING GROUND");
                UpdateSign(furniture, "Skidpad", new Vector3(56f, 2.7f, 32f), 10f, "02 SKIDPAD", "HOLD THE CIRCLE");
            }
            else
            {
                UpdateSign(furniture, "Welcome", null, furniture.Find("Welcome Sign/Teal Board").localScale.x,
                    "HORIZON", "PROVING GROUND");
                UpdateSign(furniture, "Skidpad", null, furniture.Find("Skidpad Sign/Teal Board").localScale.x,
                    "02 SKIDPAD", "HOLD THE CIRCLE");
            }
            BuildDriftZone(generated, upgradeProps);
            if (upgradeProps || generated.Find(PracticeName)) BuildPracticeCircuit(generated);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            AssetDatabase.SaveAssets();
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        Debug.Log(upgradeProps ? "Track routes, figure-eight drift zone and ink props upgraded."
            : "Road markings upgraded; existing object IDs and colliders preserved.");
    }

    private static void UpdateMarking(string name, Geometry geometry, Transform parent, Material material)
    {
        Transform marking = parent.Find(name);
        if (marking == null) throw new InvalidOperationException("Missing road marking: " + name);
        marking.GetComponent<MeshFilter>().sharedMesh = StoreMesh(name, geometry);
        MeshRenderer renderer = marking.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        ConfigurePaintRenderer(renderer);
    }

    private static void ConfigurePaintRenderer(MeshRenderer renderer)
    {
        // TEXCOORD1 contains per-marking shape data, not lightmap UVs. Sending
        // these degenerate UV charts to the lightmapper triggers meshAtlasIndex
        // assertions. Paint is lit by the sun/probes and must not enter the bake.
        StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(renderer.gameObject);
        GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, flags & ~StaticEditorFlags.ContributeGI);
        renderer.receiveGI = ReceiveGI.LightProbes;
        renderer.scaleInLightmap = 0f;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
    }

    private static void LayoutOriginalObstacles(Transform root)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("Gentle Ramp -", StringComparison.Ordinal))
                t.localPosition = new Vector3(0f, SurfaceY - 0.015f, 38f);
            else if (t.name.StartsWith("Jump Ramp -", StringComparison.Ordinal))
                t.localPosition = new Vector3(14f, SurfaceY - 0.015f, 62f);
            else if (t.name.StartsWith("Slalom Post ", StringComparison.Ordinal) &&
                     int.TryParse(t.name.Substring("Slalom Post ".Length), out int post))
                t.localPosition = new Vector3(post % 2 == 0 ? -8.5f : -11.5f, 0f, 24f + (post - 1) * 10f);
            else if (t.name.StartsWith("Rounded Bump ", StringComparison.Ordinal) &&
                     int.TryParse(t.name.Substring("Rounded Bump ".Length), out int bump))
                t.localPosition = new Vector3(-21f, SurfaceY - 0.005f, 40f + (bump - 1) * 8f);
        }
        Transform barriers = root.Find("Offset Collision Barriers");
        if (barriers != null && barriers.childCount == 2)
        {
            barriers.GetChild(0).localPosition = new Vector3(-18f, 0f, 96f);
            barriers.GetChild(1).localPosition = new Vector3(-8f, 0f, 108f);
        }
    }

    private static void ObstacleLanes(Geometry p, Geometry s, Geometry a)
    {
        foreach (float x in new[] { -25.5f, -16f, -4f, 6f, 23f })
            p.Line(new Vector2(x, 16f), new Vector2(x, 116f), 0.13f);
        Station(p, a, -21f, 12f, 8f, "BUMPS", "9 CM");
        Station(p, a, -10f, 12f, 10f, "SLALOM", "6 POSTS");
        Station(p, a, 0f, 12f, 9f, "JUMP 1", "1.1 M");
        Station(p, a, 14f, 12f, 14f, "JUMP 2", "1.8 M");
        Arrow(p, -21f, 29f);
        Arrow(p, -10f, 18f);
        Arrow(p, 0f, 28f);
        Arrow(p, 14f, 49f);
        // Landing boxes contain paint only, never extra physical obstacles.
        Landing(p, s, -2.7f, 2.7f, 48f, 78f);
        Landing(p, s, 10.5f, 17.5f, 75f, 111f);
        p.Text("LANDING", 0f, 80f, 0.13f);
        p.Text("LANDING", 14f, 113f, 0.13f);
        p.Text("CHICANE", -13f, 85f, 0.18f);
        p.Text("SLOW", -13f, 118f, 0.22f);
        foreach (float z in new[] { 35f, 43f, 51f })
            s.Line(new Vector2(-24f, z), new Vector2(-18f, z), 0.25f);
        // Ramp approach cues remain paint-only, clear of the suspension surface.
        foreach (float z in new[] { 32f, 35f })
            Chevron(s, new Vector2(0f, z), Vector2.up, 1.5f);
        foreach (float z in new[] { 54f, 57f })
            Chevron(s, new Vector2(14f, z), Vector2.up, 1.7f);
    }

    private static void Station(Geometry p, Geometry a, float x, float z, float width, string title, string subtitle)
    {
        a.Rect(x - width * 0.5f, x + width * 0.5f, z - 1f, z + 3.4f, PaintY - 0.004f);
        p.Text(title, x, z + 1.3f, Mathf.Min(0.2f, width / (title.Length * 6f + 2f)));
        p.Text(subtitle, x, z - 0.3f, 0.12f);
    }

    private static void Landing(Geometry p, Geometry s, float left, float right, float start, float end)
    {
        p.Dashes(new Vector2(left, start), new Vector2(left, end), 0.14f, 1.5f, 1.5f);
        p.Dashes(new Vector2(right, start), new Vector2(right, end), 0.14f, 1.5f, 1.5f);
        s.Line(new Vector2(left, end), new Vector2(right, end), 0.25f);
    }

    private static void Skidpad(Geometry p, Geometry s, Geometry a)
    {
        Vector2 center = new Vector2(61f, 65f);
        p.Ring(center, 27f, 0.2f);
        p.Ring(center, 12f, 0.18f);
        p.Ring(center, 19.5f, 0.14f, true);
        a.Ring(center, 11.6f, 0.5f);
        s.Ring(center, 27.6f, 0.2f);
        p.Text("SKIDPAD", 61f, 67f, 0.35f);
        p.Text("STEADY CIRCLE", 61f, 62.5f, 0.16f);
        p.Text("R 20 M", 61f, 59f, 0.18f);
        // Four tangent arrows describe a clockwise loop, with no collidable island.
        Arrow(p, 41.5f, 65f);
        Arrow(p, 61f, 84.5f, 90f);
        Arrow(p, 80.5f, 65f, 180f);
        Arrow(p, 61f, 45.5f, -90f);
        p.Line(new Vector2(29f, 35f), new Vector2(89f, 35f), 0.13f);
        p.Text("02  SKIDPAD", 61f, 28f, 0.28f);
        a.Rect(36f, 86f, 25f, 26f, PaintY);
    }

    private static void BrakingStraight(Geometry p, Geometry s, Geometry a)
    {
        p.Line(new Vector2(107f, 16f), new Vector2(107f, 187f), 0.15f);
        p.Line(new Vector2(123f, 16f), new Vector2(123f, 187f), 0.15f);
        p.Dashes(new Vector2(115f, 17f), new Vector2(115f, 184f), 0.14f, 3f, 5f);
        Station(p, a, 111f, 7f, 7f, "BRAKING", "180 M");
        Arrow(p, 111f, 21f);
        Arrow(p, 119f, 30f, 180f);
        Arrow(p, 119f, 105f, 180f);
        // Four checkered rows establish the start, safely flush with the asphalt.
        for (int row = 0; row < 4; row++)
            for (int col = 0; col < 12; col++)
                if ((row + col) % 2 == 0)
                    p.Rect(107.5f + col * 0.6f, 108.1f + col * 0.6f, 10f + row * 0.6f, 10.6f + row * 0.6f, PaintY);
        foreach (int distance in new[] { 25, 50, 75, 100 })
        {
            float z = 10f + distance;
            p.Line(new Vector2(107f, z), new Vector2(108.3f, z), 0.2f);
            p.Text(distance.ToString(), 111f, z + 1f, 0.22f);
        }
        p.Text("BRAKE", 111f, 121f, 0.2f);
        s.Rect(107f, 114.8f, 125f, 125.6f, PaintY);
        for (int i = 1; i <= 3; i++)
        {
            float z = 125f + i * 10f;
            s.Line(new Vector2(107f, z), new Vector2(108.4f, z), 0.25f);
            p.Text((i * 10).ToString(), 111f, z + 0.6f, 0.18f);
        }
        p.Text("RUNOFF", 111f, 168f, 0.18f);
        // An open end lets an overshoot continue onto the original terrain.
        for (float z = 174f; z < 188f; z += 4f)
            s.Line(new Vector2(107.5f, z), new Vector2(114.5f, z + 2f), 0.24f);
    }

    private static void ApronAndReturn(Geometry p, Geometry s, Geometry a)
    {
        p.Line(new Vector2(-25f, -3.5f), new Vector2(32.8f, -3.5f), 0.14f);
        p.Line(new Vector2(44.2f, -3.5f), new Vector2(122f, -3.5f), 0.14f);
        p.Text("DRIFT CIRCUIT", 38.5f, -.25f, .15f);
        p.Dashes(new Vector2(27f, 5f), new Vector2(103f, 5f), 0.18f, 3f, 3f);
        Arrow(p, 36f, 5f, 90f);
        Arrow(p, 96f, 5f, 90f);
        p.Text("04 DRIFT", 18f, 6f, .20f);
        Chevron(a, new Vector2(23f, 6.8f), Vector2.right, 1.1f);
        a.Dashes(new Vector2(28.5f, 19f), new Vector2(28.5f, 92f), .3f, 2.5f, 3.5f);
        foreach (float z in new[] { 23f, 45f, 72f, 91f })
            Chevron(a, new Vector2(28.5f, z), Vector2.up, .9f);
        // Pit bays double as a useful scale reference alongside the starting car.
        for (int i = 0; i <= 6; i++)
            p.Line(new Vector2(36f + i * 5f, 11f), new Vector2(36f + i * 5f, 20f), 0.12f);
        p.Line(new Vector2(36f, 20f), new Vector2(66f, 20f), 0.12f);
        p.Text("PIT / RESET R", 51f, 22f, 0.18f);
        p.Text("01  HANDLING", -2f, -2f, 0.24f);
        p.Text("03  BRAKING", 85f, -2f, 0.22f);
        p.Dashes(new Vector2(-18f, 135f), new Vector2(116f, 135f), 0.15f, 3f, 4f);
        Arrow(p, 39f, 135f, 90f);
        Arrow(p, 96f, 135f, 90f);
        p.Text("RETURN", 57f, 138f, 0.25f);
        a.Line(new Vector2(36f, 127.5f), new Vector2(84f, 127.5f), .32f);
        p.Text("DRIFT EXIT", 83f, 130f, .17f);
        // Amber hatching separates landing exits from the skidpad entry.
        for (float z = 44f; z < 115f; z += 5f)
            s.Line(new Vector2(24f, z), new Vector2(27f, z + 3f), 0.18f);
    }

    private static void BuildDriftZone(Transform generated, bool buildProps = true)
    {
        Transform zone = generated.Find(DriftName);
        if (!zone)
        {
            if (!buildProps) return;
            zone = Group(DriftName, generated);
        }

        Transform guides = zone.Find("Paint - No Colliders");
        if (!guides) guides = Group("Paint - No Colliders", zone);
        var whiteGuide = new Geometry(true);
        var tealGuide = new Geometry(true);
        var redGuide = new Geometry(true);
        // Two constant-radius arcs connected by their internal common tangents.
        // Unlike a sine-wave figure eight the turns don't pinch at the ends.
        float cut = Mathf.Acos(DriftRadius / DriftHalfSpacing);
        Vector2 left = DriftCenter - Vector2.right * DriftHalfSpacing;
        Vector2 right = DriftCenter + Vector2.right * DriftHalfSpacing;
        Vector2 leftLow = CirclePoint(left, -cut, DriftRadius);
        Vector2 leftHigh = CirclePoint(left, cut, DriftRadius);
        Vector2 rightLow = CirclePoint(right, Mathf.PI + cut, DriftRadius);
        Vector2 rightHigh = CirclePoint(right, Mathf.PI - cut, DriftRadius);
        DriftArc(left, -cut, -Mathf.PI * 2f + cut, tealGuide, whiteGuide);
        DriftArc(right, Mathf.PI + cut, 3f * Mathf.PI - cut, redGuide, whiteGuide);
        DriftLink(leftHigh, rightLow, rightHigh, leftLow, whiteGuide, tealGuide, redGuide);
        DriftLink(rightHigh, leftLow, leftHigh, rightLow, whiteGuide, redGuide, tealGuide);

        whiteGuide.Text("L", left.x, left.y - 1.5f, .39f);
        whiteGuide.Text("R", right.x, right.y - 1.5f, .39f);
        whiteGuide.Text("DRIFT ZONE", 31.5f, 94.5f, .15f);
        tealGuide.Line(new Vector2(27f, 96.4f), new Vector2(34f, 96.4f), .27f);
        tealGuide.Dashes(new Vector2(28.5f, 97f), new Vector2(28.5f, 106f), .22f, 1.2f, 1.1f);
        Chevron(tealGuide, new Vector2(29f, 102f), new Vector2(.38f, .92f), .8f);
        void Guide(string name, Geometry geometry, Material material)
        {
            if (guides.Find(name)) UpdateMarking(name, geometry, guides, material);
            else Bake(name, geometry, guides, material);
        }
        Guide("Drift White Guides", whiteGuide, MakePaintMaterial("Filtered White Paint", white));
        Guide("Drift Teal Loop", tealGuide, MakePaintMaterial("Filtered Drift Teal Paint", new Color(.07f, .57f, .58f)));
        Guide("Drift Vermilion Loop", redGuide, MakePaintMaterial("Filtered Drift Paint", new Color(.91f, .14f, .19f)));

        Transform furniture = zone.Find("Wayfinding and Soft Markers");
        if (furniture)
            UpdateSign(furniture, "Drift Zone", null, 12f, "04 DRIFT ZONE", "FOLLOW THE CROSSOVER");
        else if (buildProps)
        {
            furniture = Group("Wayfinding and Soft Markers", zone);
            Sign("Drift Zone", new Vector3(60f, 3f, 125.3f), 12f, "04 DRIFT ZONE", "FOLLOW THE CROSSOVER", furniture);
            AddDriftCones(furniture, left, right);
        }
    }

    private static Vector2 CirclePoint(Vector2 center, float angle, float radius) =>
        center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;

    private static void DriftArc(Vector2 center, float start, float end, Geometry edge, Geometry guide)
    {
        foreach (float radius in new[] { DriftRadius - DriftHalfLane, DriftRadius + DriftHalfLane })
            edge.Arc(center, radius, .4f, start, end);
        float[] arrows = { .22f, .52f, .82f };
        int dashes = Mathf.CeilToInt(Mathf.Abs(end - start) * DriftRadius / 4f);
        for (int i = 0; i < dashes; i++)
        {
            float first = (i + .12f) / dashes, last = (i + .57f) / dashes;
            if (!Array.Exists(arrows, a => a > first - .02f && a < last + .02f))
                guide.Arc(center, DriftRadius, .16f, Mathf.Lerp(start, end, first), Mathf.Lerp(start, end, last));
        }
        float direction = Mathf.Sign(end - start);
        foreach (float fraction in arrows)
        {
            float angle = Mathf.Lerp(start, end, fraction);
            Vector2 tangent = new Vector2(-Mathf.Sin(angle), Mathf.Cos(angle)) * direction;
            Chevron(edge, CirclePoint(center, angle, DriftRadius), tangent, 1.25f);
        }
    }

    private static void DriftLink(Vector2 from, Vector2 to, Vector2 otherFrom, Vector2 otherTo,
        Geometry guide, Geometry startEdge, Geometry endEdge)
    {
        Vector2 heading = (to - from).normalized;
        Vector2 side = new Vector2(heading.y, -heading.x) * DriftHalfLane;
        Vector2 otherHeading = (otherTo - otherFrom).normalized;
        Vector2 otherNormal = new Vector2(otherHeading.y, -otherHeading.x);
        // Join the tangent edges where the two lane corridors overlap. A
        // border never continues across the other driving line.
        foreach (Vector2 offset in new[] { side, -side })
        {
            Vector2 a = from + offset, b = to + offset;
            float near = Vector2.Dot(a - otherFrom, otherNormal);
            float far = Vector2.Dot(b - otherFrom, otherNormal);
            float t0 = (-DriftHalfLane - near) / (far - near);
            float t1 = (DriftHalfLane - near) / (far - near);
            startEdge.Line(a, Vector2.Lerp(a, b, Mathf.Min(t0, t1)), .4f);
            endEdge.Line(Vector2.Lerp(a, b, Mathf.Max(t0, t1)), b, .4f);
        }
        // Both diagonals get the same unmistakable straight-through guide,
        // with a small break right at the intersection to keep the X readable.
        Vector2 middle = (from + to) * .5f;
        guide.Dashes(from + heading * .55f, middle - heading * .8f, .31f, 1.65f, .85f);
        guide.Dashes(middle + heading * .8f, to - heading * .55f, .31f, 1.65f, .85f);
        Chevron(startEdge, from + heading * 3.5f, heading, 1.75f);
        Chevron(endEdge, to - heading * 3.5f, heading, 1.75f);
    }

    private static void Chevron(Geometry geometry, Vector2 position, Vector2 heading, float size)
    {
        Vector2 side = new Vector2(heading.y, -heading.x);
        Vector2 point = position + heading * size * .55f;
        Vector2 tail = position - heading * size * .4f;
        geometry.Line(tail - side * size * .65f, point, size * .15f);
        geometry.Line(tail + side * size * .65f, point, size * .15f);
    }

    private static void AddDriftCones(Transform parent, Vector2 left, Vector2 right)
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "/Drift Cone.asset");
        if (!mesh)
        {
            // Eight painted facets with a separate reflective band and rubber foot.
            const int sides = 8;
            var vertices = new List<Vector3>();
            var triangles = new[] { new List<int>(), new List<int>(), new List<int>() };
            var rings = new[]
            {
                new Vector2(.29f, 0f), new Vector2(.29f, .065f), new Vector2(.205f, .065f),
                new Vector2(.143f, .31f), new Vector2(.113f, .43f), new Vector2(.055f, .66f),
                new Vector2(0f, .66f)
            };
            foreach (var ring in rings)
                for (int i = 0; i < sides; i++)
                {
                    Vector2 point = CirclePoint(Vector2.zero, (i + .5f) * (2f * Mathf.PI / sides), ring.x);
                    vertices.Add(new Vector3(point.x, ring.y, point.y));
                }
            for (int ring = 0; ring < rings.Length - 1; ring++)
            {
                var section = triangles[ring < 2 ? 0 : ring == 3 ? 2 : 1];
                for (int i = 0; i < sides; i++)
                {
                    int a = ring * sides + i, b = ring * sides + (i + 1) % sides;
                    section.Add(a); section.Add(a + sides); section.Add(b);
                    if (ring != rings.Length - 2)
                    {
                        section.Add(b); section.Add(a + sides); section.Add(b + sides);
                    }
                }
            }
            // Close the hidden underside as well so the ink pass has a closed shell.
            int bottom = vertices.Count;
            vertices.Add(Vector3.zero);
            for (int i = 0; i < sides; i++)
            {
                triangles[0].Add(bottom); triangles[0].Add(i); triangles[0].Add((i + 1) % sides);
            }
            mesh = new Mesh { name = "Drift Cone", subMeshCount = triangles.Length };
            mesh.SetVertices(vertices);
            for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, Folder + "/Drift Cone.asset");
        }
        foreach (Vector2 center in new[] { left, right })
            for (int i = 0; i < 5; i++)
            {
                Vector2 p = CirclePoint(center, (i + .5f) * 2f * Mathf.PI / 5f, 5.85f);
                Transform cone = Group("Drift Cone - Flexible Marker", parent);
                cone.localPosition = new Vector3(p.x, SurfaceY, p.y);
                cone.localRotation = Quaternion.Euler(0f, i * 29f, 0f);
                cone.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                cone.gameObject.AddComponent<MeshRenderer>().sharedMaterials = new[] { rubber, orange, white };
            }
    }

    private static void Arrow(Geometry g, float x, float z, float degrees = 0f)
    {
        Vector2 forward = new Vector2(Mathf.Sin(degrees * Mathf.Deg2Rad), Mathf.Cos(degrees * Mathf.Deg2Rad));
        Vector2 right = new Vector2(forward.y, -forward.x);
        Vector2 c = new Vector2(x, z);
        g.Line(c - forward * 1.4f, c + forward * 0.7f, 0.3f);
        g.Triangle(c + forward * 1.8f, c + forward * 0.3f + right * 0.9f, c + forward * 0.3f - right * 0.9f, PaintY);
    }

    private static void AddCurbs(Transform parent)
    {
        Transform curbs = Group("Low Edge Curbs - Open Runoff", parent);
        int index = 0;
        for (float z = 18f; z < 143f; z += 4f)
            Box("West Curb", new Vector3(-27.25f, 0.05f, z), new Vector3(0.45f, 0.1f, 3.9f),
                index++ % 2 == 0 ? white : orange, curbs, true);
        for (float x = -25f; x < 94f; x += 4f)
            Box("North Curb", new Vector3(x, 0.05f, 145.25f), new Vector3(3.9f, 0.1f, 0.45f),
                index++ % 2 == 0 ? white : orange, curbs, true);
        for (float z = 18f; z < 125f; z += 4f)
            Box("Infield Curb", new Vector3(94.25f, 0.05f, z), new Vector3(0.45f, 0.1f, 3.9f),
                index++ % 2 == 0 ? white : orange, curbs, true);
        for (float z = 22f; z < 185f; z += 8f)
            Box("Straight Edge Marker", new Vector3(125f, 0.18f, z), new Vector3(0.35f, 0.36f, 1.5f),
                index++ % 2 == 0 ? white : orange, curbs, true);
    }

    private static void Sign(string name, Vector3 position, float width, string title, string subtitle, Transform parent)
    {
        Transform sign = Group(name + " Sign", parent);
        sign.localPosition = position;
        Box("Teal Board", Vector3.zero, new Vector3(width, 2.6f, 0.18f), teal, sign, true);
        Box("Orange Header", new Vector3(0f, 1.15f, -0.11f), new Vector3(width, 0.2f, 0.08f), orange, sign);
        foreach (float x in new[] { -width * 0.4f, width * 0.4f })
            Box("Support", new Vector3(x, -position.y * 0.5f, 0.15f),
                new Vector3(0.14f, position.y, 0.18f), rubber, sign, true);
        Transform label = Bake(name + " Sign Lettering", SignLetters(width, title, subtitle), sign,
            MakePaintMaterial("Filtered White Paint", white)).transform;
        label.localPosition = new Vector3(0f, 0f, -0.12f);
        label.localRotation = Quaternion.Euler(-90f, 0f, 0f);
    }

    private static Geometry SignLetters(float width, string title, string subtitle)
    {
        var letters = new Geometry(true);
        letters.Text(title, 0f, -.1f, .16f, width - .8f);
        letters.Text(subtitle, 0f, -.95f, .093f, width - .8f);
        return letters;
    }

    private static void UpdateSign(Transform parent, string name, Vector3? position, float width, string title, string subtitle)
    {
        Transform sign = parent.Find(name + " Sign");
        if (position.HasValue)
        {
            sign.localPosition = position.Value;
            sign.Find("Teal Board").localScale = new Vector3(width, 2.6f, .18f);
            sign.Find("Orange Header").localScale = new Vector3(width, .2f, .08f);
            foreach (Transform child in sign)
                if (child.name == "Support")
                {
                    Vector3 p = child.localPosition;
                    child.localPosition = new Vector3(Mathf.Sign(p.x) * width * .4f, p.y, p.z);
                }
        }
        string label = name + " Sign Lettering";
        UpdateMarking(label, SignLetters(width, title, subtitle), sign, MakePaintMaterial("Filtered White Paint", white));
    }

    private static Transform Group(string name, Transform parent)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static void Box(string name, Vector3 position, Vector3 scale, Material material, Transform parent, bool collision = false)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.isStatic = true;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        if (!collision) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
    }

    private static Mesh StoreMesh(string name, Geometry geometry)
    {
        string path = Folder + "/" + name + ".asset";
        Mesh mesh = geometry.ToMesh(name);
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null) AssetDatabase.CreateAsset(mesh, path);
        else
        {
            EditorUtility.CopySerialized(mesh, existing);
            EditorUtility.SetDirty(existing);
            UnityEngine.Object.DestroyImmediate(mesh);
            mesh = existing;
        }
        return mesh;
    }

    private static GameObject Bake(string name, Geometry geometry, Transform parent, Material material, bool collision = false)
    {
        Mesh mesh = StoreMesh(name, geometry);
        GameObject go = Group(name, parent).gameObject;
        go.isStatic = true;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        if (material.shader.name == PaintShader)
            ConfigurePaintRenderer(go.GetComponent<MeshRenderer>());
        if (collision) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        return go;
    }

    private static Material MakeMaterial(string name, Color color, float smoothness)
    {
        string path = Folder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.name = name;
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", smoothness);
        material.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void PreparePropMaterials()
    {
        Shader shader = Shader.Find(InkShader);
        if (!shader) throw new InvalidOperationException("The car ink shader is missing.");
        Material Prop(string name, float outline)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/" + name + ".mat");
            if (!material) throw new InvalidOperationException("Missing track prop material: " + name);
            material.shader = shader;
            material.SetFloat("_OutlineWidth", outline);
            EditorUtility.SetDirty(material);
            return material;
        }
        Prop("Ramp Concrete", .018f);
        white = Prop("Road White", .008f);
        orange = Prop("Safety Orange", .010f);
        teal = Prop("Station Teal", .018f);
        rubber = Prop("Rubber Black", .012f);
    }

    private static Material MakePaintMaterial(string name, Material source) =>
        MakePaintMaterial(name, source.GetColor("_BaseColor"));

    private static Material MakePaintMaterial(string name, Color color)
    {
        Shader shader = Shader.Find(PaintShader);
        if (shader == null) throw new InvalidOperationException("Filtered road paint shader is missing.");
        string path = Folder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.SetColor("_BaseColor", color);
        if (name == "Filtered White Paint") material.SetTexture("_GlyphAtlas", glyphAtlas);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void BakeTypeface()
    {
        var font = AssetDatabase.LoadAssetAtPath<Font>(TypefacePath);
        if (!font) throw new InvalidOperationException("Missing track typeface: " + TypefacePath);
        const int size = 80;
        font.RequestCharactersInTexture(TrackGlyphs + " ", size, FontStyle.Normal);
        Glyphs.Clear();
        foreach (char c in TrackGlyphs + " ")
        {
            if (!font.GetCharacterInfo(c, out var glyph, size, FontStyle.Normal))
                throw new InvalidOperationException("Missing track font character: " + c);
            Glyphs.Add(c, glyph);
        }
        capHeight = Glyphs['H'].glyphHeight;
        Texture source = font.material.mainTexture;
        var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32);
        var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
        var previousActive = RenderTexture.active;
        string path = Folder + "/Track Lettering Atlas.png";
        try
        {
            Graphics.Blit(source, target);
            RenderTexture.active = target;
            copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            copy.Apply();
            // Legacy dynamic fonts are alpha-only GPU textures. Store coverage
            // as linear red so importer/platform alpha handling cannot discard it.
            Color32[] pixels = copy.GetPixels32();
            bool hasCoverage = false;
            for (int i = 0; i < pixels.Length; i++)
            {
                byte coverage = pixels[i].a;
                hasCoverage |= coverage > 128;
                pixels[i] = new Color32(coverage, coverage, coverage, 255);
            }
            if (!hasCoverage) throw new InvalidOperationException("The baked track font atlas is empty.");
            copy.SetPixels32(pixels);
            copy.Apply();
            File.WriteAllBytes(path, copy.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previousActive;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.DestroyImmediate(copy);
        }
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var settings = (TextureImporter)AssetImporter.GetAtPath(path);
        settings.sRGBTexture = false;
        settings.alphaSource = TextureImporterAlphaSource.None;
        settings.wrapMode = TextureWrapMode.Clamp;
        settings.filterMode = FilterMode.Trilinear;
        settings.anisoLevel = 8;
        settings.mipmapEnabled = true;
        settings.textureCompression = TextureImporterCompression.Uncompressed;
        settings.SaveAndReimport();
        glyphAtlas = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    [MenuItem("Tools/Chasing Horizon/Refresh Asphalt Finish Only")]
    public static void RefreshAsphaltFinish()
    {
        asphalt = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Test Asphalt.mat");
        if (asphalt == null) throw new InvalidOperationException("Build the test ground before refreshing its asphalt.");
        AddAsphaltGrain(true);
        EditorUtility.SetDirty(asphalt);
        AssetDatabase.SaveAssets();
        Debug.Log("Asphalt finish refreshed; ground geometry, scene and car unchanged.");
    }

    private static void AddAsphaltGrain(bool refreshTexture = false)
    {
        string path = Folder + "/Asphalt Grain.png";
        if (refreshTexture || !File.Exists(path))
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGB24, false);
            var random = new System.Random(2407);
            var noise = new float[size * size];
            for (int i = 0; i < noise.Length; i++)
                noise[i] = 0.86f + (float)random.NextDouble() * 0.1f;
            var pixels = new Color[noise.Length];
            // Preserve the old mean brightness (0.91), but suppress single-texel
            // salt-and-pepper contrast before mip generation. Wrap the filter so
            // the generated surface remains seamless when tiled over the road.
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float grain = 0f;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                            grain += noise[((y + dy + size) % size) * size + (x + dx + size) % size]
                                * (dx == 0 ? 2f : 1f) * (dy == 0 ? 2f : 1f);
                    grain /= 16f;
                    pixels[y * size + x] = new Color(grain, grain, grain);
                }
            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
        }
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.mipmapEnabled = true;
        importer.anisoLevel = 16;
        importer.filterMode = FilterMode.Trilinear;
        var desktop = importer.GetPlatformTextureSettings("Standalone");
        desktop.overridden = true;
        desktop.format = TextureImporterFormat.RGB24;
        desktop.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SetPlatformTextureSettings(desktop);
        importer.SaveAndReimport();
        Texture2D surface = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/Asphalt Surface Albedo.png");
        asphalt.SetTexture("_BaseMap", surface != null ? surface : AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        if (surface != null) asphalt.SetFloat("_Smoothness", TrackVisualQuality.AsphaltSmoothness);
    }

    // Batch entry point also used to verify the baked assets in a disposable project.
    public static void BuildAndValidate()
    {
        Rebuild();
        ValidateCourse();
    }

    public static void UpgradeAndValidate()
    {
        UpgradeCourse();
        ValidateCourse();
    }

    private static void ValidateCourse()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Track.unity");
        var ground = GameObject.Find("Track Test Area");
        if (ground == null) throw new InvalidOperationException("Track scene is missing its test area.");
        var generated = ground.transform.Find(GeneratedName);
        if (generated == null) throw new InvalidOperationException("Generated facility missing from scene prefab.");
        foreach (MeshFilter filter in generated.GetComponentsInChildren<MeshFilter>())
            if (filter.sharedMesh == null || filter.sharedMesh.vertexCount == 0)
                throw new InvalidOperationException("Missing or empty mesh: " + filter.name);
        if (generated.Find("Paint - No Colliders").GetComponentsInChildren<Collider>().Length != 0)
            throw new InvalidOperationException("Road paint must not affect suspension/camera raycasts.");
        Transform drift = generated.Find(DriftName);
        if (drift == null || drift.Find("Paint - No Colliders").GetComponentsInChildren<Collider>().Length != 0)
            throw new InvalidOperationException("Missing drift zone or its paint has colliders.");
        int props = 0, cones = 0, signs = 0;
        var lettering = generated.Find("Paint - No Colliders/White Road Paint").GetComponent<MeshRenderer>().sharedMaterial;
        if (lettering.shader.name != PaintShader || lettering.GetTexture("_GlyphAtlas") != glyphAtlas)
            throw new InvalidOperationException("Pavement lettering is missing its font atlas.");
        foreach (var renderer in ground.GetComponentsInChildren<MeshRenderer>())
        {
            if (renderer.name == "Paved Test Ground" || renderer.name == "Drift Circuit Asphalt" ||
                renderer.transform.parent.name == "Paint - No Colliders")
                continue;
            if (renderer.name.EndsWith(" Sign Lettering", StringComparison.Ordinal))
            {
                if (renderer.sharedMaterial != lettering || renderer.GetComponent<Collider>())
                    throw new InvalidOperationException("Board lettering is missing its font atlas or has a collider.");
                signs++;
                continue;
            }
            foreach (Material material in renderer.sharedMaterials)
                if (!material || material.shader.name != InkShader || ShaderUtil.ShaderHasError(material.shader))
                    throw new InvalidOperationException("Missing ink shader on " + renderer.name);
            props++;
            if (renderer.name.StartsWith("Drift Cone", StringComparison.Ordinal))
            {
                cones++;
                if (renderer.GetComponent<Collider>())
                    throw new InvalidOperationException("Drift practice markers must not catch wheels.");
            }
        }
        bool hasCircuit = generated.Find(PracticeName) != null;
        if (props < 100 || cones != 10 || signs != (hasCircuit ? 6 : 5))
            throw new InvalidOperationException("Expected track props, station boards and both sets of drift markers.");
        Terrain terrain = Terrain.activeTerrain;
        float minHeight = float.MaxValue, maxHeight = float.MinValue;
        if (terrain == null) throw new InvalidOperationException("Original terrain is missing.");
        for (int x = -27; x <= 134; x += 7)
            for (int z = -5; z <= 190; z += 7)
            {
                Vector3 point = ground.transform.TransformPoint(new Vector3(x, 0f, z));
                Vector3 relative = point - terrain.transform.position;
                if (relative.x < 0f || relative.z < 0f || relative.x > terrain.terrainData.size.x || relative.z > terrain.terrainData.size.z)
                    throw new InvalidOperationException("Test ground extends past the original terrain.");
                float height = terrain.SampleHeight(point) + terrain.transform.position.y;
                minHeight = Mathf.Min(minHeight, height);
                maxHeight = Mathf.Max(maxHeight, height);
            }
        if (maxHeight > SurfaceY + 0.001f || minHeight < -0.05f)
            throw new InvalidOperationException("Original terrain is not flat underneath the facility: " + minHeight + ".." + maxHeight);
        Physics.SyncTransforms();
        foreach (Vector2 sample in new[] { new Vector2(0f, 5f), new Vector2(61f, 65f), new Vector2(111f, 100f),
                     new Vector2(100f, 5f), new Vector2(100f, 135f) })
        {
            Vector3 point = ground.transform.TransformPoint(new Vector3(sample.x, 5f, sample.y));
            if (!Physics.Raycast(point, Vector3.down, out RaycastHit hit, 10f) || hit.collider.name != "Paved Test Ground")
                throw new InvalidOperationException("Paving collider failed at " + sample);
        }
        foreach (Vector2 sample in new[] { new Vector2(0f, 42f), new Vector2(14f, 66.5f), new Vector2(-21f, 40.8f) })
        {
            Vector3 point = ground.transform.TransformPoint(new Vector3(sample.x, 5f, sample.y));
            if (!Physics.Raycast(point, Vector3.down, out RaycastHit hit, 10f) ||
                !(hit.collider is MeshCollider) || hit.point.y <= SurfaceY + 0.04f || hit.normal.y < 0.8f)
                throw new InvalidOperationException("Ramp/bump driving surface failed at " + sample);
        }
        Vector3 runoff = ground.transform.TransformPoint(new Vector3(111f, 0.5f, 165f));
        if (Physics.Raycast(runoff, ground.transform.forward, 35f))
            throw new InvalidOperationException("The braking runoff must remain open.");
        foreach (float side in new[] { -1f, 1f })
            for (int i = 0; i < 16; i++)
            {
                var center = DriftCenter + Vector2.right * DriftHalfSpacing * side;
                Vector2 p = CirclePoint(center, i * 2f * Mathf.PI / 16f, DriftRadius);
                RequirePaving(ground.transform, p);
            }
        RequirePaving(ground.transform, DriftCenter);
        float linkAngle = Mathf.Acos(DriftRadius / DriftHalfSpacing);
        Vector2 leftLoop = DriftCenter - Vector2.right * DriftHalfSpacing;
        foreach (float side in new[] { -1f, 1f })
        {
            Vector2 entry = CirclePoint(leftLoop, side * linkAngle, DriftRadius);
            Vector2 exit = 2f * DriftCenter - entry;
            Vector2 direction = (exit - entry).normalized;
            Vector2 normal = new Vector2(-direction.y, direction.x);
            for (int i = 0; i <= 12; i++)
                foreach (float lane in new[] { -3.7f, 0f, 3.7f })
                    RequirePaving(ground.transform, Vector2.Lerp(entry, exit, i / 12f) + normal * lane);
        }
        RequirePaving(ground.transform, new Vector2(28.5f, 89f));
        RequirePaving(ground.transform, new Vector2(91f, 108f));
        if (hasCircuit) ValidatePracticeCircuit(ground.transform);
        Debug.Log("TEST GROUND VALIDATED: terrain heights " + minHeight + ".." + maxHeight +
            "; ramp/bump rays, open runoff and both drift crossover lanes passed; " + props + " anime prop renderers.");
        string preview = Environment.GetEnvironmentVariable("TRACK_GROUND_PREVIEW");
        if (!string.IsNullOrEmpty(preview))
        {
            // Aerial documentation sits outside the driving camera's fog range.
            float fog = RenderSettings.fogDensity;
            try
            {
                RenderSettings.fogDensity *= .4f;
                RenderPreview(ground.transform, preview, new Vector3(171f, 156f, -68f), new Vector3(48f, 0f, 87f), 53f);
            }
            finally { RenderSettings.fogDensity = fog; }
            string dir = Path.GetDirectoryName(preview);
            RenderPreview(ground.transform, Path.Combine(dir, "track-drift-zone.png"),
                new Vector3(62f, 44f, 72f), new Vector3(60f, 0f, 109f), 50f);
            RenderPreview(ground.transform, Path.Combine(dir, "track-ink-props.png"),
                new Vector3(-14f, 2.2f, 30f), new Vector3(-4f, .8f, 43f), 49f);
            RenderPreview(ground.transform, Path.Combine(dir, "track-lettering.png"),
                new Vector3(58f, 4f, 112f), new Vector3(60f, 1.6f, 125f), 56f);
        }
    }

    private static void RequirePaving(Transform ground, Vector2 sample)
    {
        var point = ground.TransformPoint(new Vector3(sample.x, 5f, sample.y));
        if (!Physics.Raycast(point, Vector3.down, out var hit, 10f, ~0, QueryTriggerInteraction.Ignore) ||
            hit.collider.name != "Paved Test Ground")
            throw new InvalidOperationException("Drift corridor is blocked at " + sample);
    }

    private static void RenderPreview(Transform ground, string path, Vector3 position, Vector3 lookAt, float fov)
    {
        // A temporary camera only; never saved into the user's scene.
        bool asynchronousShaders = ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation = false;
        GameObject go = new GameObject("Test Ground Preview Camera");
        Camera camera = go.AddComponent<Camera>();
        camera.transform.position = ground.TransformPoint(position);
        camera.transform.LookAt(ground.TransformPoint(lookAt));
        camera.nearClipPlane = position.y > 20f ? 2f : .1f;
        camera.farClipPlane = 1500f;
        camera.fieldOfView = fov;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        var target = new RenderTexture(1600, 1000, 24);
        camera.targetTexture = target;
        // Initialize URP's camera resources before capturing the actual frame.
        camera.Render();
        camera.Render();
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = target;
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
        image.Apply();
        File.WriteAllBytes(path, image.EncodeToPNG());
        RenderTexture.active = previous;
        camera.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(image);
        UnityEngine.Object.DestroyImmediate(target);
        UnityEngine.Object.DestroyImmediate(go);
        ShaderUtil.allowAsyncCompilation = asynchronousShaders;
    }

    private sealed class Geometry
    {
        // Give the fragment shader room to integrate a pixel beyond the physical edge.
        private const float PaintFringe = 2f;
        private readonly bool filtered;
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<int> indices = new List<int>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<Vector4> shapes = new List<Vector4>();

        public Geometry(bool filtered = false)
        {
            this.filtered = filtered;
        }

        public void Triangle(Vector2 a, Vector2 b, Vector2 c, float y)
        {
            // Normalize winding so every horizontal marking faces up.
            if ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) > 0f)
            { Vector2 swap = b; b = c; c = swap; }
            if (!filtered)
            {
                AddTriangle(a, b, c, a * 0.25f, b * 0.25f, c * 0.25f, Vector4.zero, y);
                return;
            }
            float sideA = Vector2.Distance(b, c), sideB = Vector2.Distance(a, c), sideC = Vector2.Distance(a, b);
            float perimeter = sideA + sideB + sideC;
            float twiceArea = Mathf.Abs((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x));
            if (twiceArea < 0.000001f) return;
            Vector2 barycenter = new Vector2(sideA, sideB) / perimeter;
            Vector2 center = (a * sideA + b * sideB + c * sideC) / perimeter;
            float expansion = 1f + PaintFringe * perimeter / twiceArea;
            AddTriangle(center + (a - center) * expansion, center + (b - center) * expansion,
                center + (c - center) * expansion,
                barycenter + (Vector2.right - barycenter) * expansion,
                barycenter + (Vector2.up - barycenter) * expansion,
                barycenter * (1f - expansion), new Vector4(0f, 0f, 2f, 0f), y);
        }

        private void AddTriangle(Vector2 a, Vector2 b, Vector2 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector4 shape, float y)
        {
            if ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) > 0f)
            {
                Vector2 swap = b; b = c; c = swap;
                swap = ub; ub = uc; uc = swap;
            }
            int start = vertices.Count;
            vertices.Add(new Vector3(a.x, y, a.y));
            vertices.Add(new Vector3(b.x, y, b.y));
            vertices.Add(new Vector3(c.x, y, c.y));
            uv.Add(ua); uv.Add(ub); uv.Add(uc);
            shapes.Add(shape); shapes.Add(shape); shapes.Add(shape);
            indices.Add(start); indices.Add(start + 1); indices.Add(start + 2);
        }

        private void FilteredQuad(Vector2 center, Vector2 right, Vector2 forward, float halfWidth, float halfLength, float y)
        {
            float x = halfWidth + PaintFringe, z = halfLength + PaintFringe;
            Vector2 a = new Vector2(-x, -z), b = new Vector2(-x, z), c = new Vector2(x, z), d = new Vector2(x, -z);
            Vector4 shape = new Vector4(halfWidth, halfLength, 0f, 0f);
            AddTriangle(center + right * a.x + forward * a.y, center + right * b.x + forward * b.y,
                center + right * c.x + forward * c.y, a, b, c, shape, y);
            AddTriangle(center + right * a.x + forward * a.y, center + right * c.x + forward * c.y,
                center + right * d.x + forward * d.y, a, c, d, shape, y);
        }

        public void Rect(float left, float right, float near, float far, float y)
        {
            if (filtered)
            {
                FilteredQuad(new Vector2((left + right) * 0.5f, (near + far) * 0.5f), Vector2.right, Vector2.up,
                    (right - left) * 0.5f, (far - near) * 0.5f, y);
                return;
            }
            Triangle(new Vector2(left, near), new Vector2(left, far), new Vector2(right, far), y);
            Triangle(new Vector2(left, near), new Vector2(right, far), new Vector2(right, near), y);
        }

        public void Line(Vector2 start, Vector2 end, float width)
        {
            Vector2 direction = (end - start).normalized;
            if (filtered)
            {
                FilteredQuad((start + end) * 0.5f, new Vector2(direction.y, -direction.x), direction,
                    width * 0.5f, Vector2.Distance(start, end) * 0.5f, PaintY);
                return;
            }
            Vector2 side = new Vector2(-direction.y, direction.x) * (width * 0.5f);
            Triangle(start - side, end - side, end + side, PaintY);
            Triangle(start - side, end + side, start + side, PaintY);
        }

        public void Dashes(Vector2 start, Vector2 end, float width, float dash, float gap)
        {
            float length = Vector2.Distance(start, end);
            Vector2 direction = (end - start).normalized;
            for (float d = 0f; d < length; d += dash + gap)
                Line(start + direction * d, start + direction * Mathf.Min(d + dash, length), width);
        }

        public void Ring(Vector2 center, float radius, float width, bool dashed = false)
        {
            if (filtered)
            {
                // The annulus is only raster support; the shader draws the exact circle,
                // including dashed edges. No visible polygon facets or joins between strips.
                const int supportSegments = 128;
                float inner = Mathf.Max(0f, radius - width * 0.5f - PaintFringe);
                float outer = radius + width * 0.5f + PaintFringe;
                Vector4 shape = new Vector4(radius, width * 0.5f, 1f, dashed ? 1f : 0f);
                for (int i = 0; i < supportSegments; i++)
                {
                    float a = i * Mathf.PI * 2f / supportSegments, b = (i + 1) * Mathf.PI * 2f / supportSegments;
                    Vector2 d0 = new Vector2(Mathf.Sin(a), Mathf.Cos(a)), d1 = new Vector2(Mathf.Sin(b), Mathf.Cos(b));
                    Vector2 p0 = d0 * inner, p1 = d0 * outer, p2 = d1 * outer, p3 = d1 * inner;
                    AddTriangle(center + p0, center + p1, center + p2, p0, p1, p2, shape, PaintY);
                    AddTriangle(center + p0, center + p2, center + p3, p0, p2, p3, shape, PaintY);
                }
                return;
            }
            const int segments = 192;
            for (int i = 0; i < segments; i++)
            {
                if (dashed && i % 12 >= 6) continue;
                float a = i * Mathf.PI * 2f / segments, b = (i + 1) * Mathf.PI * 2f / segments;
                Vector2 d0 = new Vector2(Mathf.Sin(a), Mathf.Cos(a));
                Vector2 d1 = new Vector2(Mathf.Sin(b), Mathf.Cos(b));
                Vector2 p0 = center + d0 * (radius - width * 0.5f), p1 = center + d0 * (radius + width * 0.5f);
                Vector2 p2 = center + d1 * (radius + width * 0.5f), p3 = center + d1 * (radius - width * 0.5f);
                Triangle(p0, p1, p2, PaintY);
                Triangle(p0, p2, p3, PaintY);
            }
        }

        public void Arc(Vector2 center, float radius, float width, float start, float end)
        {
            float middle = (start + end) * .5f;
            float sweep = Mathf.Abs(end - start) * .5f;
            float inner = radius - width * .5f - PaintFringe;
            float outer = radius + width * .5f + PaintFringe;
            float support = sweep + Mathf.Min(.35f, PaintFringe / inner);
            int count = Mathf.CeilToInt(support * 48f);
            var shape = new Vector4(radius, width * .5f, 4f, sweep);
            Vector2 right = new Vector2(Mathf.Cos(middle), Mathf.Sin(middle));
            Vector2 forward = new Vector2(-right.y, right.x);
            Vector2 Rotate(Vector2 p) => center + p.x * right + p.y * forward;
            for (int i = 0; i < count; i++)
            {
                Vector2 d0 = CirclePoint(Vector2.zero, Mathf.Lerp(-support, support, (float)i / count), 1f);
                Vector2 d1 = CirclePoint(Vector2.zero, Mathf.Lerp(-support, support, (i + 1f) / count), 1f);
                Vector2 a = d0 * inner, b = d0 * outer, c = d1 * outer, d = d1 * inner;
                AddTriangle(Rotate(a), Rotate(b), Rotate(c), a, b, c, shape, PaintY);
                AddTriangle(Rotate(a), Rotate(c), Rotate(d), a, c, d, shape, PaintY);
            }
        }

        public void Text(string text, float centerX, float bottomZ, float scaleHint, float maxWidth = float.PositiveInfinity)
        {
            // Fit to the previous road footprint, but center on real glyph bounds
            // and keep the typeface's natural proportions and character spacing.
            float pen = 0f, left = float.PositiveInfinity, right = float.NegativeInfinity;
            foreach (char c in text)
            {
                var glyph = Glyphs[c];
                if (glyph.glyphWidth > 0)
                {
                    left = Mathf.Min(left, pen + glyph.minX);
                    right = Mathf.Max(right, pen + glyph.maxX);
                }
                pen += glyph.advance;
            }
            if (!filtered || right <= left) return;
            float scale = Mathf.Min(7f * scaleHint / capHeight, Mathf.Min(maxWidth, (text.Length * 6f - 1f) * scaleHint) / (right - left));
            float origin = centerX - (left + right) * .5f * scale;
            pen = 0f;
            Vector4 shape = new Vector4(0f, 0f, 3f, 0f);
            foreach (char c in text)
            {
                var glyph = Glyphs[c];
                if (glyph.glyphWidth > 0 && glyph.glyphHeight > 0)
                {
                    float x0 = origin + (pen + glyph.minX) * scale;
                    float x1 = origin + (pen + glyph.maxX) * scale;
                    float z0 = bottomZ + glyph.minY * scale, z1 = bottomZ + glyph.maxY * scale;
                    Vector2 a = new Vector2(x0, z0), b = new Vector2(x0, z1);
                    Vector2 c0 = new Vector2(x1, z1), d = new Vector2(x1, z0);
                    AddTriangle(a, b, c0, glyph.uvBottomLeft, glyph.uvTopLeft, glyph.uvTopRight, shape, PaintY);
                    AddTriangle(a, c0, d, glyph.uvBottomLeft, glyph.uvTopRight, glyph.uvBottomRight, shape, PaintY);
                }
                pen += glyph.advance;
            }
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(indices, 0);
            mesh.SetUVs(0, uv);
            if (filtered) mesh.SetUVs(1, shapes);
            mesh.RecalculateNormals();
            if (!filtered) mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

    }
}
