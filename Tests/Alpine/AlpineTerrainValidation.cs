// Isolated graphics-device checks for textured terrain and outlined scenery.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class AlpineTerrainValidation
{
    public static void Capture() => CaptureScene(true);

    // Exercises the committed scene/material references without repairing them.
    public static void CaptureSavedScene() => CaptureScene(false);

    private static void CaptureScene(bool refresh)
    {
        var physicsErrors = new List<string>();
        void Log(string message, string stack, LogType severity)
        {
            if (message.Contains("cleaning the mesh failed")) physicsErrors.Add(message + "\n" + stack);
        }
        Application.logMessageReceived += Log;
        try
        {
            var startup = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(startup.path)) EditorSceneManager.SaveScene(startup, "Assets/Validation Startup.unity");
            AlpineGroundTextureBaker.Ensure();
            if (!File.Exists(AlpineEndlessBuilder.ScenePath)) AlpineEndlessBuilder.Build();
            if (refresh) AlpineEndlessBuilder.RefreshPresentation();
            Directory.CreateDirectory("TerrainCaptures");
            AlpineEndlessBuilder.Capture(Path.GetFullPath("TerrainCaptures/Driving.png"));
            EditorSceneManager.OpenScene(AlpineEndlessBuilder.ScenePath);
            var course = UnityEngine.Object.FindAnyObjectByType<AlpineEndlessRoad>();
            var filters = course.GetComponentsInChildren<MeshFilter>();
            if (course.grassPerTile != 900 || course.stonesPerTile != 26)
                throw new Exception("Missing revised scenery densities.");
            var meadow = course.meadowMaterial;
            foreach (string property in new[] { "_MeadowMap", "_DirtMap" })
            {
                if (!(meadow.GetTexture(property) is Texture2D texture) || texture.width < 1024)
                    throw new Exception("Missing high-resolution terrain albedo: " + property);
                var importer = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture));
                if (!importer.sRGBTexture || !importer.mipmapEnabled || importer.wrapMode != TextureWrapMode.Repeat || importer.anisoLevel < 4)
                    throw new Exception("Incorrect terrain texture sampling settings: " + property);
            }
            if (meadow.GetFloat("_TerrainTextureStrength") < .99f) throw new Exception("Terrain textures are not enabled.");
            var shoulders = filters.First(f => f.name == "Gravel Shoulders");
            var verge = filters.First(f => f.name == "Graded Grass Verge");
            if (shoulders.GetComponent<MeshRenderer>().sharedMaterial != meadow ||
                verge.GetComponent<MeshRenderer>().sharedMaterial != meadow)
                throw new Exception("Dirt and grass do not share the continuous terrain material.");
            if (shoulders.sharedMesh.colors.Any(c => c.a > .001f) ||
                !verge.sharedMesh.colors.Any(c => c.a > .05f && c.a < .95f))
                throw new Exception("Missing continuous dirt-to-grass coverage mask.");
            foreach (string name in new[] { "Scattered Limestone", "Outlined Verge Stones", "Bend Chevrons and Reflectors" })
            {
                var filter = filters.First(f => f.name == name);
                if (filter.GetComponent<MeshRenderer>().sharedMaterial != course.propMaterial ||
                    filter.GetComponent<MeshCollider>())
                    throw new Exception("Props must be outlined, render-only solid meshes: " + name);
                var shell = new List<Vector3>();
                filter.sharedMesh.GetUVs(1, shell);
                if (shell.Count != filter.sharedMesh.vertexCount) throw new Exception("Missing prop silhouette normals: " + name);
                var properties = new MaterialPropertyBlock();
                filter.GetComponent<MeshRenderer>().GetPropertyBlock(properties);
                float width = properties.GetFloat("_OutlinePixels");
                if (name == "Bend Chevrons and Reflectors" ? width != 0 : !Mathf.Approximately(width, 1.25f))
                    throw new Exception("Only rocks and stones should receive the slightly bolder outline: " + name);
            }
            if (course.propMaterial.GetFloat("_SurfaceType") != 5 || course.propMaterial.GetFloat("_OutlinePixels") <= 0)
                throw new Exception("Props are not using the toon-outline treatment.");
            var grass = filters.First(f => f.name == "Pale Grass Flecks");
            if (grass.GetComponent<MeshRenderer>().sharedMaterial != course.grassMaterial || grass.sharedMesh.vertexCount < 36)
                throw new Exception("Missing folded grass-clump models.");
            foreach (var filter in filters.Where(f => f.GetComponent<MeshRenderer>().sharedMaterial == course.propMaterial ||
                f.GetComponent<MeshRenderer>().sharedMaterial == course.grassMaterial))
            {
                var mesh = filter.sharedMesh;
                var vertices = mesh.vertices;
                var triangles = mesh.triangles;
                foreach (Vector3 vertex in vertices)
                    if (!Finite(vertex.x) || !Finite(vertex.y) || !Finite(vertex.z))
                        throw new Exception("Non-finite scenery vertex: " + filter.name);
                for (int i = 0; i < triangles.Length; i += 3)
                    if (Vector3.Cross(vertices[triangles[i + 1]] - vertices[triangles[i]],
                        vertices[triangles[i + 2]] - vertices[triangles[i]]).sqrMagnitude <= 1e-16f)
                        throw new Exception("Collapsed scenery triangle: " + filter.name);
            }

            var camera = Camera.main;
            camera.GetComponent<RacingChaseCamera>().enabled = false;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            foreach (var car in camera.gameObject.scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ArcadeCarController>(true)))
                car.gameObject.SetActive(false);
            Vector3 clump = FirstBounds(grass, 36).center;
            View(clump + new Vector3(1.6f, 1.0f, -2.4f), clump, "MeadowClose");
            var stone = filters.First(f => f.name == "Scattered Limestone");
            Bounds stoneBounds = FirstBounds(stone, 63);
            float reach = Mathf.Max(1.7f, stoneBounds.size.magnitude * 1.8f);
            View(stoneBounds.center + new Vector3(reach * .65f, reach * .45f, -reach),
                stoneBounds.center, "ToonStone");
            var poles = filters.First(f => f.GetComponent<AlpineRoadsidePost>());
            Vector3 pole = poles.GetComponent<MeshRenderer>().bounds.center;
            View(pole + new Vector3(.8f,.25f,-1.5f), pole, "ToonPole");

            var path = new AlpineRoadPath(course.seed);
            path.EnsureAhead(250);
            var sample = path.Samples.First(s => s.distance >= 39);
            Vector3 edge = sample.position + sample.Right * (course.roadHalfWidth + .95f);
            View(edge + sample.Right * 1.9f - sample.forward * 1.7f + Vector3.up * 1.5f,
                edge + sample.forward * .8f, "VergeBlend");
            bool capturedBoard = false;
            for (int i = 0; i + 8 < path.Samples.Count; i++)
            {
                var a = path.Samples[i]; var b = path.Samples[i + 1];
                if ((int)(a.distance / 22) == (int)(b.distance / 22)) continue;
                float angle = Vector3.SignedAngle(a.forward, path.Samples[i + 7].forward, Vector3.up);
                if (Mathf.Abs(angle) <= 18) continue;
                Vector3 board = a.position + a.Right * (-Mathf.Sign(angle) * (course.roadHalfWidth + .62f)) + Vector3.up * 1.05f;
                View(board - a.forward * 2 + Vector3.up * .2f, board, "ToonBoard");
                capturedBoard = true;
                break;
            }
            if (!capturedBoard) throw new Exception("No direction-board close-up captured.");
            var errors = ShaderUtil.GetShaderMessages(Shader.Find("Chasing Horizon/Alpine Surface"))
                .Where(m => m.severity.ToString() == "Error").ToArray();
            if (errors.Length > 0 || physicsErrors.Count > 0)
                throw new Exception(string.Join("; ", errors.Select(m => m.message).Concat(physicsErrors)));
            File.WriteAllText("TerrainResult.txt", "PASS: " + (refresh ? "refreshed" : "saved") +
                " scene; 1024px repeatable sRGB/mipmapped/aniso terrain albedos; shared shoulder/verge/meadow material; continuous coverage mask; folded grass models; outlined stone/board/pole batches; finite, non-collapsed scenery triangles; no added prop colliders; shader compilation; close-up/driving/overhead captures; no PhysX cleaning errors during scene construction.");
            EditorApplication.Exit(0);

            void View(Vector3 eye, Vector3 target, string name)
            {
                camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye));
                Frame(camera, "TerrainCaptures/" + name + ".png");
            }
        }
        catch (Exception error)
        {
            File.WriteAllText("TerrainResult.txt", "FAIL: " + error);
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
        finally { Application.logMessageReceived -= Log; }
    }

    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    private static Bounds FirstBounds(MeshFilter filter, int count)
    {
        var vertices = filter.sharedMesh.vertices;
        var result = new Bounds(filter.transform.TransformPoint(vertices[0]), Vector3.zero);
        for (int i = 1; i < count; i++) result.Encapsulate(filter.transform.TransformPoint(vertices[i]));
        return result;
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
            image.ReadPixels(new Rect(0,0,1600,900), 0, 0); image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = null; RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(image); target.Release(); UnityEngine.Object.DestroyImmediate(target);
        }
    }
}
