using TMPro;
using UnityEngine;

// Shared authored/runtime text gutters. Fit to the visible card face, not its
// full rectangular hit target, and leave real room for the native italic ink.
public static class MenuTextLayout
{
    private static readonly Vector3[] Corners = new Vector3[4];

    public static Rect CardContentRect(MenuCardGraphic card)
    {
        Rect r = card.rectTransform.rect;
        float left = Mathf.Max(16, r.width * .10f);
        float right = Mathf.Max(22, r.width * .12f);
        float vertical = Mathf.Max(6, r.height * .10f);
        if (card.navigationCard) left = Mathf.Max(left, r.width * .34f);
        foreach (Transform child in card.transform)
        {
            if (!child.TryGetComponent<MenuIconGraphic>(out var icon)) continue;
            icon.rectTransform.GetWorldCorners(Corners);
            for (int i = 0; i < Corners.Length; i++)
                left = Mathf.Max(left, card.transform.InverseTransformPoint(Corners[i]).x - r.xMin + 14);
        }
        return Rect.MinMaxRect(r.xMin + left, r.yMin + vertical, r.xMax - right, r.yMax - vertical);
    }

    public static void ApplyLabel(TMP_Text label)
    {
        if (!(label is TextMeshProUGUI)) return;
        float maximum = label.enableAutoSizing ? label.fontSizeMax : label.fontSize;
        if (label.name == "Heading" && label.transform.parent &&
            label.transform.parent.GetComponent<MenuCardGraphic>()) maximum = Mathf.Min(maximum, 52);
        float vertical = Mathf.Clamp(maximum * .08f, 2, 6);
        label.margin = new Vector4(8, vertical, 12, vertical);
        label.overflowMode = TextOverflowModes.Ellipsis; // Last resort only; normal text auto-fits in full.
        var parent = label.transform.parent;
        if (!parent || !parent.TryGetComponent<MenuCardGraphic>(out var card)) return;
        Rect parentRect = card.rectTransform.rect;
        Rect content = CardContentRect(card);
        var rect = label.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = content.min - parentRect.min;
        rect.offsetMax = content.max - parentRect.max;
        if (label.name == "Heading")
        {
            label.alignment = TextAlignmentOptions.Left;
            label.fontSizeMax = Mathf.Min(maximum, 52);
            label.fontSizeMin = Mathf.Min(label.fontSizeMin, label.fontSizeMax * .55f);
        }
    }

    public static void ApplyCard(RectTransform card)
    {
        foreach (Transform child in card)
            if (child.TryGetComponent<TMP_Text>(out var label)) ApplyLabel(label);
    }

    public static void ApplyMenu(MainMenuController menu)
    {
        foreach (var label in menu.GetComponentsInChildren<TMP_Text>(true)) ApplyLabel(label);
        // These captions occupy the narrow upper shoulder of the angular panel,
        // not the full width available farther down beside the option well.
        Place(menu.customizeCarName, 143, 309, 365, 65, 44);
        Place(menu.upgradeCarName, 143, 309, 365, 65, 44);
        Place(menu.garageInfo, 147, 376, 380, 34, 24);
        if (menu.customizeHeading) RallyMenuTheme.FitText(menu.customizeHeading, 34);
        if (menu.customizeOption)
        {
            var rect = menu.customizeOption.rectTransform;
            rect.sizeDelta = new Vector2(288, rect.sizeDelta.y);
            RallyMenuTheme.FitText(menu.customizeOption, 23);
        }
        Place(menu.upgradeDescription, 397, 626, 282, 76, 20);
    }

    private static void Place(TMP_Text label, float x, float y, float width, float height, float size)
    {
        if (!label) return;
        var rect = label.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        RallyMenuTheme.FitText(label, size);
    }
}
