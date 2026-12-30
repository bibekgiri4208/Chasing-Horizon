using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// Run in an isolated batch editor. Measure two independent paths: car mask
// dilation on the left and an extruded scenery hull on the right.
public static class ResolutionInkValidation
{
    public static void Run()
    {
        if (!Application.isBatchMode) throw new System.Exception("Use an isolated batch editor.");
        ShaderUtil.allowAsyncCompilation = false;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
        QualitySettings.renderPipeline = pipeline;
        var feature = data.rendererFeatures.OfType<CarOuterOutlineFeature>().Single();
        var smoke = data.rendererFeatures.OfType<TireSmokeOutlineFeature>().Single();
        foreach (var other in data.rendererFeatures)
            if (other && other != feature) other.SetActive(false);

        var camera = new GameObject("Outline probe").AddComponent<Camera>();
        camera.fieldOfView = 60;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.white;
        camera.transform.position = Vector3.back * 5;
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        // Sample multiple subpixel positions rather than a single aligned edge.
        box.transform.SetPositionAndRotation(Vector3.left, Quaternion.Euler(0, 0, 9));
        var paint = new Material(Shader.Find("Chasing Horizon/Matte Facets Ink"));
        paint.SetFloat("_CarToon", 1);
        paint.SetFloat("_ToonGlass", 1);
        box.GetComponent<Renderer>().sharedMaterial = paint;
        var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.transform.position = Vector3.right;
        sphere.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        var hull = Object.Instantiate(sphere).GetComponent<Renderer>();
        // Course trees store a seam suppression mask in UV0. A primitive's
        // regular wrap UVs would suppress most of the silhouette.
        var mesh = Object.Instantiate(hull.GetComponent<MeshFilter>().sharedMesh);
        mesh.uv = new Vector2[mesh.vertexCount];
        hull.GetComponent<MeshFilter>().sharedMesh = mesh;
        var contour = new Material(Shader.Find("Chasing Horizon/Menu Scenery Outline"));
        contour.SetFloat("_TreeInkReach", 100);
        contour.SetColor("_InkColor", Color.black);
        hull.sharedMaterial = contour;

        Vector2 Measure(int width, int height, bool plume = false)
        {
            feature.SetActive(false);
            smoke.SetActive(false);
            hull.enabled = false;
            var plain = Strip(camera, width, height);
            feature.SetActive(true);
            smoke.SetActive(plume);
            hull.enabled = !plume;
            var ink = Strip(camera, width, height);
            Vector2 coverage = Vector2.zero;
            for (int i = 0; i < plain.Length; i++)
                coverage[i % width < width / 2 ? 0 : 1] += Mathf.Max(0, plain[i].r - ink[i].r);
            // Two edges per row, normalized to a common viewing height.
            coverage *= 1080f / height / (2 * (plain.Length / width));
            Debug.Log($"Ink at {width}x{height}, render scale {pipeline.renderScale}, " +
                $"{camera.fieldOfView:F0} deg, front face {box.transform.position.z - camera.transform.position.z - box.transform.localScale.z * .5f:F1} m: " +
                $"car {coverage.x:F2}, {(plume ? "smoke" : "scenery")} {coverage.y:F2} equivalent pixels at 1080p");
            return coverage;
        }

        var reference = Measure(1920, 1080);
        if (reference.x < 2 || reference.y < 1) throw new System.Exception("Missing reference outlines.");
        foreach (var (width, height) in new[] { (1280, 720), (2560, 1440), (3840, 2160), (2560, 1080) })
        {
            var actual = Measure(width, height);
            if (Mathf.Abs(actual.x - reference.x) > .15f * reference.x ||
                Mathf.Abs(actual.y - reference.y) > .15f * reference.y)
                throw new System.Exception($"Relative outline coverage changed at {width}x{height}.");
        }

        // Use the shared smoke pass without a running particle simulation.
        // Register a visible renderer the same way the course registers plumes.
        sphere.SetActive(false);
        var puff = Object.Instantiate(box).GetComponent<Renderer>();
        puff.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Effects/Tire Smoke.mat");
        var sources = (System.Collections.Generic.List<Renderer>)typeof(TireSmokeOutlineFeature)
            .GetField("Scenery", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
            .GetValue(null);
        sources.Add(puff);
        try
        {
            // Hold screen area constant and test a plain camera first, so
            // distance scaling cannot depend on the Touge lighting callback.
            Vector2 At(float distance)
            {
                float scale = distance / 5f;
                box.transform.position = camera.transform.position + new Vector3(-scale, 0, distance);
                puff.transform.position = camera.transform.position + new Vector3(scale, 0, distance);
                box.transform.localScale = puff.transform.localScale = Vector3.one * scale;
                return Measure(1920, 1080, true);
            }

            var close = At(5);
            if (close.y < 1 || Mathf.Abs(close.x - reference.x) > .1f)
                throw new System.Exception($"Missing close outlines: {close}");
            var previousPair = close;
            foreach (int distance in new[] { 10, 20, 32 })
            {
                var actual = At(distance);
                for (int i = 0; i < 2; ++i)
                    if (actual[i] <= 0 || actual[i] >= previousPair[i] * .87f ||
                        Mathf.Abs(actual[i] * distance / (5 * close[i]) - 1) > .35f)
                        throw new System.Exception($"Unexpected car/smoke stroke at {distance} m: {actual}");
                previousPair = actual;
            }
            camera.fieldOfView = 90;
            var wide = At(5);
            if (wide.x >= .8f * close.x || wide.y >= .8f * close.y || wide.x <= 0 || wide.y <= 0)
                throw new System.Exception($"Unexpected wide-angle outlines: {wide}");
        }
        finally
        {
            sources.Remove(puff);
            Object.DestroyImmediate(puff.gameObject);
        }

        // Exercise the real Touge camera callback with no nearby contact shadows.
        camera.fieldOfView = 60;
        sphere.SetActive(true);
        camera.gameObject.AddComponent<RacingChaseCamera>();
        var lighting = new SerializedObject(camera.gameObject.AddComponent<MenuParkingLighting>());
        lighting.FindProperty("menuCamera").objectReferenceValue = camera;
        lighting.ApplyModifiedPropertiesWithoutUndo();
        float previous = reference.x;
        foreach (int distance in new[] { 5, 10, 20, 32 })
        {
            float scale = distance / 5f;
            box.transform.position = camera.transform.position + new Vector3(-scale, 0, distance);
            box.transform.localScale = Vector3.one * scale;
            float weight = Measure(1920, 1080).x;
            if (distance == 5 ? Mathf.Abs(weight - reference.x) > .1f :
                weight <= 0 || weight >= previous * .87f)
                throw new System.Exception($"Unexpected Touge stroke at {distance} m: {weight}.");
            previous = weight;
        }
    }

    private static Color[] Strip(Camera camera, int width, int height)
    {
        const int rows = 64;
        var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear);
        var strip = new Texture2D(width, rows, TextureFormat.RGBAHalf, false, true);
        var previous = RenderTexture.active;
        try
        {
            camera.targetTexture = rt;
            camera.Render();
            camera.Render();
            RenderTexture.active = rt;
            strip.ReadPixels(new Rect(0, (height - rows) / 2, width, rows), 0, 0);
            return strip.GetPixels();
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
            Object.DestroyImmediate(strip);
            Object.DestroyImmediate(rt);
        }
    }
}
