using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Option = MenuSettings.Option;
using DisplayMode = MenuSettings.DisplayMode;

public sealed partial class SettingsScreen : MonoBehaviour
{
    [SerializeField] private Texture2D icons;
    [SerializeField] private TMP_FontAsset font;
    private Material typeMaterial;
    private static readonly Color Ink = new Color32(9, 12, 18, 255);
    private static readonly Color Paper = new Color32(244, 241, 229, 255);
    private static readonly Color Red = new Color32(255, 0, 60, 255);
    private static readonly Color Panel = new Color32(8, 11, 18, 255);
    private static readonly Color Row = new Color32(27, 30, 40, 255);
    private static readonly Color Line = new Color32(65, 68, 77, 255);
    private static readonly Color Muted = new Color32(190, 188, 181, 255);
    private static readonly string[] Categories = { "Graphics", "Camera", "Audio", "Controls", "Others" };
    private SettingsButton[] tabs;
    private string[] categories;
    private int SoundPage => pause ? 3 : 2;
    private int ControlsPage => pause ? 4 : 3;
    private const int RowCount = (int)Option.Post + 1;
    private readonly SettingsButton[] rows = new SettingsButton[RowCount];
    private readonly Action[] refresh = new Action[RowCount];
    private readonly GameObject[] pages = new GameObject[5];
    private RectTransform frame;
    private TMP_Text heading, percent, countdown, displayDetail, displayNotice, hints;
    private SettingsButton keep, revert, scrollFocus;
    private GameObject dialog;
    private ScrollRect controls;
    private Slider slider;
    private int category, displayRow, seconds, lastRow;
    private Selectable lastFocus;
    private Vector2 heldDirection;
    private float repeatAt;
    private bool usingPad;
    private Canvas overlay;
    private bool originalGamma;
    private float lastScale;
    private float deadline;
    private DisplayMode previous;
    private List<Vector2Int> resolutions;

    private static RectTransform At(Transform parent, string name, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer };
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static SettingsShape Face(Transform parent, string name, float x, float y, float w, float h,
        Color fill, float radius, float slope = 0, float stroke = 0, Color edge = default)
    {
        var shape = At(parent, name, x, y, w, h).gameObject.AddComponent<SettingsShape>();
        shape.color = fill;
        shape.radius = radius;
        shape.slope = slope;
        shape.stroke = stroke;
        shape.edge = edge;
        shape.raycastTarget = false;
        return shape;
    }

    private TMP_Text Text(Transform parent, string text, float x, float center, float width, float size,
        Color tint, bool centered = false, float condensed = .93f)
    {
        var rect = At(parent, "Label", x, center - size * .8f, width / condensed, size * 1.6f);
        rect.localScale = new Vector3(condensed, 1, 1);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.fontSharedMaterial = typeMaterial;
        label.OnPreRenderText += Slant;
        label.color = tint;
        label.fontSize = size;
        label.alignment = centered ? TextAlignmentOptions.Center : TextAlignmentOptions.Left;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
        label.text = text;
        return label;
    }

    // Slightly steeper than the menu's native Exo 2 face. Shear around
    // each baseline so the small labels and the title have the same rake.
    private static void Slant(TMP_TextInfo info)
    {
        for (int i = 0; i < info.characterCount; i++)
        {
            var glyph = info.characterInfo[i];
            if (!glyph.isVisible) continue;
            var vertices = info.meshInfo[glyph.materialReferenceIndex].vertices;
            for (int j = glyph.vertexIndex; j < glyph.vertexIndex + 4; j++)
                vertices[j].x += (vertices[j].y - glyph.baseLine - glyph.pointSize * .34f) * .105f;
        }
    }

    private void OnDestroy()
    {
        if (typeMaterial) Destroy(typeMaterial);
    }

    private RawImage Icon(Transform parent, int index, float cx, float cy, float size, Color color, bool flip = false)
    {
        var image = At(parent, "Icon", cx - size / 2, cy - size / 2, size, size).gameObject.AddComponent<RawImage>();
        image.texture = icons;
        image.uvRect = new Rect((index % 8 + (flip ? 1 : 0)) / 8f, index < 8 ? .5f : 0, flip ? -.125f : .125f, .5f);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static SettingsButton Button(SettingsShape face, UnityEngine.Events.UnityAction action)
    {
        face.raycastTarget = true;
        var button = face.gameObject.AddComponent<SettingsButton>();
        button.navigation = new Navigation { mode = Navigation.Mode.Explicit };
        button.targetGraphic = face;
        button.onClick.AddListener(action);
        return button;
    }

    private void Initialize(string[] names, int actions)
    {
        categories = names;
        tabs = new SettingsButton[names.Length + actions];
        typeMaterial = new Material(font.material) { name = "Settings Exo 2" };
        typeMaterial.SetFloat(ShaderUtilities.ID_FaceDilate, .07f);
        overlay = GetComponentInParent<Canvas>();
        // Reuse the overlay's Expand scaler. Map the 1920 x 1080 safe frame
        // to the menu's original 1672 x 941 artwork, with full-bleed backing.
        var design = At(transform, "1920 x 1080", 0, 0, 1920, 1080);
        design.anchorMin = design.anchorMax = design.pivot = Vector2.one * .5f;
        design.localScale = Vector3.one * (1672f / 1920);
        frame = At(design, "Reference", 0, 0, 1672, 940.5f);
        frame.localScale = Vector3.one * (1920f / 1672);
    }

    public void Build(MainMenuController menu)
    {
        Initialize(Categories, 1);
        var background = gameObject.AddComponent<Image>();
        background.color = new Color32(11, 16, 25, 255);

        Face(frame, "Title accent", 55, 54, 405, 71, Red, 16, .4f);
        Face(frame, "Title gap", 33, 25, 421, 88, Ink, 16, .4f);
        var title = Face(frame, "Title", 38, 29, 410, 76, Paper, 11, .4f);
        Icon(title.transform, 4, 76, 37, 61, Ink);
        Text(title.transform, "SETTINGS", 121, 36, 270, 56, Ink, false, .9f);
        for (int i = 0; i < 5; i++) CreateTab(i);
        Face(frame, "Back accent", 45, 853, 241, 60, Red, 13, .33f);
        Face(frame, "Back gap", 52, 834, 249, 72, Ink, 14, .33f);
        var back = Face(frame, "Back", 58, 839, 237, 60, Paper, 12, .33f);
        tabs[5] = Button(back, menu.Back);
        var arrow = Icon(back.transform, 6, 45, 30, 38, Ink);
        var backLabel = Text(back.transform, "Back", 94, 29, 122, 38, Ink);
        tabs[5].highlight = (focus, pressed) =>
        {
            back.color = focus ? Red : Paper;
            arrow.color = backLabel.color = focus ? Color.white : Ink;
            back.canvasRenderer.SetAlpha(pressed ? .75f : 1);
        };
        menu.settingsBack = tabs[5];

        Face(frame, "Submenu", 460, 116, 1176, 742, Panel, 28, 0, 6, Red);
        Face(frame, "Rule", 719, 161, 883, 22, Red, 6, .4f);
        Face(frame, "Tab gap", 482, 132, 280, 67, Panel, 16, .4f);
        var tab = Face(frame, "Category", 487, 136, 269, 58, Paper, 13, .4f);
        heading = Text(tab.transform, "", 9, 27, 246, 45, Ink, true);
        CreatePages();
        BuildGraphics(pages[0].transform);
        BuildAudio(pages[2].transform);
        BuildControls(pages[3].transform);
        hints = Text(frame, "", 476, 891, 1144, 22, Muted, true);
        BuildDialog();
    }

    private void CreatePages()
    {
        for (int i = 0; i < pages.Length; i++)
            pages[i] = At(frame, categories[i] + " page", 0, 0, 1672, 941).gameObject;
    }

    private void CreateTab(int index)
    {
        bool first = index == 0;
        var face = Face(frame, Categories[index], 45, 184 + 89.5f * index, 386, 73, Paper, 18, .32f);
        var button = tabs[index] = Button(face, () => Activate(index));
        var label = Text(face.transform, Categories[index], 124, 35, 202, 40, Ink, false, .86f);
        var icon = Icon(face.transform, index, 68, 36.5f, index == 4 ? 54 : index == 3 ? 66 : 60, Ink);
        var chevron = Icon(face.transform, 5, 344, 36.5f, 37, Ink);
        button.highlight = (focus, pressed) =>
        {
            bool selected = index == category;
            face.color = selected ? Red : Paper;
            face.edge = selected ? Paper : Red;
            face.stroke = selected || focus ? 4.5f : 0;
            face.SetVerticesDirty();
            label.color = icon.color = chevron.color = selected ? Color.white : Ink;
            face.canvasRenderer.SetAlpha(pressed ? .78f : 1);
        };
        button.highlight(first, false);
    }

    public void Open()
    {
        // Keep the small differences between ink, panel and background
        // through the canvas's 8-bit vertex format in this linear project.
        originalGamma = overlay.vertexColorAlwaysGammaSpace;
        overlay.vertexColorAlwaysGammaSpace = true;
        OpenDisplay();
        lastRow = 0;
        lastFocus = null;
        heldDirection = Vector2.zero;
        usingPad = Gamepad.current != null && (Gamepad.current.buttonSouth.isPressed || Gamepad.current.startButton.isPressed);
        slider.SetValueWithoutNotify(MenuSettings.Volume);
        controls.StopMovement();
        controls.verticalNormalizedPosition = 1;
        percent.text = MenuSettings.Percent(slider.value);
        Show(0);
        Focus(tabs[0]);
        if (pause)
        {
            // W/S and steering are also menu axes. An input already held
            // while driving must be released or redirected before it repeats.
            ReadAxis(Keyboard.current, Gamepad.current);
            repeatAt = float.PositiveInfinity;
        }
    }

    private void LateUpdate()
    {
        if (EventSystem.current)
        {
            var selected = EventSystem.current.currentSelectedGameObject;
            if (!selected || !selected.activeInHierarchy || !selected.transform.IsChildOf(transform))
                Focus(!dialog.activeSelf && lastFocus && lastFocus.isActiveAndEnabled ? lastFocus : Default);
            var current = EventSystem.current.currentSelectedGameObject;
            if (current && (!lastFocus || lastFocus.gameObject != current))
            {
                lastFocus = current.GetComponent<Selectable>();
                int row = Array.IndexOf(rows, lastFocus as SettingsButton);
                if (row >= 0) lastRow = row;
                UpdateHints();
            }
        }
        // A same-aspect resolution switch can change the canvas scale
        // without changing any child rect. Rebuild the 1px AA fringe once.
        if (!overlay || Mathf.Approximately(lastScale, overlay.scaleFactor)) return;
        lastScale = overlay.scaleFactor;
        foreach (var shape in GetComponentsInChildren<SettingsShape>()) shape.SetVerticesDirty();
        Refresh();
    }

    private void Show(int index)
    {
        category = index;
        heading.text = categories[index];
        for (int i = 0; i < pages.Length; i++)
        {
            pages[i].SetActive(i == index);
            tabs[i].highlight(tabs[i].Focused, false);
        }
        Refresh();
        UpdateHints();
    }

    private void Activate(int index)
    {
        Show(index);
        Focus(PageEntry(index));
    }

    private Selectable PageEntry(int index)
    {
        if (index == 0) return rows[lastRow];
        if (index == SoundPage) return slider;
        if (index == ControlsPage) return scrollFocus;
        if (pause && index == 1 && cameraMode) return cameraMode;
        if (pause && index == 2 && rain) return rain;
        return tabs[index];
    }

    private void UpdateHints()
    {
        if (pause) return;
        if (dialog.activeSelf) { hints.text = ""; return; }
        string pagesHint = usingPad ? "LB / RB   Categories" : "Tab / Shift+Tab   Categories";
        string back = usingPad ? "B" : "Esc";
        string enter = usingPad ? "A" : "Enter";
        var selected = EventSystem.current?.currentSelectedGameObject;
        if (selected && selected.transform.IsChildOf(pages[category].transform))
        {
            string action = category == ControlsPage ? "Up / Down   Scroll" : "Left / Right   Adjust";
            hints.text = $"{pagesHint}       {action}       {back}   Back to categories";
        }
        else
        {
            string action = PageEntry(category) != tabs[category] ? $"       {enter}   Select" : "";
            hints.text = $"{pagesHint}{action}       {back}   Back";
        }
    }

    public bool BackToCategories(Selectable current)
    {
        if (CancelPreview()) return true;
        if (!current || !current.transform.IsChildOf(pages[category].transform)) return false;
        Focus(tabs[category]);
        return true;
    }

    public void CycleCategory(int direction)
    {
        if (dialog.activeSelf)
        {
            if (keep.interactable) Focus(EventSystem.current.currentSelectedGameObject == revert.gameObject ? keep : revert);
            return;
        }
        int next = MenuSettings.Cycle(category, direction, pages.Length);
        Show(next);
        Focus(tabs[next]);
    }

    // Repeat vertical navigation and volume only. Holding Right to enter
    // Graphics must never also change the window mode.
    public Vector2 ReadAxis(Keyboard keyboard, Gamepad pad)
    {
        Vector2 axis = Vector2.zero;
        if (keyboard != null)
        {
            static bool Down(UnityEngine.InputSystem.Controls.KeyControl key) => key.isPressed || key.wasPressedThisFrame;
            if (Down(keyboard.leftArrowKey) || Down(keyboard.aKey)) axis.x--;
            if (Down(keyboard.rightArrowKey) || Down(keyboard.dKey)) axis.x++;
            if (Down(keyboard.upArrowKey) || Down(keyboard.wKey)) axis.y++;
            if (Down(keyboard.downArrowKey) || Down(keyboard.sKey)) axis.y--;
        }
        bool padInput = axis == Vector2.zero && pad != null;
        if (padInput)
        {
            axis = pad.dpad.ReadValue();
            if (axis == Vector2.zero) axis = pad.leftStick.ReadValue();
        }
        if (axis.magnitude < .5f)
        {
            heldDirection = Vector2.zero;
            return Vector2.zero;
        }
        SetPadHints(padInput);
        Vector2 direction = Mathf.Abs(axis.x) > Mathf.Abs(axis.y)
            ? new Vector2(Mathf.Sign(axis.x), 0) : new Vector2(0, Mathf.Sign(axis.y));
        if (direction != heldDirection)
        {
            heldDirection = direction;
            repeatAt = Time.unscaledTime + .36f;
            return direction;
        }
        if (dialog.activeSelf || (direction.x != 0 && EventSystem.current.currentSelectedGameObject != slider.gameObject) ||
            Time.unscaledTime < repeatAt) return Vector2.zero;
        repeatAt = Time.unscaledTime + .11f;
        return direction;
    }

    public void SetPadHints(bool pad)
    {
        if (usingPad == pad) return;
        usingPad = pad;
        UpdateHints();
    }

    private static void Focus(Selectable target)
    {
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(target.gameObject);
    }

    public Selectable Default => dialog.activeSelf ? revert : tabs[category];

    public void Navigate(Selectable current, int x, int y)
    {
        if (dialog.activeSelf)
        {
            if (keep.interactable) Focus(x < 0 || y < 0 ? keep : revert);
            return;
        }
        if (!current) { Focus(Default); return; }
        if (current == cameraMode || current == rain || current == night)
        {
            if (x != 0) ((Button)current).onClick.Invoke();
            else if (current == cameraMode) Focus(tabs[category]);
            else Focus(current == rain ? night : rain);
            return;
        }
        if (current == slider)
        {
            if (x != 0) slider.value = Mathf.Round(slider.value * 100 + x * 5) / 100;
            else Focus(tabs[category]);
            return;
        }
        if (current == scrollFocus)
        {
            if (x < 0) Focus(tabs[category]);
            else if (y != 0)
            {
                float start = controls.verticalNormalizedPosition;
                if ((y < 0 && start >= .999f) || (y > 0 && start <= .001f)) Focus(tabs[category]);
                else controls.verticalNormalizedPosition = Mathf.Clamp01(start - y * .14f);
            }
            return;
        }
        int i = Array.IndexOf(tabs, current as SettingsButton);
        if (i >= 0)
        {
            if (y != 0)
            {
                int next = MenuSettings.Cycle(i, y, tabs.Length);
                if (next < pages.Length) Show(next);
                Focus(tabs[next]);
            }
            else if (i < pages.Length && x > 0) Activate(i);
            return;
        }
        i = Array.IndexOf(rows, current as SettingsButton);
        if (i < 0) { Focus(Default); return; }
        if (x != 0) Change((Option)i, x);
        else
        {
            lastRow = MenuSettings.Cycle(i, y, rows.Length);
            Focus(rows[lastRow]);
        }
    }

    private void Section(Transform parent, string title, float y, float lineX)
    {
        Text(parent, title, 516, y, 160, 33, Muted, false, .9f);
        Face(parent, "Separator", lineX, y, 1581 - lineX, 3, Muted, 1.5f);
    }

    private void BuildGraphics(Transform parent)
    {
        Section(parent, "DISPLAY", 229, 668);
        displayNotice = Text(parent, "", 686, 211, 895, 19, Paper);
        displayNotice.alignment = TextAlignmentOptions.Right;
        Section(parent, "QUALITY", 493, 681);
        Setting(parent, Option.Mode, "Display Mode", 254, 44);
        Setting(parent, Option.Resolution, "Resolution", 307, 44);
        Setting(parent, Option.Sync, "V-Sync", 360, 44);
        Setting(parent, Option.Limit, "Frame Limit", 414, 45);
        Setting(parent, Option.Overall, "Overall Quality", 519, 36);
        Setting(parent, Option.Scale, "Render Scale", 561, 36);
        Setting(parent, Option.Shadows, "Shadows", 603, 36);
        Setting(parent, Option.Textures, "Textures", 645, 36);
        Setting(parent, Option.Effects, "Effects", 687, 36);
        Setting(parent, Option.AA, "Anti-Aliasing", 729, 36);
        Setting(parent, Option.Post, "Post Processing", 771, 45);
    }

    private void Setting(Transform parent, Option option, string title, float y, float h)
    {
        int i = (int)option;
        bool compact = option >= Option.Overall;
        float rowWidth = pause ? 848 : 1070;
        float rowX = pause ? PauseRowX(y) : 517;
        var face = Face(parent, title, rowX, y, rowWidth, h, pause ? PauseRow : Row, 12, pause ? .15f : 0);
        var button = rows[i] = Button(face, () => Change(option, 1));
        var label = Text(face.transform, title, pause ? 30 : compact ? 44 : 38, h / 2 - 1, pause ? 435 : 505,
            pause ? compact ? 25 : 28 : compact ? 27 : 29, Paper, false, pause ? .95f : .89f);
        bool toggle = option == Option.Sync || option == Option.Post;
        float w = pause ? toggle ? 212 : 350 : toggle ? 268 : compact ? 422 : 440;
        float x = rowWidth - w - (pause || toggle ? 14 : 0);
        float height = Mathf.Min(44, h);
        var rail = Face(face.transform, "Selector", x, (h - height) / 2, w, height, Panel, height / 2, 0, 2.6f, Line);
        HighlightRow(button, face, rail, toggle);
        if (toggle)
        {
            bool Enabled() => option == Option.Sync ? MenuSettings.Sync : MenuSettings.Post;
            refresh[i] = ToggleFace(button, rail, Enabled);
            return;
        }
        button.clickAt = p => { if (p >= x) Change(option, p < x + w / 2 ? -1 : 1); };
        var left = Icon(rail.transform, 7, 30, height / 2, 29, Paper, true);
        var right = Icon(rail.transform, 7, w - 30, height / 2, 29, Paper);
        var value = Text(rail.transform, "", 48, height / 2 - 1, w - 96, 28, Paper, true);
        value.enableAutoSizing = true;
        value.fontSizeMax = pause ? compact ? 23 : 26 : compact ? 26 : 28;
        value.fontSizeMin = 18;
        refresh[i] = () =>
        {
            if (!pause && (option == Option.Scale || option == Option.AA))
                label.text = !MenuSettings.UseMenuTaa ? title : option == Option.Scale
                    ? $"{title} (Menu: {MenuSettings.MenuRenderPercent}%)" : $"{title} (Menu: TAA)";
            value.text = option switch
            {
                Option.Mode => DisplayMode.ModeName(ShownDisplay.mode),
                Option.Resolution => DisplayMode.Label(ShownDisplay.size),
                _ => MenuSettings.Value(option)
            };
            if (option == Option.Limit)
                label.color = value.color = left.color = right.color = MenuSettings.Sync ? Muted : Paper;
        };
    }

    private void HighlightRow(SettingsButton button, SettingsShape face, SettingsShape rail, bool toggle)
    {
        button.highlight = (focus, pressed) =>
        {
            rail.edge = focus ? Red : Line;
            rail.SetVerticesDirty();
            face.color = pressed ? Line : focus ? new Color32(60, 39, 52, 255) : pause ? PauseRow : Row;
            face.radius = focus && !toggle && !pause ? rail.rectTransform.rect.height / 2 : 12;
            face.edge = Red;
            face.stroke = focus ? 2 : 0;
            face.SetVerticesDirty();
        };
    }

    private Action ToggleFace(SettingsButton button, SettingsShape rail, Func<bool> enabled)
    {
        float x = rail.rectTransform.anchoredPosition.x;
        float w = rail.rectTransform.sizeDelta.x, height = rail.rectTransform.sizeDelta.y;
        float inset = pause ? 6 : 3;
        var fill = Face(rail.transform, "Active", inset, 3, w / 2 - inset, height - 6, Red,
            pause ? 13 : (height - 6) / 2, pause ? .18f : 0);
        if (pause) fill.bottom = RedShade;
        var off = Text(rail.transform, "OFF", 0, height / 2 - 1, w / 2, pause ? 23 : 28, Muted, true);
        var on = Text(rail.transform, "ON", w / 2, height / 2 - 1, w / 2, pause ? 23 : 28, Muted, true);
        button.clickAt = p =>
        {
            if (p >= x && p <= x + w && (p > x + w / 2) != enabled()) button.onClick.Invoke();
        };
        return () =>
        {
            bool active = enabled();
            fill.rectTransform.anchoredPosition = new Vector2(active ? w / 2 : inset, -3);
            off.color = active ? Muted : Color.white;
            on.color = active ? Color.white : Muted;
        };
    }

    private void Refresh()
    {
        foreach (var update in refresh) update();
        refreshDriving?.Invoke();
    }

    private void Change(Option option, int direction)
    {
        if (dialog.activeSelf) return;
        if (option == Option.Mode || option == Option.Resolution) Preview(option, direction);
        else { MenuSettings.Step(option, direction); Refresh(); }
    }

    private void BuildAudio(Transform parent)
    {
        var face = Face(parent, "SFX Volume", pause ? 646 : 517, pause ? 240 : 254, pause ? 846 : 1070, 56,
            pause ? PauseRow : Row, 12, pause ? .15f : 0);
        Text(face.transform, "SFX Volume", 38, 27, 420, 29, Paper);
        percent = Text(face.transform, "", pause ? 722 : 953, 27, 103, 28, Paper, true);
        var area = At(face.transform, "Volume", pause ? 290 : 522, 6, 418, 44);
        area.gameObject.AddComponent<Image>().color = Color.clear;
        slider = area.gameObject.AddComponent<Slider>();
        slider.navigation = new Navigation { mode = Navigation.Mode.Explicit };
        var track = Face(area, "Track", 9, 16, 400, 12, Line, 6);
        var fill = Face(track.transform, "Fill", 0, 0, 0, 0, Red, 6);
        Stretch(fill.rectTransform);
        var handle = Face(At(area, "Travel", 9, 3, 400, 38), "Handle focus", 0, 0, 22, 0, Color.white, 9);
        handle.rectTransform.pivot = new Vector2(.5f, 1);
        Face(handle.transform, "Handle", 2, 2, 18, 34, Paper, 7);
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        var colors = slider.colors;
        colors.normalColor = Color.clear;
        colors.selectedColor = colors.highlightedColor = Red;
        slider.colors = colors;
        slider.onValueChanged.AddListener(v =>
        {
            MenuSettings.SetVolume(v);
            percent.text = MenuSettings.Percent(v);
        });
    }
}
