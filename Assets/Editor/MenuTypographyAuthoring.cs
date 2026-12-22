using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class MenuTypographyAuthoring
{
    public const string Folder = "Assets/UI/MainMenu/Fonts/Exo2";
    public const string FontPath = Folder + "/Exo2-ExtraBoldItalic SDF.asset";
    public const string SourcePath = Folder + "/Exo2-ExtraBoldItalic.ttf";

    [MenuItem("Tools/Chasing Horizon/Apply Exo 2 ExtraBold Italic UI Font")]
    public static void ApplyToBuildScenes()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string originalScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
        TMP_FontAsset font = EnsureFont();
        var settings = new SerializedObject(TMP_Settings.instance);
        settings.FindProperty("m_defaultFontAsset").objectReferenceValue = font;
        settings.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(TMP_Settings.instance);

        foreach (string path in EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path))
        {
            var scene = EditorSceneManager.OpenScene(path);
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var label in root.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    float maximum = label.enableAutoSizing ? label.fontSizeMax : label.fontSize;
                    label.font = font;
                    label.fontSharedMaterial = font.material;
                    RallyMenuTheme.FitText(label, maximum);
                    EditorUtility.SetDirty(label);
                }
                foreach (var label in root.GetComponentsInChildren<Text>(true))
                {
                    label.font = font.sourceFontFile;
                    label.fontStyle = FontStyle.Normal;
                    EditorUtility.SetDirty(label);
                }
                // Pause menus and procedural driving UI inherit the same face.
                foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (!behaviour) continue;
                    var serialized = new SerializedObject(behaviour);
                    var field = serialized.FindProperty("labelFont");
                    if (field == null || field.propertyType != SerializedPropertyType.ObjectReference) continue;
                    field.objectReferenceValue = font;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                foreach (var menu in root.GetComponentsInChildren<MainMenuController>(true))
                    MenuTextLayout.ApplyMenu(menu);
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + path);
        }
        AssetDatabase.SaveAssets();
        if (!string.IsNullOrEmpty(originalScene)) EditorSceneManager.OpenScene(originalScene);
    }

    private static TMP_FontAsset EnsureFont()
    {
        var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        if (existing) return existing;
        var source = AssetDatabase.LoadAssetAtPath<Font>(SourcePath);
        if (!source) throw new InvalidOperationException("Install the Exo 2 ExtraBold Italic source font first.");
        var font = TMP_FontAsset.CreateFontAsset(source, 90, 9, GlyphRenderMode.SDFAA,
            1024, 1024, AtlasPopulationMode.Dynamic, true);
        if (!font) throw new InvalidOperationException("Could not create the Exo 2 SDF font.");
        font.name = "Exo2-ExtraBoldItalic SDF";
        font.material.name = font.name + " Material";
        // Prewarm menu ASCII. The bundled static source face and multi-atlas
        // support retain dynamic coverage for additional runtime text.
        string ascii = new string(Enumerable.Range(32, 95).Select(i => (char)i).ToArray());
        if (!font.TryAddCharacters(ascii, out string missing))
            throw new InvalidOperationException("Missing required UI glyphs: " + missing);
        AssetDatabase.CreateAsset(font, FontPath);
        AssetDatabase.AddObjectToAsset(font.material, font);
        foreach (var atlas in font.atlasTextures)
        {
            if (!atlas) continue;
            atlas.name = font.name + " Atlas";
            if (!EditorUtility.IsPersistent(atlas)) AssetDatabase.AddObjectToAsset(atlas, font);
        }
        EditorUtility.SetDirty(font);
        AssetDatabase.SaveAssets();
        return font;
    }
}
