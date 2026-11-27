using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static partial class TrackTestAreaBuilder
{
    private const string PracticeName = "Orchard Drift Circuit";
    private const float PracticeHalfWidth = 5.5f;
    private const float EntryX = 38.5f;
    private const float EntryHalfWidth = 5.5f;
    private const float EntryEnd = -21.5f;
    private const float EntryStart = -5f;

    // The four collinear points at the top keep the access road junction flat
    // and perpendicular; the rest of the course alternates broad and tight bends.
    private static readonly Vector2[] PracticeKnots =
    {
        new Vector2(20f, -27f), new Vector2(32f, -27f), new Vector2(45f, -27f), new Vector2(55f, -27f),
        new Vector2(70f, -31f), new Vector2(78f, -44f), new Vector2(74f, -59f), new Vector2(62f, -68f),
        new Vector2(47f, -70f), new Vector2(35f, -81f), new Vector2(22f, -92f), new Vector2(5f, -92f),
        new Vector2(-8f, -81f), new Vector2(-10f, -68f), new Vector2(-5f, -56f), new Vector2(2f, -47f),
        new Vector2(9f, -35f)
    };

    private static Vector2 PracticePoint(int span, float t)
    {
        int n = PracticeKnots.Length;
        Vector2 p0 = PracticeKnots[(span + n - 1) % n], p1 = PracticeKnots[span];
        Vector2 p2 = PracticeKnots[(span + 1) % n], p3 = PracticeKnots[(span + 2) % n];
        return .5f * (2f * p1 + (-p0 + p2) * t +
            (2f * p0 - 5f * p1 + 4f * p2 - p3) * (t * t) +
            (-p0 + 3f * p1 - 3f * p2 + p3) * (t * t * t));
    }

    private static Vector2[] PracticeSamples()
    {
        var samples = new List<Vector2>();
        for (int span = 0; span < PracticeKnots.Length; span++)
        {
            int steps = Mathf.Max(8, Mathf.CeilToInt(Vector2.Distance(PracticeKnots[span],
                PracticeKnots[(span + 1) % PracticeKnots.Length]) / .92f));
            for (int i = 0; i < steps; i++) samples.Add(PracticePoint(span, i / (float)steps));
        }
        // Insert exact junction vertices into the straight so the meshes share an edge.
        int index = samples.FindIndex(p => p.y == -27f && p.x > EntryX - EntryHalfWidth && p.x < EntryX);
        if (index < 0) throw new InvalidOperationException("The drift circuit entry must intersect the north straight.");
        samples.Insert(index, new Vector2(EntryX - EntryHalfWidth, -27f));
        index = samples.FindIndex(p => p.y == -27f && p.x > EntryX + EntryHalfWidth && p.x < 45f);
        if (index < 0) index = samples.FindIndex(p => p == PracticeKnots[2]);
        samples.Insert(index, new Vector2(EntryX + EntryHalfWidth, -27f));
        return samples.ToArray();
    }

    private static readonly Lazy<Vector2[]> PracticeRoute = new Lazy<Vector2[]>(PracticeSamples);

    private static Vector2 PracticeNormal(Vector2[] route, int i)
    {
        Vector2 tangent = (route[(i + 1) % route.Length] - route[(i + route.Length - 1) % route.Length]).normalized;
        return new Vector2(-tangent.y, tangent.x);
    }

    private static bool OnEntryEdge(Vector2 a, Vector2 b) =>
        Mathf.Abs(a.y + 27f) < .001f && Mathf.Abs(b.y + 27f) < .001f &&
        a.x >= EntryX - EntryHalfWidth && b.x <= EntryX + EntryHalfWidth;

    internal static float DistanceToPracticeRoad(float x, float z)
    {
        float dx = Mathf.Max(0f, Mathf.Abs(x - EntryX) - EntryHalfWidth);
        float dz = Mathf.Max(0f, Mathf.Max(EntryEnd - z, z - EntryStart));
        float nearest = dx * dx + dz * dz;
        var p = new Vector2(x, z);
        var route = PracticeRoute.Value;
        for (int i = 0; i < route.Length; i++)
        {
            Vector2 a = route[i], ab = route[(i + 1) % route.Length] - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            float d = Mathf.Max(0f, Vector2.Distance(p, a + ab * t) - PracticeHalfWidth);
            nearest = Mathf.Min(nearest, d * d);
        }
        return Mathf.Sqrt(nearest);
    }

    private static void BuildPracticeCircuit(Transform generated)
    {
        var route = PracticeRoute.Value;
        var surface = new Geometry();
        var edge = new Geometry(true);
        var guides = new Geometry(true);
        var safety = new Geometry(true);
        float travelled = 0f, nextArrow = 15f;
        for (int i = 0; i < route.Length; i++)
        {
            int j = (i + 1) % route.Length;
            Vector2 a = route[i], b = route[j];
            Vector2 na = PracticeNormal(route, i), nb = PracticeNormal(route, j);
            Vector2 al = a + na * PracticeHalfWidth, bl = b + nb * PracticeHalfWidth;
            Vector2 ar = a - na * PracticeHalfWidth, br = b - nb * PracticeHalfWidth;
            surface.Triangle(al, bl, br, SurfaceY);
            surface.Triangle(al, br, ar, SurfaceY);
            bool access = OnEntryEdge(a, b);
            if (!access) edge.Line(a + na * 5.05f, b + nb * 5.05f, .23f);
            edge.Line(a - na * 5.05f, b - nb * 5.05f, .23f);

            // Alternating painted apex strips signal which side the next turn tightens.
            Vector2 tangent = (b - a).normalized;
            float turn = Vector2.SignedAngle(na, nb);
            if (!access && Mathf.Abs(turn) > 1.45f)
            {
                float side = Mathf.Sign(turn);
                Geometry stripe = (Mathf.FloorToInt(travelled / 1.7f) % 2 == 0) ? safety : edge;
                stripe.Line(a + na * (4.66f * side), b + nb * (4.66f * side), .56f);
            }
            float segment = Vector2.Distance(a, b);
            if (!access && travelled + segment >= nextArrow)
            {
                Chevron(guides, Vector2.Lerp(a, b, Mathf.Clamp01((nextArrow - travelled) / segment)), tangent, 1.7f);
                nextArrow += 17f;
            }
            travelled += segment;
        }
        surface.Rect(EntryX - EntryHalfWidth, EntryX + EntryHalfWidth, EntryEnd, EntryStart, SurfaceY);
        foreach (float x in new[] { EntryX - EntryHalfWidth + .34f, EntryX + EntryHalfWidth - .34f })
            edge.Line(new Vector2(x, EntryEnd + .25f), new Vector2(x, EntryStart), .25f);
        edge.Dashes(new Vector2(EntryX, EntryStart), new Vector2(EntryX, EntryEnd + 1f), .18f, 1.35f, 1.45f);
        Chevron(guides, new Vector2(35.8f, -12f), Vector2.down, 1.6f);
        Chevron(guides, new Vector2(41.2f, -12f), Vector2.up, 1.6f);
        Chevron(guides, new Vector2(38.8f, -27f), Vector2.right, 2f);
        for (int row = 0; row < 3; row++)
            for (int column = 0; column < 13; column++)
                if ((row + column) % 2 == 0)
                    edge.Rect(55.8f + row * .74f, 56.54f + row * .74f,
                        -32f + column * .74f, -31.26f + column * .74f, PaintY);

        Transform root = generated.Find(PracticeName);
        if (!root) root = Group(PracticeName, generated);
        var floor = root.Find("Drift Circuit Asphalt");
        var asphaltMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/UI/MainMenu/Countryside/Sun-worn asphalt.mat");
        if (!asphaltMaterial) throw new InvalidOperationException("Missing Track asphalt material.");
        if (floor)
        {
            var mesh = StoreMesh(floor.name, surface);
            floor.GetComponent<MeshFilter>().sharedMesh = mesh;
            floor.GetComponent<MeshCollider>().sharedMesh = mesh;
        }
        else Bake("Drift Circuit Asphalt", surface, root, asphaltMaterial, true);
        Transform paint = root.Find("Paint - No Colliders");
        if (!paint) paint = Group("Paint - No Colliders", root);
        void Guide(string name, Geometry geometry, Material material)
        {
            if (paint.Find(name)) UpdateMarking(name, geometry, paint, material);
            else Bake(name, geometry, paint, material);
        }
        Guide("Circuit Lane Edges", edge, MakePaintMaterial("Filtered White Paint", white));
        Guide("Circuit Direction", guides, MakePaintMaterial("Filtered Drift Teal Paint", new Color(.07f, .57f, .58f)));
        Guide("Circuit Apex Strips", safety, MakePaintMaterial("Filtered Amber Paint", orange));
        if (!root.Find("Practice Circuit Sign"))
        {
            // The board faces the southbound approach, set away from the driving line.
            Sign("Practice Circuit", new Vector3(53f, 2.9f, -10.8f), 10f,
                "05 DRIFT CIRCUIT", "FOLLOW THE ARROWS", root);
            root.Find("Practice Circuit Sign").localRotation = Quaternion.Euler(0f, 180f, 0f);
        }
    }

    // Existing orchard assets are shared; hide only plants in the new track
    // corridor and derive a trimmed copy of the affected grass batch.
    private static void ClearPracticeVerge(Transform ground)
    {
        var orchard = GameObject.Find("Orchard proving ground").transform;
        foreach (string name in new[] { "Shelter belts", "Hedgerows" })
            foreach (Transform plant in orchard.Find(name))
            {
                Vector3 p = ground.InverseTransformPoint(plant.position);
                if (p.z < -5f && DistanceToPracticeRoad(p.x, p.z) < (name == "Shelter belts" ? 3f : 1.35f))
                    plant.gameObject.SetActive(false);
            }
        foreach (Transform patch in orchard.Find("Wind along the verges"))
        {
            var filter = patch.GetComponent<MeshFilter>();
            Mesh source = filter.sharedMesh;
            if (source.bounds.min.z > EntryStart || source.bounds.max.x < EntryX - EntryHalfWidth - 1f ||
                source.bounds.min.x > EntryX + EntryHalfWidth + 1f) continue;
            Vector3[] points = source.vertices;
            Color32[] colors = source.colors32;
            // Original meadow grass uses five consecutive vertices per blade.
            var grass = new TrackOrchardStyleGrassCopy();
            for (int i = 0; i < points.Length; i += 5)
            {
                Vector3 p = ground.InverseTransformPoint(patch.TransformPoint((points[i] + points[i + 2]) * .5f));
                if (p.z < EntryStart + .1f && DistanceToPracticeRoad(p.x, p.z) < .35f) continue;
                grass.Append(points, colors, i);
            }
            if (grass.Count == points.Length) continue;
            string assetName = "Circuit clearance " + patch.name;
            string path = Folder + "/" + assetName + ".asset";
            Mesh mesh = grass.ToMesh(assetName);
            Mesh saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (saved)
            {
                EditorUtility.CopySerialized(mesh, saved);
                EditorUtility.SetDirty(saved);
                UnityEngine.Object.DestroyImmediate(mesh);
            }
            else
            {
                saved = mesh;
                AssetDatabase.CreateAsset(saved, path);
            }
            filter.sharedMesh = saved;
        }
    }

    private sealed class TrackOrchardStyleGrassCopy
    {
        private static readonly int[] Blade = { 0, 1, 2, 2, 1, 3, 1, 4, 3 };
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Color32> colors = new List<Color32>();
        private readonly List<int> triangles = new List<int>();
        public int Count => vertices.Count;
        public void Append(Vector3[] points, Color32[] palette, int index)
        {
            foreach (int offset in Blade) triangles.Add(Count + offset);
            for (int i = 0; i < 5; i++)
            {
                vertices.Add(points[index + i]);
                colors.Add(palette[index + i]);
            }
        }
        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }
    }

    [MenuItem("Tools/Chasing Horizon/Update Drift Areas in Track Scene")]
    public static void UpgradeDriftScene()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        UpgradeCourse();
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Track.unity");
        Transform ground = GameObject.Find("Track Test Area").transform;
        ClearPracticeVerge(ground);
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the Track scene.");
    }

    public static void UpgradeDriftAndValidate()
    {
        UpgradeDriftScene();
        ValidateCourse();
    }

    public static void ValidateDriftRunoff()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Track.unity");
        Physics.SyncTransforms();
        ValidatePracticeCircuit(GameObject.Find("Track Test Area").transform);
    }

    private static void ValidatePracticeCircuit(Transform ground)
    {
        var route = PracticeRoute.Value;
        void Check(Vector2 sample)
        {
            Vector3 point = ground.TransformPoint(new Vector3(sample.x, 4f, sample.y));
            if (!Physics.Raycast(point, Vector3.down, out var hit, 7f) || hit.collider.name != "Drift Circuit Asphalt" ||
                Mathf.Abs(hit.point.y - ground.TransformPoint(new Vector3(0f, SurfaceY, 0f)).y) > .015f)
                throw new InvalidOperationException("Practice circuit paving is missing at " + sample);
            var terrain = Terrain.activeTerrain;
            if (terrain.SampleHeight(point) + terrain.transform.position.y > hit.point.y)
                throw new InvalidOperationException("Terrain intersects the drift circuit at " + sample);
        }
        for (int i = 0; i < route.Length; i += 3)
            foreach (float offset in new[] { -4.6f, 0f, 4.6f })
                Check(route[i] + PracticeNormal(route, i) * offset);
        foreach (float x in new[] { EntryX - 4f, EntryX, EntryX + 4f })
            for (float z = -22f; z < -5f; z += 2f) Check(new Vector2(x, z));
        foreach (float x in new[] { EntryX - 4f, EntryX, EntryX + 4f })
            if (Physics.Raycast(ground.TransformPoint(new Vector3(x, 1f, -2f)), ground.TransformDirection(Vector3.back), 23f))
                throw new InvalidOperationException("The apron gate blocks circuit access.");
        ValidatePracticeMeadow(ground, route);
        Debug.Log("DRIFT CIRCUIT PASS: flat paving, unobstructed apron connection, and solid grass runoff on both sides.");

        string preview = Environment.GetEnvironmentVariable("TRACK_GROUND_PREVIEW");
        if (string.IsNullOrEmpty(preview)) return;
        string directory = Path.GetDirectoryName(preview);
        float fog = RenderSettings.fogDensity;
        try
        {
            RenderSettings.fogDensity *= .55f;
            RenderPreview(ground, Path.Combine(directory, "track-orchard-drift-circuit.png"),
                new Vector3(124f, 101f, 12f), new Vector3(32f, 0f, -55f), 53f);
        }
        finally { RenderSettings.fogDensity = fog; }
        RenderPreview(ground, Path.Combine(directory, "track-drift-crossover-driver.png"),
            new Vector3(49f, 2.9f, 118f), new Vector3(65f, .05f, 104f), 57f);
    }

    private static void ValidatePracticeMeadow(Transform ground, Vector2[] route)
    {
        var meadow = GameObject.Find("Meadow floor");
        var collider = meadow ? meadow.GetComponent<MeshCollider>() : null;
        if (!collider || !collider.enabled || collider.isTrigger ||
            collider.sharedMesh != meadow.GetComponent<MeshFilter>().sharedMesh)
            throw new InvalidOperationException("The visible meadow must support cars outside the original terrain.");

        void CheckGrass(Vector2 sample)
        {
            Vector3 point = ground.TransformPoint(new Vector3(sample.x, 4f, sample.y));
            if (!Physics.Raycast(point, Vector3.down, out var hit, 4.2f, ~0, QueryTriggerInteraction.Ignore) ||
                hit.collider != collider || Vector3.Dot(hit.normal, Vector3.up) < .98f)
                throw new InvalidOperationException("Missing or uneven grass runoff at " + sample);
        }

        foreach (var sample in new[] { new Vector2(34f, -52f), new Vector2(-20f, -70f),
                     new Vector2(89f, -44f), new Vector2(20f, -105f), new Vector2(47f, -14f) })
            CheckGrass(sample);
        for (int i = 0; i < route.Length; i += 5)
            foreach (float side in new[] { -1f, 1f })
            {
                Vector2 sample = route[i] + PracticeNormal(route, i) * ((PracticeHalfWidth + 1.4f) * side);
                if (DistanceToPracticeRoad(sample.x, sample.y) > .5f) CheckGrass(sample);
            }
    }
}
