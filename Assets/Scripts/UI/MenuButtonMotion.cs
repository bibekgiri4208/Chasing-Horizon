using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public sealed class MenuButtonMotion : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    ISelectHandler, IDeselectHandler, IPointerDownHandler, IPointerUpHandler
{
    private RectTransform rect;
    private Vector2 origin;
    private bool hovered, selected, pressed;

    private void Awake()
    {
        rect = (RectTransform)transform;
        origin = rect.anchoredPosition;
    }

    private void Update()
    {
        bool active = hovered || selected;
        float blend = 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime);
        rect.anchoredPosition = Vector2.Lerp(rect.anchoredPosition,
            origin + (active ? Vector2.right * 7f : Vector2.zero), blend);
        float scale = pressed ? 0.985f : active ? 1.018f : 1f;
        rect.localScale = Vector3.Lerp(rect.localScale, Vector3.one * scale, blend);
    }

    private void OnDisable()
    {
        hovered = selected = pressed = false;
        if (rect == null) return;
        rect.anchoredPosition = origin;
        rect.localScale = Vector3.one;
    }

    public void OnPointerEnter(PointerEventData e) => hovered = true;
    public void OnPointerExit(PointerEventData e) { hovered = false; pressed = false; }
    public void OnSelect(BaseEventData e) => selected = true;
    public void OnDeselect(BaseEventData e) => selected = false;
    public void OnPointerDown(PointerEventData e) => pressed = true;
    public void OnPointerUp(PointerEventData e) => pressed = false;
}
