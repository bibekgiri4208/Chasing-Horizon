// Copy into Assets/Editor of an isolated validation project, not the live project.
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class UnityTireSurfaceChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly StringBuilder Report = new StringBuilder();
    private static void Set(object target, string field, object value)
        => target.GetType().GetField(field, Private | BindingFlags.Public).SetValue(target, value);
    private static T Get<T>(object target, string field)
        => (T)target.GetType().GetField(field, Private | BindingFlags.Public).GetValue(target);
    private static object Call(object target, string method, params object[] args)
        => target.GetType().GetMethod(method, Private).Invoke(target, args);
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        Report.AppendLine("PASS " + message);
    }

    public static void Run()
    {
        if (!Application.isBatchMode) throw new InvalidOperationException("Use an isolated batch project.");
        int exit = 0;
        try
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Classification();
            Emission();
        }
        catch (Exception error) { Report.AppendLine("FAIL " + error); Debug.LogException(error); exit = 1; }
        File.WriteAllText("TireSurfaceResult.txt", Report.ToString());
        EditorApplication.Exit(exit);
    }

    private static void Classification()
    {
        var root = new GameObject("Surface classification checks");
        try
        {
            var ground = new GameObject("Paved Test Ground");
            ground.transform.SetParent(root.transform);
            var collider = ground.AddComponent<BoxCollider>();
            Check(TireEffectSurface.Resolve(collider) == TireEffectSurface.Kind.Road, "Baked proving ground is road");
            ground.name = "Drift Circuit Asphalt";
            Check(TireEffectSurface.Resolve(collider) == TireEffectSurface.Kind.Road, "Baked drift circuit is road");
            ground.name = "Wooden Bridge Deck";
            Check(TireEffectSurface.Resolve(collider) == TireEffectSurface.Kind.None, "Unmarked bridge cannot produce white smoke");
            ground.name = "Unknown ramp";
            Check(TireEffectSurface.Resolve(collider) == TireEffectSurface.Kind.None, "Unknown props cannot produce white smoke");
            root.AddComponent<TireEffectSurface>().surface = TireEffectSurface.Kind.Grass;
            Check(TireEffectSurface.Resolve(collider) == TireEffectSurface.Kind.Grass, "Parent surface marker is supported");
            ground.AddComponent<TireEffectSurface>().surface = TireEffectSurface.Kind.None;
            Check(TireEffectSurface.Resolve(collider) == TireEffectSurface.Kind.None, "Local bridge exclusion overrides a parent marker");
            var terrain = new GameObject("Unity terrain").AddComponent<TerrainCollider>();
            terrain.transform.SetParent(root.transform);
            // Remove the parent marker to check the legacy terrain fallback.
            Object.DestroyImmediate(root.GetComponent<TireEffectSurface>());
            Check(TireEffectSurface.Resolve(terrain) == TireEffectSurface.Kind.Grass, "Unity terrain uses dust and grass, not white smoke");
            ground.AddComponent<Rigidbody>().isKinematic = true;
            ground.GetComponent<TireEffectSurface>().surface = TireEffectSurface.Kind.Road;
            Check(TireEffectSurface.Resolve(collider) == TireEffectSurface.Kind.None, "Moving props are not roads");

            foreach (TireEffectSurface.Kind kind in Enum.GetValues(typeof(TireEffectSurface.Kind)))
            {
                var builder = new AlpineMesh();
                builder.Quad(Vector3.zero, Vector3.forward, Vector3.forward + Vector3.right, Vector3.right, Color.white);
                IEnumerator bake = builder.BakeSteps(kind.ToString(), root.transform, null, true, tireSurface: kind);
                while (bake.MoveNext()) { }
                var baked = root.transform.Find(kind.ToString()).GetComponent<MeshCollider>();
                Check(TireEffectSurface.Resolve(baked) == kind, "Streamed collider preserves " + kind + " identity");
                Object.DestroyImmediate(baked.sharedMesh);
            }
        }
        finally { Object.DestroyImmediate(root); }
    }

    private static void Emission()
    {
        var root = new GameObject("Synthetic telemetry car");
        var surfaces = new GameObject("Particle contact surfaces");
        try
        {
            // Edit-mode telemetry injection: no input, controller Awake, driving
            // forces, saved assets or live scenes are touched by these checks.
            var car = root.AddComponent<ArcadeCarController>();
            var body = root.GetComponent<Rigidbody>();
            body.useGravity = false;
            Set(car, "body", body);
            var smoke = root.AddComponent<TireSmoke>();
            Set(smoke, "car", car);
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Effects/Tire Smoke.mat");
            Check(material != null, "Shared cel particle material imported");
            Set(smoke, "smokeMaterial", material);
            Array wheels = Get<Array>(car, "wheels");
            for (int i = 2; i < 4; i++)
            {
                object wheel = Activator.CreateInstance(wheels.GetType().GetElementType(), true);
                var visual = new GameObject("Rear tire " + i).transform;
                visual.SetParent(root.transform);
                visual.localPosition = new Vector3(i == 2 ? -.7f : .7f, -.5f, -1f);
                Set(wheel, "visual", visual);
                Set(wheel, "radius", .3f);
                Set(wheel, "width", .2f);
                Set(wheel, "suspensionForce", 1000f);
                Set(wheel, "grounded", true);
                wheels.SetValue(wheel, i);
            }
            int surfaceIndex = 0;
            void Contact(TireEffectSurface.Kind kind)
            {
                float x = surfaceIndex++ * 20f;
                var ground = new GameObject(kind.ToString());
                ground.transform.SetParent(surfaces.transform);
                ground.transform.position = new Vector3(x, -.25f, 0);
                var collider = ground.AddComponent<BoxCollider>();
                collider.size = new Vector3(10, .5f, 10);
                ground.AddComponent<TireEffectSurface>().surface = kind;
                root.transform.position = new Vector3(x, .8f, 0);
                body.linearVelocity = new Vector3(5, 0, 10);
                Physics.SyncTransforms();
                for (int i = 2; i < 4; i++)
                {
                    object wheel = wheels.GetValue(i);
                    Vector3 point = Get<Transform>(wheel, "visual").position;
                    Check(collider.Raycast(new Ray(point + Vector3.up, Vector3.down), out var hit, 3f), "Rear tire contacts " + kind);
                    Set(wheel, "hit", hit);
                }
            }
            void Tick(int frames = 30)
            {
                for (int i = 0; i < frames; i++) Call(smoke, "UpdateSmoke", .02f);
            }
            int Count(string field)
            {
                var particles = Get<ParticleSystem>(smoke, field);
                return particles ? particles.particleCount : 0;
            }
            Contact(TireEffectSurface.Kind.Road);
            Tick();
            int road = Count("plume") + Count("freshSmoke");
            Check(road > 0 && Count("dust") == 0 && Count("grass") == 0, "Road drift emits white smoke only");
            Contact(TireEffectSurface.Kind.Grass);
            Tick();
            Check(Count("plume") + Count("freshSmoke") == road, "Grass never adds white tire smoke");
            int dust = Count("dust"), grass = Count("grass");
            Check(dust > 0 && grass > 0, "Grass drift emits dust and grass fragments");
            Check(dust + grass < road, "Grass debris is sparser than road smoke");
            var dustSystem = Get<ParticleSystem>(smoke, "dust");
            Check(dustSystem.main.startLifetime.constantMax <= 1.2f && dustSystem.main.startSizeY.constantMax <= .65f,
                "Dust is low-lying and shorter-lived than road smoke");
            var dustRenderer = dustSystem.GetComponent<ParticleSystemRenderer>();
            Check(dustRenderer.renderMode == ParticleSystemRenderMode.Billboard &&
                dustRenderer.sharedMaterial.shader.name == "Chasing Horizon/Ground Dust",
                "Dust uses its own soft billboard shader, not the inked road-smoke material");
            Check(!ShaderUtil.ShaderHasError(dustRenderer.sharedMaterial.shader), "Dust shader compiles");
            var blades = Get<Mesh>(smoke, "grassMesh");
            Check(blades.vertexCount == 15 && blades.triangles.Length == 48,
                "Grass is a single folded clipping, not a crossed tuft");
            var grassSystem = Get<ParticleSystem>(smoke, "grass");
            var grassShader = grassSystem.GetComponent<ParticleSystemRenderer>().sharedMaterial.shader;
            Check(grassSystem.main.startSizeY.constantMax <= .12f &&
                grassShader.name == "Chasing Horizon/Grass Clippings",
                "Clippings are at most 12 cm with a separate two-sided foliage shader");
            Check(!ShaderUtil.ShaderHasError(grassShader), "Grass shader compiles");

            Contact(TireEffectSurface.Kind.None);
            Tick();
            Check(Count("plume") + Count("freshSmoke") == road && Count("dust") == dust && Count("grass") == grass,
                "Bridge drift emits no particles of any kind");
            Contact(TireEffectSurface.Kind.Gravel);
            Tick();
            Check(Count("dust") > dust && Count("grass") == grass, "Gravel emits light dust without grass");
            Contact(TireEffectSurface.Kind.Grass);
            body.linearVelocity = Vector3.forward * 10f;
            dust = Count("dust"); grass = Count("grass");
            Tick();
            Check(Count("dust") == dust && Count("grass") == grass, "Straight grass driving emits no drift debris");
            body.linearVelocity = Vector3.zero;
            Set(car, "handbrake", true);
            Tick();
            Check(Count("dust") == dust && Count("grass") == grass, "Stationary handbrake emits no grass debris");
            Set(car, "<ResetRevision>k__BackingField", 1);
            Tick(1);
            Check(Count("plume") + Count("freshSmoke") + Count("dust") + Count("grass") == 0,
                "Car reset clears smoke, dust and grass particles");
            var owned = Get<GameObject>(smoke, "smokeObject");
            // Like Awake, a non-ExecuteAlways component's destruction callback
            // is not driven by this edit-mode telemetry harness.
            Call(smoke, "OnDestroy");
            Object.DestroyImmediate(smoke);
            Check(!owned && !blades, "Cleanup releases particle objects and grass mesh");
        }
        finally { Object.DestroyImmediate(root); Object.DestroyImmediate(surfaces); }
    }
}
