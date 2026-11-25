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
        ui = new SessionOverlay("Track Pause Menu", transform, font, new Color32(7, 13, 20, 166));
        var panel = SessionOverlay.Rect("Pause Panel", ui.Frame, 532, 185, 608, 570);
        SessionOverlay.Box("Panel", panel, 0, 0, 608, 570, SessionOverlay.Panel);
        SessionOverlay.Box("Accent", panel, 0, 0, 608, 6, SessionOverlay.Red);
        ui.Label("Eyebrow", panel, "CHASING HORIZON  /  FREE DRIVE", 48, 29, 510, 43, 24, SessionOverlay.Muted);

        actions = SessionOverlay.Rect("Pause Actions", panel, 0, 0, 608, 570);
        actions.gameObject.AddComponent<CanvasGroup>();
        ui.Label("Title", actions, "PAUSED", 46, 67, 515, 105, 76, SessionOverlay.Paper);
        resume = ui.Button("RESUME", actions, 47, 210, 510, true, Resume);
        var settings = ui.Button("OPTIONS", actions, 47, 304, 510, false, () => ShowOptions(true));
        var exit = ui.Button("EXIT TO MAIN MENU", actions, 47, 398, 510, false, ExitToMenu);
        ui.Label("Shortcut", actions, "ESC / START   •   RESUME DRIVING", 49, 504, 510, 40, 22, SessionOverlay.Muted);
        LinkVertical(resume, settings, exit);

        options = SessionOverlay.Rect("Pause Options", panel, 0, 0, 608, 570);
        ui.Label("Options title", options, "OPTIONS", 46, 67, 515, 105, 76, SessionOverlay.Paper);
        BuildOptions();
        back = ui.Button("BACK", options, 47, 425, 510, true, () => ShowOptions(false));
        LinkVertical(volume, fullscreen, back);
    }

    private void BuildOptions()
    {
        ui.Label("Master volume label", options, "MASTER VOLUME", 49, 196, 380, 44, 30, SessionOverlay.Paper);
        volumeValue = ui.Label("Master volume value", options, "", 427, 196, 130, 44, 30,
            SessionOverlay.Paper, TextAnchor.MiddleRight);
        var slider = SessionOverlay.Box("Master Volume", options, 49, 251, 508, 32, SessionOverlay.Track);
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

        var row = SessionOverlay.Box("Fullscreen", options, 49, 323, 508, 59, SessionOverlay.Track);
        row.raycastTarget = true;
        ui.Label("Fullscreen label", row.transform, "FULLSCREEN", 17, 0, 305, 59, 30, SessionOverlay.Paper);
        fullscreenValue = ui.Label("Fullscreen value", row.transform, "", 323, 0, 166, 59, 30,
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
