using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class MenuTextBoundsAssertions
{
    public static int GlyphChecks { get; private set; }

    public static void Check(TextMeshProUGUI label)
    {
        if (!label.gameObject.activeInHierarchy || string.IsNullOrEmpty(label.text)) return;
        label.ForceMeshUpdate(true, true);
        var card = label.transform.parent ? label.transform.parent.GetComponent<MenuCardGraphic>() : null;
        var frame = FindFrame(label.transform);
        bool header = card && label.name == "Heading";
        for (int index = 0; index < label.textInfo.characterCount; index++)
        {
            var character = label.textInfo.characterInfo[index];
            if (!character.isVisible) continue;
            Vector3[] vertices = label.textInfo.meshInfo[character.materialReferenceIndex].vertices;
            for (int corner = 0; corner < 4; corner++)
            {
                Vector3 local = vertices[character.vertexIndex + corner];
                Vector3 world = label.transform.TransformPoint(local);
                Require(Contains(label.rectTransform.rect, local, .75f), label,
                    "italic glyph quad escapes its text rectangle", character.character);
                if (card)
                {
                    Vector3 p = card.transform.InverseTransformPoint(world);
                    Require(Contains(MenuTextLayout.CardContentRect(card), p, .75f), label,
                        "glyph overlaps an icon or angled button border", character.character);
                }
                if (!header && frame && VisibleThroughMasks(label.transform, world))
                    Require(frame.ContainsContentPoint(frame.transform.InverseTransformPoint(world)), label,
                        "glyph crosses the menu's painted inner border", character.character);
                GlyphChecks++;
            }
        }
    }

    private static GaragePanelGraphic FindFrame(Transform label)
    {
        for (Transform owner = label.parent; owner; owner = owner.parent)
            foreach (Transform child in owner)
                if (child.TryGetComponent<GaragePanelGraphic>(out var graphic) &&
                    (graphic.profile == GaragePanelGraphic.Profile.Garage ||
                     graphic.profile == GaragePanelGraphic.Profile.Customize))
                    return graphic;
        return null;
    }

    private static bool VisibleThroughMasks(Transform label, Vector3 world)
    {
        foreach (var mask in label.GetComponentsInParent<RectMask2D>())
            if (mask.isActiveAndEnabled && !mask.rectTransform.rect.Contains(mask.transform.InverseTransformPoint(world)))
                return false;
        return true;
    }

    private static bool Contains(Rect rect, Vector2 point, float tolerance) =>
        point.x >= rect.xMin - tolerance && point.x <= rect.xMax + tolerance &&
        point.y >= rect.yMin - tolerance && point.y <= rect.yMax + tolerance;

    private static void Require(bool value, TMP_Text label, string message, char character)
    {
        if (value) return;
        throw new InvalidOperationException(message + ": " + label.transform.parent.name + "/" + label.name +
            " = " + label.text + " (character " + character + ", font size " + label.fontSize + ").");
    }
}
