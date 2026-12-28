using UnityEngine;
using UnityEngine.UI;
using Option = MenuSettings.Option;
using DisplayMode = MenuSettings.DisplayMode;

public sealed partial class SettingsScreen
{
    private const string EditorPreviewKey = "Display.EditorPreview.v1";
    private DisplayMode target;
    private bool switching, exclusiveUnavailable;
    private Vector2Int windowSize;
    private float noticeUntil;
    private int stableFrames;
    private DisplayMode ShownDisplay => Application.isEditor || switching ? target : DisplayMode.Current;

    private void OpenDisplay()
    {
        resolutions = DisplayMode.Resolutions();
        target = DisplayMode.Current;
        displayNotice.text = "";
        if (Application.isEditor && PlayerPrefs.HasKey(EditorPreviewKey))
        {
            target = JsonUtility.FromJson<DisplayMode>(PlayerPrefs.GetString(EditorPreviewKey));
            if (target.size.x <= 0 || target.size.y <= 0) target = DisplayMode.Current;
            EditorNotice();
        }
    }

    private void EditorNotice()
    {
        displayNotice.text = "Editor preview only · Unity controls the Game view window";
        noticeUntil = float.PositiveInfinity;
    }

    private void BuildDialog()
    {
        var shade = At(transform, "Confirm display", 0, 0, 0, 0);
        Stretch(shade);
        dialog = shade.gameObject;
        dialog.AddComponent<Image>().color = new Color(0, 0, 0, .68f);
        var box = Face(shade, "Confirmation", 0, 0, 820, 262, Panel, 22, 0, 4, Red);
        box.rectTransform.anchorMin = box.rectTransform.anchorMax = box.rectTransform.pivot = Vector2.one * .5f;
        countdown = Text(box.transform, "", 10, 55, 800, 34, Paper, true);
        displayDetail = Text(box.transform, "", 10, 106, 800, 28, Muted, true);
        SettingsButton Choice(string title, float x, bool accept)
        {
            var face = Face(box.transform, title, x, 158, 250, 62, Paper, 14, .3f);
            var label = Text(face.transform, title, 0, 30, 250, 32, Ink, true);
            var button = Button(face, () => FinishPreview(accept));
            button.highlight = (focused, pressed) =>
            {
                face.color = focused ? Red : Paper;
                label.color = focused ? Color.white : Ink;
            };
            return button;
        }
        keep = Choice("Keep", 135, true);
        revert = Choice("Revert", 435, false);
        dialog.SetActive(false);
    }

    private void Preview(Option option, int delta)
    {
        previous = ShownDisplay;
        var next = previous;
        if (option == Option.Mode)
        {
            int index = System.Array.IndexOf(DisplayMode.Modes, previous.mode);
            do
            {
                index = MenuSettings.Cycle(index, delta, DisplayMode.Modes.Length);
                next.mode = DisplayMode.Modes[index];
            } while (exclusiveUnavailable && next.mode == FullScreenMode.ExclusiveFullScreen);
            if (previous.mode == FullScreenMode.Windowed) windowSize = previous.size;
            if (next.mode == FullScreenMode.Windowed && windowSize.x > 0) next.size = windowSize;
            // A native-size window won't fit under the title bar on Windows.
            if (next.mode == FullScreenMode.Windowed && next.size.y >= Screen.currentResolution.height)
            {
                var fit = resolutions.FindLast(s => s.y <= Screen.currentResolution.height * .9f &&
                    s.x <= Screen.currentResolution.width * .9f);
                if (fit.x > 0) next.size = fit;
            }
            if (next.mode == FullScreenMode.ExclusiveFullScreen && !resolutions.Contains(next.size))
                next.size = new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height);
        }
        else
        {
            if (resolutions.Count == 0) { Notice("No other resolutions reported by this display."); return; }
            int index = resolutions.IndexOf(previous.size);
            if (index < 0) index = delta > 0 ? -1 : 0;
            next.size = resolutions[MenuSettings.Cycle(index, delta, resolutions.Count)];
            if (next.size == previous.size) { Notice("No other resolutions reported by this display."); return; }
        }
        displayRow = (int)option;
        target = next;
        // SetResolution cannot resize a docked Game view. Keep an explicitly
        // labelled preview separate from the player's confirmed display state.
        if (Application.isEditor)
        {
            PlayerPrefs.SetString(EditorPreviewKey, JsonUtility.ToJson(target));
            EditorNotice();
            Refresh();
            return;
        }
        displayNotice.text = "";
        switching = true;
        stableFrames = 0;
        deadline = Time.realtimeSinceStartup + 4;
        keep.interactable = false;
        keep.gameObject.SetActive(false);
        revert.GetComponent<RectTransform>().anchoredPosition = new Vector2(285, -158);
        countdown.text = "Applying display settings…";
        displayDetail.text = Describe(target);
        dialog.SetActive(true);
        Focus(revert);
        Refresh();
        next.Apply();
    }

    private static string Describe(DisplayMode display) =>
        $"{DisplayMode.ModeName(display.mode)}   ·   {DisplayMode.Label(display.size)}";

    private void Notice(string text)
    {
        displayNotice.text = text;
        noticeUntil = Time.realtimeSinceStartup + 6;
    }

    private void Update()
    {
        if (!dialog) return;
        if (!dialog.activeSelf)
        {
            if (displayNotice.text.Length > 0 && Time.realtimeSinceStartup > noticeUntil) displayNotice.text = "";
            if (!Application.isEditor && category == 0)
            {
                var current = DisplayMode.Current;
                if (current.mode != target.mode || current.size != target.size) { target = current; Refresh(); }
            }
            return;
        }
        var actual = DisplayMode.Current;
        if (switching)
        {
            bool applied = actual.mode == target.mode &&
                (displayRow == (int)Option.Mode || actual.size == target.size);
            stableFrames = applied ? stableFrames + 1 : 0;
            if (stableFrames < 2)
            {
                if (Time.realtimeSinceStartup < deadline) return;
                if (target.mode == FullScreenMode.ExclusiveFullScreen && actual.mode != target.mode)
                    exclusiveUnavailable = true;
                Notice($"Unavailable: {Describe(target)}. Restoring previous display.");
                FinishPreview(false);
                return;
            }
            switching = false;
            target = actual;
            displayDetail.text = Describe(actual);
            keep.gameObject.SetActive(true);
            keep.interactable = true;
            revert.GetComponent<RectTransform>().anchoredPosition = new Vector2(435, -158);
            deadline = Time.realtimeSinceStartup + 15;
            seconds = -1;
            Refresh();
        }
        if (actual.mode != target.mode || actual.size != target.size)
        {
            Notice("The display changed again. Restoring previous settings.");
            FinishPreview(false);
            return;
        }
        int remaining = Mathf.CeilToInt(deadline - Time.realtimeSinceStartup);
        if (remaining <= 0) { FinishPreview(false); return; }
        if (remaining == seconds) return;
        seconds = remaining;
        countdown.text = $"Keep these display settings?  ({seconds}s)";
    }

    private void FinishPreview(bool accept)
    {
        if (!dialog.activeSelf || (accept && switching)) return;
        var actual = DisplayMode.Current;
        switching = false;
        dialog.SetActive(false);
        if (accept && actual.mode == target.mode && actual.size == target.size) actual.Save();
        else { target = previous; previous.Apply(); }
        Refresh();
        Focus(rows[displayRow]);
    }

    private void OnRectTransformDimensionsChange()
    {
        if (resolutions != null && isActiveAndEnabled) Refresh();
    }

    public bool CancelPreview()
    {
        if (!dialog.activeSelf) return false;
        FinishPreview(false);
        return true;
    }

    private void OnDisable()
    {
        if (overlay) overlay.vertexColorAlwaysGammaSpace = originalGamma;
        if (dialog && dialog.activeSelf)
        {
            switching = false;
            dialog.SetActive(false);
            previous.Apply();
        }
    }
}
