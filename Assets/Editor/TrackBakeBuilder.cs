using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Generated assets are a local cache. Each player build gets a fresh bake
// from the authored scene, independent of whether Play Mode has used it.
public sealed class TrackBakeBuilder : IPreprocessBuildWithReport
{
    private const string Folder = "Assets/GeneratedTracks";
    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        foreach (var scene in EditorBuildSettings.scenes.Where(s => s.enabled))
        {
            if (scene.path == TougeDownhillBuilder.ScenePath) Bake(scene.path, TrackGeometryBake.Downhill);
            if (scene.path == AlpineEndlessBuilder.ScenePath) Bake(scene.path, TrackGeometryBake.Endless);
        }
    }

    [MenuItem("Tools/Chasing Horizon/Bake Alpine and Touge")]
    public static void Bake()
    {
        Bake(AlpineEndlessBuilder.ScenePath, TrackGeometryBake.Endless);
        Bake(TougeDownhillBuilder.ScenePath, TrackGeometryBake.Downhill);
    }

    private static void Bake(string path, string resource)
    {
        if (EditorApplication.isPlaying) throw new InvalidOperationException("Bake outside Play Mode.");
        var previous = SceneManager.GetActiveScene();
        var scene = SceneManager.GetSceneByPath(path);
        bool opened = !scene.isLoaded;
        TrackGeometryBake copy = null;
        try
        {
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            var road = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<AlpineEndlessRoad>()).Single();
            // The editor preview may have been built under another scene's sun.
            copy = road.CopyGeometryForBake();
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", Path.GetFileName(Folder));
            if (!AssetDatabase.IsValidFolder(Folder + "/Resources")) AssetDatabase.CreateFolder(Folder, "Resources");
            SaveGeometry(copy, resource);
        }
        finally
        {
            if (copy) Object.DestroyImmediate(copy.gameObject);
            if (previous.isLoaded) SceneManager.SetActiveScene(previous);
            if (opened && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static void SaveGeometry(TrackGeometryBake copy, string resource)
    {
        string prefab = Folder + "/Resources/" + resource + ".prefab";
        string geometry = Folder + "/" + resource + ".asset";
        // Clone only transient meshes. Never turn a live preview mesh into
        // an asset: preview teardown explicitly destroys its working buffers.
        var meshes = new Dictionary<Mesh, Mesh>();
        Mesh Persist(Mesh source)
        {
            if (!source || EditorUtility.IsPersistent(source)) return source;
            if (meshes.TryGetValue(source, out var existing)) return existing;
            var asset = Object.Instantiate(source);
            asset.name = source.name;
            asset.hideFlags = HideFlags.None;
            AssetDatabase.AddObjectToAsset(asset, geometry);
            meshes.Add(source, asset);
            return asset;
        }

        if (File.Exists(prefab)) AssetDatabase.DeleteAsset(prefab);
        if (File.Exists(geometry)) AssetDatabase.DeleteAsset(geometry);
        var container = ScriptableObject.CreateInstance<TrackBakeMeshes>();
        AssetDatabase.CreateAsset(container, geometry);
        foreach (var filter in copy.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.GetComponent<TMPro.TMP_Text>()) continue;
            filter.sharedMesh = Persist(filter.sharedMesh);
        }
        foreach (var collider in copy.GetComponentsInChildren<MeshCollider>(true))
            collider.sharedMesh = Persist(collider.sharedMesh);
        foreach (var renderer in copy.GetComponentsInChildren<ParticleSystemRenderer>(true))
        {
            var particles = new Mesh[renderer.meshCount];
            renderer.GetMeshes(particles);
            renderer.SetMeshes(Array.ConvertAll(particles, Persist));
        }
        EditorUtility.SetDirty(container);
        AssetDatabase.SaveAssetIfDirty(container);
        AssetDatabase.ImportAsset(geometry);
        if (!PrefabUtility.SaveAsPrefabAsset(copy.gameObject, prefab))
            throw new BuildFailedException("Failed to save " + resource);
        Debug.Log($"Baked {resource}: {meshes.Count} shared meshes, {new FileInfo(geometry).Length / 1048576f:F1} MiB.");
    }
}
