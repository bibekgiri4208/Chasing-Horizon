using UnityEngine;
using UnityEngine.UI;

public static class RallyMenuTheme
{
    public static readonly Color Ink = new Color32(15, 22, 25, 255);
    public static readonly Color Paper = new Color32(235, 231, 225, 255);
    public static readonly Color Panel = new Color32(15, 22, 28, 242);
    public static readonly Color Accent = new Color32(229, 29, 62, 255);
    public static readonly Color Control = new Color32(66, 77, 85, 255);
    public static readonly Color Focus = new Color32(255, 211, 101, 255);
    public static readonly Color FocusOutline = new Color32(255, 255, 255, 255);

    public static Button AddCardButton(RectTransform rect, bool primary)
    {
        var graphic = rect.gameObject.AddComponent<MenuCardGraphic>();
        graphic.primary = primary;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = graphic;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        // Pointer movement must not brighten a button. Selection remains
        // visible through MenuButtonMotion's focus band and motion.
        colors.highlightedColor = colors.normalColor;
        colors.selectedColor = new Color(1.08f, 1.08f, 1.08f);
        colors.pressedColor = new Color(.88f, .88f, .88f);
        colors.fadeDuration = .1f;
        button.colors = colors;
        rect.gameObject.AddComponent<MenuButtonMotion>();
        return button;
    }
}
