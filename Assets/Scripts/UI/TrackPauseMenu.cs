using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-100)]
public sealed class TrackPauseMenu : MonoBehaviour
{
    [SerializeField] private Font font;
    private SessionOverlay ui;
    private RectTransform actions, options;
    private Button resume, back;
    private Slider volume;
    private Toggle fullscreen;
    private Text volumeValue, fullscreenValue;
    private EventSystem ownedEvents;
    private bool paused, leaving, priorAudioPause, priorCursorVisible;
    private float priorTimeScale;
    private CursorLockMode priorCursorLock;

    private void Start() => MenuSettings.Apply();

    private void Update()
    {
        if (leaving) return;
        bool toggle = (Keyboard.current?.escapeKey.wasPressedThisFrame ?? false)
            || (Gamepad.current?.startButton.wasPressedThisFrame ?? false);
        if (toggle)
        {
            if (!paused) Pause();
            else if (options.gameObject.activeSelf) ShowOptions(false);
            else Resume();
        }
        else if (paused && options.gameObject.activeSelf && (Gamepad.current?.buttonEast.wasPressedThisFrame ?? false))
            ShowOptions(false);
    }

    private void Pause()
    {
        if (ui == null) Build();
        if (Camera.main && Camera.main.TryGetComponent(out RacingChaseCamera chase)) chase.ReleaseCursor();
        priorCursorLock = Cursor.lockState;
        priorCursorVisible = Cursor.visible;
        priorTimeScale = Time.timeScale;
        priorAudioPause = AudioListener.pause;
        paused = true;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        ui.Root.gameObject.SetActive(true);
        if (ownedEvents) ownedEvents.gameObject.SetActive(true);
        ShowOptions(false);
    }

    private void Resume()
    {
        if (!paused || leaving) return;
        PlayerPrefs.Save();
        Restore();
    }

    private void Restore()
    {
        if (!paused) return;
        paused = false;
        Time.timeScale = priorTimeScale;
        AudioListener.pause = priorAudioPause;
        Cursor.lockState = priorCursorLock;
        Cursor.visible = priorCursorVisible;
        if (ui.Root)
        {
            if (EventSystem.current && EventSystem.current.currentSelectedGameObject &&
                EventSystem.current.currentSelectedGameObject.transform.IsChildOf(ui.Root))
                EventSystem.current.SetSelectedGameObject(null);
            ui.Root.gameObject.SetActive(false);
        }
        if (ownedEvents) ownedEvents.gameObject.SetActive(false);
    }

    private void ExitToMenu()
    {
        const string menu = "Main menu";
        if (leaving || !Application.CanStreamedLevelBeLoaded(menu)) return;
        leaving = true;
        PlayerPrefs.Save();
        actions.GetComponent<CanvasGroup>().interactable = false;
        SceneManager.LoadSceneAsync(menu);
    }

    private void ShowOptions(bool show)
    {
        actions.gameObject.SetActive(!show);
        options.gameObject.SetActive(show);
        if (show)
        {
            volume.SetValueWithoutNotify(MenuSettings.Volume);
            volumeValue.text = MenuSettings.Percent(volume.value);
            fullscreen.SetIsOnWithoutNotify(MenuSettings.Fullscreen);
            fullscreenValue.text = fullscreen.isOn ? "ON" : "OFF";
        }
        if (EventSystem.current)
            EventSystem.current.SetSelectedGameObject(show ? volume.gameObject : resume.gameObject);
    }

    private void Build()
    {
        if (!EventSystem.current)
        {
            var go = new GameObject("Pause input", typeof(EventSystem), typeof(InputSystemUIInputModule));
            go.transform.SetParent(transform, false);
            go.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            ownedEvents = go.GetComponent<EventSystem>();
        }
        ui = new SessionOverlay("Track Pause Menu", transform, font, new Color32(7, 13, 20, 175));
        const float width = 660, height = 604;
        var panel = SessionOverlay.Rect("Pause Panel", ui.Frame, (1672 - width) / 2, (941 - height) / 2, width, height);
        panel.gameObject.AddComponent<PauseSurfaceGraphic>().raycastTarget = false;
        for (int i = 0; i < 3; i++)
        {
            var stripe = SessionOverlay.Box("Rally stripe", panel, 62 + i * 15, 37, 9, 24,
                i == 0 ? SessionOverlay.Red : new Color32(143, 39, 66, 255));
            stripe.rectTransform.localRotation = Quaternion.Euler(0, 0, -24);
        }
        ui.Label("Wordmark", panel, "CHASING HORIZON", 115, 29, 250, 38, 23, SessionOverlay.Paper);
        ui.Label("Session type", panel, "01  /  FREE DRIVE", 380, 29, 224, 38, 21, SessionOverlay.Muted, TextAnchor.MiddleRight);
        Rule(panel, 83);
        Rule(panel, 520);

        actions = SessionOverlay.Rect("Pause Actions", panel, 0, 0, width, height);
        actions.gameObject.AddComponent<CanvasGroup>();
        Heading(actions, "PAUSED");
        resume = PauseButton("RESUME", actions, 227, true, Resume);
        var settings = PauseButton("OPTIONS", actions, 315, false, () => ShowOptions(true));
        var exit = PauseButton("EXIT TO MAIN MENU", actions, 403, false, ExitToMenu);
        Footer(actions, "RESUME DRIVING");
        LinkVertical(resume, settings, exit);

        options = SessionOverlay.Rect("Pause Options", panel, 0, 0, width, height);
        Heading(options, "OPTIONS");
        BuildOptions();
        back = PauseButton("BACK", options, 422, true, () => ShowOptions(false));
        Footer(options, "BACK TO PAUSE");
        LinkVertical(volume, fullscreen, back);
    }

    private static void Rule(RectTransform panel, float y)
    {
        SessionOverlay.Box("Divider", panel, 56, y, 548, 1, new Color32(69, 86, 104, 255));
        SessionOverlay.Box("Divider accent", panel, 56, y, 45, 2, SessionOverlay.Red);
    }

    private void Heading(RectTransform page, string title)
    {
        ui.Label("Title", page, title, 56, 96, 548, 101, 80, SessionOverlay.Paper, TextAnchor.MiddleCenter);
        SessionOverlay.Box("Title tick", page, 306, 198, 48, 3, SessionOverlay.Red);
    }

    private void Footer(RectTransform page, string hint)
    {
        var key = SessionOverlay.Box("Shortcut key", page, 181, 544, 126, 32, new Color32(37, 51, 67, 255));
        ui.Label("Keys", key.transform, "ESC / START", 0, 0, 126, 32, 19, SessionOverlay.Paper, TextAnchor.MiddleCenter);
        ui.Label("Shortcut", page, hint, 323, 544, 265, 32, 20, SessionOverlay.Muted);
    }

    private Button PauseButton(string text, RectTransform parent, float y, bool primary, UnityEngine.Events.UnityAction clicked)
    {
        const float width = 516, height = 68;
        var rect = SessionOverlay.Rect(text, parent, 72, y, width, height);
        var surface = rect.gameObject.AddComponent<PauseSurfaceGraphic>();
        surface.style = primary ? PauseSurfaceGraphic.Surface.Primary : PauseSurfaceGraphic.Surface.Secondary;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = surface;
        var colors = button.colors;
        colors.normalColor = primary ? new Color(.86f, .86f, .86f) : new Color(.73f, .73f, .73f);
        colors.highlightedColor = Color.white;
        colors.selectedColor = Color.white;
        colors.pressedColor = new Color(.62f, .62f, .62f);
        button.colors = colors;
        button.onClick.AddListener(clicked);
        ui.Label("Label", rect, text, 0, 0, width, height, 35, SessionOverlay.Paper, TextAnchor.MiddleCenter);
        return button;
    }

    private void BuildOptions()
    {
        ui.Label("Master volume label", options, "MASTER VOLUME", 72, 216, 380, 44, 28, SessionOverlay.Paper);
        volumeValue = ui.Label("Master volume value", options, "", 458, 216, 130, 44, 28,
            SessionOverlay.Paper, TextAnchor.MiddleRight);
        var slider = SessionOverlay.Box("Master Volume", options, 72, 268, 516, 30, SessionOverlay.Track);
        slider.raycastTarget = true;
        var fillArea = SessionOverlay.Rect("Fill area", slider.transform, 0, 0, 0, 0);
        fillArea.anchorMin = Vector2.zero;
        fillArea.anchorMax = Vector2.one;
        var fill = SessionOverlay.Box("Fill", fillArea, 0, 0, 0, 0, SessionOverlay.Red);
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = Vector2.one;
        var handleArea = SessionOverlay.Rect("Handle area", slider.transform, 10, 0, -20, 0);
        handleArea.anchorMin = Vector2.zero;
        handleArea.anchorMax = Vector2.one;
        var handle = SessionOverlay.Box("Handle", handleArea, 0, 0, 20, 0, SessionOverlay.Paper);
        handle.rectTransform.anchorMin = Vector2.zero;
        handle.rectTransform.anchorMax = new Vector2(0, 1);
        handle.rectTransform.pivot = new Vector2(.5f, 1);
        volume = slider.gameObject.AddComponent<Slider>();
        volume.fillRect = fill.rectTransform;
        volume.handleRect = handle.rectTransform;
        volume.targetGraphic = handle;
        volume.onValueChanged.AddListener(value =>
        {
            MenuSettings.SetVolume(value);
            volumeValue.text = MenuSettings.Percent(value);
        });

        var row = SessionOverlay.Box("Fullscreen", options, 72, 326, 516, 62, SessionOverlay.Track);
        row.raycastTarget = true;
        ui.Label("Fullscreen label", row.transform, "FULLSCREEN", 17, 0, 305, 62, 30, SessionOverlay.Paper);
        fullscreenValue = ui.Label("Fullscreen value", row.transform, "", 324, 0, 175, 62, 30,
            SessionOverlay.Paper, TextAnchor.MiddleRight);
        fullscreen = row.gameObject.AddComponent<Toggle>();
        fullscreen.targetGraphic = row;
        fullscreen.onValueChanged.AddListener(value =>
        {
            MenuSettings.SetFullscreen(value);
            fullscreenValue.text = value ? "ON" : "OFF";
        });
    }

    private static void LinkVertical(params Selectable[] items)
    {
        for (int i = 0; i < items.Length; i++)
        {
            var nav = new Navigation { mode = Navigation.Mode.Explicit };
            nav.selectOnUp = items[(i + items.Length - 1) % items.Length];
            nav.selectOnDown = items[(i + 1) % items.Length];
            items[i].navigation = nav;
        }
    }

    private void OnDisable() => Restore();
}
