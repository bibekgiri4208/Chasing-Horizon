#if UNITY_EDITOR
using System.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Timer = System.Diagnostics.Stopwatch;

public sealed partial class FreeRoamWorld
{
    // Use a separate, unsaved generator so even with domain reload disabled
    // the scene's driver, camera, lighting and streaming state stay untouched.
    private const string PreviewMenu = "Tools/Chasing Horizon/Free Roam/";
    private static FreeRoamWorld preview;
    private static IEnumerator building;

    [InitializeOnLoadMethod]
    private static void InstallPreview()
    {
        if (Application.isBatchMode) return;
        QueuePreview();
        EditorSceneManager.activeSceneChangedInEditMode += (_, _) => QueuePreview();
        EditorSceneManager.sceneOpened += (_, _) => QueuePreview();
        EditorSceneManager.sceneClosing += (scene, _) =>
        {
            if (preview && preview.gameObject.scene == scene) ClearPreview();
        };
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingEditMode) ClearPreview();
            if (state == PlayModeStateChange.EnteredEditMode) QueuePreview();
        };
        AssemblyReloadEvents.beforeAssemblyReload += ClearPreview;
        EditorApplication.quitting += ClearPreview;
    }

    private static void QueuePreview()
    {
        // Wait until scene deserialization and editor window restoration finish.
        EditorApplication.delayCall -= OpenPreview;
        EditorApplication.delayCall += OpenPreview;
    }

    [MenuItem(PreviewMenu + "Rebuild Preview", true)]
    [MenuItem(PreviewMenu + "Review Harbour Architecture", true)]
    [MenuItem(PreviewMenu + "Frame Island", true)]
    [MenuItem(PreviewMenu + "Frame Harbour", true)]
    [MenuItem(PreviewMenu + "Clear Preview", true)]
    private static bool CanPreview() => !EditorApplication.isPlayingOrWillChangePlaymode &&
        SceneManager.GetActiveScene().path == "Assets/Scenes/Free Roam.unity";

    [MenuItem(PreviewMenu + "Rebuild Preview")]
    private static void OpenPreview()
    {
        ClearPreview();
        if (!CanPreview()) return;
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (!root.TryGetComponent(out FreeRoamWorld source) || !source.isActiveAndEnabled) continue;
            var go = new GameObject("Free Roam preview") { hideFlags = HideFlags.HideAndDontSave };
            preview = go.AddComponent<FreeRoamWorld>();
            EditorUtility.CopySerialized(source, preview);
            preview.quality = 2;
            preview.Palette();
            building = preview.Prepare();
            EditorApplication.update += AdvancePreview;
            SceneView.beforeSceneGui += PreviewTrees;
            SceneView.duringSceneGui += PreviewStatus;
            var sceneView = SceneView.lastActiveSceneView;
            if (sceneView && (sceneView.pivot.y < 1 || Mathf.Abs(sceneView.pivot.x) > Island.Radius ||
                Mathf.Abs(sceneView.pivot.z) > Island.Radius)) FrameHarbour();
            break;
        }
    }

    [MenuItem(PreviewMenu + "Review Harbour Architecture")]
    private static void ReviewArchitecture()
    {
        OpenPreview();
        if(!preview) return;
        var scene=SceneView.lastActiveSceneView;
        if(scene) scene.LookAt(Island.Point(461.6f,597.8f,8),Quaternion.Euler(12,105,0),14);
    }

    private static void AdvancePreview()
    {
        if (!preview || !CanPreview()) { ClearPreview(); return; }
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        try
        {
            long end = Timer.GetTimestamp() + Timer.Frequency / 200;
            do
            {
                if (building.MoveNext()) continue;
                building = null;
                EditorApplication.update -= AdvancePreview;
                SceneView.duringSceneGui -= PreviewStatus;
                break;
            } while (preview.island != null && Timer.GetTimestamp() < end);
            SceneView.RepaintAll();
        }
        catch (System.Exception error)
        {
            ClearPreview();
            Debug.LogException(error);
        }
    }

    private static void PreviewStatus(SceneView scene)
    {
        if (!preview) return;
        Handles.BeginGUI();
        GUI.Box(new Rect(12, 12, 320, 24), $"Free Roam: {preview.Stage} ({preview.Progress:P0})");
        Handles.EndGUI();
    }

    private static void PreviewTrees(SceneView scene)
    {
        if (!preview || building != null || Event.current.type != EventType.Repaint || !scene.camera) return;
        preview.DrawPreviewTrees(scene.camera);
    }

    private void DrawPreviewTrees(Camera camera)
    {
        view = camera;
        foreach (var model in models) model.PreviewCamera(camera);
        foreach (var model in grasses) model.PreviewCamera(camera);
        foreach (var model in castingGrass) model.PreviewCamera(camera);
        DrawGroves();
    }

    [MenuItem(PreviewMenu + "Frame Harbour")]
    private static void FrameHarbour() => FramePreview(Island.Start + Vector3.forward * 32, 16, 31);

    [MenuItem(PreviewMenu + "Frame Island")]
    private static void FrameIsland() => FramePreview(new Vector3(0, 30, 0), 81, 740);

    private static void FramePreview(Vector3 point, float pitch, float size)
    {
        if (!preview) OpenPreview();
        var scene = SceneView.lastActiveSceneView;
        if (scene) scene.LookAt(point, Quaternion.Euler(pitch, 0, 0), size, false, true);
    }

    [MenuItem(PreviewMenu + "Clear Preview")]
    private static void ClearPreview()
    {
        EditorApplication.delayCall -= OpenPreview;
        EditorApplication.update -= AdvancePreview;
        SceneView.beforeSceneGui -= PreviewTrees;
        SceneView.duringSceneGui -= PreviewStatus;
        building = null;
        if (!preview) return;
        var owner = preview;
        preview = null;
        foreach (var obj in owner.owned) if (obj) DestroyImmediate(obj);
        owner.owned.Clear();
        DestroyImmediate(owner.gameObject);
        SceneView.RepaintAll();
    }
}
#endif
