using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class GaragePanelGraphic : MaskableGraphic
{
    public enum Profile { Garage, Customize, Recess, Thumbnail, StockLivery, StripeLivery, SlashLivery, Dot }
    public Profile profile;
    private Color factoryPaint = Color.red;
    private bool pandaPaint;
    private RawImage wrapSwatch;

    public void SetLiverySwatch(GarageCar car, int option)
    {
        int style = GarageLivery.VisualStyle(car, option);
        profile = style == 1 ? Profile.StripeLivery : style == 2 ? Profile.SlashLivery : Profile.StockLivery;
        factoryPaint = GarageLivery.FactoryColor(car);
        pandaPaint = style == 0 && car == GarageCar.Tofu86;
        if (style >= 3 && !wrapSwatch)
        {
            var art = new GameObject("Wrap artwork", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            art.layer = gameObject.layer;
            var rect = (RectTransform)art.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(7, 7);
            rect.offsetMax = new Vector2(-7, -7);
            wrapSwatch = art.GetComponent<RawImage>();
            wrapSwatch.raycastTarget = false;
        }
        if (wrapSwatch)
        {
            wrapSwatch.gameObject.SetActive(style >= 3);
            if (style >= 3)
            {
                wrapSwatch.texture = GarageLivery.Atlas;
                wrapSwatch.uvRect = GarageLivery.SwatchRect(style);
            }
        }
        SetVerticesDirty();
    }

    // Rounded silhouettes traced in the same 1672 x 941 design space as the menu.
    private static readonly Vector2[] Garage = Points(
        83,0, 458,0, 477,5, 491,20, 568,143, 578,165, 578,187, 526,394,
        541,413, 550,432, 550,467, 539,496, 524,511, 504,519, 32,519,
        14,515, 4,504, 0,482, 7,443, 23,376, 23,354, 10,334, 6,316,
        10,281, 28,78, 32,47, 44,20, 59,7);
    private static readonly Vector2[] Customize = Points(
        83,0, 440,0, 461,5, 476,16, 510,63, 528,76, 611,76, 639,84, 654,105,
        712,238, 722,258, 716,280, 650,523, 643,542, 628,556, 610,562,
        44,562, 24,559, 9,548, 2,531, 0,510, 14,91, 23,52, 38,23, 56,6);
    private static readonly Vector2[] Recess = Points(20,0, 320,0, 333,3, 340,12, 342,26,
        330,168, 326,182, 317,190, 303,193, 17,193, 6,189, 0,177, 0,163,
        9,26, 12,11);
    private static readonly Vector2[] Thumbnail = Points(46,0, 346,0, 356,3, 361,10, 360,19,
        332,119, 326,128, 315,133, 12,133, 3,129, 0,122, 1,113, 28,17, 36,5);
    private static readonly Vector2[] Tile = Points(11,0, 72,0, 79,4, 82,12, 79,107, 75,117,
        68,121, 9,121, 2,117, 0,109, 3,13, 6,5);
    private static readonly Vector2[] Stripe = Points(5,94, 80,19, 80,40, 4,116);
    private static readonly Vector2[] FineStripe = Points(9,119, 79,49, 79,58, 18,119);
    private static readonly Vector2[] Slash = Points(6,81, 79,17, 61,48, 78,37, 67,61, 5,112, 24,86);
    private static readonly Vector2[] Panda = Points(7,81, 76,64, 75,105, 70,114, 10,114, 7,106);

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        switch (profile)
        {
            case Profile.Garage: Frame(vh, Garage, 578, 519); break;
            case Profile.Customize: Frame(vh, Customize, 722, 562); break;
            case Profile.Recess:
                Layer(vh, Recess, 342, 193, 0f, new Color32(74, 82, 88, 255), new Color32(48, 56, 62, 255));
                Layer(vh, Recess, 342, 193, 2.5f, new Color32(26, 33, 38, 255), new Color32(32, 39, 44, 255));
                break;
            case Profile.Thumbnail:
                Layer(vh, Thumbnail, 361, 133, 0f, Color.white, Color.white);
                break;
            case Profile.Dot:
                var r = rectTransform.rect;
                vh.AddVert(r.center, color, Vector2.zero);
                for (int i = 0; i < 24; i++)
                {
                    float angle = i * Mathf.PI / 12f;
                    vh.AddVert(r.center + Vector2.Scale(r.size * .5f, new Vector2(Mathf.Cos(angle), Mathf.Sin(angle))), color, Vector2.zero);
                    vh.AddTriangle(0, i + 1, (i + 1) % 24 + 1);
                }
                break;
            default:
                Layer(vh, Tile, 82, 121, 0f, Color.white, Color.white);
                Color top = profile == Profile.StockLivery ? Color.Lerp(factoryPaint, Color.white, .07f) : (Color)new Color32(31, 38, 44, 255);
                Color bottom = profile == Profile.StockLivery ? Color.Lerp(factoryPaint, Color.black, .21f) : (Color)new Color32(17, 24, 29, 255);
                Layer(vh, Tile, 82, 121, 3f, top, bottom, false);
                if (pandaPaint)
                    Layer(vh, Panda, 82, 121, 0f, new Color32(48, 53, 56, 255), new Color32(36, 40, 44, 255), false);
                if (profile == Profile.StripeLivery)
                {
                    Layer(vh, Stripe, 82, 121, 0f, RallyMenuTheme.Paper, RallyMenuTheme.Paper, false);
                    Layer(vh, FineStripe, 82, 121, 0f, RallyMenuTheme.Paper, RallyMenuTheme.Paper, false);
                }
                if (profile == Profile.SlashLivery)
                    Layer(vh, Slash, 82, 121, 0f, RallyMenuTheme.Accent, RallyMenuTheme.Accent, false);
                break;
        }
    }

    private void Frame(VertexHelper vh, Vector2[] points, float width, float height)
    {
        Layer(vh, points, width, height, 0f, new Color32(15, 16, 20, 255), new Color32(15, 16, 20, 255));
        Layer(vh, points, width, height, 4f, new Color32(222, 18, 54, 255), new Color32(251, 13, 55, 255));
        Layer(vh, points, width, height, 14f, new Color32(217, 224, 225, 255), new Color32(232, 232, 220, 255));
        Layer(vh, points, width, height, 16f, new Color32(33, 40, 46, 255), new Color32(21, 29, 33, 255));
    }

    private void Layer(VertexHelper vh, Vector2[] points, float width, float height, float inset,
        Color top, Color bottom, bool tint = true)
    {
        Rect r = rectTransform.rect;
        r = Rect.MinMaxRect(r.xMin + inset, r.yMin + inset, r.xMax - inset, r.yMax - inset);
        if (tint) { top *= color; bottom *= color; }
        int start = vh.currentVertCount;
        foreach (var p in points)
            vh.AddVert(new Vector2(r.xMin + p.x / width * r.width, r.yMax - p.y / height * r.height),
                Color.Lerp(top, bottom, p.y / height), Vector2.zero);
        float area = 0f;
        for (int i = 0; i < points.Length; i++) area += Cross(points[i], points[(i + 1) % points.Length]);
        var indices = new List<int>(points.Length);
        for (int i = 0; i < points.Length; i++) indices.Add(area > 0f ? i : points.Length - 1 - i);
        while (indices.Count > 2)
        {
            bool clipped = false;
            for (int i = 0; i < indices.Count; i++)
            {
                int a = indices[(i + indices.Count - 1) % indices.Count], b = indices[i], c = indices[(i + 1) % indices.Count];
                if (Side(points[a], points[b], points[c]) <= 0f) continue;
                bool contains = false;
                foreach (int p in indices)
                {
                    if (p != a && p != b && p != c && Side(points[a], points[b], points[p]) >= 0f &&
                        Side(points[b], points[c], points[p]) >= 0f && Side(points[c], points[a], points[p]) >= 0f)
                    {
                        contains = true;
                        break;
                    }
                }
                if (contains) continue;
                vh.AddTriangle(start + a, start + b, start + c);
                indices.RemoveAt(i);
                clipped = true;
                break;
            }
            if (!clipped) break;
        }
    }

    private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    private static float Side(Vector2 a, Vector2 b, Vector2 p) => Cross(b - a, p - a);

    private static Vector2[] Points(params float[] values)
    {
        var points = new Vector2[values.Length / 2];
        for (int i = 0; i < points.Length; i++) points[i] = new Vector2(values[2 * i], values[2 * i + 1]);
        return points;
    }
}
