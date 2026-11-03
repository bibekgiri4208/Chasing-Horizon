using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Bakes ordinary meshes/colliders into the existing prefab; no runtime generator.
public static class TrackTestAreaBuilder
{
    private const string Folder = "Assets/Track Test Area";
    private const string PrefabPath = "Assets/Prefab/Track Test Area.prefab";
    private const string GeneratedName = "Proving Ground - Generated";
    private const float SurfaceY = 0.03f;
    private const float PaintY = 0.045f;
    private static Material asphalt, white, orange, teal, rubber;

    [MenuItem("Tools/Chasing Horizon/Rebuild Track Test Ground")]
    public static void Rebuild()
    {
        if (!Application.isBatchMode && !EditorUtility.DisplayDialog("Rebuild test ground?",
            "Replaces the generated paving, markings and signs, and resets the original obstacle positions. " +
            "The car, scene and terrain are not changed. Save any prefab edits first.", "Rebuild", "Cancel"))
            return;

        asphalt = MakeMaterial("Test Asphalt", new Color(0.19f, 0.215f, 0.235f), 0.08f);
        teal = MakeMaterial("Station Teal", new Color(0.055f, 0.38f, 0.42f), 0.15f);
        white = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Road White.mat");
        orange = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Safety Orange.mat");
        rubber = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Rubber Black.mat");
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
            Sign("Welcome", new Vector3(56f, 2.7f, -3.8f), 17f,
                "HORIZON", "PROVING GROUND", furniture);
            Sign("Handling", new Vector3(-21f, 2.8f, 121f), 9f,
                "01 HANDLING", "SLOW RETURN", furniture);
            Sign("Skidpad", new Vector3(61f, 2.7f, 101f), 13f,
                "02 SKIDPAD", "DRIFT AND RECOVER", furniture);
            Sign("Braking", new Vector3(131f, 2.7f, 119f), 9f,
                "03 BRAKING", "BRAKE AT LINE", furniture);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            AssetDatabase.SaveAssets();
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        Debug.Log("Track test ground rebuilt. Scene, car spawn and terrain unchanged.");
    }

    [MenuItem("Tools/Chasing Horizon/Upgrade Road Markings Only")]
    public static void UpgradeRoadMarkings()
    {
        white = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Road White.mat");
        orange = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Safety Orange.mat");
        teal = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Station Teal.mat");
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            Transform markings = root.transform.Find(GeneratedName + "/Paint - No Colliders");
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
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            AssetDatabase.SaveAssets();
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        Debug.Log("Road markings upgraded; existing object IDs, layout and colliders preserved.");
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
        p.Text("DRIFT + RECOVER", 61f, 62.5f, 0.15f);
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
        p.Line(new Vector2(-25f, -3.5f), new Vector2(122f, -3.5f), 0.14f);
        p.Dashes(new Vector2(27f, 5f), new Vector2(103f, 5f), 0.14f, 3f, 3f);
        Arrow(p, 36f, 5f, 90f);
        Arrow(p, 92f, 5f, 90f);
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
        p.Line(new Vector2(29f, 101f), new Vector2(29f, 127f), 0.13f);
        p.Line(new Vector2(87f, 101f), new Vector2(87f, 127f), 0.13f);
        // Amber hatching separates landing exits from the skidpad entry.
        for (float z = 44f; z < 115f; z += 5f)
            s.Line(new Vector2(24f, z), new Vector2(27f, z + 3f), 0.18f);
        a.Rect(31f, 85f, 126f, 127f, PaintY);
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
        var letters = new Geometry();
        letters.Text(title, 0f, -0.1f, Mathf.Min(0.16f, (width - 0.8f) / (title.Length * 6f)));
        letters.Text(subtitle, 0f, -0.95f, Mathf.Min(0.1f, (width - 0.8f) / (subtitle.Length * 6f)));
        Transform label = Bake(name + " Sign Lettering", letters, sign, white).transform;
        label.localPosition = new Vector3(0f, 0f, -0.12f);
        label.localRotation = Quaternion.Euler(-90f, 0f, 0f);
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
        if (material.shader.name == "Chasing Horizon/Filtered Road Paint")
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

    private static Material MakePaintMaterial(string name, Material source)
    {
        Shader shader = Shader.Find("Chasing Horizon/Filtered Road Paint");
        if (shader == null) throw new InvalidOperationException("Filtered road paint shader is missing.");
        string path = Folder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.SetColor("_BaseColor", source.GetColor("_BaseColor"));
        EditorUtility.SetDirty(material);
        return material;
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
        Debug.Log("TEST GROUND VALIDATED: terrain heights " + minHeight + ".." + maxHeight +
            "; paving/ramp/bump rays passed; open runoff; paint has no colliders; original scene was not saved.");
        string preview = Environment.GetEnvironmentVariable("TRACK_GROUND_PREVIEW");
        if (!string.IsNullOrEmpty(preview)) RenderPreview(ground.transform, preview);
    }

    private static void RenderPreview(Transform ground, string path)
    {
        // A temporary camera only; never saved into the user's scene.
        bool asynchronousShaders = ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation = false;
        GameObject go = new GameObject("Test Ground Preview Camera");
        Camera camera = go.AddComponent<Camera>();
        camera.transform.position = ground.TransformPoint(new Vector3(204f, 185f, -112f));
        camera.transform.LookAt(ground.TransformPoint(new Vector3(46f, 0f, 76f)));
        camera.nearClipPlane = 3f;
        camera.farClipPlane = 1500f;
        camera.fieldOfView = 49f;
        var target = new RenderTexture(1600, 1200, 24);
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

        public void Text(string text, float centerX, float bottomZ, float pixel)
        {
            float left = centerX - (text.Length * 6f - 1f) * pixel * 0.5f;
            for (int i = 0; i < text.Length; i++)
            {
                int glyph = Alphabet.IndexOf(text[i]);
                if (glyph < 0) continue;
                string bits = Glyphs[glyph];
                for (int row = 0; row < 7; row++)
                    for (int col = 0; col < 5; col++)
                        if (bits[row * 5 + col] == '1')
                        {
                            float x = left + (i * 6 + col) * pixel;
                            float z = bottomZ + (6 - row) * pixel;
                            if (!filtered) Rect(x, x + pixel, z, z + pixel, PaintY);
                            else
                            {
                                // Adjacent bitmap cells share hard edges: do not introduce
                                // semi-transparent seams inside the original block font.
                                Vector4 solid = new Vector4(0f, 0f, 3f, 0f);
                                Vector2 a = new Vector2(x, z), b = new Vector2(x, z + pixel);
                                Vector2 c = new Vector2(x + pixel, z + pixel), d = new Vector2(x + pixel, z);
                                AddTriangle(a, b, c, a, b, c, solid, PaintY);
                                AddTriangle(a, c, d, a, c, d, solid, PaintY);
                            }
                        }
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

        // Compact, dependency-free block lettering, baked into the paint mesh.
        private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789/+.";
        private static readonly string[] Glyphs =
        {
            "01110100011000111111100011000110001", "11110100011000111110100011000111110",
            "01111100001000010000100001000001111", "11110100011000110001100011000111110",
            "11111100001000011110100001000011111", "11111100001000011110100001000010000",
            "01111100001000010111100011000101111", "10001100011000111111100011000110001",
            "11111001000010000100001000010011111", "00111000100001000010000101001001100",
            "10001100101010011000101001001010001", "10000100001000010000100001000011111",
            "10001110111010110101100011000110001", "10001110011010110011100011000110001",
            "01110100011000110001100011000101110", "11110100011000111110100001000010000",
            "01110100011000110001101011001001101", "11110100011000111110101001001010001",
            "01111100001000001110000010000111110", "11111001000010000100001000010000100",
            "10001100011000110001100011000101110", "10001100011000110001100010101000100",
            "10001100011000110101101011010101010", "10001100010101000100010101000110001",
            "10001100010101000100001000010000100", "11111000010001000100010001000011111",
            "01110100011001110101110011000101110", "00100011000010000100001000010001110",
            "01110100010000100010001000100011111", "11110000010000101110000010000111110",
            "00010001100101010010111110001000010", "11111100001000011110000010000111110",
            "01110100001000011110100011000101110", "11111000010001000100010000100001000",
            "01110100011000101110100011000101110", "01110100011000101111000010000101110",
            "00001000010001000100010001000010000", "00000001000010011111001000010000000",
            "00000000000000000000000000011000110"
        };
    }
}
