using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

[DisallowMultipleComponent]
public sealed class MenuButtonMotion : MonoBehaviour, IPointerExitHandler, IPointerDownHandler,
    IPointerUpHandler
{
    private RectTransform rect;
    private Selectable selectable;
    private Button button;
    private MenuCardGraphic card;
    private Outline outline;
    private Color outlineColor;
    public Color focusOutlineColor;
    public bool suppressCardFocus;
    public bool hoverPrimaryCard;
    public Color hoverGraphicColor = Color.clear;
    private bool hoverGraphicApplied;
    private Color baseGraphicColor;
    private TMP_Text[] hoverLabels;
    private MenuIconGraphic[] hoverIcons;

    public void SyncBaseGraphicColor(Color color)
    {
        baseGraphicColor = color;
        if (!hoverGraphicApplied && selectable && selectable.targetGraphic)
            selectable.targetGraphic.color = color;
    }
    private Vector2 origin;
    private Vector2 offsetVelocity;
    private float scaleVelocity;
    private float focusVelocity;
    private float focus;
    private bool pressed;
    private bool CanFocus => isActiveAndEnabled && selectable && selectable.gameObject.activeInHierarchy &&
        selectable.enabled && selectable.interactable;

    private void Awake()
    {
        rect = (RectTransform)transform;
        origin = rect.anchoredPosition;
        selectable = GetComponent<Selectable>();
        button = selectable as Button;
        if (selectable)
        {
            // Mouse movement only highlights through Unity's built-in color
            // tint. Keep that tint neutral; selection and keyboard/gamepad
            // focus are shown by this component's own motion and focus band.
            ColorBlock colors = selectable.colors;
            colors.highlightedColor = colors.normalColor;
            selectable.colors = colors;
        }
        card = GetComponent<MenuCardGraphic>();
        if (card && hoverPrimaryCard)
        {
            hoverLabels = GetComponentsInChildren<TMP_Text>(true);
            hoverIcons = GetComponentsInChildren<MenuIconGraphic>(true);
        }
        if (card || !selectable || !selectable.targetGraphic) return;

        // Sliders, toggles, and solid swatches use a soft outline instead of
        // the vector card's painted focus band.
        outlineColor = focusOutlineColor.a > 0f ? focusOutlineColor : RallyMenuTheme.Focus;
        outline = selectable.targetGraphic.GetComponent<Outline>();
        if (!outline) outline = selectable.targetGraphic.gameObject.AddComponent<Outline>();
        outline.effectColor = outlineColor;
        outline.effectDistance = new Vector2(6, 6);
        outline.enabled = false;
    }

    private void LateUpdate()
    {
        var selection = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
        bool active = CanFocus && selection == gameObject;

        // Damped motion keeps the same authored endpoints but removes the
        // first-frame snap when focus moves between gamepad, keys, and mouse.
        float delta = Mathf.Min(Time.unscaledDeltaTime, .05f);
        Vector2 targetOffset = active ? Vector2.right * 7f : Vector2.zero;
        float targetScale = pressed ? .985f : active ? 1.018f : 1f;
        float targetFocus = active ? 1f : 0f;
        if (card)
        {
            rect.anchoredPosition = Vector2.SmoothDamp(rect.anchoredPosition, origin + targetOffset,
                ref offsetVelocity, .12f, 64f, delta);
            float scale = Mathf.SmoothDamp(rect.localScale.x, targetScale, ref scaleVelocity, .1f, 6f, delta);
            rect.localScale = Vector3.one * scale;
        }
        focus = Mathf.SmoothDamp(focus, targetFocus, ref focusVelocity, .11f, 8f, delta);
        if (card)
        {
            card.SetFocus(suppressCardFocus ? 0f : focus);
            if (hoverPrimaryCard)
            {
                card.SetHovered(active);
                Color contentColor = active || card.primary ? Color.white : RallyMenuTheme.Ink;
                if (hoverLabels != null)
                    foreach (TMP_Text label in hoverLabels)
                        if (label) label.color = contentColor;
                if (hoverIcons != null)
                    foreach (MenuIconGraphic icon in hoverIcons)
                        if (icon) icon.color = contentColor;
            }
            if (hoverGraphicColor.a > 0f)
            {
                if (active)
                {
                    if (!hoverGraphicApplied)
                    {
                        baseGraphicColor = selectable.targetGraphic.color;
                        hoverGraphicApplied = true;
                    }
                    selectable.targetGraphic.color = hoverGraphicColor;
                }
                else if (hoverGraphicApplied)
                {
                    selectable.targetGraphic.color = baseGraphicColor;
                    hoverGraphicApplied = false;
                }
            }
        }
        else if (outline)
        {
            if (focusOutlineColor.a > 0f) outlineColor = focusOutlineColor;
            outline.enabled = focus > .002f;
            outline.effectColor = new Color(outlineColor.r, outlineColor.g, outlineColor.b, outlineColor.a * focus);
        }
    }

    private void OnDisable()
    {
        pressed = false;
        offsetVelocity = Vector2.zero;
        scaleVelocity = focusVelocity = 0f;
        focus = 0f;
        if (card)
        {
            card.SetFocus(0f);
            card.SetHovered(false);
            if (hoverPrimaryCard)
            {
                Color contentColor = card.primary ? Color.white : RallyMenuTheme.Ink;
                if (hoverLabels != null)
                    foreach (TMP_Text label in hoverLabels)
                        if (label) label.color = contentColor;
                if (hoverIcons != null)
                    foreach (MenuIconGraphic icon in hoverIcons)
                        if (icon) icon.color = contentColor;
            }
            if (hoverGraphicApplied && selectable && selectable.targetGraphic)
            {
                selectable.targetGraphic.color = baseGraphicColor;
                hoverGraphicApplied = false;
            }
        }
        if (outline)
        {
            outline.enabled = false;
            outline.effectColor = outlineColor;
        }
        if (!rect || !card) return;
        rect.anchoredPosition = origin;
        rect.localScale = Vector3.one;
    }

    public void OnPointerExit(PointerEventData e) => pressed = false;
    public void OnPointerDown(PointerEventData e) => pressed = true;
    public void OnPointerUp(PointerEventData e) => pressed = false;
}
