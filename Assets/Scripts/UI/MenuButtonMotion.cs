using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class MenuButtonMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerMoveHandler, ISelectHandler, IPointerDownHandler, IPointerUpHandler
{
    private static MenuButtonMotion pointerTarget;
    private static GameObject selectionAtHover;
    private RectTransform rect;
    private Vector2 origin;
    private Button button;
    private MenuCardGraphic card;
    private Outline rectangularOutline;
    private bool pressed;
    private bool CanFocus => isActiveAndEnabled && button && button.IsInteractable();

    private void Awake()
    {
        rect = (RectTransform)transform;
        origin = rect.anchoredPosition;
        button = GetComponent<Button>();
        card = GetComponent<MenuCardGraphic>();
        // The Settings Back button uses a plain Image, not a vector card.
        if (!card && button && button.targetGraphic is Image image)
        {
            rectangularOutline = image.gameObject.AddComponent<Outline>();
            rectangularOutline.effectColor = RallyMenuTheme.Focus;
            rectangularOutline.effectDistance = new Vector2(6, 6);
            rectangularOutline.enabled = false;
        }
    }

    private void LateUpdate()
    {
        var selection = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
        if (pointerTarget && selection != selectionAtHover && selection != pointerTarget.gameObject)
            ClearPointerTarget();
        bool active = CanFocus && (pointerTarget && pointerTarget.CanFocus
            ? pointerTarget == this
            : selection == gameObject);
        SetOutline(active);
        if (!card) return;

        float blend = 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime);
        rect.anchoredPosition = Vector2.Lerp(rect.anchoredPosition,
            origin + (active ? Vector2.right * 7f : Vector2.zero), blend);
        float scale = pressed ? 0.985f : active ? 1.018f : 1f;
        rect.localScale = Vector3.Lerp(rect.localScale, Vector3.one * scale, blend);
    }

    private void OnDisable()
    {
        if (pointerTarget == this) ClearPointerTarget();
        pressed = false;
        SetOutline(false);
        if (!rect || !card) return;
        rect.anchoredPosition = origin;
        rect.localScale = Vector3.one;
    }

    private void SetOutline(bool visible)
    {
        if (card) card.SetFocused(visible);
        if (rectangularOutline && rectangularOutline.enabled != visible)
            rectangularOutline.enabled = visible;
    }

    public void OnPointerEnter(PointerEventData e)
    {
        if (!CanFocus) return;
        pointerTarget = this;
        selectionAtHover = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
    }

    public void OnPointerMove(PointerEventData e)
    {
        if (e.IsPointerMoving()) OnPointerEnter(e);
    }

    public void OnPointerExit(PointerEventData e)
    {
        if (pointerTarget == this) ClearPointerTarget();
        pressed = false;
    }

    public void OnSelect(BaseEventData e)
    {
        // Keyboard/gamepad selection takes over until the mouse moves again.
        if (!(e is PointerEventData)) ClearPointerTarget();
    }

    private static void ClearPointerTarget()
    {
        pointerTarget = null;
        selectionAtHover = null;
    }

    public void OnPointerDown(PointerEventData e) => pressed = true;
    public void OnPointerUp(PointerEventData e) => pressed = false;
}
