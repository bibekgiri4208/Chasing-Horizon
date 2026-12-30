using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Runs on the persistent loading canvas, not on the menu being unloaded.
public sealed class TrackSceneLoader : MonoBehaviour
{
    public static bool IsLoading { get; private set; }

    internal void Begin(string scene, TrackLoadingScreen screen)
    {
        IsLoading = true;
        StartCoroutine(Load(scene, screen));
    }

    private IEnumerator Load(string scene, TrackLoadingScreen screen)
    {
        yield return null; // Present the overlay before touching scene assets.
        // Unity reports only scene assets. Reserve the rest for the actual
        // course work; ordinary scene switches have no generation phase.
        // Scene activation accounts for roughly two fifths of a cold baked
        // load.
        float sceneWeight = scene switch
        {
            "Alpine Endless" or "Touge Downhill" or "Free Roam" => .40f,
            _ => .95f
        };
        AsyncOperation operation = SceneManager.LoadSceneAsync(scene);
        operation.allowSceneActivation = false;
        while (operation.progress < .9f)
        {
            screen.SetProgress(sceneWeight * operation.progress / .9f);
            yield return null;
        }
        screen.SetProgress(sceneWeight, "Opening scene");
        operation.allowSceneActivation = true;
        while (!operation.isDone) yield return null;

        var course = FindAnyObjectByType<AlpineEndlessRoad>();
        while (course && !course.StartupReady)
        {
            // Weighted completed work, not a timer or an animated estimate.
            // Reserve 100% for collision, spawn and input actually being ready.
            screen.SetProgress(Mathf.Lerp(sceneWeight, .99f, course.StartupProgress), course.StartupStage);
            yield return null;
        }
        var island = FindAnyObjectByType<FreeRoamWorld>();
        while (island && !island.Ready)
        {
            screen.SetProgress(Mathf.Lerp(sceneWeight, .99f, island.Progress), island.Stage);
            yield return null;
        }
        screen.SetProgress(1f, "Ready");
        yield return null;
        Destroy(gameObject);
    }

    private void OnDestroy() { IsLoading = false; }
}
