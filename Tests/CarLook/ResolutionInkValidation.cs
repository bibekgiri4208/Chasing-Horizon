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
        foreach (var other in data.rendererFeatures)
            if (other && other != feature) other.SetActive(false);

        var camera = new GameObject("Outline probe").AddComponent<Camera>();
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

        Vector2 Measure(int width, int height)
        {
            feature.SetActive(false);
            hull.enabled = false;
            var plain = Strip(camera, width, height);
            feature.SetActive(true);
            hull.enabled = true;
            var ink = Strip(camera, width, height);
            Vector2 coverage = Vector2.zero;
            for (int i = 0; i < plain.Length; i++)
                coverage[i % width < width / 2 ? 0 : 1] += Mathf.Max(0, plain[i].r - ink[i].r);
            // Two edges per row, normalized to a common viewing height.
            coverage *= 1080f / height / (2 * (plain.Length / width));
            Debug.Log($"Ink at {width}x{height}, render scale {pipeline.renderScale}: " +
                $"car {coverage.x:F2}, scenery {coverage.y:F2} equivalent pixels at 1080p");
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

        // Exercise the real Touge camera callback with no nearby contact
        // shadows. Hold the projected test patch constant to isolate line width.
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
