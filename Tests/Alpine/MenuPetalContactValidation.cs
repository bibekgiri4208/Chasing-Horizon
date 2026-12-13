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
    private static readonly string[] Cars = { "Red Coupe", "Tofu86", "BMW M3", "Roadster", "Lancer_Evo", "Skyline" };

    static MenuPetalContactValidation() { EditorApplication.update += Tick; }

    public static void Run()
    {
        try
        {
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
        Type type = typeof(MainMenuController).Assembly.GetType("MenuPetalContacts", true);
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var errors = new List<string>();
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
            var camera = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)).Single();
            contacts = Activator.CreateInstance(type, flags, null, new object[] { scene, camera }, null);
            var update = type.GetMethod("UpdateShowcase", flags);
            var sweep = type.GetMethod("Sweep", flags);
            var inkMeshes = new HashSet<Mesh>();
            int checkedCars = 0, checkedInk = 0;
            foreach (string name in Cars)
            {
                var car = scene.GetRootGameObjects().Single(g => g.name == name);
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
                    .Where(r => !inkMeshes.Contains(r.GetComponent<MeshFilter>().sharedMesh))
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
            if (checkedCars != 6 || checkedInk < 6 || errors.Count > 0)
                throw new Exception("Contact regression: " + string.Join("; ", errors));
            File.WriteAllText("MenuPetalContactResult.txt", "PASS: six cars; " + checkedInk +
                " renamed ink overlays excluded; real-body spherecasts; cached collider reactivation; no PhysX errors.");
        }
        catch (Exception error)
        {
            File.WriteAllText("MenuPetalContactResult.txt", "FAIL: " + error);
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
