using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Baked perimeter furniture. One frame and one wire mesh per run; no runtime generator.
public static class TrackFenceBuilder
{
    private const string Folder = "Assets/Track Test Area";
    private const string Prefab = "Assets/Prefab/Track Test Area.prefab";
    private const string Generated = "Proving Ground - Generated";
    private const string Fence = "Perimeter - Chain Link";
    private const string ShaderName = "Chasing Horizon/Matte Facets Ink";
    private const float LowerRail = .24f;
    private const float UpperRail = 1.66f;
    private const float PostHeight = 1.86f;
    private const float WireStep = .28f;

    private static readonly (string name, Vector2 start, Vector2 end)[] Runs =
    {
        ("West Orchard", new Vector2(-29.4f, -7.4f), new Vector2(-29.4f, 147.4f)),
        ("North Return", new Vector2(-29.4f, 147.4f), new Vector2(103.3f, 147.4f)),
        ("Inner Orchard", new Vector2(96.3f, 14.6f), new Vector2(96.3f, 124.2f)),
        ("Inner North", new Vector2(96.3f, 124.2f), new Vector2(103.3f, 124.2f)),
        ("Inner Straight", new Vector2(103.3f, 124.2f), new Vector2(103.3f, 14.6f)),
        ("Inner South", new Vector2(103.3f, 14.6f), new Vector2(96.3f, 14.6f)),
        ("Braking West", new Vector2(103.3f, 147.4f), new Vector2(103.3f, 180f)),
        ("Braking East", new Vector2(126.2f, -7.4f), new Vector2(126.2f, 180f)),
        ("Apron West", new Vector2(-29.4f, -7.4f), new Vector2(31f, -7.4f)),
        ("Apron East", new Vector2(46f, -7.4f), new Vector2(126.2f, -7.4f))
    };

    [MenuItem("Tools/Chasing Horizon/Bake Track Perimeter Fences")]
    public static void Bake()
    {
        var prefab = PrefabUtility.LoadPrefabContents(Prefab);
        try
        {
            Build(prefab.transform.Find(Generated));
            if (!PrefabUtility.SaveAsPrefabAsset(prefab, Prefab))
                throw new InvalidOperationException("Could not save the Track perimeter.");
            AssetDatabase.SaveAssets();
        }
        finally { PrefabUtility.UnloadPrefabContents(prefab); }
    }

    public static void Build(Transform generated)
    {
        if (!generated) throw new InvalidOperationException("Build the proving ground before adding its fence.");
        var shader = Shader.Find(ShaderName);
        if (!shader) throw new InvalidOperationException("Missing the vehicle ink shader.");
        Material frame = Ink("Fence Frame", shader, new Color32(90, 117, 127, 255), .012f);
        Material wire = Ink("Fence Wire", shader, new Color32(130, 149, 152, 255), .002f);
        Material cap = Ink("Fence End Cap", shader, new Color32(187, 103, 67, 255), .009f);

        Transform root = Child(generated, Fence);
        var postLocations = new HashSet<Vector2>();
        foreach (var (name, start, end) in Runs)
        {
            Transform run = Child(root, name);
            run.localPosition = new Vector3(start.x, 0f, start.y);
            var offset = end - start;
            run.localRotation = Quaternion.LookRotation(new Vector3(offset.x, 0f, offset.y));
            float length = offset.magnitude;
            int panels = Mathf.CeilToInt(length / 3.2f);
            float span = length / panels;

            var solid = new FenceMesh(2);
            var links = new FenceMesh(1);
            solid.Bar(new Vector3(0f, LowerRail, 0f), new Vector3(0f, LowerRail, length), .044f, 0);
            solid.Bar(new Vector3(0f, UpperRail, 0f), new Vector3(0f, UpperRail, length), .042f, 0);
            for (int i = 0; i <= panels; i++)
            {
                float along = i == panels ? length : i * span;
                Vector2 position = i == panels ? end : i == 0 ? start : Vector2.Lerp(start, end, i / (float)panels);
                // Share posts where two runs meet.
                if (postLocations.Add(position))
                {
                    bool terminal = (i == panels && name.StartsWith("Braking", StringComparison.Ordinal)) ||
                        (name == "Apron West" && i == panels) || (name == "Apron East" && i == 0);
                    solid.Bar(new Vector3(0f, 0f, along), new Vector3(0f, PostHeight, along), .065f, 0);
                    solid.Bar(new Vector3(0f, PostHeight - .13f, along),
                        new Vector3(0f, PostHeight + .02f, along), .071f, terminal ? 1 : 0);
                }
                if (i < panels) Panel(links, along + .04f, along + span - .04f);
            }
            Renderer(run, "Posts and Rails", solid, frame, cap);
            Renderer(run, "Diamond Wire", links, wire).shadowCastingMode = ShadowCastingMode.Off;
            // Smooth single-piece collision along each run, independent of the wire holes.
            if (!run.TryGetComponent(out BoxCollider barrier)) barrier = run.gameObject.AddComponent<BoxCollider>();
            barrier.center = new Vector3(0f, PostHeight * .5f, length * .5f);
            barrier.size = new Vector3(.18f, PostHeight, length);
        }
    }

    private static void Panel(FenceMesh mesh, float from, float to)
    {
        float height = UpperRail - LowerRail;
        int lines = Mathf.CeilToInt((to - from + height) / WireStep);
        for (int i = 0; i < lines; i++)
        {
            float baseZ = from - height + (i + .5f) * WireStep;
            float first = Mathf.Max(0f, from - baseZ);
            float last = Mathf.Min(height, to - baseZ);
            if (last <= first) continue;
            // Opposite diagonals are offset a few millimetres to avoid coplanar crossings.
            mesh.Bar(new Vector3(-.004f, LowerRail + first, baseZ + first),
                new Vector3(-.004f, LowerRail + last, baseZ + last), .008f, 0);
            mesh.Bar(new Vector3(.004f, UpperRail - first, baseZ + first),
                new Vector3(.004f, UpperRail - last, baseZ + last), .008f, 0);
        }
    }

    private static Transform Child(Transform parent, string name)
    {
        var child = parent.Find(name);
        if (child) return child;
        child = new GameObject(name).transform;
        child.SetParent(parent, false);
        return child;
    }

    private static Material Ink(string name, Shader shader, Color color, float outline)
    {
        string path = Folder + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.SetColor("_BaseColor", color);
        material.SetFloat("_OutlineWidth", outline);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static MeshRenderer Renderer(Transform parent, string name, FenceMesh source, params Material[] materials)
    {
        string assetName = "Fence " + parent.name + " " + name;
        string path = Folder + "/" + assetName + ".asset";
        Mesh result = source.Make(assetName);
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh)
        {
            EditorUtility.CopySerialized(result, mesh);
            EditorUtility.SetDirty(mesh);
            Object.DestroyImmediate(result);
        }
        else
        {
            mesh = result;
            AssetDatabase.CreateAsset(mesh, path);
        }
        var go = Child(parent, name).gameObject;
        if (!go.TryGetComponent(out MeshFilter filter)) filter = go.AddComponent<MeshFilter>();
        if (!go.TryGetComponent(out MeshRenderer renderer)) renderer = go.AddComponent<MeshRenderer>();
        filter.sharedMesh = mesh;
        renderer.sharedMaterials = materials;
        return renderer;
    }

    public static void BakeAndValidate()
    {
        Bake();
        EditorSceneManager.OpenScene("Assets/Scenes/Track.unity");
        var ground = GameObject.Find("Track Test Area").transform;
        var fence = ground.Find(Generated + "/" + Fence);
        if (!fence || fence.childCount != Runs.Length) throw new InvalidOperationException("Fence runs are missing.");
        foreach (MeshRenderer renderer in fence.GetComponentsInChildren<MeshRenderer>())
            if (renderer.GetComponent<MeshFilter>().sharedMesh.vertexCount == 0 ||
                Array.Exists(renderer.sharedMaterials, m => !m || m.shader.name != ShaderName || ShaderUtil.ShaderHasError(m.shader)))
                throw new InvalidOperationException("Invalid fence geometry or material: " + renderer.name);

        Physics.SyncTransforms();
        RaycastHit Trace(float x, float z, Vector3 direction, float distance)
        {
            Physics.Raycast(ground.TransformPoint(new Vector3(x, .9f, z)),
                ground.TransformDirection(direction), out var hit, distance, ~0, QueryTriggerInteraction.Ignore);
            return hit;
        }
        foreach (var (name, start, end) in Runs)
        {
            Vector2 middle = (start + end) * .5f;
            Vector2 side = new Vector2(end.y - start.y, start.x - end.x).normalized;
            Vector2 origin = middle - side * .6f;
            if (Trace(origin.x, origin.y, new Vector3(side.x, 0f, side.y), 1.25f).collider !=
                fence.Find(name).GetComponent<BoxCollider>())
                throw new InvalidOperationException("Fence collision missing: " + name);
        }
        foreach (float x in new[] { 33f, 38.5f, 44f })
            if (Trace(x, -5f, Vector3.back, 5f).collider)
                throw new InvalidOperationException("The apron opening is blocked.");
        foreach (float x in new[] { 111f, 119f })
            if (Trace(x, 165f, Vector3.forward, 35f).collider)
                throw new InvalidOperationException("The braking runoff is blocked.");
        if (Trace(29f, 109f, Vector3.right, 63f).collider)
            throw new InvalidOperationException("The figure-eight drift zone is obstructed.");

        string directory = Environment.GetEnvironmentVariable("TRACK_FENCE_PREVIEWS");
        if (!string.IsNullOrEmpty(directory))
        {
            Render(ground, new Vector3(-24.5f, 2.75f, 27f), new Vector3(-29f, 1.1f, 39f),
                Path.Combine(directory, "track-toon-fence.png"));
            Render(ground, new Vector3(143f, 105f, -37f), new Vector3(48f, 0f, 80f),
                Path.Combine(directory, "track-fence-overview.png"), true);
        }
        Debug.Log($"TRACK FENCE PASS: {Runs.Length} ink-shaded mesh runs and collision; open apron, braking runoff and drift lanes.");
    }

    private static void Render(Transform ground, Vector3 position, Vector3 aim, string path, bool aerial = false)
    {
        var go = new GameObject("Fence validation camera");
        var camera = go.AddComponent<Camera>();
        camera.transform.position = ground.TransformPoint(position);
        camera.transform.LookAt(ground.TransformPoint(aim));
        camera.nearClipPlane = aerial ? 2f : .12f;
        camera.farClipPlane = 1500f;
        camera.fieldOfView = aerial ? 66f : 49f;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        var rt = new RenderTexture(1600, 960, 24);
        var image = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        var oldTarget = RenderTexture.active;
        float oldFog = RenderSettings.fogDensity;
        try
        {
            if (aerial) RenderSettings.fogDensity *= .43f;
            camera.targetTexture = rt;
            camera.Render();
            camera.Render();
            RenderTexture.active = rt;
            image.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            RenderSettings.fogDensity = oldFog;
            RenderTexture.active = oldTarget;
            camera.targetTexture = null;
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(go);
        }
    }

    private sealed class FenceMesh
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<int>[] triangles;

        public FenceMesh(int materials)
        {
            triangles = new List<int>[materials];
            for (int i = 0; i < materials; i++) triangles[i] = new List<int>();
        }

        public void Bar(Vector3 start, Vector3 end, float halfWidth, int material)
        {
            Vector3 axis = (end - start).normalized;
            Vector3 cross = Vector3.Cross(axis, Vector3.right).normalized * halfWidth;
            Vector3 side = Vector3.right * halfWidth;
            int offset = vertices.Count;
            foreach (Vector3 p in new[] { start, end })
            {
                vertices.Add(p - side - cross);
                vertices.Add(p + side - cross);
                vertices.Add(p + side + cross);
                vertices.Add(p - side + cross);
            }
            var list = triangles[material];
            void Quad(int a, int b, int c, int d)
            {
                list.Add(offset + a); list.Add(offset + b); list.Add(offset + c);
                list.Add(offset + a); list.Add(offset + c); list.Add(offset + d);
            }
            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) % 4;
                Quad(i, next, next + 4, i + 4);
            }
            Quad(3, 2, 1, 0);
            Quad(4, 5, 6, 7);
        }

        public Mesh Make(string name)
        {
            var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.subMeshCount = triangles.Length;
            for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
