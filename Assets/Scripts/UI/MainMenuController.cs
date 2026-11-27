using System.Collections;
using System.Collections.Generic;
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
    public Slider garageSlider;
    public Button garagePrevious;
    public Button garageNext;
    public Button garageUse;
    public GarageCarThumbnail garageThumbnail;
    public GaragePanelGraphic[] garageDots;
    public GameObject customizePanel;
    public Button garageCustomize, customizeBack, customizeApply, customizePrevious, customizeNext;
    public Text customizeCarName, customizeHeading, customizeOption;
    public Button[] customizeCategories, liveryOptions;
    public GaragePanelGraphic[] liveryDots;
    public Transform showcaseRider;
    private GarageCar preview;
    private readonly List<GarageCar> garageCars = new();
    private static readonly string[] Categories = { "LIVERY", "EXHAUST", "HOOD", "FENDERS", "SPOILERS" };
    private int category, draftLivery;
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
        foreach (GarageCar car in System.Enum.GetValues(typeof(GarageCar)))
            if (ShowcaseFor(car)) garageCars.Add(car);
        if (garageSlider)
        {
            garageSlider.maxValue = Mathf.Max(0, garageCars.Count - 1);
            garageSlider.interactable = garageCars.Count > 1;
        }
        if (garagePrevious) garagePrevious.interactable = garageCars.Count > 1;
        if (garageNext) garageNext.interactable = garageCars.Count > 1;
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
        if (back && (garagePanel.activeSelf || settingsPanel.activeSelf || (customizePanel && customizePanel.activeSelf)))
        {
            Back();
            return;
        }
        bool customizing = customizePanel && customizePanel.activeSelf;
        if (garagePanel.activeSelf || customizing)
        {
            var keyboard = Keyboard.current;
            var pad = Gamepad.current;
            bool left = (keyboard != null && keyboard.leftArrowKey.wasPressedThisFrame) ||
                        (pad != null && pad.dpad.left.wasPressedThisFrame);
            bool right = (keyboard != null && keyboard.rightArrowKey.wasPressedThisFrame) ||
                         (pad != null && pad.dpad.right.wasPressedThisFrame);
            if (left != right)
            {
                int direction = left ? -1 : 1;
                if (customizing && category == 0) StepLivery(direction);
                else if (!customizing) CycleCar(direction);
            }
        }
        // Make keyboard/controller navigation available without imposing a hover state at startup.
        bool navigate = (Keyboard.current != null && (Keyboard.current.upArrowKey.wasPressedThisFrame ||
                         Keyboard.current.downArrowKey.wasPressedThisFrame || Keyboard.current.tabKey.wasPressedThisFrame)) ||
                        (Gamepad.current != null && (Gamepad.current.dpad.ReadValue().sqrMagnitude > 0.1f ||
                         Gamepad.current.leftStick.ReadValue().sqrMagnitude > 0.3f));
        if (navigate && EventSystem.current != null && EventSystem.current.currentSelectedGameObject == null)
            Select(customizing ? customizeApply : garagePanel.activeSelf ? garageUse : settingsPanel.activeSelf ? settingsBack : playButton);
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

    private Transform ShowcaseFor(GarageCar car) => car switch
    {
        GarageCar.RedCoupe => redShowcase,
        GarageCar.Tofu86 => tofuShowcase,
        GarageCar.BmwM3 => bmwShowcase,
        GarageCar.Roadster => roadsterShowcase,
        _ => null
    };

    private void ShowCar(GarageCar car)
    {
        EndSettle();
        if (garageCars.Count == 0) return;
        int index = Mathf.Max(0, garageCars.IndexOf(car));
        preview = garageCars[index];
        displayCar = ShowcaseFor(preview);
        foreach (var option in garageCars)
        {
            var showcase = ShowcaseFor(option);
            showcase.gameObject.SetActive(showcase == displayCar);
        }
        displayCar.rotation = originalCarRotation;
        garageName.text = preview switch
        {
            GarageCar.Tofu86 => "TOFU86",
            GarageCar.BmwM3 => "BMW M3",
            GarageCar.Roadster => "ROADSTER",
            _ => "RED COUPE"
        };
        garageInfo.text = $"{index + 1:00} / {garageCars.Count:00}     /     RWD     /     " +
            (preview == GarageChoice.Selected ? "EQUIPPED" : "AVAILABLE");
        if (garageSlider) garageSlider.SetValueWithoutNotify(index);
        int style = GarageLivery.Get(preview);
        GarageLivery.Apply(displayCar, preview, style);
        if (garageThumbnail) garageThumbnail.Show(displayCar, preview, style);
        SetDots(garageDots, index, garageCars.Count);
    }

    private static void SetDots(GaragePanelGraphic[] dots, int index, int total)
    {
        if (dots == null) return;
        int active = total <= dots.Length ? index : Mathf.RoundToInt(index * (dots.Length - 1f) / (total - 1f));
        for (int i = 0; i < dots.Length; i++)
        {
            dots[i].gameObject.SetActive(i < Mathf.Min(total, dots.Length));
            dots[i].color = i == active ? RallyMenuTheme.Accent : new Color32(194, 201, 199, 255);
            dots[i].rectTransform.localScale = Vector3.one * (i == active ? 1.18f : 1f);
        }
    }

    public void OpenCustomize()
    {
        if (!customizePanel || !garagePanel.activeSelf || !displayCar) return;
        draftLivery = GarageLivery.Get(preview);
        customizeCarName.text = garageName.text;
        garagePanel.SetActive(false);
        customizePanel.SetActive(true);
        ChooseCategory(0);
        Select(customizeCategories[0]);
    }

    public void ChooseCategory(int index)
    {
        category = Mathf.Clamp(index, 0, Categories.Length - 1);
        customizeHeading.text = Categories[category];
        for (int i = 0; i < customizeCategories.Length; i++)
        {
            var button = customizeCategories[i];
            if (button.targetGraphic is MenuCardGraphic card)
            {
                card.primary = i == category;
                card.SetVerticesDirty();
            }
            button.GetComponentInChildren<Text>().color = i == category ? Color.white : RallyMenuTheme.Ink;
            button.GetComponentInChildren<MenuIconGraphic>().color = i == category ? Color.white : RallyMenuTheme.Ink;
        }
        RefreshLiveries();
    }

    public void ChooseLivery(int index)
    {
        if (category != 0) return;
        draftLivery = Mathf.Clamp(index, 0, GarageLivery.Options(preview).Length - 1);
        GarageLivery.Apply(displayCar, preview, draftLivery);
        RefreshLiveries();
    }

    public void PreviousLivery() => StepLivery(-1);
    public void NextLivery() => StepLivery(1);
    private void StepLivery(int direction)
    {
        int count = GarageLivery.Options(preview).Length;
        ChooseLivery((draftLivery + direction + count) % count);
    }

    private void RefreshLiveries()
    {
        bool livery = category == 0;
        var styles = GarageLivery.Options(preview);
        customizePrevious.gameObject.SetActive(livery);
        customizeNext.gameObject.SetActive(livery);
        for (int i = 0; i < liveryOptions.Length; i++)
        {
            var option = liveryOptions[i];
            option.gameObject.SetActive(livery && i < styles.Length);
            if (!option.gameObject.activeSelf) continue;
            var rect = (RectTransform)option.transform;
            rect.anchoredPosition = new Vector2(417 + (liveryOptions.Length - styles.Length) * 44.5f + 89 * i,
                rect.anchoredPosition.y);
            option.targetGraphic.color = i == draftLivery ? Color.white : new Color32(96, 105, 110, 255);
            ((GaragePanelGraphic)option.targetGraphic).SetLiverySwatch(preview, i);
        }
        SetDots(liveryDots, draftLivery, livery ? styles.Length : 0);
        for (int i = 0; i < liveryDots.Length; i++)
        {
            var rect = liveryDots[i].rectTransform;
            rect.anchoredPosition = new Vector2(507 + (liveryDots.Length - styles.Length) * 12.5f + 25 * i,
                rect.anchoredPosition.y);
        }
        customizeOption.text = livery ? styles[draftLivery] : "FACTORY FITTED\nNO ALTERNATE PARTS";
        customizeOption.rectTransform.anchoredPosition = new Vector2(390, livery ? -658 : -526);
    }

    public void ApplyCustomize()
    {
        if (!customizePanel || !customizePanel.activeSelf) return;
        GarageLivery.Save(preview, draftLivery);
        CloseCustomize();
    }

    public void CloseCustomize()
    {
        if (!customizePanel || !customizePanel.activeSelf) return;
        customizePanel.SetActive(false);
        garagePanel.SetActive(true);
        ShowCar(preview);
        Select(garageCustomize);
    }

    public void PreviewGarageIndex(float index)
    {
        if (garageCars.Count == 0) return;
        PreviewGarageCar(garageCars[Mathf.Clamp(Mathf.RoundToInt(index), 0, garageCars.Count - 1)]);
    }

    public void PreviousCar() => CycleCar(-1);
    public void CycleCar() => CycleCar(1);
    private void CycleCar(int direction)
    {
        int count = garageCars.Count;
        if (count <= 1) return;
        int index = garageCars.IndexOf(preview);
        PreviewGarageCar(garageCars[(index + direction + count) % count]);
    }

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
        if (customizePanel && customizePanel.activeSelf)
        {
            CloseCustomize();
            return;
        }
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
