using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Shared visual language for overlays; doesn't touch either scene's camera.
internal sealed class SessionOverlay
{
    public static readonly Color Paper = new Color32(244, 241, 234, 255);
    public static readonly Color Muted = new Color32(173, 186, 194, 255);
    public static readonly Color Red = new Color32(235, 38, 71, 255);
    public static readonly Color Track = new Color32(50, 62, 72, 255);
    private const int TextDensity = 3;

    public readonly RectTransform Root, Frame;
    private readonly Font font;

    public SessionOverlay(string name, Transform parent, Font font, Color background)
    {
        var uiFont = TMP_Settings.defaultFontAsset;
        this.font = font ? font : uiFont && uiFont.sourceFontFile ?
            uiFont.sourceFontFile : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        var go = new GameObject(name, typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(parent, false);
        Root = (RectTransform)go.transform;
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1672, 941);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        var scrim = Box("Backdrop", Root, 0, 0, 0, 0, background);
        scrim.raycastTarget = true;
        scrim.rectTransform.anchorMin = Vector2.zero;
        scrim.rectTransform.anchorMax = Vector2.one;
        Frame = Rect("Design Frame", Root, -836, -470.5f, 1672, 941);
        Frame.anchorMin = Frame.anchorMax = new Vector2(.5f,.5f);
    }

    public static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
    {
        var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
        r.anchoredPosition = new Vector2(x, -y);
        r.sizeDelta = new Vector2(w, h);
        return r;
    }

    public static Image Box(string name, Transform parent, float x, float y, float w, float h, Color color)
    {
        var image = Rect(name, parent, x, y, w, h).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    public Text Label(string name, Transform parent, string value, float x, float y, float w, float h,
        int size, Color color, TextAnchor alignment = TextAnchor.MiddleLeft)
    {
        var r = Rect(name, parent, x, y, w * TextDensity, h * TextDensity);
        r.localScale = Vector3.one / TextDensity;
        var label = r.gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = size * TextDensity;
        label.alignment = alignment;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.color = color;
        label.text = value;
        label.raycastTarget = false;
        return label;
    }

}
