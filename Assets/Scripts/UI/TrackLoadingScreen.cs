using UnityEngine;
using UnityEngine.UI;

internal sealed class TrackLoadingScreen
{
    private readonly RectTransform fill;
    private readonly Text percent;
    private readonly Text stage;
    private readonly RectTransform root;

    public TrackLoadingScreen(Transform parent, Font font, Texture2D artwork)
    {
        var ui = new SessionOverlay("Track Loading Screen", parent, font, new Color32(12, 19, 27, 255));
        root = ui.Root;
        if (artwork)
        {
            var rect = SessionOverlay.Rect("Loading artwork", ui.Root, 0, 0, 0, 0);
            rect.pivot = new Vector2(.5f, .5f);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = artwork;
            image.raycastTarget = false;
            var fit = rect.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectRatio = artwork.width / (float)artwork.height;
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        }

        // Anchor to the viewport, not the centered 16:9 design frame.
        const float margin = 48f;
        percent = ui.Label("Percentage", ui.Root, "", margin, -97, 130, 48, 41, Color.white);
        percent.rectTransform.anchorMin = percent.rectTransform.anchorMax = Vector2.zero;
        stage = ui.Label("Loading stage", ui.Root, "", margin + 144, -97, 820, 48, 28, Color.white);
        stage.rectTransform.anchorMin = stage.rectTransform.anchorMax = Vector2.zero;
        foreach (var label in new[] { percent, stage })
        {
            var shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, .9f);
            shadow.effectDistance = new Vector2(3, -4);
        }

        var rail = SessionOverlay.Box("Progress rail", ui.Root, 0, 0, 0, 0, new Color32(15, 21, 31, 205)).rectTransform;
        rail.anchorMin = Vector2.zero;
        rail.anchorMax = Vector2.right;
        rail.offsetMin = new Vector2(margin, 32);
        rail.offsetMax = new Vector2(-margin, 45);
        fill = SessionOverlay.Box("Progress fill", rail, 0, 0, 0, 0, SessionOverlay.Red).rectTransform;
        fill.anchorMin = Vector2.zero;
        SetProgress(0);
    }

    public void LoadScene(string scene)
    {
        // The menu is destroyed during activation, but the progress display
        // must survive until the new scene's procedural startup has finished.
        root.SetParent(null, false);
        Object.DontDestroyOnLoad(root.gameObject);
        root.gameObject.AddComponent<TrackSceneLoader>().Begin(scene, this);
    }

    public void SetProgress(float value, string phase = "Loading scene")
    {
        value = Mathf.Clamp01(value);
        fill.anchorMax = new Vector2(value, 1f);
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        percent.text = MenuSettings.Percent(value);
        stage.text = phase;
    }
}
