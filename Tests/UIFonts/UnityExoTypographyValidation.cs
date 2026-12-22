using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Run in an isolated, silent project; BuildAndValidate authors only that copy.
public static class UnityExoTypographyValidation
{
    private static readonly List<string> Results = new();

    public static void BuildAndValidate()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use an isolated batch-mode project.");
        try
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
            Capture("exo-ui-before.png");
            MenuTypographyAuthoring.ApplyToBuildScenes();
            Validate();
            Results.Add("PASS: native Exo 2 ExtraBold Italic throughout the game UI.");
            File.WriteAllLines("ExoTypography.result", Results);
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Results.Add("FAIL: " + error);
            File.WriteAllLines("ExoTypography.result", Results);
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    private static void Validate()
    {
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(MenuTypographyAuthoring.FontPath);
        Require(font && font.sourceFontFile, "Bundled native source font and TMP atlas.");
        Require(font.faceInfo.familyName.Contains("Exo 2") &&
            (font.faceInfo.familyName + font.faceInfo.styleName).Replace(" ", "").Contains("ExtraBold") &&
            font.faceInfo.styleName.Contains("Italic"), "Actual ExtraBold Italic face, not a synthetic style.");
        Require(TMP_Settings.defaultFontAsset == font, "Default UI font is Exo 2.");
        Require(!ShaderUtil.ShaderHasError(font.material.shader), "SDF shader compiles.");
        int labels = 0, references = 0;
        foreach (var setting in EditorBuildSettings.scenes.Where(s => s.enabled))
        {
            var scene = EditorSceneManager.OpenScene(setting.path);
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var label in root.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    Require(label.font == font && label.fontSharedMaterial == font.material, "Shared Exo font/material: " + label.name);
                    Require(label.fontStyle == FontStyles.Normal && label.fontWeight == FontWeight.Regular,
                        "No synthetic bold/italic: " + label.name);
                    Require(label.enableAutoSizing && label.fontSizeMin > 0 && label.fontSizeMax >= label.fontSizeMin,
                        "Wider labels can shrink to fit: " + label.name);
                    Vector3 scale = label.rectTransform.localScale;
                    Require(Mathf.Abs(scale.x - scale.y) < .001f, "No horizontal font distortion.");
                    labels++;
                }
                foreach (var label in root.GetComponentsInChildren<Text>(true))
                    Require(label.font == font.sourceFontFile, "Legacy UI uses the same native source face.");
                foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (!behaviour) continue;
                    var property = new SerializedObject(behaviour).FindProperty("labelFont");
                    if (property == null) continue;
                    Require(property.objectReferenceValue == font, "Runtime UI font references updated.");
                    references++;
                }
            }
        }
        Results.Add(labels + " authored UI labels and " + references + " procedural UI font references checked across all four build scenes.");
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        Capture("exo-ui-main-menu.png");
        var menu = Object.FindAnyObjectByType<MainMenuController>();
        menu.navigation.SetActive(false);
        menu.garagePanel.SetActive(true);
        Capture("exo-ui-garage.png");
        menu.garagePanel.SetActive(false);
        menu.customizePanel.SetActive(true);
        Capture("exo-ui-customize.png");
        menu.customizePanel.SetActive(false);
        menu.settingsPanel.SetActive(true);
        Capture("exo-ui-settings.png");
        Results.Add("Captured Main Menu, Garage, Customize and Settings with the native font.");
    }

    private static void Capture(string name)
    {
        MainMenuBuilder.CapturePreview();
        File.Copy(Path.Combine(Path.GetTempPath(), "opencode", "chasing-horizon-main-menu.png"), name, true);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
