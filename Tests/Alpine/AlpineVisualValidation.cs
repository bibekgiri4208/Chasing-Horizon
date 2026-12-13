// Isolated graphics-device validation. Does not touch the user's open editor.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class AlpineVisualValidation
{
    public static void Capture()
    {
        try
        {
            var startup = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(startup.path)) EditorSceneManager.SaveScene(startup, "Assets/Validation Startup.unity");
            CheckEdgeSelection();
            CheckPinePolygons();
            CarPanelInkBuilder.Bake();
            if (!File.Exists(AlpineEndlessBuilder.ScenePath)) AlpineEndlessBuilder.Build();
            AlpineEndlessBuilder.Validate();
            Directory.CreateDirectory("VisualCaptures");
            AlpineEndlessBuilder.Capture(Path.GetFullPath("VisualCaptures/Preview.png"));
            EditorSceneManager.OpenScene(AlpineEndlessBuilder.ScenePath);
            var course = UnityEngine.Object.FindAnyObjectByType<AlpineEndlessRoad>();
            if (!course.meadowMaterial || !course.mountainMaterial || !course.foliageMaterial || !course.inkMaterial)
                throw new Exception("Missing scene-local surface treatments.");
            if (course.foliageMaterial.FindPass("Jagged pine silhouette") < 0 ||
                course.foliageMaterial.GetFloat("_OutlinePixels") <= 0)
                throw new Exception("Missing outlined pine treatment.");
            var filters = course.GetComponentsInChildren<MeshFilter>();
            foreach (string name in new[] { "Faceted Meadow", "Graded Grass Verge", "Pale Mountain Faces",
                "Angular Alpine Pines", "Roadside Pine Silhouettes", "Drawn Branch Edges" })
            {
                var filter = filters.First(f => f.name == name);
                if (!filter.GetComponent<MeshRenderer>().sharedMaterial) throw new Exception("Missing material: " + name);
            }
            // Shared mountain edges must have matching positions and smooth normals.
            var bands = filters.Where(f => f.name == "Pale Mountain Faces").OrderBy(f => f.transform.position.z).ToArray();
            for (int i = 0; i < bands.Length - 1; i++)
            {
                var a = bands[i]; var b = bands[i + 1];
                var av = a.sharedMesh.vertices; var an = a.sharedMesh.normals;
                var bv = b.sharedMesh.vertices; var bn = b.sharedMesh.normals;
                for (int v = 0; v < av.Length; v++)
                {
                    if (Mathf.Abs(av[v].z - 512) > .001f) continue;
                    int match = Array.FindIndex(bv, p => Mathf.Abs(p.z) < .001f && Mathf.Abs(p.x - av[v].x) < .002f);
                    if (match < 0 || Mathf.Abs(av[v].y - bv[match].y) > .002f || Vector3.Angle(an[v], bn[match]) > .15f)
                        throw new Exception("Mountain band seam at " + a.transform.parent.name);
                }
            }
            var camera = Camera.main;
            camera.GetComponent<RacingChaseCamera>().enabled = false;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            var cars = camera.gameObject.scene.GetRootGameObjects()
                .SelectMany(g => g.GetComponentsInChildren<ArcadeCarController>(true)).ToArray();
            foreach (var candidate in cars) candidate.gameObject.SetActive(false);
            var pine = filters.First(f => f.name == "Roadside Pine Silhouettes");
            var pineVertices = pine.sharedMesh.vertices;
            var shellNormals = new System.Collections.Generic.List<Vector3>();
            pine.sharedMesh.GetUVs(1, shellNormals);
            if (shellNormals.Count != pineVertices.Length)
                throw new Exception("Pine silhouette normals are missing from the independent UV1 channel.");
            var trunk = new Bounds(pineVertices[0], Vector3.zero);
            for (int i = 1; i < 36; i++) trunk.Encapsulate(pineVertices[i]);
            Vector3 foot = pine.transform.TransformPoint(new Vector3(trunk.center.x, trunk.min.y, trunk.center.z));
            float treeHeight = trunk.size.y / .54f;
            Vector3 treeTarget = foot + Vector3.up * treeHeight * .52f;
            Vector3 treeView = foot + new Vector3(6.6f, treeHeight * .5f, 4.5f);
            camera.transform.SetPositionAndRotation(treeView, Quaternion.LookRotation(treeTarget - treeView));
            Frame(camera, "VisualCaptures/TreeClose.png");
            var pathPreview = new AlpineRoadPath(course.seed);
            pathPreview.EnsureAhead(100);
            var roadSample = pathPreview.Samples.First(s => s.distance >= 39);
            Vector3 roadView = roadSample.position - roadSample.forward * 2 + Vector3.up * 1.8f;
            camera.transform.SetPositionAndRotation(roadView,
                Quaternion.LookRotation(roadSample.position + roadSample.forward * 3 - roadView));
            Frame(camera, "VisualCaptures/AsphaltClose.png");
            foreach (var car in cars)
            {
                car.gameObject.SetActive(true);
                foreach (var entry in new[] { ("Rear", new Vector3(2.7f, 1.5f, -4f)), ("Front", new Vector3(-2.6f, 1.4f, 4f)) })
                {
                    Vector3 target = car.transform.position + Vector3.up * .45f;
                    Vector3 p = car.transform.position + car.transform.rotation * entry.Item2;
                    camera.transform.SetPositionAndRotation(p, Quaternion.LookRotation(target - p));
                    Frame(camera, "VisualCaptures/" + car.name + "-" + entry.Item1 + ".png");
                }
                car.gameObject.SetActive(false);
            }
            foreach (string path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefab/Cars" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!prefab.GetComponent<ArcadeCarController>()) continue;
                var ink = prefab.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name == "Toon Panel Lines").ToArray();
                if (ink.Length == 0 || ink.Any(f => !f.sharedMesh || f.sharedMesh.vertexCount == 0))
                    throw new Exception("Missing baked car lines: " + path);
                if (ink.Sum(f => f.sharedMesh.vertexCount / 4) < 100)
                    throw new Exception("Body detail was lost; only small lamp/border meshes were inked: " + path);
                foreach (var line in ink)
                {
                    var sides = new System.Collections.Generic.List<Vector2>();
                    line.sharedMesh.GetUVs(3, sides);
                    if (sides.Count != line.sharedMesh.vertexCount) throw new Exception("Missing screen-width data: " + path);
                }
            }
            foreach (string name in new[] { "Chasing Horizon/Alpine Surface", "Chasing Horizon/Car Panel Ink" })
            {
                var shader = Shader.Find(name);
                var errors = ShaderUtil.GetShaderMessages(shader).Where(m => m.severity.ToString() == "Error").ToArray();
                if (!shader.isSupported || errors.Length > 0)
                    throw new Exception(name + ": " + string.Join("; ", errors.Select(m => m.message)));
            }
            File.WriteAllText("VisualResult.txt", "PASS: surface materials; mountain position/normal joins; six cars with baked panel ink; shaders compiled; road determinism; offscreen landscape and car captures.");
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            File.WriteAllText("VisualResult.txt", "FAIL: " + error);
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    private static void CheckPinePolygons()
    {
        var mesh = new AlpineMesh();
        for (int i = 0; i < 24; i++)
        {
            mesh.Reuse(Vector2.zero);
            float height = 2.8f + i * .21f;
            mesh.Pine(Vector3.zero, height, height * .225f, i * .317f, new Color(.45f,.55f,.3f));
            if (mesh.VertexCount != 756)
                throw new Exception("A concave pine branch failed to triangulate at rotation " + i);
        }
    }

    private static void CheckEdgeSelection()
    {
        var go = new GameObject("Synthetic panel");
        var metricRoot = new GameObject("Metric root");
        var mesh = new Mesh();
        try
        {
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            // Deliberately split shared vertices, as imported UV seams do.
            mesh.vertices = new[] { Vector3.zero, Vector3.forward, Vector3.right,
                Vector3.right, Vector3.forward, Vector3.right + Vector3.forward };
            mesh.triangles = new[] { 0, 1, 2, 3, 4, 5 };
            var palettes = new System.Collections.Generic.Dictionary<Texture, Texture2D>();
            var ink = CarPanelInkBuilder.BuildEdges(filter, go.transform, Array.Empty<Material>(), palettes, out int edges);
            if (ink) UnityEngine.Object.DestroyImmediate(ink);
            if (edges != 4) throw new Exception("Coplanar triangulation/UV splits were incorrectly inked: " + edges);
            var points = mesh.vertices; points[5].y = .35f; mesh.vertices = points;
            ink = CarPanelInkBuilder.BuildEdges(filter, go.transform, Array.Empty<Material>(), palettes, out edges);
            if (ink) UnityEngine.Object.DestroyImmediate(ink);
            if (edges != 4) throw new Exception("A shallow incidental body facet was traced: " + edges);
            points[5].y = 1; mesh.vertices = points;
            ink = CarPanelInkBuilder.BuildEdges(filter, go.transform, Array.Empty<Material>(), palettes, out edges);
            if (ink) UnityEngine.Object.DestroyImmediate(ink);
            if (edges != 5) throw new Exception("A sharp internal crease was not inked: " + edges);
            points[5].y = 0; mesh.vertices = points;
            mesh.subMeshCount = 2;
            mesh.SetTriangles(new[] { 0, 1, 2 }, 0);
            mesh.SetTriangles(new[] { 3, 4, 5 }, 1);
            ink = CarPanelInkBuilder.BuildEdges(filter, go.transform, Array.Empty<Material>(), palettes, out edges);
            if (ink) UnityEngine.Object.DestroyImmediate(ink);
            if (edges != 5) throw new Exception("A coplanar material boundary was not inked: " + edges);
            filter.transform.localScale = Vector3.one * 1000;
            mesh.vertices = mesh.vertices.Select(p => p / 1000).ToArray();
            ink = CarPanelInkBuilder.BuildEdges(filter, metricRoot.transform,
                Array.Empty<Material>(), palettes, out edges);
            if (ink) UnityEngine.Object.DestroyImmediate(ink);
            if (edges != 5) throw new Exception("Small FBX local coordinates lost valid panel faces: " + edges);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(mesh);
            UnityEngine.Object.DestroyImmediate(go);
            UnityEngine.Object.DestroyImmediate(metricRoot);
        }
    }

    private static void Frame(Camera camera, string path)
    {
        var target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var image = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        var previous = RenderTexture.active;
        try
        {
            camera.targetTexture = target; camera.Render(); camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = null; RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(image); target.Release(); UnityEngine.Object.DestroyImmediate(target);
        }
    }
}
