using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class MainMenuController : MonoBehaviour
{
    [Header("Navigation")]
    public GameObject navigation;
    public GameObject garagePanel;
    public GameObject settingsPanel;
    public Button playButton;
    public Button garageBack;
    public Button settingsBack;
    public Text status;
    [SerializeField] private string raceScene = "Track";
    public Texture2D loadingArtwork;

    [Header("Showcase (scene instance only)")]
    public Transform displayCar;
    public Transform redShowcase;
    public Transform tofuShowcase;
    public Transform bmwShowcase;
    public Transform roadsterShowcase;
    public Text garageName;
    public Text garageInfo;
    public Button garageRedCar;
    public Button garageTofuCar;
    public Button garageBmwCar;
    public Button garageRoadsterCar;
    public Button garageUse;
    public Transform showcaseRider;
    private GarageCar preview;
    public Camera menuCamera;
    public Vector3 showcaseCenter;
    public float showcaseDistance = 5f;
    public float showcaseHeight = 0.8f;
    public float showcaseYaw = 16f;
    [Range(0f, 0.3f)] public float showcaseHorizontalOffset = 0.11f;
    [SerializeField, Range(0f, 1f)] private float showcaseSway = 1f;

    [Header("Settings")]
    public Slider volume;
    public Toggle fullscreen;
    public Text volumeValue;
    private Quaternion originalCarRotation;
    private Vector3 showcaseRestPosition;
    private Quaternion showcaseRestRotation;
    private float previousAspect = -1f;
    private bool loading;
    private RacerReactionBubble riderReaction;
    // Settle into the authored ride height, never below it: the wheel arches
    // have very little clearance and the wheel transforms stay on the floor.
    private const float GarageSettleDuration = .34f;
    private static readonly AnimationCurve GarageSettle = new AnimationCurve(
        new Keyframe(0f, .009f), new Keyframe(.13f, 0f),
        new Keyframe(.21f, .002f), new Keyframe(GarageSettleDuration, 0f));
    private Transform settlingBody, settlingLenses;
    private Vector3 bodyRest, lensRest;
    private float settleStart;

    private void Start()
    {
        Time.timeScale = 1f;
        originalCarRotation = displayCar != null ? displayCar.rotation : Quaternion.identity;
        ShowCar(GarageChoice.Selected);
        MenuSettings.Apply();
        volume.SetValueWithoutNotify(MenuSettings.Volume);
        fullscreen.SetIsOnWithoutNotify(MenuSettings.Fullscreen);
        RefreshVolumeLabel();
        volume.onValueChanged.AddListener(SetVolume);
        fullscreen.onValueChanged.AddListener(SetFullscreen);
        if (settingsBack && !settingsBack.TryGetComponent<MenuButtonMotion>(out _))
            settingsBack.gameObject.AddComponent<MenuButtonMotion>();
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        FrameShowcase();
        if (showcaseRider && menuCamera && status)
            riderReaction = RacerReactionBubble.Create(showcaseRider, menuCamera, status);
    }

    private void LateUpdate() => riderReaction?.Refresh(!loading);

    private void Update()
    {
        if (settlingBody)
        {
            float elapsed = Time.unscaledTime - settleStart;
            if (elapsed >= GarageSettleDuration) EndSettle();
            else PoseSettle(elapsed);
        }
        if (menuCamera != null && !Mathf.Approximately(previousAspect, menuCamera.aspect))
            FrameShowcase();
        if (loading) return;
        SwayShowcase();
        bool back = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
                    (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
        if (back && (garagePanel.activeSelf || settingsPanel.activeSelf))
        {
            Back();
            return;
        }
        if (garagePanel.activeSelf)
        {
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            bool left = (keyboard != null && keyboard.leftArrowKey.wasPressedThisFrame) ||
                        (pad != null && pad.dpad.left.wasPressedThisFrame);
            bool right = (keyboard != null && keyboard.rightArrowKey.wasPressedThisFrame) ||
                         (pad != null && pad.dpad.right.wasPressedThisFrame);
            if (left != right) CycleCar(left ? -1 : 1);
        }
        // Make keyboard/controller navigation available without imposing a hover state at startup.
        bool navigate = (Keyboard.current != null && (Keyboard.current.upArrowKey.wasPressedThisFrame ||
                         Keyboard.current.downArrowKey.wasPressedThisFrame || Keyboard.current.tabKey.wasPressedThisFrame)) ||
                        (Gamepad.current != null && (Gamepad.current.dpad.ReadValue().sqrMagnitude > 0.1f ||
                         Gamepad.current.leftStick.ReadValue().sqrMagnitude > 0.3f));
        if (navigate && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null)
            Select(garagePanel.activeSelf ? garageUse : settingsPanel.activeSelf ? settingsBack : playButton);
    }

    public void FrameShowcase()
    {
        if (menuCamera == null) return;
        float angle = showcaseYaw * Mathf.Deg2Rad;
        Vector3 outward = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
        showcaseRestRotation = Quaternion.LookRotation(-outward) * Quaternion.Euler(-1.7f, 0f, 0f);
        float distance = showcaseDistance * Mathf.Max(1f, (1672f / 941f) / menuCamera.aspect);
        float width = 2f * distance * Mathf.Tan(menuCamera.fieldOfView * 0.5f * Mathf.Deg2Rad) * menuCamera.aspect;
        showcaseRestPosition = showcaseCenter + outward * distance +
            Vector3.up * showcaseHeight - (showcaseRestRotation * Vector3.right) * (width * showcaseHorizontalOffset);
        menuCamera.transform.SetPositionAndRotation(showcaseRestPosition, showcaseRestRotation);
        previousAspect = menuCamera.aspect;
    }

    private void SwayShowcase()
    {
        if (!menuCamera) return;
        float phase = Time.unscaledTime * .58f;
        float sideways = Mathf.Sin(phase);
        float lift = Mathf.Sin(phase * .73f);
        Vector3 offset = new Vector3(.047f * sideways, .018f * lift, 0f) * showcaseSway;
        // Slightly counter-pan to keep the car framed; don't tilt the horizon.
        Quaternion aim = Quaternion.Euler(.12f * lift * showcaseSway, -.24f * sideways * showcaseSway, 0f);
        menuCamera.transform.SetPositionAndRotation(showcaseRestPosition + showcaseRestRotation * offset,
            showcaseRestRotation * aim);
    }

    public void Play()
    {
        if (loading) return;
        if (!Application.CanStreamedLevelBeLoaded(raceScene))
        {
            status.text = "TRACK IS NOT IN THE BUILD SCENE LIST";
            return;
        }
        loading = true;
        var screen = new TrackLoadingScreen(transform, status.font, loadingArtwork);
        navigation.SetActive(false);
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
        PlayerPrefs.Save();
        StartCoroutine(LoadTrack(screen));
    }

    private IEnumerator LoadTrack(TrackLoadingScreen screen)
    {
        yield return null; // Present the overlay before starting scene loading.
        float shownAt = Time.unscaledTime;
        AsyncOperation operation = SceneManager.LoadSceneAsync(raceScene);
        operation.allowSceneActivation = false;
        while (operation.progress < .9f)
        {
            screen.SetProgress(operation.progress / .9f);
            yield return null;
        }
        screen.SetProgress(1f);
        // Leave time to read the overlay even on a fast drive; use real time.
        yield return new WaitForSecondsRealtime(Mathf.Max(.12f, .65f - (Time.unscaledTime - shownAt)));
        operation.allowSceneActivation = true;
    }

    public void OpenGarage()
    {
        navigation.SetActive(false);
        garagePanel.SetActive(true);
        ShowCar(GarageChoice.Selected);
        Select(garageUse);
    }

    private void ShowCar(GarageCar car)
    {
        EndSettle();
        if (!redShowcase || !tofuShowcase) return;
        if (car == GarageCar.BmwM3 && !bmwShowcase) car = GarageCar.RedCoupe;
        if (car == GarageCar.Roadster && !roadsterShowcase) car = GarageCar.RedCoupe;
        preview = car;
        displayCar = car switch
        {
            GarageCar.Tofu86 => tofuShowcase,
            GarageCar.BmwM3 => bmwShowcase,
            GarageCar.Roadster => roadsterShowcase,
            _ => redShowcase
        };
        redShowcase.gameObject.SetActive(displayCar == redShowcase);
        tofuShowcase.gameObject.SetActive(displayCar == tofuShowcase);
        if (bmwShowcase) bmwShowcase.gameObject.SetActive(displayCar == bmwShowcase);
        if (roadsterShowcase) roadsterShowcase.gameObject.SetActive(displayCar == roadsterShowcase);
        displayCar.rotation = originalCarRotation;
        garageName.text = car switch
        {
            GarageCar.Tofu86 => "TOFU86",
            GarageCar.BmwM3 => "BMW M3",
            GarageCar.Roadster => "ROADSTER",
            _ => "RED COUPE"
        };
        garageInfo.text = $"{(int)car + 1:00} / {GarageCount:00}     /     RWD     /     " +
            (car == GarageChoice.Selected ? "EQUIPPED" : "AVAILABLE");
        StyleGarageCard(garageRedCar, car == GarageCar.RedCoupe);
        StyleGarageCard(garageTofuCar, car == GarageCar.Tofu86);
        StyleGarageCard(garageBmwCar, car == GarageCar.BmwM3);
        StyleGarageCard(garageRoadsterCar, car == GarageCar.Roadster);
    }

    private static void StyleGarageCard(Button button, bool selected)
    {
        if (!button || !(button.targetGraphic is MenuCardGraphic card)) return;
        card.primary = selected;
        card.SetVerticesDirty();
        button.GetComponentInChildren<Text>(true).color = selected ? Color.white : RallyMenuTheme.Ink;
    }

    public void PreviewRedCoupe() => PreviewGarageCar(GarageCar.RedCoupe);
    public void PreviewTofu86() => PreviewGarageCar(GarageCar.Tofu86);
    public void PreviewBmwM3() => PreviewGarageCar(GarageCar.BmwM3);
    public void PreviewRoadster() => PreviewGarageCar(GarageCar.Roadster);
    private int GarageCount => roadsterShowcase ? 4 : bmwShowcase ? 3 : 2;
    public void CycleCar() => CycleCar(1);
    private void CycleCar(int direction) =>
        PreviewGarageCar((GarageCar)(((int)preview + direction + GarageCount) % GarageCount));

    private void PreviewGarageCar(GarageCar car)
    {
        if (!garagePanel.activeSelf || car == preview) return;
        ShowCar(car);
        if (!displayCar) return;
        settlingBody = displayCar.Find("Car body");
        if (!settlingBody) return;
        bodyRest = settlingBody.localPosition;
        // The coupe's inset lamps are a separate mesh alongside its body.
        settlingLenses = displayCar.Find("Inset rally lenses");
        if (settlingLenses) lensRest = settlingLenses.localPosition;
        settleStart = Time.unscaledTime;
        PoseSettle(0f);
    }

    private void PoseSettle(float elapsed)
    {
        Vector3 offset = Vector3.up * Mathf.Max(0f, GarageSettle.Evaluate(elapsed));
        settlingBody.localPosition = bodyRest + offset;
        if (settlingLenses) settlingLenses.localPosition = lensRest + offset;
    }

    private void EndSettle()
    {
        if (settlingBody) settlingBody.localPosition = bodyRest;
        if (settlingLenses) settlingLenses.localPosition = lensRest;
        settlingBody = settlingLenses = null;
    }

    private void OnDisable()
    {
        EndSettle();
        riderReaction?.Refresh(false);
    }

    public void EquipCar()
    {
        GarageChoice.Equip(preview);
        Back();
    }

    public void OpenSettings()
    {
        navigation.SetActive(false);
        settingsPanel.SetActive(true);
        Select(settingsBack);
    }

    public void Back()
    {
        if (garagePanel.activeSelf) ShowCar(GarageChoice.Selected);
        garagePanel.SetActive(false);
        settingsPanel.SetActive(false);
        navigation.SetActive(true);
        if (displayCar != null) displayCar.rotation = originalCarRotation;
        PlayerPrefs.Save();
        Select(playButton);
    }

    public void RotateCarLeft()
    {
        if (displayCar != null) displayCar.Rotate(Vector3.up, -30f, Space.World);
    }

    public void RotateCarRight()
    {
        if (displayCar != null) displayCar.Rotate(Vector3.up, 30f, Space.World);
    }

    public void Quit()
    {
        PlayerPrefs.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void SetVolume(float value)
    {
        MenuSettings.SetVolume(value);
        RefreshVolumeLabel();
    }

    private void RefreshVolumeLabel() => volumeValue.text = MenuSettings.Percent(volume.value);
    private void SetFullscreen(bool value) => MenuSettings.SetFullscreen(value);

    private static void Select(Selectable selectable)
    {
        if (EventSystem.current != null && selectable != null)
            EventSystem.current.SetSelectedGameObject(selectable.gameObject);
    }

    private void OnDestroy()
    {
        if (volume != null) volume.onValueChanged.RemoveListener(SetVolume);
        if (fullscreen != null) fullscreen.onValueChanged.RemoveListener(SetFullscreen);
    }
}
