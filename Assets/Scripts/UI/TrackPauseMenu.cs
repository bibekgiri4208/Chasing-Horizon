using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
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
    private SettingsScreen screen;
    private RawImage backdrop;
    private RenderTexture snapshot;
    private EventSystem ownedEvents, events;
    private bool paused, leaving, priorAudioPause, priorCursorVisible, priorNavigation;
    private float priorTimeScale;
    private CursorLockMode priorCursorLock;

    private void Start() => MenuSettings.Apply();

    private void Update()
    {
        if (leaving || TrackSceneLoader.IsLoading) return;
        var keys = Keyboard.current;
        var pad = Gamepad.current;
        bool escape = keys?.escapeKey.wasPressedThisFrame == true;
        bool start = pad?.startButton.wasPressedThisFrame == true;
        if (!paused)
        {
            if (escape || start) Pause();
            return;
        }

        var selected = events.currentSelectedGameObject;
        var current = selected ? selected.GetComponent<Selectable>() : null;
        if (escape || start || pad?.buttonEast.wasPressedThisFrame == true)
        {
            if (start || escape)
            {
                if (!screen.CancelPreview()) Resume();
            }
            else if (!screen.BackToCategories(current)) Resume();
            return;
        }
        if (keys?.tabKey.wasPressedThisFrame == true)
        {
            screen.SetPadHints(false);
            screen.CycleCategory(keys.shiftKey.isPressed ? -1 : 1);
            return;
        }
        if (pad != null && (pad.leftShoulder.wasPressedThisFrame || pad.rightShoulder.wasPressedThisFrame))
        {
            screen.SetPadHints(true);
            screen.CycleCategory(pad.leftShoulder.wasPressedThisFrame ? -1 : 1);
            return;
        }
        if (pad?.buttonSouth.wasPressedThisFrame == true ||
            (keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame ||
                              keys.spaceKey.wasPressedThisFrame)))
        {
            screen.SetPadHints(pad?.buttonSouth.wasPressedThisFrame == true);
            if (current && current.transform.IsChildOf(screen.transform))
                ExecuteEvents.Execute(current.gameObject, new BaseEventData(events), ExecuteEvents.submitHandler);
            return;
        }
        Vector2 axis = screen.ReadAxis(keys, pad);
        if (axis != Vector2.zero) screen.Navigate(current, (int)axis.x, -(int)axis.y);
    }

    private void Pause()
    {
        if (paused || leaving) return;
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
        if (ownedEvents) ownedEvents.gameObject.SetActive(true);
        events = EventSystem.current;
        // Keep the existing pointer module, but route navigation once through
        // the same two-column handling as the Settings screen.
        priorNavigation = events.sendNavigationEvents;
        events.sendNavigationEvents = false;
        CaptureBackdrop();
        ui.Root.gameObject.SetActive(true);
        screen.Open();
    }

    internal void CaptureBackdrop()
    {
        // A small, bilinearly filtered copy of the actual driving camera
        // softens the frozen frame without blurring text or including the HUD.
        var camera = Camera.main;
        if (!camera) return;
        if (!snapshot)
        {
            int width = Mathf.Clamp(Mathf.RoundToInt(160 * camera.aspect), 160, 640);
            snapshot = new RenderTexture(width, 160, 24, RenderTextureFormat.ARGB32)
            {
                name = "Paused driving view", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
        }
        var previous = camera.targetTexture;
        var active = RenderTexture.active;
        var data = camera.GetUniversalAdditionalCameraData();
        var aa = data.antialiasing;
        try
        {
            // A one-off low-resolution snapshot must not resize or sample
            // the driving camera's full-resolution temporal history.
            if (aa == AntialiasingMode.TemporalAntiAliasing) data.antialiasing = AntialiasingMode.None;
            camera.targetTexture = snapshot;
            camera.Render();
            backdrop.texture = snapshot;
        }
        finally
        {
            camera.targetTexture = previous;
            RenderTexture.active = active;
            data.antialiasing = aa;
            // URP consumes pending cuts even when the snapshot skips TAA.
            MenuSettings.ResetCameraHistory(camera);
        }
    }

    internal void Resume()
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
        if (events)
        {
            events.sendNavigationEvents = priorNavigation;
            if (events.currentSelectedGameObject && events.currentSelectedGameObject.transform.IsChildOf(ui.Root))
                events.SetSelectedGameObject(null);
        }
        if (ui.Root) ui.Root.gameObject.SetActive(false);
        if (ownedEvents) ownedEvents.gameObject.SetActive(false);
        if (snapshot)
        {
            if (backdrop) backdrop.texture = null;
            snapshot.Release();
            Destroy(snapshot);
            snapshot = null;
        }
    }

    internal void Restart()
    {
        if (!paused || leaving) return;
        if (RestartRace != null) { Resume(); RestartRace(); return; }
        var run = FindAnyObjectByType<TougeDownhillRun>();
        if (run)
        {
            Resume();
            run.RestartRun();
            if (Camera.main && Camera.main.TryGetComponent(out RacingChaseCamera chase)) chase.SnapToTarget();
            return;
        }
        // Reload Track and Endless to reset the whole session, not just the
        // driver's most recent recovery point.
        Load(gameObject.scene.name);
    }

    internal void ExitToMenu() => Load("Main menu");

    private void Load(string scene)
    {
        if (leaving || !Application.CanStreamedLevelBeLoaded(scene)) return;
        leaving = true;
        PlayerPrefs.Save();
        Restore();
        var loading = new TrackLoadingScreen(transform, labelFont ? labelFont.sourceFontFile : null, loadingArtwork);
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        loading.LoadScene(scene);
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
        ui = new SessionOverlay("Track Pause Menu", transform, null, new Color32(11, 16, 25, 150));
        ui.Root.GetComponent<Canvas>().sortingOrder = 110;
        var background = SessionOverlay.Rect("Frozen race", ui.Root, 0, 0, 0, 0);
        background.anchorMin = Vector2.zero;
        background.anchorMax = Vector2.one;
        backdrop = background.gameObject.AddComponent<RawImage>();
        backdrop.color = new Color32(156, 165, 186, 255);
        screen = Instantiate(Resources.Load<SettingsScreen>("SettingsScreen"), ui.Root, false);
        screen.BuildPause(this, !hideCameraSetting && Camera.main && Camera.main.GetComponent<RacingChaseCamera>());
    }

    private void OnDisable() => Restore();
}
