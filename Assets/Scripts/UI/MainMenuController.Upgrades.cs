using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class MainMenuController
{
    [Header("Performance upgrades")]
    public GameObject upgradePanel;
    public Button garageUpgrade, upgradeEngine, upgradeBack, upgradeApply;
    public Button[] engineOptions;
    public TMP_Text upgradeCarName, upgradeDescription;
    public CanvasGroup engineOptionGroup;
    private bool engineCategoryOpen;
    private int draftEngine;
    private CarEngineShowcase engineShowcase;
    private float engineAppliedUntil;
    private Selectable lastEngineSelection;

    // Also used by the editor to migrate the existing scene without rebuilding
    // scenery, cars, or any of the player's other menu authoring.
    public void EnsureUpgradeUI()
    {
        if (!garagePanel || !garageCustomize) return;
        if (!garageUpgrade)
        {
            var surround = garagePanel.transform.Find("Garage surround") as RectTransform;
            if (surround) surround.sizeDelta = new Vector2(surround.sizeDelta.x, 496);
            PositionUpgradeFooter(garageBack, new Vector2(88, -685));
            PositionUpgradeFooter(garageUse, new Vector2(300, -683));
            garageUpgrade = SettingsButton((RectTransform)garagePanel.transform,
                "Upgrade", "UPGRADE", 127, 605, 431, 58, OpenUpgrade);
            garageUpgrade.GetComponentInChildren<TMP_Text>().fontSize = 36;
        }
        if (!garageUpgrade.GetComponentInChildren<MenuIconGraphic>(true))
        {
            SettingsIcon((RectTransform)garageUpgrade.transform, MenuIconGraphic.Symbol.Wrench,
                97, 7, 44, RallyMenuTheme.Ink);
            garageUpgrade.GetComponentInChildren<TMP_Text>().rectTransform.anchoredPosition += Vector2.right * 27;
        }
        SettingsLink(garageCustomize, garageSlider, garageUpgrade);
        SettingsLink(garageUpgrade, garageCustomize, garageUse);
        SettingsLink(garageUse, garageUpgrade, garageBack);
        SettingsLink(garageBack, garageUse, garagePrevious);
        if (!upgradePanel)
        {
            var panel = SettingsAt(garagePanel.transform.parent, "Upgrade Panel", 0, 0, 1672, 941);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, .5f);
            panel.anchoredPosition = Vector2.zero;
            upgradePanel = panel.gameObject;
            var backing = SettingsAt(panel, "Header red backing", 122, 211, 502, 87)
                .gameObject.AddComponent<MenuCardGraphic>();
            backing.primary = backing.toonOutline = true;
            backing.raycastTarget = false;
            var header = SettingsAt(panel, "UPGRADE header", 95, 182, 506, 96);
            var card = header.gameObject.AddComponent<MenuCardGraphic>();
            card.toonOutline = true;
            card.raycastTarget = false;
            SettingsIcon(header, MenuIconGraphic.Symbol.Wrench, 62, 18, 59, RallyMenuTheme.Ink);
            SettingsLabel(header, "Heading", "UPGRADE", 147, -1, 346, 96, 65, RallyMenuTheme.Ink, status.font);
            SettingsShape(panel, "Upgrade surround", 50, 288, 722, 562, GaragePanelGraphic.Profile.Customize);
            upgradeCarName = SettingsLabel(panel, "Car Name", "", 143, 309, 520, 65, 56,
                RallyMenuTheme.Paper, status.font);
            SettingsShape(panel, "Category divider", 368, 404, 2, 309, GaragePanelGraphic.Profile.Rule,
                new Color32(114, 126, 134, 255));
            upgradeEngine = SettingsButton(panel, "ENGINE", "ENGINE", 98, 392, 258, 58, OpenEngineCategory);
            upgradeEngine.GetComponentInChildren<TMP_Text>().fontSize = 33;
            SettingsIcon((RectTransform)upgradeEngine.transform, MenuIconGraphic.Symbol.Wrench,
                22, 10, 38, RallyMenuTheme.Ink);
            var engineLabel = upgradeEngine.GetComponentInChildren<TMP_Text>();
            engineLabel.rectTransform.anchoredPosition += Vector2.right * 21;
            var options = SettingsAt(panel, "Engine Options", 0, 0, 1672, 941);
            engineOptionGroup = options.gameObject.AddComponent<CanvasGroup>();
            SettingsLabel(options, "Category Title", "ENGINE", 397, 399, 256, 55, 39,
                RallyMenuTheme.Paper, status.font);
            SettingsShape(options, "Option well", 383, 462, 329, 196, GaragePanelGraphic.Profile.Recess);
            engineOptions = new Button[GarageEngines.Count];
            for (int i = 0; i < engineOptions.Length; i++)
            {
                int option = i;
                engineOptions[i] = SettingsButton(options, GarageEngines.Name(i), GarageEngines.Name(i),
                    425, 480 + 72 * i, 230, 44, () => ChooseEngine(option));
                engineOptions[i].GetComponentInChildren<TMP_Text>().fontSize = 25;
                engineOptions[i].GetComponent<MenuButtonMotion>().UseRedHover();
            }
            upgradeDescription = SettingsLabel(options, "Engine Description", "", 390, 623, 318, 86,
                22, RallyMenuTheme.Paper, status.font);
            upgradeDescription.alignment = TextAlignmentOptions.Top;
            upgradeBack = SettingsButton(panel, "Upgrade Back", "BACK", 89, 737, 272, 70, CloseUpgrade);
            upgradeApply = SettingsButton(panel, "Equip Engine", "EQUIP", 368, 737, 326, 70, EquipEngine);
            upgradePanel.SetActive(false);
        }
        // Replace serialized events as well, so migrated and newly built scenes
        // have exactly one action for every control.
        BindUpgrade(garageUpgrade, OpenUpgrade);
        BindUpgrade(upgradeEngine, OpenEngineCategory);
        BindUpgrade(upgradeBack, CloseUpgrade);
        BindUpgrade(upgradeApply, EquipEngine);
        ((MenuCardGraphic)upgradeApply.targetGraphic).primary = true;
        upgradeApply.targetGraphic.SetVerticesDirty();
        upgradeApply.GetComponentInChildren<TMP_Text>().color = Color.white;
        ((MenuCardGraphic)upgradeEngine.targetGraphic).primary = true;
        upgradeEngine.targetGraphic.SetVerticesDirty();
        upgradeEngine.GetComponentInChildren<TMP_Text>().color = Color.white;
        upgradeEngine.GetComponentInChildren<MenuIconGraphic>().color = Color.white;
        for (int i = 0; i < engineOptions.Length; i++)
        {
            int option = i;
            BindUpgrade(engineOptions[i], () => ChooseEngine(option));
            SettingsLink(engineOptions[i], i == 0 ? upgradeEngine : engineOptions[i - 1],
                i == engineOptions.Length - 1 ? upgradeApply : engineOptions[i + 1]);
        }
        SettingsLink(upgradeEngine, upgradeBack, engineOptions[0]);
        SettingsLink(upgradeApply, engineOptions[engineOptions.Length - 1], upgradeBack);
        SettingsLink(upgradeBack, upgradeApply, upgradeEngine);
    }

    private static void BindUpgrade(Button button, UnityEngine.Events.UnityAction action)
    {
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(action);
    }

    private static void PositionUpgradeFooter(Button button, Vector2 position)
    {
        var motion = button.GetComponent<MenuButtonMotion>();
        if (motion) motion.SetRestPosition(position);
        else ((RectTransform)button.transform).anchoredPosition = position;
    }

    public void OpenUpgrade()
    {
        if (!garagePanel.activeSelf || !displayCar || !upgradePanel) return;
        EndSettle();
        garageReturn = garageUpgrade;
        draftEngine = GarageEngines.Get(preview);
        engineCategoryOpen = false;
        engineAppliedUntil = 0;
        lastEngineSelection = null;
        upgradeCarName.text = garageName.text;
        garagePanel.SetActive(false);
        upgradePanel.SetActive(true);
        RefreshEngineOptions();
        Select(upgradeEngine);
    }

    public void OpenEngineCategory()
    {
        if (!upgradePanel || !upgradePanel.activeSelf) return;
        engineCategoryOpen = true;
        if (!engineShowcase || engineShowcase.transform != displayCar)
            engineShowcase = displayCar.GetComponent<CarEngineShowcase>();
        if (!engineShowcase) engineShowcase = displayCar.gameObject.AddComponent<CarEngineShowcase>();
        engineShowcase.Open(preview, GarageBodyKit.Get(preview), draftEngine);
        FrameShowcase();
        RefreshEngineOptions();
        Select(engineOptions[draftEngine]);
        lastEngineSelection = engineOptions[draftEngine];
    }

    public void PreviewEngine(int option)
    {
        if (!engineCategoryOpen || !upgradePanel || !upgradePanel.activeSelf) return;
        draftEngine = GarageEngines.Clamp(option);
        engineAppliedUntil = 0;
        if (engineShowcase) engineShowcase.SetEngine(draftEngine);
        RefreshEngineOptions();
    }

    public void ChooseEngine(int option)
    {
        if (!engineCategoryOpen || !upgradePanel || !upgradePanel.activeSelf) return;
        PreviewEngine(option);
        EquipEngine();
    }

    public void EquipEngine()
    {
        if (!engineCategoryOpen || !upgradePanel || !upgradePanel.activeSelf) return;
        GarageEngines.Save(preview, draftEngine);
        engineAppliedUntil = Time.unscaledTime + 1.15f;
        lastEngineSelection = CurrentSelection();
        RefreshEngineOptions();
    }

    private void StepEngine(int direction)
    {
        if (!engineCategoryOpen) { Select(upgradeEngine); return; }
        PreviewEngine((draftEngine + direction + GarageEngines.Count) % GarageEngines.Count);
        Select(engineOptions[draftEngine]);
        lastEngineSelection = engineOptions[draftEngine];
    }

    private void UpdateUpgradeView()
    {
        if (!upgradePanel || !upgradePanel.activeSelf) return;
        var selected = CurrentSelection();
        if (selected != lastEngineSelection)
        {
            lastEngineSelection = selected;
            if (engineCategoryOpen)
                for (int i = 0; i < engineOptions.Length; i++)
                    if (selected == engineOptions[i]) { PreviewEngine(i); break; }
        }
        if (engineAppliedUntil > 0 && Time.unscaledTime >= engineAppliedUntil)
        {
            engineAppliedUntil = 0;
            RefreshEngineOptions();
        }
    }

    private void RefreshEngineOptions()
    {
        engineOptionGroup.alpha = engineCategoryOpen ? 1 : .42f;
        engineOptionGroup.interactable = engineOptionGroup.blocksRaycasts = engineCategoryOpen;
        upgradeApply.interactable = engineCategoryOpen;
        for (int i = 0; i < engineOptions.Length; i++)
        {
            engineOptions[i].interactable = engineCategoryOpen;
            var card = (MenuCardGraphic)engineOptions[i].targetGraphic;
            card.primary = i == draftEngine;
            card.SetVerticesDirty();
            engineOptions[i].GetComponentInChildren<TMP_Text>().color =
                i == draftEngine ? Color.white : RallyMenuTheme.Ink;
        }
        // Skip the locked option list during keyboard/gamepad navigation.
        SettingsLink(upgradeEngine, upgradeBack, engineCategoryOpen ? engineOptions[0] : upgradeBack);
        SettingsLink(upgradeBack, engineCategoryOpen ? upgradeApply : upgradeEngine, upgradeEngine);
        upgradeDescription.text = engineAppliedUntil > 0 ? GarageEngines.Name(draftEngine) + " EQUIPPED" :
            draftEngine == GarageEngines.Turbo ? "+12% ENGINE POWER\nSTOCK TOP-SPEED LIMIT" : "FACTORY ENGINE\nORIGINAL POWER";
        upgradeDescription.color = engineAppliedUntil > 0 ? RallyMenuTheme.Focus : RallyMenuTheme.Paper;
    }

    public bool ReturnToUpgradeCategories()
    {
        if (!engineCategoryOpen) return false;
        engineCategoryOpen = false;
        draftEngine = GarageEngines.Get(preview);
        engineAppliedUntil = 0;
        CloseEnginePreview();
        RefreshEngineOptions();
        Select(upgradeEngine);
        return true;
    }

    private void CloseEnginePreview()
    {
        if (engineShowcase) engineShowcase.Close();
        FrameShowcase();
    }

    public void CloseUpgrade()
    {
        if (!upgradePanel || !upgradePanel.activeSelf) return;
        CloseEnginePreview();
        engineCategoryOpen = false;
        upgradePanel.SetActive(false);
        garagePanel.SetActive(true);
        ShowCar(preview);
        Select(garageUpgrade);
    }
}
