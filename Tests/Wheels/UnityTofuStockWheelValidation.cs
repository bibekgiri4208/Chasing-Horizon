using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Disposable project only: migrates the prefab/showroom, then checks driving.
public static class UnityTofuStockWheelValidation
{
    private const string Running = "TofuStockWheelValidation.Running";
    private static readonly string[] Wheels = { "FL", "FR", "RL", "RR" };
    private static readonly List<string> Results = new();
    private static int stage, frames;
    private static double started;

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use a disposable project.");
        try
        {
            PlayerSettings.companyName = "Chasing Horizon Tofu Stock Wheel Validation";
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var before = Car();
            var snapshot = new Snapshot(before.transform);
            Capture(before.transform, "TofuStock-Before.png");
            Object.DestroyImmediate(before);
            EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
            var showroom = new Snapshot(Object.FindAnyObjectByType<MainMenuController>().tofuShowcase);

            Tofu86StockWheelAuthoring.Apply();
            var car = Car();
            snapshot.Validate(car.transform);
            ValidateShared(car.transform);
            var rims = Rims(car.transform);
            var matrices = rims.Select(r => r.transform.localToWorldMatrix).ToArray();
            Tofu86StockWheelAuthoring.ApplyToCar(car.transform);
            Require(rims.Select((r, i) => r.transform.localToWorldMatrix == matrices[i]).All(v => v),
                "Explicit authoring is idempotent; no accumulating rim transforms.");
            Capture(car.transform, "TofuStock-After.png");
            Object.DestroyImmediate(car);
            var menu = Object.FindAnyObjectByType<MainMenuController>();
            showroom.Validate(menu.tofuShowcase);
            ValidateShared(menu.tofuShowcase);
            Results.Add("PASS: prefab and copied showroom share the other cars' exact stock rim mesh and material.");
            Results.Add("PASS: original rim envelope, tire meshes/materials, wheel mounts, camber, body, and colliders retained.");
            Results.Add("PASS: repeated authoring does not accumulate offsets, rotations, or scale.");

            GarageChoice.Equip(GarageCar.Tofu86);
            GarageWheels.Save(GarageCar.Tofu86, 0);
            GarageBodyKit.Save(GarageCar.Tofu86, 0);
            GarageTunes.Save(GarageCar.Tofu86, 0);
            SessionState.SetString(Running + ".Results", string.Join("\n", Results));
            EditorSceneManager.OpenScene("Assets/Scenes/Track.unity");
            SessionState.SetBool(Running, true);
            EditorApplication.EnterPlaymode();
        }
        catch (Exception e) { Finish(false, e.ToString()); }
    }

    private static GameObject Car()
    {
        var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Tofu86StockWheelAuthoring.PrefabPath));
        car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        return car;
    }

    private static MeshFilter[] Rims(Transform car) => Wheels.Select(n =>
        car.Find(n).GetComponentsInChildren<MeshFilter>(true)
            .Single(f => f.name == "WheelsBase" || f.name.StartsWith("RIM_"))).ToArray();

    private static void ValidateShared(Transform car)
    {
        var source = Tofu86StockWheelAuthoring.SharedRim;
        foreach (var rim in Rims(car))
            Require(rim.sharedMesh == source.sharedMesh && rim.GetComponent<MeshRenderer>().sharedMaterials
                .SequenceEqual(source.GetComponent<MeshRenderer>().sharedMaterials),
                "All four rims share the common mesh and material, not a copied approximation.");
    }

    private sealed class Snapshot
    {
        private readonly Vector3[] positions, scales;
        private readonly Quaternion[] rotations;
        private readonly Mesh[] tires;
        private readonly Material[][] materials;
        private readonly Bounds[] tireBounds, rimBounds;
        private readonly Mesh body;
        private readonly int colliders;

        public Snapshot(Transform car)
        {
            var wheels = Wheels.Select(car.Find).ToArray();
            positions = wheels.Select(w => w.localPosition).ToArray();
            rotations = wheels.Select(w => w.localRotation).ToArray();
            scales = wheels.Select(w => w.localScale).ToArray();
            var filters = wheels.Select(w => w.Find("TireBase").GetComponent<MeshFilter>()).ToArray();
            tires = filters.Select(f => f.sharedMesh).ToArray();
            materials = filters.Select(f => f.GetComponent<MeshRenderer>().sharedMaterials).ToArray();
            tireBounds = filters.Select(f => f.GetComponent<MeshRenderer>().bounds).ToArray();
            rimBounds = Rims(car).Select(f => f.GetComponent<MeshRenderer>().bounds).ToArray();
            body = car.Find("Car body").GetComponent<MeshFilter>().sharedMesh;
            colliders = car.GetComponentsInChildren<Collider>(true).Length;
        }

        public void Validate(Transform car)
        {
            var rims = Rims(car);
            for (int i = 0; i < Wheels.Length; i++)
            {
                var w = car.Find(Wheels[i]);
                Require(w.localPosition == positions[i] && w.localRotation == rotations[i] && w.localScale == scales[i],
                    "Original wheel mount and camber unchanged.");
                var tire = w.Find("TireBase").GetComponent<MeshFilter>();
                Require(tire.sharedMesh == tires[i] &&
                    tire.GetComponent<MeshRenderer>().sharedMaterials.SequenceEqual(materials[i]),
                    "Original tire mesh and material unchanged.");
                Bounds actual = tire.GetComponent<MeshRenderer>().bounds;
                Require(Vector3.Distance(actual.center, tireBounds[i].center) < .00001f &&
                    Vector3.Distance(actual.size, tireBounds[i].size) < .00001f, "Tire dimensions unchanged.");
                actual = rims[i].GetComponent<MeshRenderer>().bounds;
                Require(Vector3.Distance(actual.center, rimBounds[i].center) < .00001f &&
                    Vector3.Distance(actual.size, rimBounds[i].size) < .00001f, "Stock rim envelope preserved.");
                Require(Vector3.Dot(rims[i].transform.TransformDirection(Vector3.right),
                    car.right * (i % 2 == 0 ? -1 : 1)) > .99f, "Shared stock rim faces outward.");
            }
            Require(car.Find("Car body").GetComponent<MeshFilter>().sharedMesh == body &&
                car.GetComponentsInChildren<Collider>(true).Length == colliders, "Body and colliders unchanged.");
        }
    }

    private static void Capture(Transform car, string path)
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
        var rim = Rims(car)[1];
        Bounds bounds = rim.GetComponent<MeshRenderer>().bounds;
        var camera = new GameObject("Stock wheel inspection").AddComponent<Camera>();
        foreach (Transform t in car.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 31;
        camera.cullingMask = 1 << 31;
        camera.orthographic = true;
        camera.orthographicSize = .25f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(27, 30, 37, 255);
        camera.transform.position = bounds.center + car.right + car.forward * .32f + car.up * .12f;
        camera.transform.LookAt(bounds.center);
        var light = new GameObject("Inspection key").AddComponent<Light>();
        light.type = LightType.Directional;
        light.cullingMask = 1 << 31;
        light.transform.rotation = Quaternion.Euler(30, -40, 0);
        var target = new RenderTexture(768, 768, 24);
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        var image = new Texture2D(768, 768, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 768, 768), 0, 0);
        image.Apply();
        File.WriteAllBytes(path, image.EncodeToPNG());
        RenderTexture.active = null;
        camera.targetTexture = null;
        target.Release();
        Object.DestroyImmediate(image);
        Object.DestroyImmediate(target);
        Object.DestroyImmediate(camera.gameObject);
        Object.DestroyImmediate(light.gameObject);
    }

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool(Running, false)) return;
        stage = frames = 0;
        started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup - started > 180) throw new TimeoutException("Stage " + stage);
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling || ++frames < 30) return;
            ArcadeCarController driver;
            if (stage == 0)
            {
                if (SceneManager.GetActiveScene().name != "Track") return;
                driver = Object.FindAnyObjectByType<ArcadeCarController>();
            }
            else
            {
                if (SceneManager.GetActiveScene().name != "Alpine Endless") return;
                var road = Object.FindAnyObjectByType<AlpineEndlessRoad>();
                if (!road || !road.StartupReady) return;
                driver = road.driver;
            }
            Require(driver && driver.name.StartsWith("Tofu86"), "Tofu86 selected for driving.");
            ValidateShared(driver.transform);
            Require(Rims(driver.transform).All(r => r.GetComponent<MeshRenderer>().enabled), "Shared stock rims visible.");
            Require(GarageWheels.Apply(driver.transform, 16) &&
                GarageWheels.Apply(driver.transform, 0), "New customization base fits and restores Factory.");
            Require(Rims(driver.transform).All(r => r.GetComponent<MeshRenderer>().enabled) &&
                driver.DrivenWheelRadius > .05f, "Factory restores with valid original tire physics.");
            if (stage == 0)
            {
                SceneManager.LoadScene("Alpine Endless");
                stage = 1; frames = 0;
            }
            else Finish(true, "PASS: Tofu86 shared stock rims load on Training Track and Alpine Endless; custom rim preview and Factory restore work.");
        }
        catch (Exception e) { Finish(false, e.ToString()); }
    }

    private static void Require(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    private static void Finish(bool success, string message)
    {
        EditorApplication.update -= Tick;
        SessionState.SetBool(Running, false);
        string result = SessionState.GetString(Running + ".Results", "") + "\n" + message;
        File.WriteAllText("TofuStockWheelValidation.result", result);
        Debug.Log(result);
        EditorApplication.Exit(success ? 0 : 1);
    }
}
