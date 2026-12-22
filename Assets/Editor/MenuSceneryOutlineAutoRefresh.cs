using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Edit-mode only. A source signature ignores camera/UI/particle activity and
// the generated mesh itself, so rebuilding cannot trigger a refresh loop.
[InitializeOnLoad]
public static class MenuSceneryOutlineAutoRefresh
{
    private static Scene lastScene;
    private static Hash128 lastSignature;
    private static bool remembered, refreshing, pending;
    private static double refreshAfter;

    static MenuSceneryOutlineAutoRefresh()
    {
        EditorApplication.hierarchyChanged+=Queue;
        EditorApplication.projectChanged+=Queue;
        Undo.undoRedoPerformed+=Queue;
        ObjectChangeEvents.changesPublished+=ObjectsChanged;
        EditorSceneManager.sceneOpened+=SceneOpened;
        EditorSceneManager.sceneSaving+=SceneSaving;
        EditorApplication.playModeStateChanged+=PlayModeChanged;
        EditorApplication.update+=Update;
        Queue();
    }

    private static void ObjectsChanged(ref ObjectChangeEventStream changes) => Queue();
    private static void SceneOpened(Scene scene, OpenSceneMode mode) => Queue();
    private static void SceneSaving(Scene scene, string path) => RefreshNow(scene);
    private static void PlayModeChanged(PlayModeStateChange state)
    {
        if (state==PlayModeStateChange.ExitingEditMode) RefreshNow(SceneManager.GetActiveScene());
        if (state==PlayModeStateChange.EnteredEditMode) Queue();
    }

    private static void Queue()
    {
        if (Application.isBatchMode || refreshing || EditorApplication.isPlaying || pending) return;
        pending=true;
        refreshAfter=EditorApplication.timeSinceStartup+.25;
    }

    private static void Update()
    {
        if (!pending || EditorApplication.timeSinceStartup<refreshAfter ||
            EditorApplication.isCompiling || EditorApplication.isUpdating ||
            EditorApplication.isPlayingOrWillChangePlaymode) return;
        pending=false;
        RefreshNow(SceneManager.GetActiveScene());
    }

    public static void Remember(Scene scene)
    {
        lastScene=scene;
        lastSignature=SourceSignature(scene);
        remembered=true;
    }

    // Also callable by isolated regression tests. Only the derived mesh asset
    // is saved; the scene, source models, materials and undo history are not.
    public static bool RefreshNow(Scene scene)
    {
        if (refreshing || EditorApplication.isPlaying || !scene.IsValid() || !scene.isLoaded ||
            scene.path!=MenuSceneryOutlineAuthoring.ScenePath ||
            !scene.GetRootGameObjects().Any(go=>go.name==MenuSceneryOutlineAuthoring.ObjectName)) return false;
        Hash128 signature=SourceSignature(scene);
        if (remembered && lastScene==scene && signature==lastSignature) return false;
        refreshing=true;
        try
        {
            if (!MenuSceneryOutlineAuthoring.RefreshExisting(scene)) return false;
            Remember(scene);
            return true;
        }
        finally { refreshing=false; }
    }

    private static Hash128 SourceSignature(Scene scene)
    {
        var text=new StringBuilder();
        var lotObject=scene.GetRootGameObjects().SingleOrDefault(go=>go.name=="Sakura Parking Lot");
        if (!lotObject) return Hash128.Compute("No remaining parking scenery");
        var lot=lotObject.transform;
        var assetHashes=new Dictionary<string,Hash128>();
        foreach (var filter in lot.GetComponentsInChildren<MeshFilter>())
        {
            var renderer=filter.GetComponent<MeshRenderer>();
            var kind=MenuSceneryOutlineAuthoring.Classify(filter.transform,lot);
            Mesh mesh=filter.sharedMesh;
            if (!renderer || !renderer.enabled || !mesh || kind==MenuSceneryOutlineAuthoring.Kind.None) continue;
            text.Append(filter.GetEntityId().ToString()).Append(':').Append((int)kind).Append(':')
                .Append(mesh.GetEntityId().ToString()).Append(':').Append(mesh.vertexCount).Append(':')
                .Append(EditorUtility.GetDirtyCount(mesh)).Append('|');
            Matrix4x4 world=filter.transform.localToWorldMatrix;
            for (int i=0;i<16;i++) text.Append(world[i].ToString("R",CultureInfo.InvariantCulture)).Append(',');
            string path=AssetDatabase.GetAssetPath(mesh);
            if (!string.IsNullOrEmpty(path))
            {
                if (!assetHashes.TryGetValue(path,out var hash))
                    assetHashes.Add(path,hash=AssetDatabase.GetAssetDependencyHash(path));
                text.Append(hash);
            }
            text.Append(';');
        }
        return Hash128.Compute(text.ToString());
    }
}
