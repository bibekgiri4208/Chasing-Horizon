// Isolated editor regression: panel ink must never enter the petal physics scene.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class MenuPetalContactValidation
{
    private const string Running = "MenuPetalContactValidation.Running";
    private const string ActualScene = "MenuPetalContactValidation.ActualScene";
    private static readonly string[] Cars = { "Red Coupe", "Tofu86", "BMW M3", "Roadster", "Lancer_Evo", "Skyline" };

    static MenuPetalContactValidation() { EditorApplication.update += Tick; }

    public static void Run()
    {
        try
        {
            CheckAssetNames();
            SessionState.SetBool(ActualScene, false);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Regression menu").AddComponent<MainMenuController>().enabled = false;
            new GameObject("Regression camera").AddComponent<Camera>();
            foreach (string name in Cars)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/" + name + ".prefab");
                var car = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                car.name = name;
                // Keep the real visual hierarchy but remove gameplay scripts from
                // these isolated instances before Play can run their Awake/Start.
                foreach (var behaviour in car.GetComponentsInChildren<MonoBehaviour>(true))
                    UnityEngine.Object.DestroyImmediate(behaviour);
                foreach (var body in car.GetComponentsInChildren<Rigidbody>(true))
                    UnityEngine.Object.DestroyImmediate(body);
                foreach (var collider in car.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(collider);
                // Legacy showcase copies can have the wrong material. Their
                // zero-area CPU geometry must still be excluded independently.
                var ordinary = car.GetComponentsInChildren<MeshRenderer>(true).SelectMany(r => r.sharedMaterials)
                    .First(m => m && m.GetTag("MenuPetalContact", false, "") != "Ignore");
                foreach (var filter in car.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name == "Toon Panel Lines").ToArray())
                {
                    var legacy = new GameObject("Legacy overlay without opt-out", typeof(MeshFilter), typeof(MeshRenderer));
                    legacy.transform.SetParent(filter.transform, false);
                    legacy.GetComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                    legacy.GetComponent<MeshRenderer>().sharedMaterial = ordinary;
                }
                car.SetActive(false);
            }
            EditorSceneManager.SaveScene(scene, "Assets/Petal Contact Validation.unity");
            SessionState.SetBool(Running, true);
            EditorApplication.isPlaying = true;
        }
        catch (Exception error)
        {
            File.WriteAllText("MenuPetalContactResult.txt", "FAIL: " + error);
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    public static void RunMenuScene()
    {
        try
        {
            CheckAssetNames();
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
            // Keep the actual source geometry, materials and transforms. Only
            // isolate UI/particle startup from the contact-query regression.
            foreach (var root in scene.GetRootGameObjects())
                foreach (var behaviour in root.GetComponentsInChildren<MonoBehaviour>(true))
                    behaviour.enabled = false;
            EditorSceneManager.SaveScene(scene, "Assets/Full Menu Contact Validation.unity");
            SessionState.SetBool(ActualScene, true);
            SessionState.SetBool(Running, true);
            EditorApplication.isPlaying = true;
        }
        catch (Exception error)
        {
            File.WriteAllText("FullMenuContactResult.txt", "FAIL: " + error);
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    private static void CheckAssetNames()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Mesh", new[] { "Assets/Effects/Car Panel Ink" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh.name != Path.GetFileNameWithoutExtension(path))
                throw new Exception("Mesh asset name does not match filename: " + path);
        }
    }

    private static void Tick()
    {
        if (!SessionState.GetBool(Running, false) || !EditorApplication.isPlaying ||
            EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        SessionState.SetBool(Running, false);
        Check();
    }

    private static void Check()
    {
        object contacts = null;
        MenuDriftingLeaves leaves = null;
        Type type = typeof(MainMenuController).Assembly.GetType("MenuPetalContacts", true);
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var errors = new List<string>();
        bool actual = SessionState.GetBool(ActualScene, false);
        string resultPath = actual ? "FullMenuContactResult.txt" : "MenuPetalContactResult.txt";
        void Log(string message, string stack, LogType severity)
        {
            if (severity == LogType.Error || severity == LogType.Exception || severity == LogType.Assert)
                errors.Add(message);
        }
        Application.logMessageReceived += Log;
        try
        {
            var scene = SceneManager.GetActiveScene();
            var menu = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MainMenuController>(true)).Single();
            var camera = menu.menuCamera ? menu.menuCamera :
                scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)).First();
            var candidates = actual
                ? new[] { menu.redShowcase, menu.tofuShowcase, menu.bmwShowcase, menu.roadsterShowcase, menu.lancerShowcase, menu.skylineShowcase }
                : Cars.Select(name => scene.GetRootGameObjects().Single(g => g.name == name).transform).ToArray();
            if (candidates.Any(t => !t)) throw new Exception("Missing showcase reference in the actual menu.");
            foreach (var candidate in candidates) candidate.gameObject.SetActive(false);
            if (actual)
            {
                leaves = camera.GetComponent<MenuDriftingLeaves>();
                if (!leaves) throw new Exception("The real menu camera has no drifting-leaf effect.");
                typeof(MenuDriftingLeaves).GetMethod("CreateBatch", flags).Invoke(leaves, null);
                contacts = typeof(MenuDriftingLeaves).GetField("contacts", flags).GetValue(leaves);
                if (contacts == null) throw new Exception("The leaf effect did not create its contact scene.");
            }
            else contacts = Activator.CreateInstance(type, flags, null, new object[] { scene, camera }, null);
            var update = type.GetMethod("UpdateShowcase", flags);
            var sweep = type.GetMethod("Sweep", flags);
            var inkMeshes = new HashSet<Mesh>();
            int checkedCars = 0, checkedInk = 0;
            foreach (var candidate in candidates)
            {
                var car = candidate.gameObject;
                string name = car.name;
                car.SetActive(true);
                foreach (var filter in car.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.name != "Toon Panel Lines") continue;
                    var ink = filter.GetComponent<MeshRenderer>().sharedMaterial;
                    if (ink.GetTag("MenuPetalContact", false, "") != "Ignore")
                        throw new Exception("Missing render-only ink tag.");
                    inkMeshes.Add(filter.sharedMesh);
                    filter.name = "Renamed decorative overlay"; // Exclusion must not depend on a child name.
                    checkedInk++;
                }
                menu.displayCar = car.transform;
                update.Invoke(contacts, null);
                var physicsScene = SceneManager.GetSceneByName("Menu Petal Contacts");
                var colliders = physicsScene.GetRootGameObjects()
                    .SelectMany(g => g.GetComponentsInChildren<MeshCollider>(true)).ToArray();
                if (colliders.Length == 0 || colliders.Any(c => inkMeshes.Contains(c.sharedMesh)))
                    throw new Exception("Ink was cooked as collision, or real contact surfaces were lost: " + name);
                var body = car.GetComponentsInChildren<MeshRenderer>()
                    .Where(r => r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh && !inkMeshes.Contains(f.sharedMesh))
                    .OrderByDescending(r => r.bounds.size.sqrMagnitude).First();
                var start = body.bounds.center;
                start.y = body.bounds.max.y + 2;
                object[] query = { start, .02f, Vector3.down, 10f, default(RaycastHit) };
                if (!(bool)sweep.Invoke(contacts, query))
                    throw new Exception("Petals no longer hit the actual car body: " + name);
                // Exercise cached deactivation/reactivation, the second reported stack.
                menu.displayCar = null;
                update.Invoke(contacts, null);
                menu.displayCar = car.transform;
                update.Invoke(contacts, null);
                checkedCars++;
                car.SetActive(false);
            }
            if (checkedCars != 6 || (!actual && checkedInk < 6) || errors.Count > 0)
                throw new Exception("Contact regression: " + string.Join("; ", errors));
            if (actual)
            {
                // Exercise real OnDisable cleanup, including a live particle
                // batch and the scenery/cached-car physics proxies it owns.
                leaves.enabled = true;
                leaves.enabled = false;
                if (typeof(MenuDriftingLeaves).GetField("contacts", flags).GetValue(leaves) != null ||
                    typeof(MenuDriftingLeaves).GetField("mesh", flags).GetValue(leaves) != null)
                    throw new Exception("The leaf effect retained its batch or collision cache after disable.");
                contacts = null; // OnDisable already disposed this scene.
                if (errors.Count > 0) throw new Exception(string.Join("; ", errors));
            }
            File.WriteAllText(resultPath, "PASS: " + (actual ? "actual menu scenery and showcases; " : "prefabs plus legacy untagged ribbons; ") +
                "six cars; " + checkedInk + " renamed ink overlays excluded; real-body spherecasts; " +
                "cached collider reactivation; " + (actual ? "leaf-disable resource cleanup; " : "") +
                "asset names match filenames; no PhysX errors.");
        }
        catch (Exception error)
        {
            File.WriteAllText(resultPath, "FAIL: " + error);
            Debug.LogException(error);
            EditorApplication.Exit(1);
            return;
        }
        finally
        {
            if (contacts != null) type.GetMethod("Dispose", flags).Invoke(contacts, null);
            Application.logMessageReceived -= Log;
        }
        EditorApplication.Exit(0);
    }
}
