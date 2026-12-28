using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class SettingsButton : Button, IPointerMoveHandler
{
    public System.Action<float> clickAt;
    public System.Action<bool, bool> highlight;
    public bool Focused => currentSelectionState is SelectionState.Selected or SelectionState.Pressed;

    // A parked mouse must not leave a second highlighted row or steal focus
    // when a page or confirmation opens beneath the cursor.
    public void OnPointerMove(PointerEventData e)
    {
        if (e.delta.sqrMagnitude > 0 && !e.dragging && IsInteractable() && EventSystem.current &&
            EventSystem.current.currentSelectedGameObject != gameObject)
            EventSystem.current.SetSelectedGameObject(gameObject, e);
    }

    protected override void DoStateTransition(SelectionState state, bool instant)
    {
        if (!gameObject.activeInHierarchy) return;
        highlight?.Invoke(Focused, state == SelectionState.Pressed);
    }

    public override void OnPointerClick(PointerEventData e)
    {
        if (clickAt == null) { base.OnPointerClick(e); return; }
        if (e.button != PointerEventData.InputButton.Left || !IsInteractable()) return;
        var rect = (RectTransform)transform;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, e.position, e.pressEventCamera, out var p))
            clickAt(p.x - rect.rect.xMin);
    }
}
