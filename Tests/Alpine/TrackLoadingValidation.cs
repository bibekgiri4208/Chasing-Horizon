// Run only in the isolated, muted project from Tests/Touge/PrepareValidation.ps1.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class TrackLoadingValidation
{
    private const string Key = "TrackLoadingValidation";
    private static readonly string[] Scenes = { "Alpine Endless", "Touge Downhill", "Touge Downhill", "Alpine Endless" };
    private static int index, lastPercent, frames, changes, spawnChunks;
    private static double start, activated, ready;
    private static bool loading;

    static TrackLoadingValidation() => EditorApplication.update += Tick;

    public static void BakeAndRun()
    {
        TrackBakeBuilder.Bake();
        RunBaked();
    }

    public static void RunBaked()
    {
        SessionState.SetBool(Key + ".Baked", true);
        Begin();
    }

    public static void Begin()
    {
        PlayerSettings.companyName = "Chasing Horizon Load Validation";
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SessionState.SetBool(Key, true);
        EditorApplication.isPlaying = true;
    }

    private static void Tick()
    {
        if (!SessionState.GetBool(Key, false) || !EditorApplication.isPlaying) return;
        try
        {
            double now = EditorApplication.timeSinceStartup;
            if (!loading)
            {
                var type = typeof(TrackSceneLoader).Assembly.GetType("TrackLoadingScreen");
                var screen = Activator.CreateInstance(type, new object[] { null, null, null });
                type.GetMethod("LoadScene").Invoke(screen, new object[] { Scenes[index] });
                loading = true;
                lastPercent = frames = changes = 0;
                start = now;
                activated = ready = 0;
                return;
            }
            if (now - start > 120) throw new Exception("Loading timed out");
            var road = Object.FindAnyObjectByType<AlpineEndlessRoad>();
            bool active = road && road.gameObject.scene.name == Scenes[index] && road.GetEntityId() != previous;
            if (active && activated == 0) activated = now;
            if (TrackSceneLoader.IsLoading)
            {
                var canvas = GameObject.Find("Track Loading Screen");
                int percent = int.Parse(canvas.GetComponentsInChildren<Text>().First(t => t.name == "Percentage").text.TrimEnd('%'));
                if (percent < lastPercent || (percent == 100 && (!active || !road.StartupReady)))
                    throw new Exception("Progress reversed or completed early.");
                if (percent != lastPercent) changes++;
                lastPercent = percent;
                frames++;
                return;
            }
            if (!active || !road.StartupReady || !road.driver.enabled || road.driver.Body.isKinematic || lastPercent != 100)
                throw new Exception("Overlay finished without a playable course.");
            if (ready == 0)
            {
                ready = now;
                spawnChunks = road.LiveRoadChunks;
                string result = $"{Scenes[index]}: scene {activated-start:F3}s, startup {ready-activated:F3}s, " +
                    $"total {ready-start:F3}s, {frames} frames, {changes} progress updates; " +
                    $"{road.LiveRoadChunks} roads, {road.LiveSceneryTiles} tiles, " +
                    $"{road.GetComponentsInChildren<MeshCollider>().Length} colliders";
                Debug.Log(result);
                File.AppendAllText("LoadingResults.txt", result + "\n");
            }
            if (now - ready < .65) return;
            if (road.driver.GroundedFraction < .5f) throw new Exception("Car failed to settle.");
            if (road.tougeDownhill && (!road.FinishPaddock || !road.StreamingReady ||
                !road.GetComponentInChildren<TougeFinishCrowd>().AnimatedMesh ||
                road.GetComponentsInChildren<AlpineForestPatch>().Sum(p => p.TreeCount) == 0))
                throw new Exception("Incomplete Touge scenery.");
            if (road.tougeDownhill && SessionState.GetBool(Key + ".Baked", false))
            {
                if (!road.GetComponentInChildren<TrackGeometryBake>()) throw new Exception("Missed pre-baked geometry.");
                if (road.GetComponentsInChildren<MeshCollider>().Any(c => !c.sharedMesh))
                    throw new Exception("Missing baked collider mesh.");
                if (road.GetComponentsInChildren<MeshFilter>().Any(f => !f.sharedMesh && !f.GetComponent<TMPro.TMP_Text>()))
                    throw new Exception("Missing baked visual mesh.");
                var asphalt = road.GetComponentsInChildren<MeshRenderer>().First(r => r.name == "Alpine Asphalt");
                var block = new MaterialPropertyBlock();
                asphalt.GetPropertyBlock(block);
                if (!block.GetTexture("_AsphaltMap")) throw new Exception("Road shading not restored.");
            }
            if (!road.tougeDownhill && SessionState.GetBool(Key + ".Baked", false))
            {
                if (!road.GetComponentInChildren<TrackGeometryBake>()) throw new Exception("Missed Alpine spawn bake.");
                if (spawnChunks >= 17) throw new Exception("Full driving window built before spawn.");
                if (road.LiveRoadChunks <= spawnChunks)
                {
                    if (now - ready < 15) return;
                    throw new Exception("Deferred road failed to stream.");
                }
                Physics.SyncTransforms();
                for (int distance = 10; distance < 440; distance += 10)
                {
                    var sample = road.SampleAtDistance(distance);
                    if (!Physics.RaycastAll(sample.position + Vector3.up * 2, Vector3.down, 4)
                        .Any(h => h.collider.name == "Alpine Asphalt" || h.collider.name == "Wooden Bridge Deck"))
                        throw new Exception("Initial road gap at " + distance);
                }
            }
            previous = road.GetEntityId();
            loading = false;
            if (++index == Scenes.Length) Finish(0);
        }
        catch (Exception e) { Debug.LogException(e); Finish(1); }
    }

    private static EntityId previous;
    private static void Finish(int code)
    {
        SessionState.SetBool(Key, false);
        SessionState.SetBool(Key + ".Baked", false);
        EditorApplication.Exit(code);
    }
}
