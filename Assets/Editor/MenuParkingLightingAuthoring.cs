using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class MenuParkingLightingAuthoring
{
    private const string ScenePath = "Assets/Scenes/Main menu.unity";
    public const string ReflectionPath = "Assets/UI/MainMenu/Countryside/Lighting/Parking lot sunlight.exr";

    [MenuItem("Tools/Chasing Horizon/Refresh Parking Lot Sunlight and Reflection")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);
        var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
        if (!menu || !RenderSettings.sun) throw new InvalidOperationException("Main menu camera/sun is missing.");
        var sun = RenderSettings.sun;
        sun.color = new Color(1,.9254902f,.827451f);
        sun.intensity = 2.3f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = .86f;
        sun.shadowBias = .02f;
        sun.shadowNormalBias = .12f;
        var shadowSettings = sun.GetUniversalAdditionalLightData();
        shadowSettings.usePipelineSettings = false;
        shadowSettings.softShadowQuality = SoftShadowQuality.High;
        EditorUtility.SetDirty(shadowSettings);
        EditorUtility.SetDirty(sun);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.66f,.77f,.91f);
        RenderSettings.ambientEquatorColor = new Color(.66f,.64f,.60f);
        RenderSettings.ambientGroundColor = new Color(.54f,.45f,.34f);
        var accents = menu.menuCamera.GetComponent<MenuParkingLighting>();
        if (!accents) accents = menu.menuCamera.gameObject.AddComponent<MenuParkingLighting>();
        var settings = new SerializedObject(accents);
        settings.FindProperty("menuCamera").objectReferenceValue = menu.menuCamera;
        settings.ApplyModifiedPropertiesWithoutUndo();

        var probe = scene.GetRootGameObjects().SelectMany(go=>go.GetComponentsInChildren<ReflectionProbe>(true))
            .Single(p=>p.name=="Showcase Sky Reflection");
        probe.enabled = true;
        probe.resolution = 256;
        probe.size = new Vector3(48,16,48);
        probe.boxProjection = true;
        probe.intensity = .85f;
        probe.renderDynamicObjects = true;
        probe.hdr = true;
        probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
        probe.mode = ReflectionProbeMode.Baked;
        probe.cullingMask &= ~(1<<5);
        var cars = new[] { menu.redShowcase,menu.tofuShowcase,menu.bmwShowcase,menu.roadsterShowcase,
            menu.lancerShowcase,menu.skylineShowcase,menu.sycloneShowcase,menu.peugeotShowcase,
            menu.wranglerShowcase,menu.porsche911Showcase,menu.dodgeViperShowcase,menu.showcaseRider };
        var hidden = new Dictionary<Renderer,bool>();
        var mist = UnityEngine.Object.FindAnyObjectByType<MenuMistClouds>();
        bool mistEnabled = mist && mist.enabled;
        try
        {
            // Reflections belong to the parking lot, not whichever car happened
            // to be selected while baking. Do not disable the car-parented sun.
            foreach (var root in cars.Where(root=>root))
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                    if (!hidden.ContainsKey(renderer)) { hidden.Add(renderer,renderer.enabled); renderer.enabled=false; }
            if (mistEnabled) mist.enabled = false;
            AssetDatabase.SaveAssets();
            if (!Lightmapping.BakeReflectionProbe(probe,ReflectionPath))
                throw new InvalidOperationException("Parking reflection bake failed.");
            AssetDatabase.ImportAsset(ReflectionPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(ReflectionPath);
            importer.sRGBTexture = false;
            importer.filterMode = FilterMode.Trilinear;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.compressionQuality = 100;
            importer.SaveAndReimport();
            probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(ReflectionPath);
            if (!probe.customBakedTexture) throw new InvalidOperationException("Parking reflection asset missing.");
            probe.mode = ReflectionProbeMode.Custom;
        }
        finally
        {
            foreach (var pair in hidden) if (pair.Key) pair.Key.enabled=pair.Value;
            if (mist) mist.enabled=mistEnabled;
        }
        EditorUtility.SetDirty(probe);
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save menu sunlight.");
        Debug.Log("PARKING SUNLIGHT BUILT: warm daylight, high-quality soft shadows and a baked, car-independent lot reflection.");
    }
}
