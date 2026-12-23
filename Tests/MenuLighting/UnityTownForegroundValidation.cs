using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Copy to Assets/Editor in an isolated validation project. Does not save assets.
public static class UnityTownForegroundValidation
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        var air = Object.FindAnyObjectByType<AlpineAtmosphere>();
        Require(air && air.protectForegroundEdges, "Menu protects partially covered foreground edges.");
        Require(air.localFogDensity == 0 && air.shaftStrength == 0,
            "User-disabled local fog and sun shafts stay disabled.");
        Require(air.mistDensity > 0 && air.farBlurStart >= 180,
            "Distant valley atmosphere is retained separately.");
        foreach (string platform in new[] { "PC", "Mobile" })
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(
                "Assets/Settings/" + platform + "_Renderer.asset");
            var feature = renderer.rendererFeatures.Find(f => f is AlpineAtmosphereFeature);
            var shader = (Shader)new SerializedObject(feature).FindProperty("foregroundDepthCopyShader").objectReferenceValue;
            Require(shader && !ShaderUtil.ShaderHasError(shader), platform + " foreground-depth shader compiles.");
        }
        SyntheticEdges();
        Debug.Log("TOWN FOREGROUND PASS: no local fog/shafts, retained distant mist, foreground-preserving MSAA resolve.");
    }

    private static void SyntheticEdges()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        var camera = new GameObject("Foreground edge test").AddComponent<Camera>();
        camera.enabled = false;
        camera.fieldOfView = 50;
        camera.nearClipPlane = .1f;
        camera.farClipPlane = 1000;
        camera.allowMSAA = true;
        camera.allowHDR = true;
        var data = camera.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = false;
        data.antialiasing = AntialiasingMode.None;
        var air = new GameObject("Synthetic atmosphere").AddComponent<AlpineAtmosphere>();
        Require(!air.protectForegroundEdges, "Other scenes retain their existing resolve by default.");
        air.hazeDensity = .003f;
        air.hazeHeight = 1000;
        air.hazeColor = Color.white;
        air.clearDistance = 10;
        air.nearFadeDistance = 1;
        air.mistDensity = 0;
        air.localFogDensity = 0;
        air.sunScattering = 0;
        air.wind = Vector2.zero;
        air.downsample = 3;
        var material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        material.SetColor("_BaseColor", Color.black);
        var background = GameObject.CreatePrimitive(PrimitiveType.Quad);
        background.transform.position = new Vector3(0,0,500);
        background.transform.localScale = new Vector3(2000,1000,1);
        background.GetComponent<MeshRenderer>().sharedMaterial = material;
        var cable = GameObject.CreatePrimitive(PrimitiveType.Quad);
        cable.transform.position = new Vector3(0,0,5);
        cable.transform.localScale = new Vector3(5,.012f,1);
        cable.transform.rotation = Quaternion.Euler(0,0,19);
        cable.GetComponent<MeshRenderer>().sharedMaterial = material;
        var previous = QualitySettings.renderPipeline;
        var source = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        var pipeline = Object.Instantiate(source);
        pipeline.msaaSampleCount = 4;
        QualitySettings.renderPipeline = pipeline;
        try
        {
            air.protectForegroundEdges = false;
            var old = Render(camera, "town-edges-old.png");
            air.protectForegroundEdges = true;
            var corrected = Render(camera, "town-edges-corrected.png");
            int rescued = 0, backgroundChanged = 0;
            for (int i=0; i<old.Length; i++)
            {
                if (old[i].r - corrected[i].r > 12) rescued++;
                if (Mathf.Abs(old[i].r - corrected[i].r) > 3 && i/640 > 270) backgroundChanged++;
            }
            Require(rescued > 25, "Thin cable retains MSAA coverage instead of being fogged at background depth: " + rescued);
            Require(backgroundChanged == 0, "Foreground resolve does not remove the distant atmosphere.");
            Debug.Log("Foreground cable samples protected: " + rescued);
            pipeline.msaaSampleCount = 1;
            air.protectForegroundEdges = false;
            var singleOld = Render(camera, "town-edges-no-msaa-old.png");
            air.protectForegroundEdges = true;
            var singleNew = Render(camera, "town-edges-no-msaa.png");
            for (int i=0; i<singleOld.Length; i++)
                Require(Mathf.Abs(singleOld[i].r-singleNew[i].r) <= 1, "Single-sample depth is unchanged.");
            Require(!ShaderUtil.ShaderHasError(Shader.Find("Hidden/Chasing Horizon/Atmosphere Foreground Depth")),
                "MSAA and single-sample shader variants compile.");
        }
        finally
        {
            QualitySettings.renderPipeline = previous;
            Object.DestroyImmediate(pipeline);
            Object.DestroyImmediate(material);
        }
    }

    private static Color32[] Render(Camera camera, string name)
    {
        int samples = ((UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline).msaaSampleCount;
        var rt = RenderTexture.GetTemporary(640,360,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,samples);
        var previous = RenderTexture.active;
        var texture = new Texture2D(640,360,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture = rt;
            camera.Render(); camera.Render();
            RenderTexture.active = rt;
            texture.ReadPixels(new Rect(0,0,640,360),0,0); texture.Apply();
            File.WriteAllBytes(name,texture.EncodeToPNG());
            return texture.GetPixels32();
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(texture);
        }
    }

    private static void Require(bool valid, string message)
    {
        if (!valid) throw new InvalidOperationException(message);
    }
}
