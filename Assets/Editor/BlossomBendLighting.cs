using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Editor-only authoring for the low-poly menu's daylight and atmosphere.
public static class BlossomBendLighting
{
    const string Folder = "Assets/UI/MainMenu/Countryside/Lighting";
    const string ScenePath = "Assets/Scenes/Main menu.unity";
    const string RigName = "Late afternoon light";

    [MenuItem("Tools/Chasing Horizon/Light Countryside Menu")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);
        Apply(GameObject.Find("Countryside - Blossom Bend")?.transform, Object.FindAnyObjectByType<MainMenuController>());
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene);
    }

    public static void Apply(Transform landscape, MainMenuController menu)
    {
        if (!landscape || !menu) throw new InvalidOperationException("The menu and countryside must both exist.");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/UI/MainMenu/Countryside", "Lighting");
        Transform previous = landscape.Find(RigName);
        if (previous) Object.DestroyImmediate(previous.gameObject);
        Transform rig = new GameObject(RigName).transform;
        rig.SetParent(landscape, false);

        var sun = RenderSettings.sun;
        sun.transform.rotation = Quaternion.LookRotation(landscape.TransformDirection(new Vector3(.64f, -.81f, .86f)));
        sun.color = new Color32(255, 236, 209, 255);
        sun.intensity = 1.78f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = .79f;
        sun.GetUniversalAdditionalLightData().softShadowQuality = SoftShadowQuality.High;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color32(150, 184, 226, 255);
        RenderSettings.ambientEquatorColor = new Color32(128, 138, 157, 255);
        RenderSettings.ambientGroundColor = new Color32(98, 82, 85, 255);
        RenderSettings.fogDensity = .020f;
        RenderSettings.fogColor = new Color32(169, 197, 201, 255);

        BlossomLowPoly.Dress(landscape, menu);
        var probe = menu.GetComponentInChildren<ReflectionProbe>();
        if (probe) probe.enabled = false;

        var volume = rig.gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 20;
        volume.sharedProfile = MakeProfile();
        var cam = menu.menuCamera;
        cam.allowHDR = true;
        var data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.requiresDepthTexture = false;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        data.antialiasingQuality = AntialiasingQuality.High;
        data.dithering = true;
    }

    static T Override<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (!profile.TryGet(out T effect))
        {
            effect = profile.Add<T>(false);
            effect.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(effect, profile);
        }
        EditorUtility.SetDirty(effect);
        return effect;
    }

    static VolumeProfile MakeProfile()
    {
        string path = Folder + "/Blossom Bend Afternoon.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (!profile)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
        }

        var bloom = Override<Bloom>(profile);
        bloom.intensity.Override(.09f);
        bloom.threshold.Override(1.15f);
        bloom.scatter.Override(.42f);
        bloom.clamp.Override(5f);
        bloom.tint.Override(new Color32(255, 244, 226, 255));
        bloom.highQualityFiltering.Override(true);
        Override<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);
        var grade = Override<ColorAdjustments>(profile);
        grade.postExposure.Override(.12f);
        grade.contrast.Override(2f);
        grade.saturation.Override(-6f);
        var focus = Override<DepthOfField>(profile);
        focus.mode.Override(DepthOfFieldMode.Off);
        var vignette = Override<Vignette>(profile);
        vignette.intensity.Override(.075f);
        vignette.smoothness.Override(.46f);
        vignette.center.Override(new Vector2(.61f, .48f));
        EditorUtility.SetDirty(profile);
        return profile;
    }

}
