using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

[DefaultExecutionOrder(-100)]
public sealed class TrackPauseMenu : MonoBehaviour
{
    [SerializeField] private TMP_FontAsset labelFont;
    [SerializeField] private Texture2D loadingArtwork;
    [SerializeField] private bool hideCameraSetting;
    public WeatherManager weather;
    internal bool IsPaused => paused;
    internal System.Action RestartRace { get; set; }
    private SessionOverlay ui;
    private RectTransform actions, options;
    private Button resume, back;
    private Slider volume;
    private Toggle fullscreen, firstPerson, rain, night;
    private TMP_Text volumeValue, fullscreenValue, cameraValue, rainValue, nightValue;
    private EventSystem ownedEvents;
    private bool paused, leaving, priorAudioPause, priorCursorVisible;
    private float priorTimeScale;
    private CursorLockMode priorCursorLock;

    private TMP_FontAsset LabelFont => labelFont ? labelFont : TMP_Settings.defaultFontAsset;

    private void Start() => MenuSettings.Apply();

    private void Update()
    {
        if (leaving || TrackSceneLoader.IsLoading) return;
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

    internal void ExitToMenu()
    {
        const string menu = "Main menu";
        if (leaving || !Application.CanStreamedLevelBeLoaded(menu)) return;
        leaving = true;
        PlayerPrefs.Save();
        // A race can also exit directly from its time slip, before the
        // pause overlay has ever been opened.
        if (actions) actions.GetComponent<CanvasGroup>().interactable = false;
        // Reuse the same artwork/progress screen as the menu's Track launch.
        var screen = new TrackLoadingScreen(transform,
            labelFont ? labelFont.sourceFontFile : null, loadingArtwork);
        if (ui != null) ui.Root.gameObject.SetActive(false);
        if (ownedEvents) ownedEvents.gameObject.SetActive(false);
        // Hand the menu a clean state; skip Restore so it can't reapply the
        // racing cursor lock on scene teardown.
        paused = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        screen.LoadScene(menu);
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
            if (firstPerson)
            {
                firstPerson.SetIsOnWithoutNotify(MenuSettings.FirstPerson);
                cameraValue.text = CameraLabel(firstPerson.isOn);
            }
            if (night)
            {
                night.SetIsOnWithoutNotify(weather.NightMode);
                nightValue.text = night.isOn ? "ON" : "OFF";
            }
            if (rain)
            {
                rain.SetIsOnWithoutNotify(weather.Rainy);
                rainValue.text = rain.isOn ? "ON" : "OFF";
            }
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

        ui = new SessionOverlay("Track Pause Menu", transform, null, new Color32(15, 22, 25, 146));
        actions = SessionOverlay.Rect("Pause Actions", ui.Frame, 0, 0, 1672, 941);
        actions.gameObject.AddComponent<CanvasGroup>();

        // Match the garage's header card, angular surround, and card buttons,
        // centered as a modal instead of anchored to the garage's left edge.
        Header(actions, "PAUSED", MenuIconGraphic.Symbol.Pause);
        Shape(actions, "Pause surround", 547, 293, 578, 418, GaragePanelGraphic.Profile.Garage);
        bool canRestart = RestartRace != null;
        resume = PauseButton("RESUME", actions, 620.5f, canRestart ? 337 : 375, 431, 66, true, Resume,
            MenuIconGraphic.Symbol.Play);
        var restart = canRestart ? PauseButton("RESTART RACE", actions, 620.5f, 425, 431, 66, false,
            () => { Resume(); RestartRace(); }, MenuIconGraphic.Symbol.Restart) : null;
        var settings = PauseButton("OPTIONS", actions, 620.5f, canRestart ? 513 : 469, 431, 66, false,
            () => ShowOptions(true), MenuIconGraphic.Symbol.Settings);
        var exit = PauseButton("EXIT TO MAIN MENU", actions, 620.5f, canRestart ? 601 : 563, 431, 66, false,
            ExitToMenu, MenuIconGraphic.Symbol.Quit);
        LinkVertical(resume, restart, settings, exit);

        options = SessionOverlay.Rect("Pause Options", ui.Frame, 0, 0, 1672, 941);
        Header(options, "OPTIONS", MenuIconGraphic.Symbol.Settings);
        Shape(options, "Options surround", 475, 288, 722, 562, GaragePanelGraphic.Profile.Customize);
        string section = hideCameraSetting ? "AUDIO  /  DISPLAY" : "AUDIO  /  CAMERA  /  DISPLAY";
        Label(options, "Section", weather ? section + "  /  WEATHER" : section, 536, 322, 399, 38, 28,
            new Color32(195, 200, 200, 255));
        Rule(options, 536, 392, 520);
        BuildOptions();
        back = PauseButton("BACK", options, 620.5f, 737, 431, 70, false, () => ShowOptions(false));
        LinkVertical(volume, firstPerson, fullscreen, rain, night, back);
    }

    private void Header(RectTransform page, string title, MenuIconGraphic.Symbol symbol)
    {
        var accentRect = SessionOverlay.Rect("Header red backing", page, 610, 211, 502, 87);
        var accent = accentRect.gameObject.AddComponent<MenuCardGraphic>();
        accent.primary = accent.toonOutline = true;
        accent.raycastTarget = false;

        var rect = SessionOverlay.Rect(title + " header", page, 583, 182, 506, 96);
        var header = rect.gameObject.AddComponent<MenuCardGraphic>();
        header.toonOutline = true;
        header.raycastTarget = false;
        Icon(rect, symbol, 62, 18, 59, RallyMenuTheme.Ink);
        // Header labels are drawn after the card so they inherit the garage
        // header's left-aligned treatment with room for its sloped edge.
        var label = Label(rect, "Heading", title, 147, -1, 346, 96, 65, RallyMenuTheme.Ink);
        label.alignment = TextAlignmentOptions.Left;
    }

    private static GaragePanelGraphic Shape(RectTransform parent, string name, float x, float y,
        float w, float h, GaragePanelGraphic.Profile profile)
    {
        var shape = SessionOverlay.Rect(name, parent, x, y, w, h).gameObject.AddComponent<GaragePanelGraphic>();
        shape.profile = profile;
        shape.color = Color.white;
        shape.raycastTarget = false;
        return shape;
    }

    private static void Rule(RectTransform page, float x, float y, float width)
    {
        SessionOverlay.Box("Divider", page, x, y, width, 2, RallyMenuTheme.Control);
        SessionOverlay.Box("Divider accent", page, x, y, 66, 3, RallyMenuTheme.Accent);
    }

    private Button PauseButton(string text, RectTransform parent, float x, float y, float w, float h,
        bool primary, UnityEngine.Events.UnityAction clicked, MenuIconGraphic.Symbol? icon = null)
    {
        var rect = SessionOverlay.Rect(text, parent, x, y, w, h);
        var button = RallyMenuTheme.AddCardButton(rect, primary);
        ((MenuCardGraphic)button.targetGraphic).toonOutline = true;
        button.onClick.AddListener(clicked);
        Color ink = primary ? Color.white : RallyMenuTheme.Ink;
        if (icon.HasValue) Icon(rect, icon.Value, 28, (h - 42) / 2, 42, ink);
        Label(rect, "Label", text, icon.HasValue ? 82 : 0, 0, icon.HasValue ? w - 102 : w, h,
            36, ink, TextAlignmentOptions.Center);
        return button;
    }

    private static void Icon(RectTransform parent, MenuIconGraphic.Symbol symbol, float x, float y,
        float size, Color tint)
    {
        var icon = SessionOverlay.Rect("Icon", parent, x, y, size, size).gameObject.AddComponent<MenuIconGraphic>();
        icon.symbol = symbol;
        icon.color = tint;
        icon.raycastTarget = false;
    }

    private void BuildOptions()
    {
        Shape(options, "Option well", 536, 404, 570, weather ? 324 : 280, GaragePanelGraphic.Profile.Recess);
        Label(options, "Master volume label", "MASTER VOLUME", 578, 418, 360, 44, 32,
            RallyMenuTheme.Paper);
        volumeValue = Label(options, "Master volume value", "", 938, 418, 126, 44, 32,
            RallyMenuTheme.Paper, TextAlignmentOptions.Right);
        var slider = SessionOverlay.Box("Master Volume", options, 578, 468, 486, 30,
            RallyMenuTheme.Control);
        slider.raycastTarget = true;
        var fillArea = SessionOverlay.Rect("Fill area", slider.transform, 0, 0, 0, 0);
        fillArea.anchorMin = Vector2.zero;
        fillArea.anchorMax = Vector2.one;
        var fill = SessionOverlay.Box("Fill", fillArea, 0, 0, 0, 0, RallyMenuTheme.Accent);
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = Vector2.one;
        var handleArea = SessionOverlay.Rect("Handle area", slider.transform, 10, 0, -20, 0);
        handleArea.anchorMin = Vector2.zero;
        handleArea.anchorMax = Vector2.one;
        var handle = SessionOverlay.Box("Handle", handleArea, 0, 0, 20, 0, RallyMenuTheme.Paper);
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

        EnsureMotion(volume);
        if (!hideCameraSetting)
            firstPerson = ToggleRow("Camera", weather ? 502 : 520, MenuSettings.SetFirstPerson, out cameraValue, CameraLabel);
        fullscreen = ToggleRow("Fullscreen", weather ? 555 : hideCameraSetting ? 546 : 584, MenuSettings.SetFullscreen, out fullscreenValue);
        if (weather)
        {
            rain = ToggleRow("Rainy Weather", 608, weather.SetRainy, out rainValue);
            night = ToggleRow("Night Mode", 661, weather.SetNightMode, out nightValue);
        }
    }

    private static string CameraLabel(bool first) => first ? "FIRST PERSON" : "THIRD PERSON";

    private Toggle ToggleRow(string title, float y, UnityEngine.Events.UnityAction<bool> changed,
        out TMP_Text valueLabel, System.Func<bool, string> format = null)
    {
        var row = SessionOverlay.Box(title, options, 578, y, 486, 52, Color.clear);
        row.raycastTarget = true;
        Label(row.transform, title + " label", title.ToUpperInvariant(), 0, 0, 264, 52, 32,
            RallyMenuTheme.Paper);
        var status = Label(row.transform, title + " value", "", 265, 0, 168, 52, 26,
            RallyMenuTheme.Paper, TextAlignmentOptions.Right);
        valueLabel = status;
        var toggleBox = SessionOverlay.Box("Box", row.transform, 448, 7, 38, 38,
            RallyMenuTheme.Control);
        var check = SessionOverlay.Box("Enabled", toggleBox.transform, 7, 7, 24, 24,
            RallyMenuTheme.Accent);
        var toggle = row.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = toggleBox;
        toggle.graphic = check;
        toggle.onValueChanged.AddListener(value =>
        {
            changed(value);
            status.text = format != null ? format(value) : value ? "ON" : "OFF";
        });
        EnsureMotion(toggle);
        return toggle;
    }

    private static void EnsureMotion(Selectable target)
    {
        if (target && !target.GetComponent<MenuButtonMotion>())
            target.gameObject.AddComponent<MenuButtonMotion>();
    }

    private TMP_Text Label(Transform parent, string name, string value, float x, float y,
        float w, float h, float size, Color color,
        TextAlignmentOptions alignment = TextAlignmentOptions.Left)
    {
        var rect = SessionOverlay.Rect(name, parent, x, y, w, h);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = LabelFont;
        label.fontSize = size;
        label.fontStyle = FontStyles.Normal;
        RallyMenuTheme.FitText(label, size);
        label.text = value;
        label.color = color;
        label.alignment = alignment;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.raycastTarget = false;
        return label;
    }

    private static void LinkVertical(params Selectable[] items)
    {
        items = System.Array.FindAll(items, item => item != null);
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
