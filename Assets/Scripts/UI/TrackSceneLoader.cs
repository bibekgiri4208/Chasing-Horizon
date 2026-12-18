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
        AsyncOperation operation = SceneManager.LoadSceneAsync(scene);
        operation.allowSceneActivation = false;
        while (operation.progress < .9f)
        {
            screen.SetProgress(.8f * operation.progress / .9f);
            yield return null;
        }
        screen.SetProgress(.8f);
        operation.allowSceneActivation = true;
        while (!operation.isDone) yield return null;

        var course = FindAnyObjectByType<AlpineEndlessRoad>();
        while (course && !course.StartupReady)
        {
            // Weighted completed work, not a timer or an animated estimate.
            // Reserve 100% for collision, spawn and input actually being ready.
            screen.SetProgress(Mathf.Min(.99f, .8f + .19f * course.StartupProgress));
            yield return null;
        }
        var desert = FindAnyObjectByType<DesertDuneEndless>();
        while (desert && !desert.StartupReady)
        {
            screen.SetProgress(Mathf.Min(.99f, .8f + .19f * desert.StartupProgress));
            yield return null;
        }
        screen.SetProgress(1f);
        yield return null;
        Destroy(gameObject);
    }

    private void OnDestroy() { IsLoading = false; }
}
