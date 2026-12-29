using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

[DisallowMultipleComponent]
public sealed class MenuButtonMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler,
    IPointerUpHandler, IPointerClickHandler, ISubmitHandler, ISelectHandler, IDeselectHandler
{
    private RectTransform rect;
    private Selectable selectable;
    private MenuCardGraphic card;
    private MenuComicOutline outline;
    public Color focusOutlineColor;
    public bool suppressCardFocus;
    public bool hoverPrimaryCard;
    public bool selectOnHover;
    public bool immediateFocus;
    public Color hoverGraphicColor = Color.clear;
    private bool hoverGraphicApplied;
    private Color baseGraphicColor;
    private TMP_Text[] hoverLabels;
    private MenuIconGraphic[] hoverIcons;
    private RectTransform feedbackRect;
    private Vector3 restScale = Vector3.one;
    private CanvasGroup entranceGroup;
    private bool entranceEnabled, entering, pointerInside;
    private bool settled, lastActive, lastHover, lastPressed, lastPrimary;
    private float entranceDelay, entranceStarted, clickedAt = -1f;

    public void ConfigureEntrance(float delay)
    {
        entranceEnabled = true;
        entranceDelay = delay;
        // An existing CanvasGroup may belong to gameplay's locked/disabled
        // state. Only own a new per-control group, never overwrite that alpha.
        if (!entranceGroup && !GetComponent<CanvasGroup>())
            entranceGroup = gameObject.AddComponent<CanvasGroup>();
        if (rect && isActiveAndEnabled) BeginEntrance();
    }

    private void BeginEntrance()
    {
        settled = false;
        entering = true;
        entranceStarted = Time.unscaledTime;
        if (entranceGroup) entranceGroup.alpha = 0f;
    }

    private void OnEnable()
    {
        if (entranceEnabled) BeginEntrance();
    }

    public void SetRestPosition(Vector2 position)
    {
        settled = false;
        rect = (RectTransform)transform;
        origin = position;
        rect.anchoredPosition = position;
        offsetVelocity = Vector2.zero;
        animatedOffset = Vector2.zero;
    }

    public void SyncBaseGraphicColor(Color color)
    {
        settled = false;
        baseGraphicColor = color;
        if (!hoverGraphicApplied && selectable && selectable.targetGraphic)
            selectable.targetGraphic.color = color;
    }

    // Runtime-built rows add their content after this component's Awake.
    public void UseRedHover()
    {
        settled = false;
        suppressCardFocus = true;
        hoverPrimaryCard = true;
        hoverGraphicColor = Color.clear;
        hoverLabels = GetComponentsInChildren<TMP_Text>(true);
        hoverIcons = GetComponentsInChildren<MenuIconGraphic>(true);
    }

    private Vector2 origin;
    private Vector2 offsetVelocity;
    private Vector2 animatedOffset;
    private float scaleVelocity;
    private float focusVelocity;
    private float focus;
    private bool pressed;
    private bool CanFocus => isActiveAndEnabled && selectable && selectable.gameObject.activeInHierarchy &&
        selectable.enabled && selectable.IsInteractable();

    private void Awake()
    {
        rect = (RectTransform)transform;
        origin = rect.anchoredPosition;
        selectable = GetComponent<Selectable>();
        if (selectable)
        {
            // Keep Unity's pointer tint neutral; this component owns hover
            // motion, selection styling and keyboard/gamepad focus feedback.
            ColorBlock colors = selectable.colors;
            colors.highlightedColor = colors.normalColor;
            selectable.colors = colors;
        }
        card = GetComponent<MenuCardGraphic>();
        feedbackRect = card ? rect : selectable && selectable.targetGraphic ? selectable.targetGraphic.rectTransform : null;
        if (feedbackRect) restScale = feedbackRect.localScale;
        if (card && hoverPrimaryCard)
        {
            hoverLabels = GetComponentsInChildren<TMP_Text>(true);
            hoverIcons = GetComponentsInChildren<MenuIconGraphic>(true);
        }
        if (card || !selectable || !selectable.targetGraphic) return;

        // Sliders, toggles, and solid swatches use a two-tone comic outline
        // instead of the vector card's painted focus band.
        Outline legacy = selectable.targetGraphic.GetComponent<Outline>();
        if (legacy) legacy.enabled = false;
        outline = selectable.targetGraphic.GetComponent<MenuComicOutline>();
        if (!outline) outline = selectable.targetGraphic.gameObject.AddComponent<MenuComicOutline>();
        outline.SetInsideColor(focusOutlineColor.a > 0f ? focusOutlineColor : RallyMenuTheme.FocusOutline);
        outline.SetIntensity(0f);
    }

    private void LateUpdate()
    {
        var events = EventSystem.current;
        bool selected = events && events.currentSelectedGameObject == gameObject;
        bool interactive = (selected || pointerInside || pressed) && CanFocus;
        bool active = selected && interactive;
        bool hover = entranceEnabled && interactive && pointerInside;
        bool down = pressed && interactive;
        bool primary = card && card.primary;
        // Selection and equipped state can change without a pointer event.
        if (settled && active == lastActive && hover == lastHover &&
            down == lastPressed && primary == lastPrimary) return;
        lastActive = active;
        lastHover = hover;
        lastPressed = down;
        lastPrimary = primary;

        // Damped motion keeps the same authored endpoints but removes the
        // first-frame snap when focus moves between gamepad, keys, and mouse.
        float delta = Mathf.Min(Time.unscaledDeltaTime, .05f);
        Vector2 targetOffset = active ? Vector2.right * 7f : hover ? Vector2.right * 3f : Vector2.zero;
        float targetScale = down ? (entranceEnabled ? .965f : .985f) :
            active ? 1.018f : hover ? 1.01f : 1f;
        float targetFocus = active ? 1f : 0f;
        float entrance = 1f;
        if (entering)
        {
            float t = Mathf.Clamp01((Time.unscaledTime - entranceStarted - entranceDelay) / .28f);
            entrance = 1f - Mathf.Pow(1f - t, 3f);
            if (entranceGroup) entranceGroup.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 1.35f));
            if (t >= 1f) entering = false;
        }
        float click = clickedAt < 0f ? 1f : Mathf.Clamp01((Time.unscaledTime - clickedAt) / .22f);
        settled = !entering && click >= 1f;
        float rebound = click >= 1f ? 0f : Mathf.Sin(click * Mathf.PI) * .025f;
        if (card)
        {
            animatedOffset = Vector2.SmoothDamp(animatedOffset, targetOffset,
                ref offsetVelocity, .12f, 300f, delta);
            if ((animatedOffset - targetOffset).sqrMagnitude < .000001f && offsetVelocity.sqrMagnitude < .0004f)
            {
                animatedOffset = targetOffset;
                offsetVelocity = Vector2.zero;
            }
            else settled = false;
            // Keep entrance translation separate from the damped focus state.
            rect.anchoredPosition = origin + animatedOffset + Vector2.left * (18f * (1f - entrance));
        }
        if (feedbackRect && (card || entranceEnabled))
        {
            float current = restScale.x != 0f ? feedbackRect.localScale.x / restScale.x : 1f;
            float scale = Mathf.SmoothDamp(current, targetScale + rebound,
                ref scaleVelocity, .08f, 8f, delta);
            if (Mathf.Abs(scale - targetScale) < .00001f && Mathf.Abs(scaleVelocity) < .0003f && click >= 1f)
            {
                scale = targetScale;
                scaleVelocity = 0f;
            }
            else settled = false;
            feedbackRect.localScale = restScale * scale;
        }
        focus = immediateFocus ? targetFocus :
            Mathf.SmoothDamp(focus, targetFocus, ref focusVelocity, .11f, 8f, delta);
        if (Mathf.Abs(focus - targetFocus) < .0001f && Mathf.Abs(focusVelocity) < .002f)
        {
            focus = targetFocus;
            focusVelocity = 0f;
        }
        else settled = false;
        if (card)
        {
            card.SetFocus(suppressCardFocus ? 0f : focus);
            if (hoverPrimaryCard)
            {
                card.SetHovered(active || (hover && !card.navigationCard && !selectOnHover));
                Color contentColor = card.PrimaryLook ? Color.white : RallyMenuTheme.Ink;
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
            if (focusOutlineColor.a > 0f) outline.SetInsideColor(focusOutlineColor);
            outline.SetIntensity(hoverPrimaryCard ? 0f : focus);
        }
    }

    private void OnDisable()
    {
        settled = false;
        pressed = false;
        pointerInside = false;
        entering = false;
        clickedAt = -1f;
        if (entranceGroup) entranceGroup.alpha = 1f;
        offsetVelocity = Vector2.zero;
        animatedOffset = Vector2.zero;
        scaleVelocity = focusVelocity = 0f;
        focus = 0f;
        if (card)
        {
            card.SetFocus(0f);
            card.SetHovered(false);
            if (hoverPrimaryCard)
            {
                Color contentColor = card.PrimaryLook ? Color.white : RallyMenuTheme.Ink;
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
        if (outline) outline.SetIntensity(0f);
        if (rect && card) rect.anchoredPosition = origin;
        if (feedbackRect) feedbackRect.localScale = restScale;
    }

    private void SetImmediateFocus(bool active)
    {
        settled = false;
        if (!immediateFocus) return;
        focus = active ? 1f : 0f;
        focusVelocity = 0f;
        if (card) card.SetFocus(suppressCardFocus ? 0f : focus);
        else if (outline)
        {
            if (focusOutlineColor.a > 0f) outline.SetInsideColor(focusOutlineColor);
            outline.SetIntensity(hoverPrimaryCard ? 0f : focus);
        }
    }

    public void OnSelect(BaseEventData e) => SetImmediateFocus(CanFocus);
    public void OnDeselect(BaseEventData e) => SetImmediateFocus(false);
    public void OnPointerExit(PointerEventData e)
    {
        pointerInside = false;
        pressed = false;
    }
    public void OnPointerEnter(PointerEventData e)
    {
        pointerInside = CanFocus;
        // Navigation and game modes share one highlight across input devices.
        // Other submenus retain their existing preview/selection behavior.
        if (card && (card.navigationCard || selectOnHover) && CanFocus && EventSystem.current)
            EventSystem.current.SetSelectedGameObject(gameObject, e);
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (e.button == PointerEventData.InputButton.Left && CanFocus) pressed = true;
    }

    public void OnPointerUp(PointerEventData e) => pressed = false;
    public void OnPointerClick(PointerEventData e)
    {
        if (e.button == PointerEventData.InputButton.Left) Rebound();
    }

    public void OnSubmit(BaseEventData e) => Rebound();

    private void Rebound()
    {
        if (!entranceEnabled || !CanFocus) return;
        settled = false;
        clickedAt = Time.unscaledTime;
    }
}
