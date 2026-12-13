using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Author normal Unity components into the car prefabs. No runtime-created light
// objects or whole-scene bloom boost are required for the brake light effect.
public static class BrakeLightPrefabBuilder
{
    private const string Folder = "Assets/Effects/Brake Lights";

    [MenuItem("Tools/Chasing Horizon/Rebuild Unity Brake Light Fixtures")]
    public static void Rebuild()
    {
        RefreshSourceGlow();
        var flareData = AssetDatabase.LoadAssetAtPath<LensFlareDataSRP>(Folder + "/Brake Lamp Source Glow.asset");
        foreach (string name in new[] { "Tofu86", "Red Coupe" })
            Build("Assets/Prefab/Cars/" + name + ".prefab", flareData);
        AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/Chasing Horizon/Refresh Rally Brake Source Glow")]
    public static void RefreshSourceGlow()
    {
        LensFlareDataSRP flareData = AssetDatabase.LoadAssetAtPath<LensFlareDataSRP>(Folder + "/Brake Lamp Source Glow.asset");
        if (flareData == null)
        {
            flareData = ScriptableObject.CreateInstance<LensFlareDataSRP>();
            AssetDatabase.CreateAsset(flareData, Folder + "/Brake Lamp Source Glow.asset");
        }
        flareData.elements = new[]
        {
            new LensFlareDataElementSRP
            {
                visible = true, flareType = SRPLensFlareType.Circle,
                position = 0f, localIntensity = 1.1f,
                sizeXY = new Vector2(0.9f, 0.55f), uniformScale = 1f,
                tint = Color.white, modulateByLightColor = true,
                blendMode = SRPLensFlareBlendMode.Additive,
                allowMultipleElement = false, fallOff = 1f, edgeOffset = 0.7f
            },
            new LensFlareDataElementSRP
            {
                visible = true, flareType = SRPLensFlareType.Circle,
                position = 0f, localIntensity = 1.5f,
                sizeXY = new Vector2(0.3f, 0.15f), uniformScale = 1f,
                tint = new Color(1f, .32f, .08f), modulateByLightColor = false,
                blendMode = SRPLensFlareBlendMode.Additive,
                allowMultipleElement = false, fallOff = 1f, edgeOffset = 0.65f
            }
        };
        EditorUtility.SetDirty(flareData);
        AssetDatabase.SaveAssets();
    }

    private static void Build(string path, LensFlareDataSRP flareData)
    {
        GameObject car = PrefabUtility.LoadPrefabContents(path);
        try
        {
            Transform body = car.transform.Find("Car body");
            Mesh source = body.GetComponent<MeshFilter>().sharedMesh;
            Mesh temporary = BrakeLightMeshBuilder.Extract(source, "Lamp centers", out Vector3 left, out Vector3 right);
            UnityEngine.Object.DestroyImmediate(temporary);

            Transform previous = body.Find("Brake Lights") ?? body.Find(car.name + " Brake Lights");
            GameObject fixture = previous != null ? previous.gameObject : Child(body, "Brake Lights");
            if (PrefabUtility.IsAnyPrefabInstanceRoot(fixture))
                PrefabUtility.UnpackPrefabInstance(fixture, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            string lensName = car.name == "Red Coupe" ? "Drift car red" : car.name;
            GetOrAdd<MeshFilter>(fixture).sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "/" + lensName + " Brake Lenses.asset");
            MeshRenderer lenses = GetOrAdd<MeshRenderer>(fixture);
            lenses.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Brake Lens.mat");
            lenses.shadowCastingMode = ShadowCastingMode.Off;
            lenses.receiveShadows = true;
            lenses.lightProbeUsage = LightProbeUsage.BlendProbes;

            var lights = new Light[2];
            var glows = new LensFlareComponentSRP[2];
            for (int i = 0; i < 2; i++)
            {
                GameObject lamp = Child(fixture.transform, i == 0 ? "Left Brake Light" : "Right Brake Light");
                lamp.transform.localPosition = (i == 0 ? left : right) + Vector3.back * 0.045f;
                lamp.transform.localRotation = Quaternion.Euler(15f, 180f, 0f);
                Light light = GetOrAdd<Light>(lamp);
                light.type = LightType.Spot;
                light.color = new Color(1f, 0.025f, 0.01f);
                light.intensity = 0.65f;
                light.range = 1.75f;
                light.spotAngle = 135f;
                light.innerSpotAngle = 85f;
                light.lightmapBakeType = LightmapBakeType.Realtime;
                light.renderMode = LightRenderMode.ForcePixel;
                light.shadows = LightShadows.Soft;
                light.shadowResolution = LightShadowResolution.Low;
                light.shadowBias = 0.02f;
                light.shadowNormalBias = 0.05f;
                light.shadowNearPlane = 0.03f;
                light.bounceIntensity = 0f;
                light.enabled = false;
                var data = GetOrAdd<UniversalAdditionalLightData>(lamp);
                var lightSettings = new SerializedObject(data);
                lightSettings.FindProperty("m_AdditionalLightsShadowResolutionTier").intValue = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow;
                lightSettings.ApplyModifiedPropertiesWithoutUndo();
                lights[i] = light;

                LensFlareComponentSRP glow = GetOrAdd<LensFlareComponentSRP>(lamp);
                glow.lensFlareData = flareData;
                glow.intensity = 0.35f;
                glow.scale = car.name == "Tofu86" ? 0.7f : 1f;
                glow.attenuationByLightShape = true;
                glow.useOcclusion = true;
                glow.occlusionRadius = 0.025f;
                glow.occlusionOffset = 0.02f;
                glow.sampleCount = 16;
                glow.allowOffScreen = false;
                glow.maxAttenuationDistance = 40f;
                glow.maxAttenuationScale = 30f;
                glow.distanceAttenuationCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
                glow.scaleByDistanceCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.15f, 1f), new Keyframe(1f, 0.15f));
                glow.enabled = false;
                glows[i] = glow;
            }
            // Keep the fixtures as ordinary nested prefabs: their actual Unity
            // Light inspectors are available without running the game.
            string fixturePath = Folder + "/" + lensName + " Brake Lights.prefab";
            GameObject fixtureAsset = PrefabUtility.SaveAsPrefabAsset(fixture, fixturePath);
            UnityEngine.Object.DestroyImmediate(fixture);
            fixture = (GameObject)PrefabUtility.InstantiatePrefab(fixtureAsset, body);
            fixture.name = "Brake Lights";
            lenses = fixture.GetComponent<MeshRenderer>();
            for (int i = 0; i < 2; i++)
            {
                Transform lamp = fixture.transform.Find(i == 0 ? "Left Brake Light" : "Right Brake Light");
                lights[i] = lamp.GetComponent<Light>();
                glows[i] = lamp.GetComponent<LensFlareComponentSRP>();
            }
            CarBrakeLights controller = GetOrAdd<CarBrakeLights>(car);
            var serialized = new SerializedObject(controller);
            serialized.FindProperty("lenses").objectReferenceValue = lenses;
            Assign(serialized.FindProperty("brakeLights"), lights);
            Assign(serialized.FindProperty("sourceGlows"), glows);
            serialized.FindProperty("emissionColor").colorValue = new Color(1f, .18f, .035f);
            serialized.FindProperty("brakeEmission").floatValue = 8f;
            serialized.FindProperty("fadeInDuration").floatValue = 0.14f;
            serialized.FindProperty("fadeOutDuration").floatValue = 0.28f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(car, path);
            Debug.Log("Authored Unity brake lights, shadows, source glows and fade settings in " + path);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }

    private static void Assign<T>(SerializedProperty property, T[] components) where T : UnityEngine.Object
    {
        property.arraySize = components.Length;
        for (int i = 0; i < components.Length; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = components[i];
    }

    private static GameObject Child(Transform parent, string name)
    {
        Transform existing = parent.Find(name);
        if (existing != null) return existing.gameObject;
        var child = new GameObject(name);
        child.transform.SetParent(parent, false);
        child.layer = parent.gameObject.layer;
        return child;
    }

    private static T GetOrAdd<T>(GameObject target) where T : Component
    {
        return target.TryGetComponent(out T component) ? component : target.AddComponent<T>();
    }
}
