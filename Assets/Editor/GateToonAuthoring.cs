using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Applies the same faceted ink shader and flat palette treatment used by the
// cars to the two props the user placed in the Main menu scene. The imported
// FBX files stay untouched; only the scene instances receive material overrides.
public static class GateToonAuthoring
{
    private const string MenuScene = "Assets/Scenes/Main menu.unity";
    private const string SharedArt = "Assets/UI/MainMenu/Countryside/Faceted/";
    private const string InkShader = "Chasing Horizon/Matte Facets Ink";
    private const float OutlineWidth = .006f;
    private static readonly Color Ink = new Color(.105f, .079f, .106f, 1f);

    [MenuItem("Tools/Chasing Horizon/Apply Gate Toon Style")]
    public static void Apply()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Shader shader = Shader.Find(InkShader);
        if (!shader) throw new InvalidOperationException("Missing shader: " + InkShader);

        var shrine = new Dictionary<string, Material>
        {
            ["Gate"] = InkMaterial(shader, "Vermilion shrine timber", new Color32(204, 56, 40, 255)),
            ["Black"] = InkMaterial(shader, "Shrine gate ink", new Color32(26, 26, 26, 255)),
            ["White"] = InkMaterial(shader, "Shrine paper", new Color32(231, 231, 231, 255)),
            ["Material.001"] = InkMaterial(shader, "Shrine rope ochre", new Color32(85, 53, 13, 255))
        };
        var temple = new Dictionary<string, Material>
        {
            ["Material.001"] = InkMaterial(shader, "Vermilion temple timber", new Color32(230, 69, 50, 255)),
            ["Material.002"] = InkMaterial(shader, "Temple pale stone", new Color32(163, 163, 157, 255)),
            ["Material"] = InkMaterial(shader, "Temple slate blue", new Color32(93, 112, 122, 255))
        };

        Scene scene = EditorSceneManager.OpenScene(MenuScene);
        int renderers = Style(scene, "ShrineGateFenceTogether",
            "Assets/3D Models/Props/Shrine gate/source/ShrineGateFenceTogether.fbx", shrine);
        renderers += Style(scene, "super gate",
            "Assets/3D Models/Props/Temple gate/source/super gate.fbx", temple);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save gate styling to " + MenuScene);
        Debug.Log($"GATE TOON PASS: styled {renderers} renderers with {InkShader}.");
    }

    private static int Style(Scene scene, string objectName, string sourcePath, IReadOnlyDictionary<string, Material> palette)
    {
        GameObject root = scene.GetRootGameObjects().FirstOrDefault(go => go.name == objectName);
        if (!root) throw new InvalidOperationException("Missing gate: " + objectName);
        GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(root);
        string actual = source ? AssetDatabase.GetAssetPath(source) : null;
        if (actual != sourcePath)
            throw new InvalidOperationException($"{objectName} came from {actual ?? "no FBX"}, expected {sourcePath}.");

        int count = 0;
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            Material[] original = renderer.sharedMaterials;
            if (original.Length == 0)
                throw new InvalidOperationException($"{objectName}/{renderer.name} has no materials.");
            var styled = new Material[original.Length];
            for (int i = 0; i < original.Length; i++)
            {
                Material material = original[i];
                string name = material ? material.name : "MISSING";
                if (!material || !palette.TryGetValue(name, out styled[i]))
                    throw new InvalidOperationException($"{objectName}/{renderer.name} has unmapped material '{name}'.");
            }
            renderer.sharedMaterials = styled;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            EditorUtility.SetDirty(renderer);
            count++;
        }
        return count;
    }

    private static Material InkMaterial(Shader shader, string name, Color pigment)
    {
        string path = SharedArt + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        else material.shader = shader;
        material.SetTexture("_BaseMap", null);
        material.SetColor("_BaseColor", pigment);
        material.SetColor("_OutlineColor", Ink);
        material.SetFloat("_OutlineWidth", OutlineWidth);
        material.SetFloat("_Cull", 2f);
        material.SetFloat("_VertexTint", 0f);
        EditorUtility.SetDirty(material);
        return material;
    }
}
