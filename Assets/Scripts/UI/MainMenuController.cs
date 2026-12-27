using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

public sealed partial class MainMenuController : MonoBehaviour
{
    [Header("Navigation")]
    public GameObject navigation;
    public GameObject garagePanel;
    public GameObject settingsPanel;
    public Button playButton;
    public Button garageBack;
    public Button settingsBack;
    public TMP_Text status;
    [SerializeField] private string raceScene = "Alpine Endless";
    public Texture2D loadingArtwork;

    [Header("Game modes")]
    public GameObject gameModePanel;
    public Button alpineButton;
    public Button tougeButton;
    public Button trainingButton;
    public Button gameModeBack;
    public TMP_Text gameModeStatus;

    [Header("Showcase (scene instance only)")]
    public Transform displayCar;
    public Transform redShowcase;
    public Transform tofuShowcase;
    public Transform bmwShowcase;
    public Transform roadsterShowcase;
    public Transform lancerShowcase;
    public Transform skylineShowcase;
    public Transform sycloneShowcase;
    public Transform peugeotShowcase;
    public Transform wranglerShowcase;
    public Transform porsche911Showcase;
    public Transform dodgeViperShowcase;
    public TMP_Text garageName;
    public TMP_Text garageInfo;
    public Slider garageSlider;
    public Button garagePrevious;
    public Button garageNext;
    public Button garageUse;
    public GameObject customizePanel;
    public Button garageCustomize, customizeBack, customizeApply, customizePrevious, customizeNext;
    public TMP_Text customizeCarName, customizeHeading, customizeOption;
    public Button[] customizeCategories, liveryOptions;
    public CanvasGroup[] customizeSubmenuGroups;
    public Transform showcaseRider;
    private GarageCar preview;
    private readonly List<GarageCar> garageCars = new();
    private static readonly string[] Categories = { "LIVERY", "WHEELS", "BODY KIT", "UNDERGLOW", "TUNES" };
    public const int BodyKitCategory = 2;
    public const int WheelsCategory = 1;
    public const int UnderglowCategory = 3;
    public const int TunesCategory = 4;
    private int draftTune;
    private GameObject tuneOptionsRoot;
    private Button[] tuneOptions = System.Array.Empty<Button>();
    private int draftUnderglow;
    private GameObject underglowOptionsRoot;
    private Button[] underglowOptions = System.Array.Empty<Button>();
    private int draftWheels;
    private GameObject wheelOptionsRoot;
    private Button[] wheelOptions = System.Array.Empty<Button>();
    private ScrollRect wheelScroll;
    private Selectable wheelScrollSelection;
    private int draftBodyKit;
    private GameObject bodyKitOptionsRoot;
    private Button[] bodyKitOptions = System.Array.Empty<Button>();
    private RectTransform bodyKitOptionWell;
    private Vector2 liveryOptionWellSize, liveryOptionLabelSize;
    private int category = -1, draftLivery;
    private bool HasCategory => category >= 0 && category < Categories.Length;
    public Camera menuCamera;
    public Vector3 showcaseCenter;
    public float showcaseDistance = 5f;
    public float showcaseHeight = 0.8f;
    public float showcaseYaw = 16f;
    [Range(30f, 80f)] public float showcaseFieldOfView = 55f;
    [Range(0f, 0.3f)] public float showcaseHorizontalOffset = 0.11f;
    [SerializeField, Range(0f, 1f)] private float showcaseSway = 0f;

    [Header("Settings")]
    public Slider volume;
    public Toggle fullscreen;
    public TMP_Text volumeValue;
    private Quaternion originalCarRotation;
    private Vector3 showcaseRestPosition;
    private Quaternion showcaseRestRotation;
    private float previousAspect = -1f;
    private bool loading;
    private Vector2 lastAnalogAxis;
    private float nextAnalogMove;
    private Selectable navigationReturn;
    private Selectable garageReturn;
    private ScrollRect categoryScroll;
    private int previewCategory = -1, lastCategory;
    private float appliedUntil;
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
        // A scene sun parented to the coupe must survive garage model switches.
        var sun = RenderSettings.sun;
        if (sun && redShowcase && sun.transform.IsChildOf(redShowcase))
            sun.transform.SetParent(null, true);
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
        RestyleSettings();
        EnsureUpgradeUI();
        BuildCourseChoices();
        MenuTextLayout.ApplyMenu(this);
        volume.SetValueWithoutNotify(MenuSettings.Volume);
        fullscreen.SetIsOnWithoutNotify(MenuSettings.Fullscreen);
        RefreshVolumeLabel();
        volume.onValueChanged.AddListener(SetVolume);
        fullscreen.onValueChanged.AddListener(SetFullscreen);
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        if (navigation)
            foreach (var motion in navigation.GetComponentsInChildren<MenuButtonMotion>(true))
                motion.immediateFocus = true;
        MenuPanelMotion.Attach(navigation, true);
        MenuPanelMotion.Attach(gameModePanel);
        MenuPanelMotion.Attach(garagePanel);
        MenuPanelMotion.Attach(customizePanel);
        MenuPanelMotion.Attach(upgradePanel);
        MenuPanelMotion.Attach(settingsPanel);
        UseRedMenuHover(gameModePanel, true);
        UseRedMenuHover(garagePanel);
        UseRedMenuHover(upgradePanel);
        MenuValueMotion.Attach(garageName);
        MenuValueMotion.Attach(garageInfo);
        MenuValueMotion.Attach(customizeHeading);
        MenuValueMotion.Attach(customizeOption);
        MenuValueMotion.Attach(upgradeDescription);
        MenuValueMotion.Attach(volumeValue);
        // Hover Play as soon as the menu appears, including when it reloads
        // from a drive, so the first confirm press opens the game modes.
        Select(playButton);
        FrameShowcase();
        if (showcaseRider && menuCamera && status)
            riderReaction = RacerReactionBubble.Create(showcaseRider, menuCamera, status);
    }

    private void LateUpdate() => riderReaction?.Refresh(!loading);

    private static void UseRedMenuHover(GameObject panel, bool singleSelection = false)
    {
        if (!panel) return;
        foreach (var motion in panel.GetComponentsInChildren<MenuButtonMotion>(true))
        {
            motion.UseRedHover();
            motion.selectOnHover = singleSelection;
            // Mode choices are not permanently equipped/primary actions.
            // Also repair scenes authored with an always-red Alpine button.
            if (singleSelection && motion.TryGetComponent<MenuCardGraphic>(out var card))
            {
                card.primary = false;
                card.SetVerticesDirty();
            }
        }
    }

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
        KeepCategoryInView();
        KeepWheelSelectionInView();
        UpdateUpgradeView();
        if (appliedUntil > 0f && Time.unscaledTime >= appliedUntil)
        {
            appliedUntil = 0f;
            if (customizePanel && customizePanel.activeSelf) RefreshLiveries();
        }
        var keyboard = Keyboard.current;
        var gamepad = Gamepad.current;
        bool back = (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ||
                    (gamepad != null && gamepad.buttonEast.wasPressedThisFrame);
        if (back)
        {
            if (upgradePanel && upgradePanel.activeSelf && ReturnToUpgradeCategories()) return;
            if (customizePanel && customizePanel.activeSelf && ReturnToCategories()) return;
            if (garagePanel.activeSelf || settingsPanel.activeSelf || customizePanel.activeSelf ||
                (gameModePanel && gameModePanel.activeSelf) || (upgradePanel && upgradePanel.activeSelf))
            {
                Back();
                return;
            }
        }
        if (keyboard != null && keyboard.tabKey.wasPressedThisFrame)
        {
            CycleFocus(keyboard.shiftKey.isPressed ? -1 : 1);
            return;
        }
        bool submit = (keyboard != null && (keyboard.enterKey.wasPressedThisFrame ||
                       keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)) ||
                      (gamepad != null && gamepad.buttonSouth.wasPressedThisFrame);
        if (submit && CurrentSelection() == null)
        {
            Selectable target = DefaultSelection();
            Select(target);
            if (target && EventSystem.current)
                ExecuteEvents.Execute(target.gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
            return;
        }
        Vector2 axis = ReadNavigationAxis();
        if (axis.sqrMagnitude < .01f) return;
        if (Mathf.Abs(axis.x) > Mathf.Abs(axis.y))
        {
            // Horizontal input belongs to the focused value: the car carousel,
            // livery choice, or a settings slider/toggle.
            NavigateHorizontal(axis.x > 0f);
            return;
        }
        MoveSelection(axis.y > 0f);
    }

    private Vector2 ReadNavigationAxis()
    {
        var keyboard = Keyboard.current;
        float x = 0f, y = 0f;
        if (keyboard != null)
        {
            if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame) x -= 1f;
            if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame) x += 1f;
            if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame) y -= 1f;
            if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame) y += 1f;
        }
        if (x != 0f || y != 0f) return new Vector2(x, y).normalized;

        var gamepad = Gamepad.current;
        if (gamepad == null) return Vector2.zero;
        Vector2 analog = gamepad.leftStick.ReadValue();
        Vector2 dpad = gamepad.dpad.ReadValue();
        if (dpad.sqrMagnitude > analog.sqrMagnitude) analog = dpad;
        if (analog.magnitude < .42f)
        {
            lastAnalogAxis = Vector2.zero;
            return Vector2.zero;
        }
        Vector2 direction = analog.normalized;
        bool turned = lastAnalogAxis.sqrMagnitude < .01f || Vector2.Dot(direction, lastAnalogAxis) < .72f;
        if (!turned && Time.unscaledTime < nextAnalogMove) return Vector2.zero;
        lastAnalogAxis = direction;
        nextAnalogMove = Time.unscaledTime + (turned ? .22f : .13f);
        return direction;
    }

    public void NavigateHorizontal(bool right)
    {
        if (upgradePanel && upgradePanel.activeSelf)
        {
            StepEngine(right ? 1 : -1);
            return;
        }
        if (CurrentSelection() == null)
        {
            Select(DefaultSelection());
            return;
        }
        if (garagePanel.activeSelf)
        {
            CycleCar(right ? 1 : -1);
            return;
        }
        if (customizePanel && customizePanel.activeSelf && category == 0)
        {
            SelectLivery(draftLivery + (right ? 1 : -1));
            return;
        }
        if (customizePanel && customizePanel.activeSelf && category == UnderglowCategory)
        {
            SelectUnderglow(draftUnderglow + (right ? 1 : -1));
            return;
        }
        if (customizePanel && customizePanel.activeSelf && category == BodyKitCategory)
        {
            SelectBodyKit(draftBodyKit + (right ? 1 : -1));
            return;
        }
        if (customizePanel && customizePanel.activeSelf && category == WheelsCategory)
        {
            SelectWheels(draftWheels + (right ? 1 : -1));
            return;
        }
        if (customizePanel && customizePanel.activeSelf && category == TunesCategory)
        {
            SelectTune(draftTune + (right ? 1 : -1));
            return;
        }
        if (!settingsPanel.activeSelf) return;
        Selectable current = CurrentSelection();
        if (current == volume)
            volume.value = Mathf.Clamp01(volume.value + (right ? .05f : -.05f));
        else if (current == fullscreen)
            fullscreen.isOn = !fullscreen.isOn;
    }

    public void MoveSelection(bool up)
    {
        Selectable current = CurrentSelection();
        if (!current)
        {
            Select(DefaultSelection());
            return;
        }
        Navigation nav = current.navigation;
        Selectable next = Resolve(up ? nav.selectOnUp : nav.selectOnDown, !up, 0);
        next = SubmenuOptionTarget(current, next, !up);
        if (!next) return;
        Select(next);
        PreviewFromSelection(next);
        PreviewFocusedLivery(next);
    }

    public void CycleFocus(int direction)
    {
        Selectable current = CurrentSelection();
        if (!current)
        {
            Select(DefaultSelection());
            return;
        }
        bool down = direction >= 0;
        Navigation nav = current.navigation;
        Selectable next = Resolve(down ? nav.selectOnDown : nav.selectOnUp, down, 0);
        next = SubmenuOptionTarget(current, next, down);
        if (!next) return;
        Select(next);
        PreviewFromSelection(next);
        PreviewFocusedLivery(next);
    }

    private static Selectable Resolve(Selectable target, bool down, int depth)
    {
        if (!target || depth > 16) return null;
        if (target.gameObject.activeInHierarchy && target.enabled && target.interactable) return target;
        Navigation nav = target.navigation;
        Selectable skip = down ? nav.selectOnDown : nav.selectOnUp;
        return skip == target ? null : Resolve(skip, down, depth + 1);
    }

    private Selectable SubmenuOptionTarget(Selectable current, Selectable next, bool down)
    {
        if (!customizePanel || !customizePanel.activeSelf || !HasCategory) return next;
        var options = ActiveSubmenuOptions();
        if (options.Count == 0)
            return IsCustomizeFooter(current) ? null : next;
        if (category == WheelsCategory || category == BodyKitCategory || category == TunesCategory)
        {
            int index = options.IndexOf(current);
            // Once entered, arrows and Tab stay in this list. Back/Cancel
            // explicitly returns to category navigation; mouse clicks still work.
            return index < 0 ? FirstSubmenuSelection() :
                options[(index + (down ? 1 : options.Count - 1)) % options.Count];
        }
        if (IsSubmenuOption(current, options))
            return NearestVerticalOption(current, options, down);
        if (IsCustomizeFooter(current))
            return down ? options[0] : options[options.Count - 1];
        return next;
    }

    private static Selectable NearestVerticalOption(Selectable current, List<Selectable> options, bool down)
    {
        var currentRect = current ? current.transform as RectTransform : null;
        if (!currentRect) return null;
        float currentX = currentRect.anchoredPosition.x;
        float currentY = currentRect.anchoredPosition.y;
        Selectable best = null;
        float bestScore = float.MaxValue;
        foreach (Selectable option in options)
        {
            if (!option || option == current) continue;
            var rect = option.transform as RectTransform;
            if (!rect) continue;
            float deltaY = rect.anchoredPosition.y - currentY;
            if (down ? deltaY >= -1f : deltaY <= 1f) continue;
            float score = Mathf.Abs(rect.anchoredPosition.x - currentX) + Mathf.Abs(deltaY) * .001f;
            if (score < bestScore)
            {
                bestScore = score;
                best = option;
            }
        }
        return best;
    }

    private List<Selectable> ActiveSubmenuOptions()
    {
        var options = new List<Selectable>();
        if (category == TunesCategory)
        {
            foreach (var option in tuneOptions)
                if (option && option.gameObject.activeInHierarchy && option.enabled && option.interactable)
                    options.Add(option);
            return options;
        }
        if (category == WheelsCategory)
        {
            foreach (var option in wheelOptions)
                if (option && option.gameObject.activeInHierarchy && option.enabled && option.interactable)
                    options.Add(option);
            return options;
        }
        if (category == BodyKitCategory)
        {
            foreach (var option in bodyKitOptions)
                if (option && option.gameObject.activeInHierarchy && option.enabled && option.interactable)
                    options.Add(option);
            return options;
        }
        if (category != 0 && category != UnderglowCategory) return options;
        foreach (Button swatch in category == UnderglowCategory ? underglowOptions : liveryOptions)
            if (swatch && swatch.gameObject.activeInHierarchy && swatch.enabled && swatch.interactable)
                options.Add(swatch);
        return options;
    }

    private static bool IsSubmenuOption(Selectable target, List<Selectable> options) => options.Contains(target);

    private bool IsCustomizeFooter(Selectable target) =>
        target && (target == customizeApply || target == customizeBack);

    private void PreviewFocusedLivery(Selectable target)
    {
        if (upgradePanel && upgradePanel.activeSelf && engineCategoryOpen && target)
        {
            for (int i = 0; i < engineOptions.Length; i++)
                if (engineOptions[i] == target) { PreviewEngine(i); return; }
        }
        if (customizePanel && customizePanel.activeSelf && category == TunesCategory && target)
        {
            for (int i = 0; i < tuneOptions.Length; i++)
                if (tuneOptions[i] == target) { PreviewTune(i); return; }
        }
        if (customizePanel && customizePanel.activeSelf && category == UnderglowCategory && target)
        {
            for (int i = 0; i < underglowOptions.Length; i++)
                if (underglowOptions[i] == target) { PreviewUnderglow(i); return; }
        }
        if (customizePanel && customizePanel.activeSelf && category == WheelsCategory && target)
        {
            for (int i = 0; i < wheelOptions.Length; i++)
                if (wheelOptions[i] == target) { PreviewWheels(i); return; }
        }
        if (customizePanel && customizePanel.activeSelf && category == BodyKitCategory && target)
        {
            for (int i = 0; i < bodyKitOptions.Length; i++)
                if (bodyKitOptions[i] == target) { PreviewBodyKit(i); return; }
        }
        if (!customizePanel || !customizePanel.activeSelf || category != 0 || !target) return;
        for (int i = 0; i < liveryOptions.Length; i++)
            if (liveryOptions[i] && liveryOptions[i] == target)
            {
                PreviewLivery(i);
                return;
            }
    }

    private static Selectable CurrentSelection()
    {
        if (!EventSystem.current) return null;
        GameObject selected = EventSystem.current.currentSelectedGameObject;
        return selected ? selected.GetComponent<Selectable>() : null;
    }

    private Selectable DefaultSelection()
    {
        if (upgradePanel && upgradePanel.activeSelf)
            return engineCategoryOpen ? engineOptions[draftEngine] : upgradeEngine;
        if (customizePanel && customizePanel.activeSelf)
        {
            if (HasCategory) return FirstSubmenuSelection();
            return customizeCategories != null && customizeCategories.Length > 0
                ? customizeCategories[0] : customizeBack;
        }
        if (garagePanel.activeSelf) return garageUse;
        if (settingsPanel.activeSelf) return volume;
        if (gameModePanel && gameModePanel.activeSelf) return alpineButton;
        return playButton;
    }

    private bool IsLiveryControl(GameObject target)
    {
        if (!target) return false;
        if (customizePrevious && target == customizePrevious.gameObject) return true;
        if (customizeNext && target == customizeNext.gameObject) return true;
        foreach (Button option in liveryOptions)
            if (option && target == option.gameObject) return true;
        return false;
    }

    public void FrameShowcase()
    {
        if (menuCamera == null) return;
        const float designAspect = 1672f / 941f;
        if (engineCategoryOpen && engineShowcase && engineShowcase.IsOpen)
        {
            menuCamera.fieldOfView = showcaseFieldOfView;
            Vector3 focus = engineShowcase.FocusPoint;
            float engineDistance = engineShowcase.ViewDistance * Mathf.Max(1f, designAspect / menuCamera.aspect);
            showcaseRestRotation = Quaternion.LookRotation(-engineShowcase.ViewDirection);
            float engineWidth = 2 * engineDistance * Mathf.Tan(menuCamera.fieldOfView * .5f * Mathf.Deg2Rad) * menuCamera.aspect;
            showcaseRestPosition = focus + engineShowcase.ViewDirection * engineDistance -
                showcaseRestRotation * Vector3.right * (engineWidth * .22f);
            menuCamera.transform.SetPositionAndRotation(showcaseRestPosition, showcaseRestRotation);
            previousAspect = menuCamera.aspect;
            return;
        }
        float angle = showcaseYaw * Mathf.Deg2Rad;
        Vector3 outward = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
        showcaseRestRotation = Quaternion.LookRotation(-outward) * Quaternion.Euler(-2.2f, 0f, 0f);
        // Match CanvasScaler.Expand without dollying the camera away from the
        // parking bay: reveal more sky and road on narrow displays, sides on wide ones.
        float tangent = Mathf.Tan(showcaseFieldOfView * .5f * Mathf.Deg2Rad);
        menuCamera.fieldOfView = 2f * Mathf.Atan(tangent * Mathf.Max(1f, designAspect / menuCamera.aspect)) * Mathf.Rad2Deg;
        float width = 2f * showcaseDistance * tangent * designAspect;
        showcaseRestPosition = showcaseCenter + outward * showcaseDistance +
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
        if (loading || !gameModePanel) return;
        Selectable remembered = RememberSelection(navigation);
        if (remembered) navigationReturn = remembered;
        navigation.SetActive(false);
        gameModePanel.SetActive(true);
        if (gameModeStatus) gameModeStatus.text = "";
        Select(alpineButton);
    }

    public void PlayAlpineEndless() => LoadTrack(raceScene);
    public void PlayTougeDownhill() => LoadTrack("Touge Downhill");
    public void PlayTrainingTrack() => LoadTrack("Track");

    private void BuildCourseChoices()
    {
        if (!alpineButton || !tougeButton || !trainingButton || !gameModeBack) return;
        Button Course(string title, string scene)
        {
            var button = Instantiate(tougeButton, tougeButton.transform.parent);
            button.name = title;
            button.transform.SetSiblingIndex(trainingButton.transform.GetSiblingIndex());
            button.GetComponentInChildren<TMP_Text>(true).text = title.ToUpperInvariant();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() => LoadTrack(scene));
            return button;
        }
        var rows = new[] { alpineButton, tougeButton, Course("Sakura Pass", "Sakura Pass"),
            Course("Drag Race", "DragRace"), trainingButton, gameModeBack };
        var first = ((RectTransform)alpineButton.transform).anchoredPosition;
        for (int i = 0; i < rows.Length; i++)
        {
            var rect = (RectTransform)rows[i].transform;
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, 58);
            var position = new Vector2(rect.anchoredPosition.x, first.y + 10 - 70 * i - (i == rows.Length - 1 ? 8 : 0));
            if (rows[i].TryGetComponent<MenuButtonMotion>(out var motion)) motion.SetRestPosition(position);
            else rect.anchoredPosition = position;
            var nav = rows[i].navigation;
            nav.mode = Navigation.Mode.Explicit;
            if (i > 0) nav.selectOnUp = rows[i - 1];
            if (i + 1 < rows.Length) nav.selectOnDown = rows[i + 1];
            rows[i].navigation = nav;
        }
    }

    private void LoadTrack(string scene)
    {
        // Only a visible mode choice may start a drive.
        if (!gameModePanel || !gameModePanel.activeSelf) return;
        if (loading) return;
        if (!Application.CanStreamedLevelBeLoaded(scene))
        {
            if (gameModeStatus) gameModeStatus.text = "TRACK IS NOT IN THE BUILD SCENE LIST";
            return;
        }
        loading = true;
        var screen = new TrackLoadingScreen(transform, status.font ? status.font.sourceFontFile : null, loadingArtwork);
        navigation.SetActive(false);
        gameModePanel.SetActive(false);
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
        PlayerPrefs.Save();
        screen.LoadScene(scene);
    }

    private static Selectable RememberSelection(GameObject panel)
    {
        Selectable current = CurrentSelection();
        return current && current.gameObject.activeInHierarchy && current.transform.IsChildOf(panel.transform)
            ? current : null;
    }

    private static Selectable ReturnTarget(Selectable remembered, Selectable fallback)
    {
        return remembered && remembered.gameObject.activeInHierarchy && remembered.enabled && remembered.interactable
            ? remembered : fallback;
    }

    public void OpenGarage()
    {
        Selectable remembered = RememberSelection(navigation);
        if (remembered) navigationReturn = remembered;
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
        GarageCar.LancerEvo => lancerShowcase,
        GarageCar.Skyline => skylineShowcase,
        GarageCar.Syclone => sycloneShowcase,
        GarageCar.Peugeot => peugeotShowcase,
        GarageCar.Wrangler => wranglerShowcase,
        GarageCar.Porsche911 => porsche911Showcase,
        GarageCar.DodgeViper => dodgeViperShowcase,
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
            GarageCar.LancerEvo => "LANCER EVO",
            GarageCar.Skyline => "SKYLINE",
            GarageCar.Syclone => "SYCLONE",
            GarageCar.Peugeot => "PEUGEOT",
            GarageCar.Wrangler => "WRANGLER",
            GarageCar.Porsche911 => "PORSCHE 911",
            GarageCar.DodgeViper => "DODGE VIPER",
            _ => "RED COUPE"
        };
        garageInfo.text = $"{index + 1:00} / {garageCars.Count:00}     /     RWD     /     " +
            (preview == GarageChoice.Selected ? "EQUIPPED" : "AVAILABLE");
        if (garageSlider) garageSlider.SetValueWithoutNotify(index);
        GarageBodyKit.Apply(displayCar, preview, GarageBodyKit.Get(preview));
        GarageWheels.Apply(displayCar, GarageWheels.Get(preview));
        GarageTunes.Apply(displayCar, GarageTunes.Get(preview));
        int style = GarageLivery.Get(preview);
        GarageLivery.Apply(displayCar, preview, style);
        GarageUnderglow.Apply(displayCar, GarageUnderglow.Get(preview));
    }

    public void OpenCustomize()
    {
        if (!customizePanel || !garagePanel.activeSelf || !displayCar) return;
        EnsureCategoryButtons();
        EnsureBodyKitOptions();
        EnsureWheelOptions();
        EnsureUnderglowOptions();
        EnsureTuneOptions();
        draftLivery = GarageLivery.Get(preview);
        draftBodyKit = GarageBodyKit.Get(preview);
        draftWheels = GarageWheels.Get(preview);
        draftUnderglow = GarageUnderglow.Get(preview);
        draftTune = GarageTunes.Get(preview);
        customizeCarName.text = garageName.text;
        Selectable remembered = RememberSelection(garagePanel);
        if (remembered) garageReturn = remembered;
        garagePanel.SetActive(false);
        customizePanel.SetActive(true);
        lastCategory = 0;
        ClearCategory();
        Select(customizeCategories[0]);
    }

    private void ClearCategory()
    {
        category = -1;
        // Livery is the first category, so show its palette immediately. The
        // active category stays unset, keeping the submenu greyed and locked
        // until the player clicks Livery.
        previewCategory = 0;
        appliedUntil = 0f;
        RefreshCustomizeView();
    }

    private void EnsureCategoryButtons()
    {
        if (customizeCategories == null || customizeCategories.Length == 0) return;

        RectTransform firstRect = (RectTransform)customizeCategories[0].transform;
        RectTransform list = EnsureCategoryList(firstRect);

        bool categoriesMatch = customizeCategories.Length == Categories.Length;
        for (int i = 0; categoriesMatch && i < Categories.Length; i++)
            categoriesMatch = customizeCategories[i] && customizeCategories[i].name == Categories[i];
        if (!categoriesMatch)
        {
            // Older scenes still serialize the removed part categories and
            // their old click indices. Keep only the requested categories and
            // rebind them to the compact list without rebuilding the whole UI.
            var previous = customizeCategories;
            var retained = new List<Button>();
            Button template = previous[0];
            for (int i = 0; i < Categories.Length; i++)
            {
                Button button = System.Array.Find(previous, b => b && b.name == Categories[i]);
                if (!button) button = Instantiate(template.gameObject, template.transform.parent).GetComponent<Button>();
                button.name = Categories[i];
                button.onClick = new Button.ButtonClickedEvent();
                int index = i;
                button.onClick.AddListener(() => ChooseCategory(index));

                var label = button.GetComponentInChildren<TMP_Text>(true);
                if (label) label.text = Categories[i];

                var icon = button.GetComponentInChildren<MenuIconGraphic>(true);
                if (icon) icon.symbol = CategoryIcon(Categories[i]);

                retained.Add(button);
            }
            foreach (Button button in previous)
                if (button && !retained.Contains(button))
                {
                    button.gameObject.SetActive(false);
                    Destroy(button.gameObject);
                }
            customizeCategories = retained.ToArray();
        }

        // Preserve the original authored spacing (68px vertical step).
        for (int i = 0; i < customizeCategories.Length; i++)
        {
            var label = customizeCategories[i].GetComponentInChildren<TMP_Text>(true);
            if (label && i == UnderglowCategory) RallyMenuTheme.FitText(label, 28);
            var rect = (RectTransform)customizeCategories[i].transform;
            rect.SetParent(list, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(8 - 2f * i, -(6 + 68f * i));
            rect.sizeDelta = new Vector2(firstRect.sizeDelta.x - 4f * i, firstRect.sizeDelta.y);
        }
        list.sizeDelta = new Vector2(list.sizeDelta.x, 6 + 68f * customizeCategories.Length + 10);
        categoryScroll.StopMovement();
        categoryScroll.verticalNormalizedPosition = 1f;

        for (int i = 0; i < customizeCategories.Length; i++)
        {
            var nav = customizeCategories[i].navigation;
            nav.mode = Navigation.Mode.Explicit;
            nav.selectOnUp = customizeCategories[(i + customizeCategories.Length - 1) % customizeCategories.Length];
            nav.selectOnDown = i == customizeCategories.Length - 1
                ? (customizePrevious ? (Selectable)customizePrevious : customizeApply)
                : customizeCategories[i + 1];
            customizeCategories[i].navigation = nav;
        }
        foreach (Button option in new[] { customizePrevious, customizeNext })
        {
            if (!option) continue;
            var nav = option.navigation;
            nav.selectOnUp = customizeCategories[customizeCategories.Length - 1];
            option.navigation = nav;
        }
        foreach (Button option in liveryOptions)
        {
            if (!option) continue;
            var motion = option.GetComponent<MenuButtonMotion>();
            if (!motion) motion = option.gameObject.AddComponent<MenuButtonMotion>();
            motion.immediateFocus = true;
            var nav = option.navigation;
            nav.selectOnUp = customizeCategories[customizeCategories.Length - 1];
            option.navigation = nav;
        }
        if (customizeBack)
        {
            var nav = customizeBack.navigation;
            nav.selectOnDown = customizeCategories[0];
            customizeBack.navigation = nav;
        }
    }

    private void EnsureBodyKitOptions()
    {
        if (bodyKitOptionsRoot) return;
        bodyKitOptionWell = customizePanel.transform.Find("Option well") as RectTransform;
        if (bodyKitOptionWell) liveryOptionWellSize = bodyKitOptionWell.sizeDelta;
        liveryOptionLabelSize = customizeOption.rectTransform.sizeDelta;
        var root = SettingsAt((RectTransform)customizePanel.transform, "Body Kit Options", 0, 0, 1672, 941);
        bodyKitOptionsRoot = root.gameObject;
        var group = root.gameObject.AddComponent<CanvasGroup>();
        var groups = new List<CanvasGroup>(customizeSubmenuGroups ?? System.Array.Empty<CanvasGroup>());
        groups.Add(group);
        customizeSubmenuGroups = groups.ToArray();
        bodyKitOptions = new Button[GarageBodyKit.Count];
        for (int i = 0; i < bodyKitOptions.Length; i++)
        {
            int option = i;
            // Keep the category list's spacing and red-only focus treatment.
            var rect = SettingsAt(root, GarageBodyKit.Name(i), 425, 480 + 72 * i, 230, 44);
            var button = RallyMenuTheme.AddCardButton(rect, i == 0);
            ((MenuCardGraphic)button.targetGraphic).toonOutline = true;
            button.onClick.AddListener(() => ChooseBodyKit(option));
            var label = SettingsLabel(rect, "Label", GarageBodyKit.Name(i), 0, 0, 230, 44, 23,
                i == 0 ? Color.white : RallyMenuTheme.Ink, customizeOption.font);
            label.alignment = TextAlignmentOptions.Center;
            button.GetComponent<MenuButtonMotion>().UseRedHover();
            bodyKitOptions[i] = button;
        }
        for (int i = 0; i < bodyKitOptions.Length; i++)
            bodyKitOptions[i].navigation = new Navigation {
                mode = Navigation.Mode.Explicit,
                selectOnUp = bodyKitOptions[(i + bodyKitOptions.Length - 1) % bodyKitOptions.Length],
                selectOnDown = bodyKitOptions[(i + 1) % bodyKitOptions.Length]
            };
        bodyKitOptionsRoot.SetActive(false);
    }

    private void EnsureUnderglowOptions()
    {
        if (underglowOptionsRoot) return;
        var root = SettingsAt((RectTransform)customizePanel.transform, "Underglow Options", 0, 0, 1672, 941);
        underglowOptionsRoot = root.gameObject;
        var groups = new List<CanvasGroup>(customizeSubmenuGroups ?? System.Array.Empty<CanvasGroup>());
        groups.Add(root.gameObject.AddComponent<CanvasGroup>());
        customizeSubmenuGroups = groups.ToArray();
        underglowOptions = new Button[GarageUnderglow.Count];
        for (int i = 0; i < underglowOptions.Length; i++)
        {
            int option = i;
            var rect = SettingsAt(root, GarageUnderglow.Name(i), 425 + i % 5 * 49, 486 + i / 5 * 67, 44, 54);
            var swatch = rect.gameObject.AddComponent<GaragePanelGraphic>();
            swatch.profile = GaragePanelGraphic.Profile.Swatch;
            swatch.SetUnderglowSwatch(i);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = swatch;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => ChooseUnderglow(option));
            var motion = rect.gameObject.AddComponent<MenuButtonMotion>();
            motion.focusOutlineColor = Color.white;
            motion.immediateFocus = true;
            underglowOptions[i] = button;
        }
        for (int i = 0; i < underglowOptions.Length; i++)
            underglowOptions[i].navigation = new Navigation {
                mode = Navigation.Mode.Explicit,
                selectOnUp = i >= 5 ? underglowOptions[i - 5] : customizeCategories[UnderglowCategory],
                selectOnDown = i < 5 ? underglowOptions[i + 5] : customizeApply,
                selectOnLeft = underglowOptions[(i + GarageUnderglow.Count - 1) % GarageUnderglow.Count],
                selectOnRight = underglowOptions[(i + 1) % GarageUnderglow.Count]
            };
        underglowOptionsRoot.SetActive(false);
    }

    private void EnsureTuneOptions()
    {
        if (tuneOptionsRoot) return;
        var root = SettingsAt((RectTransform)customizePanel.transform, "Tune Options", 0, 0, 1672, 941);
        tuneOptionsRoot = root.gameObject;
        var groups = new List<CanvasGroup>(customizeSubmenuGroups ?? System.Array.Empty<CanvasGroup>());
        groups.Add(root.gameObject.AddComponent<CanvasGroup>());
        customizeSubmenuGroups = groups.ToArray();
        tuneOptions = new Button[GarageTunes.Count];
        for (int i = 0; i < tuneOptions.Length; i++)
        {
            int option = i;
            var rect = SettingsAt(root, GarageTunes.Name(i), 425, 480 + 72 * i, 230, 44);
            var button = RallyMenuTheme.AddCardButton(rect, i == 0);
            ((MenuCardGraphic)button.targetGraphic).toonOutline = true;
            button.onClick.AddListener(() => ChooseTune(option));
            var label = SettingsLabel(rect, "Label", GarageTunes.Name(i), 0, 0, 230, 44, 25,
                RallyMenuTheme.Ink, customizeOption.font);
            label.alignment = TextAlignmentOptions.Center;
            button.GetComponent<MenuButtonMotion>().UseRedHover();
            tuneOptions[i] = button;
        }
        for (int i = 0; i < tuneOptions.Length; i++)
            tuneOptions[i].navigation = new Navigation {
                mode = Navigation.Mode.Explicit,
                selectOnUp = tuneOptions[(i + tuneOptions.Length - 1) % tuneOptions.Length],
                selectOnDown = tuneOptions[(i + 1) % tuneOptions.Length],
                selectOnLeft = tuneOptions[(i + tuneOptions.Length - 1) % tuneOptions.Length],
                selectOnRight = tuneOptions[(i + 1) % tuneOptions.Length]
            };
        tuneOptionsRoot.SetActive(false);
    }

    private void EnsureWheelOptions()
    {
        if (wheelOptionsRoot) return;
        var root = SettingsAt((RectTransform)customizePanel.transform, "Wheel Options", 0, 0, 1672, 941);
        wheelOptionsRoot = root.gameObject;
        var groups = new List<CanvasGroup>(customizeSubmenuGroups ?? System.Array.Empty<CanvasGroup>());
        groups.Add(root.gameObject.AddComponent<CanvasGroup>());
        customizeSubmenuGroups = groups.ToArray();
        var viewport = SettingsAt(root, "Wheel List", 391, 470, 308, 224);
        var hitArea = viewport.gameObject.AddComponent<Image>();
        hitArea.color = Color.clear;
        viewport.gameObject.AddComponent<RectMask2D>();
        wheelScroll = viewport.gameObject.AddComponent<ScrollRect>();
        var content = SettingsAt(viewport, "Content", 0, 0, 308, 32 + (GarageWheels.Count - 1) * 54 + 42);
        wheelScroll.viewport = viewport;
        wheelScroll.content = content;
        wheelScroll.horizontal = false;
        wheelScroll.vertical = true;
        wheelScroll.movementType = ScrollRect.MovementType.Clamped;
        wheelScroll.scrollSensitivity = 34f;
        wheelScroll.inertia = true;
        // Inset from the well's sloped right edge, with a wider invisible
        // drag target around the slim rounded rail.
        var track = SettingsAt(root, "Wheel Scrollbar", 682, 488, 14, 192);
        track.gameObject.AddComponent<Image>().color = Color.clear;
        SettingsShape(track, "Rail", 4, 0, 6, 192, GaragePanelGraphic.Profile.ScrollRail, RallyMenuTheme.Control);
        var handle = SettingsAt(track, "Handle", 0, 0, 14, 70);
        SettingsStretch(handle, Vector2.zero, Vector2.zero);
        var handleGraphic = SettingsShape(handle, "Thumb", 0, 0, 0, 0,
            GaragePanelGraphic.Profile.ScrollRail, RallyMenuTheme.Accent);
        SettingsStretch(handleGraphic.rectTransform, new Vector2(4, 2), new Vector2(-4, -2));
        var scrollbar = track.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.handleRect = handle;
        scrollbar.targetGraphic = handleGraphic;
        scrollbar.transition = Selectable.Transition.None;
        scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
        wheelScroll.verticalScrollbar = scrollbar;
        wheelOptions = new Button[GarageWheels.Count];
        for (int i = 0; i < wheelOptions.Length; i++)
        {
            int option = i;
            var rect = SettingsAt(content, GarageWheels.Name(i), 16, 16 + i * 54, 254, 42);
            var button = RallyMenuTheme.AddCardButton(rect, i == 0);
            ((MenuCardGraphic)button.targetGraphic).toonOutline = true;
            button.onClick.AddListener(() => ChooseWheels(option));
            SettingsIcon(rect, WheelIcon(i), 16, 5, 32, RallyMenuTheme.Ink);
            var label = SettingsLabel(rect, "Label", GarageWheels.Label(i), 61, 0, 173, 42, 25,
                RallyMenuTheme.Ink, customizeOption.font);
            label.alignment = TextAlignmentOptions.Left;
            button.GetComponent<MenuButtonMotion>().UseRedHover();
            wheelOptions[i] = button;
        }
        for (int i = 0; i < wheelOptions.Length; i++)
            wheelOptions[i].navigation = new Navigation {
                mode = Navigation.Mode.Explicit,
                selectOnUp = wheelOptions[(i + wheelOptions.Length - 1) % wheelOptions.Length],
                selectOnDown = wheelOptions[(i + 1) % wheelOptions.Length],
                selectOnLeft = wheelOptions[(i + GarageWheels.Count - 1) % GarageWheels.Count],
                selectOnRight = wheelOptions[(i + 1) % GarageWheels.Count]
            };
        wheelScroll.verticalNormalizedPosition = 1;
        wheelOptionsRoot.SetActive(false);
    }

    private static MenuIconGraphic.Symbol WheelIcon(int option) => option switch
    {
        1 => MenuIconGraphic.Symbol.RimSix,
        2 => MenuIconGraphic.Symbol.RimDeep,
        3 => MenuIconGraphic.Symbol.RimMesh,
        4 => MenuIconGraphic.Symbol.RimForged,
        5 => MenuIconGraphic.Symbol.RimSplit,
        6 => MenuIconGraphic.Symbol.RimEight,
        7 => MenuIconGraphic.Symbol.RimDish,
        8 => MenuIconGraphic.Symbol.RimTurbine,
        9 => MenuIconGraphic.Symbol.RimRetro,
        10 => MenuIconGraphic.Symbol.RimCross,
        11 => MenuIconGraphic.Symbol.RimPetal,
        12 => MenuIconGraphic.Symbol.RimThreePiece,
        13 => MenuIconGraphic.Symbol.RimTriangle,
        14 => MenuIconGraphic.Symbol.RimStar,
        15 => MenuIconGraphic.Symbol.RimTwelve,
        16 => MenuIconGraphic.Symbol.RimDoubleThree,
        _ => MenuIconGraphic.Symbol.Wheel
    };

    private void KeepWheelSelectionInView()
    {
        var selected = CurrentSelection();
        if (wheelScrollSelection == selected) return;
        wheelScrollSelection = selected;
        RevealWheelOption(selected);
    }

    private void RevealWheelOption(Selectable target)
    {
        if (!wheelScroll || !wheelScroll.gameObject.activeInHierarchy || !target ||
            target.transform.parent != wheelScroll.content) return;
        Canvas.ForceUpdateCanvases();
        var rect = (RectTransform)target.transform;
        float range = Mathf.Max(0, wheelScroll.content.rect.height - wheelScroll.viewport.rect.height);
        float visibleTop = wheelScroll.content.anchoredPosition.y;
        // Leave room for the card's animated focus outline and shadow.
        float top = -rect.anchoredPosition.y - 16;
        float bottom = -rect.anchoredPosition.y + rect.rect.height + 16;
        float next = top < visibleTop ? top :
            bottom > visibleTop + wheelScroll.viewport.rect.height ? bottom - wheelScroll.viewport.rect.height : visibleTop;
        if (Mathf.Abs(next - visibleTop) < .1f) return;
        wheelScroll.StopMovement();
        wheelScroll.verticalNormalizedPosition = 1 - Mathf.Clamp(next, 0, range) / Mathf.Max(1, range);
    }

    private RectTransform EnsureCategoryList(RectTransform firstRect)
    {
        Transform parent = firstRect.parent;
        var existing = parent as RectTransform;
        if (existing && existing.parent && existing.parent.GetComponent<ScrollRect>())
        {
            categoryScroll = existing.parent.GetComponent<ScrollRect>();
            return existing;
        }

        var panel = parent as RectTransform;
        var viewport = new GameObject("Category List", typeof(RectTransform), typeof(RectMask2D), typeof(ScrollRect));
        viewport.layer = firstRect.gameObject.layer;
        var viewportRect = (RectTransform)viewport.transform;
        viewportRect.SetParent(panel, false);
        viewportRect.anchorMin = viewportRect.anchorMax = viewportRect.pivot = new Vector2(0, 1);
        // Cover the original category column area while keeping spacing intact.
        viewportRect.anchoredPosition = new Vector2(90, -386);
        viewportRect.sizeDelta = new Vector2(280, 330);

        var content = new GameObject("Content", typeof(RectTransform));
        content.layer = firstRect.gameObject.layer;
        var contentRect = (RectTransform)content.transform;
        contentRect.SetParent(viewportRect, false);
        contentRect.anchorMin = new Vector2(0, 1);
        contentRect.anchorMax = new Vector2(1, 1);
        contentRect.pivot = new Vector2(0, 1);
        contentRect.anchoredPosition = Vector2.zero;
        contentRect.sizeDelta = new Vector2(280, 420);

        var scroll = viewport.GetComponent<ScrollRect>();
        scroll.viewport = viewportRect;
        scroll.content = contentRect;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 28f;
        scroll.inertia = true;
        categoryScroll = scroll;

        return contentRect;
    }

    private void KeepCategoryInView()
    {
        if (!categoryScroll || !customizePanel || !customizePanel.activeSelf) return;
        Selectable selected = CurrentSelection();
        if (!selected || !categoryScroll.content) return;
        var rect = selected.transform as RectTransform;
        if (!rect || !rect.IsChildOf(categoryScroll.content)) return;

        Canvas.ForceUpdateCanvases();
        float range = Mathf.Max(0f, categoryScroll.content.rect.height - categoryScroll.viewport.rect.height);
        float top = -rect.anchoredPosition.y;
        float bottom = top + rect.rect.height;
        float visibleTop = (1f - categoryScroll.verticalNormalizedPosition) * range;
        float visibleBottom = visibleTop + categoryScroll.viewport.rect.height;
        if (top < visibleTop)
            categoryScroll.verticalNormalizedPosition = Mathf.Clamp01(1f - top / Mathf.Max(1f, range));
        else if (bottom > visibleBottom)
            categoryScroll.verticalNormalizedPosition = Mathf.Clamp01(
                1f - (bottom - categoryScroll.viewport.rect.height) / Mathf.Max(1f, range));
    }

    private static MenuIconGraphic.Symbol CategoryIcon(string category) => category switch
    {
        "LIVERY" => MenuIconGraphic.Symbol.Spray,
        "WHEELS" => MenuIconGraphic.Symbol.Wheel,
        "BODY KIT" => MenuIconGraphic.Symbol.BodyKit,
        "UNDERGLOW" => MenuIconGraphic.Symbol.Underglow,
        _ => MenuIconGraphic.Symbol.Wrench,
    };

    public void ChooseCategory(int index)
    {
        if (!customizePanel || !customizePanel.activeSelf) return;
        category = Mathf.Clamp(index, 0, Categories.Length - 1);
        lastCategory = category;
        previewCategory = category;
        appliedUntil = 0f;
        RefreshCustomizeView();
        Select(customizeCategories[category]);
        KeepCategoryInView();
        Select(FirstSubmenuSelection());
    }

    private void RefreshCategoryHighlights()
    {
        int count = Mathf.Min(customizeCategories.Length, Categories.Length);
        for (int i = 0; i < count; i++)
        {
            var button = customizeCategories[i];
            bool selected = DisplayCategory == i;
            if (button.targetGraphic is MenuCardGraphic card)
            {
                card.primary = selected;
                card.SetVerticesDirty();
            }
            var motion = button.GetComponent<MenuButtonMotion>();
            if (motion) motion.SyncBaseGraphicColor(Color.white);
            button.GetComponentInChildren<TMP_Text>().color = selected ? Color.white : RallyMenuTheme.Ink;
            button.GetComponentInChildren<MenuIconGraphic>().color = selected ? Color.white : RallyMenuTheme.Ink;
        }
    }

    private void SetSubmenuEnabled(bool enabled)
    {
        if (customizeApply) customizeApply.interactable = enabled;
        if (customizeSubmenuGroups == null) return;
        foreach (CanvasGroup group in customizeSubmenuGroups)
        {
            if (!group) continue;
            group.alpha = enabled ? 1f : .42f;
            group.interactable = enabled;
            group.blocksRaycasts = enabled;
        }
    }

    private int DisplayCategory => previewCategory >= 0 ? previewCategory : category;

    private void RefreshCustomizeView()
    {
        int shown = DisplayCategory;
        customizeHeading.text = shown < 0 ? "SELECT CATEGORY" : Categories[shown];
        RefreshCategoryHighlights();
        RefreshLiveries();
        SetSubmenuEnabled(HasCategory && (previewCategory < 0 || previewCategory == category) &&
            (shown != BodyKitCategory || GarageBodyKit.Supports(preview)));
    }

    public void PreviewCategory(int index)
    {
        if (!customizePanel || !customizePanel.activeSelf) return;
        int next = Mathf.Clamp(index, 0, Categories.Length - 1);
        if (previewCategory == next) return;
        previewCategory = next;
        RefreshCustomizeView();
        KeepCategoryInView();
    }

    private void PreviewFromSelection(Selectable target)
    {
        if (!customizePanel || !customizePanel.activeSelf || !target) return;
        int count = Mathf.Min(customizeCategories.Length, Categories.Length);
        for (int i = 0; i < count; i++)
            if (customizeCategories[i] && target.transform.IsChildOf(customizeCategories[i].transform))
            {
                PreviewCategory(i);
                return;
            }
        if (HasCategory && target.transform.IsChildOf(customizePanel.transform)) PreviewCategory(category);
    }

    private Selectable FirstSubmenuSelection()
    {
        if (category == 0 && liveryOptions.Length > 0)
            return liveryOptions[Mathf.Clamp(draftLivery, 0, liveryOptions.Length - 1)];
        if (category == BodyKitCategory && GarageBodyKit.Supports(preview) && bodyKitOptions.Length > 0)
            return bodyKitOptions[draftBodyKit];
        if (category == WheelsCategory && wheelOptions.Length > 0) return wheelOptions[draftWheels];
        if (category == UnderglowCategory && underglowOptions.Length > 0) return underglowOptions[draftUnderglow];
        if (category == TunesCategory && tuneOptions.Length > 0) return tuneOptions[draftTune];
        return customizeCategories[Mathf.Clamp(category, 0, customizeCategories.Length - 1)];
    }

    public bool ReturnToCategories()
    {
        if (!customizePanel || !customizePanel.activeSelf || !HasCategory) return false;
        // Leave the current submenu visible as a disabled preview, just like
        // focusing a category before entering it.
        previewCategory = category;
        category = -1;
        appliedUntil = 0f;
        RefreshCustomizeView();
        if (customizeCategories.Length > 0)
            Select(customizeCategories[Mathf.Clamp(lastCategory, 0, customizeCategories.Length - 1)]);
        return true;
    }

    public void ChooseLivery(int index)
    {
        if (!HasCategory || category != 0 || !customizePanel.activeSelf) return;
        int applied = GarageLivery.Clamp(index);
        draftLivery = applied;
        GarageLivery.Save(preview, applied);
        GarageLivery.Apply(displayCar, preview, applied);
        RefreshLiveries();
        ShowApplied(GarageLivery.Name(applied) + " APPLIED");
    }

    public void PreviewLivery(int index)
    {
        if (!HasCategory || category != 0) return;
        draftLivery = GarageLivery.Clamp(index);
        GarageLivery.Apply(displayCar, preview, draftLivery);
        RefreshLiveries();
    }

    public void PreviousLivery() => StepLivery(-1);
    public void NextLivery() => StepLivery(1);
    private void StepLivery(int direction)
    {
        if (category == BodyKitCategory) SelectBodyKit(draftBodyKit + direction);
        else if (category == WheelsCategory) SelectWheels(draftWheels + direction);
        else if (category == UnderglowCategory) SelectUnderglow(draftUnderglow + direction);
        else if (category == TunesCategory) SelectTune(draftTune + direction);
        else SelectLivery(draftLivery + direction);
    }

    public void PreviewTune(int option)
    {
        if (category != TunesCategory || !customizePanel || !customizePanel.activeSelf) return;
        option = GarageTunes.Clamp(option);
        if (!GarageTunes.Apply(displayCar, option)) return;
        draftTune = option;
        appliedUntil = 0f;
        RefreshLiveries();
    }

    public void ChooseTune(int option)
    {
        if (category != TunesCategory || !customizePanel || !customizePanel.activeSelf) return;
        PreviewTune(option);
        if (draftTune != GarageTunes.Clamp(option)) return;
        GarageTunes.Save(preview, draftTune);
        ShowApplied(GarageTunes.Name(draftTune) + " APPLIED");
    }

    private void SelectTune(int option)
    {
        int next = ((option % GarageTunes.Count) + GarageTunes.Count) % GarageTunes.Count;
        PreviewTune(next);
        if (next < tuneOptions.Length) Select(tuneOptions[next]);
    }

    public void PreviewUnderglow(int option)
    {
        if (!HasCategory || category != UnderglowCategory || !customizePanel || !customizePanel.activeSelf) return;
        option = GarageUnderglow.Clamp(option);
        if (!GarageUnderglow.Apply(displayCar, option)) return;
        draftUnderglow = option;
        appliedUntil = 0f;
        RefreshLiveries();
    }

    public void ChooseUnderglow(int option)
    {
        if (!HasCategory || category != UnderglowCategory || !customizePanel || !customizePanel.activeSelf) return;
        PreviewUnderglow(option);
        if (draftUnderglow != GarageUnderglow.Clamp(option)) return;
        GarageUnderglow.Save(preview, draftUnderglow);
        ShowApplied(GarageUnderglow.Name(draftUnderglow) + " APPLIED");
    }

    private void SelectUnderglow(int option)
    {
        int next = ((option % GarageUnderglow.Count) + GarageUnderglow.Count) % GarageUnderglow.Count;
        PreviewUnderglow(next);
        if (next < underglowOptions.Length) Select(underglowOptions[next]);
    }

    public void PreviewWheels(int option)
    {
        if (!HasCategory || category != WheelsCategory || !customizePanel || !customizePanel.activeSelf) return;
        option = GarageWheels.Clamp(option);
        if (!GarageWheels.Apply(displayCar, option)) return;
        draftWheels = option;
        appliedUntil = 0f;
        RefreshLiveries();
    }

    public void ChooseWheels(int option)
    {
        if (!HasCategory || category != WheelsCategory || !customizePanel || !customizePanel.activeSelf) return;
        PreviewWheels(option);
        if (draftWheels != GarageWheels.Clamp(option)) return;
        GarageWheels.Save(preview, draftWheels);
        ShowApplied(GarageWheels.Label(draftWheels) + " EQUIPPED");
    }

    private void SelectWheels(int option)
    {
        int next = ((option % GarageWheels.Count) + GarageWheels.Count) % GarageWheels.Count;
        PreviewWheels(next);
        if (next < wheelOptions.Length) Select(wheelOptions[next]);
    }

    public void PreviewBodyKit(int option)
    {
        if (!HasCategory || category != BodyKitCategory || !GarageBodyKit.Supports(preview)) return;
        option = GarageBodyKit.Clamp(preview, option);
        if (!GarageBodyKit.Apply(displayCar, preview, option)) return;
        draftBodyKit = option;
        GarageWheels.Apply(displayCar, draftWheels);
        GarageLivery.Apply(displayCar, preview, draftLivery);
        GarageUnderglow.Apply(displayCar, draftUnderglow);
        appliedUntil = 0f;
        RefreshLiveries();
    }

    public void ChooseBodyKit(int option)
    {
        if (!customizePanel || !customizePanel.activeSelf || category != BodyKitCategory ||
            !GarageBodyKit.Supports(preview)) return;
        PreviewBodyKit(option);
        if (draftBodyKit != GarageBodyKit.Clamp(preview, option)) return;
        GarageBodyKit.Save(preview, draftBodyKit);
        ShowApplied(GarageBodyKit.Name(preview, draftBodyKit) + " APPLIED");
    }

    private void SelectBodyKit(int option)
    {
        if (!GarageBodyKit.Supports(preview)) return;
        int count = GarageBodyKit.CountFor(preview);
        int next = ((option % count) + count) % count;
        PreviewBodyKit(next);
        if (next < bodyKitOptions.Length) Select(bodyKitOptions[next]);
    }

    private void SelectLivery(int index)
    {
        int count = GarageLivery.Count;
        int next = ((index % count) + count) % count;
        PreviewLivery(next);
        if (next < liveryOptions.Length && liveryOptions[next]) Select(liveryOptions[next]);
    }

    private void RefreshLiveries()
    {
        int shown = DisplayCategory;
        bool livery = shown == 0;
        bool underglow = shown == UnderglowCategory;
        bool wheels = shown == WheelsCategory;
        bool tunes = shown == TunesCategory;
        bool bodyKit = shown == BodyKitCategory && GarageBodyKit.Supports(preview);
        // Wheel names already live in the rows; retain the shared label only
        // for livery/body-kit descriptions and their feedback.
        customizeOption.gameObject.SetActive(!wheels);
        // Cards already provide direct selection; only color palettes use arrows.
        customizePrevious.gameObject.SetActive(livery || underglow);
        customizeNext.gameObject.SetActive(livery || underglow);
        int kitCount = GarageBodyKit.CountFor(preview);
        if (bodyKitOptionWell)
            bodyKitOptionWell.sizeDelta = wheels ? new Vector2(liveryOptionWellSize.x, 246) :
                bodyKit ? new Vector2(liveryOptionWellSize.x, 222) : liveryOptionWellSize;
        if (wheelOptionsRoot) wheelOptionsRoot.SetActive(wheels);
        if (tuneOptionsRoot) tuneOptionsRoot.SetActive(tunes);
        for (int i = 0; i < tuneOptions.Length; i++)
        {
            var button = tuneOptions[i];
            var card = (MenuCardGraphic)button.targetGraphic;
            card.primary = i == draftTune;
            card.SetVerticesDirty();
            var motion = button.GetComponent<MenuButtonMotion>();
            if (motion) motion.SyncBaseGraphicColor(Color.white);
            button.GetComponentInChildren<TMP_Text>().color = i == draftTune ? Color.white : RallyMenuTheme.Ink;
        }
        if (underglowOptionsRoot) underglowOptionsRoot.SetActive(underglow);
        for (int i = 0; i < underglowOptions.Length; i++)
            underglowOptions[i].targetGraphic.color = i == draftUnderglow ? Color.white : new Color32(96, 105, 110, 255);
        for (int i = 0; i < wheelOptions.Length; i++)
        {
            var button = wheelOptions[i];
            var card = (MenuCardGraphic)button.targetGraphic;
            card.primary = i == draftWheels;
            card.SetVerticesDirty();
            var motion = button.GetComponent<MenuButtonMotion>();
            if (motion) motion.SyncBaseGraphicColor(Color.white);
            button.GetComponentInChildren<TMP_Text>().color = i == draftWheels ? Color.white : RallyMenuTheme.Ink;
            button.GetComponentInChildren<MenuIconGraphic>().color = i == draftWheels ? Color.white : RallyMenuTheme.Ink;
        }
        if (bodyKitOptionsRoot)
        {
            // Center two- and three-option lists without changing card-local
            // positions cached by MenuButtonMotion.
            ((RectTransform)bodyKitOptionsRoot.transform).anchoredPosition =
                new Vector2(0, -(GarageBodyKit.Count - kitCount) * 36f);
            bodyKitOptionsRoot.SetActive(bodyKit);
        }
        for (int i = 0; i < bodyKitOptions.Length; i++)
        {
            var button = bodyKitOptions[i];
            bool available = i < kitCount;
            button.gameObject.SetActive(available);
            if (!available) continue;
            var navigation = button.navigation;
            navigation.selectOnUp = bodyKitOptions[(i + kitCount - 1) % kitCount];
            navigation.selectOnDown = bodyKitOptions[(i + 1) % kitCount];
            navigation.selectOnLeft = bodyKitOptions[(i + kitCount - 1) % kitCount];
            navigation.selectOnRight = bodyKitOptions[(i + 1) % kitCount];
            button.navigation = navigation;
            var card = (MenuCardGraphic)button.targetGraphic;
            card.primary = i == draftBodyKit;
            card.SetVerticesDirty();
            var motion = button.GetComponent<MenuButtonMotion>();
            if (motion) motion.SyncBaseGraphicColor(Color.white);
            var label = button.GetComponentInChildren<TMP_Text>();
            label.text = GarageBodyKit.Name(preview, i);
            label.color = i == draftBodyKit ? Color.white : RallyMenuTheme.Ink;
        }
        for (int i = 0; i < liveryOptions.Length; i++)
        {
            var option = liveryOptions[i];
            option.gameObject.SetActive(livery);
            if (!livery) continue;
            option.targetGraphic.color = i == draftLivery ? Color.white : new Color32(96, 105, 110, 255);
            ((GaragePanelGraphic)option.targetGraphic).SetLiverySwatch(preview, i);
        }
        if (appliedUntil <= 0f)
        {
            customizeOption.text = shown < 0 ? "CHOOSE A CATEGORY ABOVE" :
                livery ? GarageLivery.Name(draftLivery) :
                underglow ? GarageUnderglow.Name(draftUnderglow) :
                tunes ? (draftTune == GarageTunes.Drift ? "DRIFT WHEEL CAMBER" : "ORIGINAL WHEEL STANCE") :
                wheels ? string.Empty :
                shown == BodyKitCategory ? bodyKit ? GarageBodyKit.Name(preview, draftBodyKit) : "NO KIT FOR THIS CAR" :
                "FACTORY FITTED\nNO ALTERNATE PARTS";
            customizeOption.color = RallyMenuTheme.Paper;
        }
        customizeOption.rectTransform.sizeDelta = bodyKit || wheels || tunes ?
            new Vector2(liveryOptionLabelSize.x, 28) : liveryOptionLabelSize;
        customizeOption.rectTransform.anchoredPosition = new Vector2(390,
            wheels ? -700 : bodyKit ? -692 : livery || underglow || tunes ? -623 : -526);
    }

    private void ShowApplied(string message)
    {
        if (!customizeOption || DisplayCategory == WheelsCategory) return;
        customizeOption.text = message;
        customizeOption.color = RallyMenuTheme.Focus;
        appliedUntil = Time.unscaledTime + 1.15f;
    }

    public void ApplyCustomize()
    {
        if (!customizePanel || !customizePanel.activeSelf || !HasCategory) return;
        if (category == TunesCategory)
        {
            ChooseTune(draftTune);
            return;
        }
        if (category == UnderglowCategory)
        {
            ChooseUnderglow(draftUnderglow);
            return;
        }
        if (category == WheelsCategory)
        {
            ChooseWheels(draftWheels);
            return;
        }
        if (category == BodyKitCategory)
        {
            if (!GarageBodyKit.Supports(preview) || !GarageBodyKit.Apply(displayCar, preview, draftBodyKit)) return;
            GarageBodyKit.Save(preview, draftBodyKit);
            GarageLivery.Apply(displayCar, preview, draftLivery);
            ShowApplied(GarageBodyKit.Name(preview, draftBodyKit) + " APPLIED");
            return;
        }
        GarageLivery.Save(preview, draftLivery);
        ShowApplied(Categories[category] + " APPLIED");
    }

    public void CloseCustomize()
    {
        if (!customizePanel || !customizePanel.activeSelf) return;
        appliedUntil = 0f;
        customizePanel.SetActive(false);
        garagePanel.SetActive(true);
        ShowCar(preview);
        Select(ReturnTarget(garageReturn, garageCustomize));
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
        CloseEnginePreview();
        EndSettle();
        riderReaction?.Refresh(false);
    }

    public void EquipCar()
    {
        GarageChoice.Equip(preview);
        Back();
    }

    // The settings screen is rebuilt at runtime so scenes authored before the
    // garage restyle still pick up the same header, inked surround, cards, and
    // Barlow TMP labels as Garage and Customize.
    private void RestyleSettings()
    {
        if (!settingsPanel) return;
        var panel = (RectTransform)settingsPanel.transform;
        for (int i = panel.childCount - 1; i >= 0; i--)
            Destroy(panel.GetChild(i).gameObject);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, .5f);
        panel.anchoredPosition = Vector2.zero;
        panel.sizeDelta = new Vector2(1672, 941);
        TMP_FontAsset labelFont = status ? status.font : null;

        RectTransform accent = SettingsAt(panel, "Header red backing", 122, 211, 502, 87);
        var accentCard = accent.gameObject.AddComponent<MenuCardGraphic>();
        accentCard.primary = accentCard.toonOutline = true;
        accentCard.raycastTarget = false;

        RectTransform header = SettingsAt(panel, "SETTINGS header", 95, 182, 506, 96);
        var headerCard = header.gameObject.AddComponent<MenuCardGraphic>();
        headerCard.toonOutline = true;
        headerCard.raycastTarget = false;
        SettingsIcon(header, MenuIconGraphic.Symbol.Settings, 62, 18, 59, RallyMenuTheme.Ink);
        SettingsLabel(header, "Heading", "SETTINGS", 147, -1, 346, 96, 65, RallyMenuTheme.Ink, labelFont);

        SettingsShape(panel, "Settings surround", 50, 288, 722, 562, GaragePanelGraphic.Profile.Customize);
        SettingsLabel(panel, "Section", "AUDIO  /  DISPLAY", 111, 322, 600, 38, 28,
            new Color32(195, 200, 200, 255), labelFont);
        SettingsShape(panel, "Divider", 111, 392, 520, 2, GaragePanelGraphic.Profile.Rule,
            RallyMenuTheme.Control);
        SettingsShape(panel, "Divider accent", 111, 392, 66, 3, GaragePanelGraphic.Profile.Rule,
            RallyMenuTheme.Accent);
        // Clear the surround's sloping upper-right shoulder.
        SettingsShape(panel, "Option well", 111, 414, 570, 250, GaragePanelGraphic.Profile.Recess);

        SettingsLabel(panel, "Volume Label", "MASTER VOLUME", 153, 440, 360, 44, 32,
            RallyMenuTheme.Paper, labelFont);
        volumeValue = SettingsLabel(panel, "Volume Value", "80%", 535, 440, 126, 44, 32,
            RallyMenuTheme.Paper, labelFont);
        volumeValue.alignment = TextAlignmentOptions.Right;

        RectTransform sliderRect = SettingsAt(panel, "Master Volume", 153, 492, 486, 30);
        volume = sliderRect.gameObject.AddComponent<Slider>();
        Image track = SettingsImage("Track", sliderRect, RallyMenuTheme.Control);
        SettingsStretch(track.rectTransform, Vector2.zero, Vector2.zero);
        RectTransform fillArea = SettingsAt(sliderRect, "Fill Area", 0, 0, 0, 0);
        SettingsStretch(fillArea, Vector2.zero, Vector2.zero);
        Image fill = SettingsImage("Fill", fillArea, RallyMenuTheme.Accent);
        SettingsStretch(fill.rectTransform, Vector2.zero, Vector2.zero);
        RectTransform handleArea = SettingsAt(sliderRect, "Handle Area", 0, 0, 0, 0);
        SettingsStretch(handleArea, new Vector2(10, 0), new Vector2(-10, 0));
        Image handle = SettingsImage("Handle", handleArea, RallyMenuTheme.Paper);
        handle.rectTransform.anchorMin = Vector2.zero;
        handle.rectTransform.anchorMax = new Vector2(0, 1);
        handle.rectTransform.pivot = new Vector2(.5f, 1);
        handle.rectTransform.sizeDelta = new Vector2(20, 0);
        volume.fillRect = fill.rectTransform;
        volume.handleRect = handle.rectTransform;
        volume.targetGraphic = handle;
        volume.direction = Slider.Direction.LeftToRight;
        volume.value = MenuSettings.Volume;
        volume.gameObject.AddComponent<MenuButtonMotion>();

        RectTransform toggleRect = SettingsAt(panel, "Fullscreen", 153, 552, 486, 62);
        fullscreen = toggleRect.gameObject.AddComponent<Toggle>();
        SettingsLabel(toggleRect, "Label", "FULLSCREEN", 0, 0, 305, 62, 32,
            RallyMenuTheme.Paper, labelFont);
        Image box = SettingsImage("Box", toggleRect, RallyMenuTheme.Control);
        box.rectTransform.anchorMin = box.rectTransform.anchorMax = new Vector2(0, 1);
        box.rectTransform.pivot = new Vector2(0, 1);
        box.rectTransform.anchoredPosition = new Vector2(448, -12);
        box.rectTransform.sizeDelta = new Vector2(38, 38);
        Image check = SettingsImage("Enabled", box.transform, RallyMenuTheme.Accent);
        SettingsStretch(check.rectTransform, new Vector2(7, 7), new Vector2(-7, -7));
        fullscreen.targetGraphic = box;
        fullscreen.graphic = check;
        fullscreen.isOn = MenuSettings.Fullscreen;
        fullscreen.gameObject.AddComponent<MenuButtonMotion>();

        settingsBack = SettingsButton(panel, "Back", "BACK", 195.5f, 737, 431, 70, Back);

        SettingsLink(volume, settingsBack, fullscreen);
        SettingsLink(fullscreen, volume, settingsBack);
        SettingsLink(settingsBack, fullscreen, volume);
    }

    private static RectTransform SettingsAt(Transform parent, string name, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = parent.gameObject.layer;
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    private static void SettingsStretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = min;
        rect.offsetMax = max;
    }

    private static TMP_Text SettingsLabel(Transform parent, string name, string value, float x, float y,
        float w, float h, float size, Color tint, TMP_FontAsset labelFont)
    {
        RectTransform rect = SettingsAt(parent, name, x, y, w, h);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (labelFont) label.font = labelFont;
        label.fontStyle = FontStyles.Normal;
        label.text = value;
        label.fontSize = size;
        RallyMenuTheme.FitText(label, size);
        label.color = tint;
        label.alignment = TextAlignmentOptions.Left;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.raycastTarget = false;
        return label;
    }

    private static Image SettingsImage(string name, Transform parent, Color tint)
    {
        RectTransform rect = SettingsAt(parent, name, 0, 0, 0, 0);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = tint;
        return image;
    }

    private static GaragePanelGraphic SettingsShape(RectTransform parent, string name, float x, float y,
        float w, float h, GaragePanelGraphic.Profile profile, Color? tint = null)
    {
        RectTransform rect = SettingsAt(parent, name, x, y, w, h);
        var shape = rect.gameObject.AddComponent<GaragePanelGraphic>();
        shape.profile = profile;
        shape.color = tint ?? Color.white;
        shape.raycastTarget = false;
        return shape;
    }

    private static void SettingsIcon(RectTransform parent, MenuIconGraphic.Symbol symbol, float x, float y,
        float size, Color tint)
    {
        RectTransform rect = SettingsAt(parent, "Icon", x, y, size, size);
        var icon = rect.gameObject.AddComponent<MenuIconGraphic>();
        icon.symbol = symbol;
        icon.color = tint;
        icon.raycastTarget = false;
        MenuTextLayout.ApplyCard(parent);
    }

    private Button SettingsButton(RectTransform parent, string name, string title, float x, float y,
        float w, float h, UnityEngine.Events.UnityAction action)
    {
        RectTransform rect = SettingsAt(parent, name, x, y, w, h);
        Button button = RallyMenuTheme.AddCardButton(rect, false);
        ((MenuCardGraphic)button.targetGraphic).toonOutline = true;
        button.onClick.AddListener(action);
        TMP_Text label = SettingsLabel(rect, "Label", title, 0, 0, w, h, 39, RallyMenuTheme.Ink,
            status ? status.font : null);
        label.alignment = TextAlignmentOptions.Center;
        return button;
    }

    private static void SettingsLink(Selectable target, Selectable up, Selectable down)
    {
        if (!target) return;
        Navigation nav = target.navigation;
        nav.mode = Navigation.Mode.Explicit;
        nav.selectOnUp = up;
        nav.selectOnDown = down;
        nav.selectOnLeft = null;
        nav.selectOnRight = null;
        target.navigation = nav;
    }

    public void OpenSettings()
    {
        Selectable remembered = RememberSelection(navigation);
        if (remembered) navigationReturn = remembered;
        navigation.SetActive(false);
        settingsPanel.SetActive(true);
        Select(volume);
    }

    public void Back()
    {
        if (loading) return;
        if (upgradePanel && upgradePanel.activeSelf)
        {
            CloseUpgrade();
            return;
        }
        if (customizePanel && customizePanel.activeSelf)
        {
            CloseCustomize();
            return;
        }
        if (garagePanel.activeSelf) ShowCar(GarageChoice.Selected);
        garagePanel.SetActive(false);
        settingsPanel.SetActive(false);
        if (gameModePanel) gameModePanel.SetActive(false);
        navigation.SetActive(true);
        if (displayCar != null) displayCar.rotation = originalCarRotation;
        PlayerPrefs.Save();
        Select(ReturnTarget(navigationReturn, playButton));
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

    private void Select(Selectable selectable)
    {
        if (!EventSystem.current || !selectable || !selectable.gameObject.activeInHierarchy || !selectable.interactable)
            return;
        EventSystem.current.SetSelectedGameObject(selectable.gameObject);
        wheelScrollSelection = selectable;
        RevealWheelOption(selectable);
    }

    private void OnDestroy()
    {
        if (volume != null) volume.onValueChanged.RemoveListener(SetVolume);
        if (fullscreen != null) fullscreen.onValueChanged.RemoveListener(SetFullscreen);
    }
}
