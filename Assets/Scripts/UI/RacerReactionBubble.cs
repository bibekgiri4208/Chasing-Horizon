using System;
using UnityEngine;
using TMPro;

// A presentation-only overlay: observe the Animator without changing its states.
internal sealed class RacerReactionBubble
{
    private const float AppearAt = .55f;
    private const float HideAt = 2.55f;
    private static readonly Vector2 Size = new Vector2(184, 72);
    private readonly Animator animator;
    private readonly Transform head;
    private readonly Camera camera;
    private readonly RectTransform canvas, bubble;
    private readonly CanvasGroup visibility;
    private readonly RacerReactionGraphic graphic;
    private readonly TMP_Text label;
    private int shownState;

    public static RacerReactionBubble Create(Transform rider, Camera camera, TMP_Text style)
    {
        var animator = rider.GetComponent<Animator>();
        var canvas = style.GetComponentInParent<Canvas>(true);
        if (!animator || !canvas) return null;
        var head = Array.Find(rider.GetComponentsInChildren<Transform>(true), t => t.name == "Bip001 Head");
        return head ? new RacerReactionBubble(animator, head, camera, canvas, style.font) : null;
    }

    private RacerReactionBubble(Animator animator, Transform head, Camera camera, Canvas canvas, TMP_FontAsset font)
    {
        this.animator = animator;
        this.head = head;
        this.camera = camera;
        this.canvas = (RectTransform)canvas.transform;

        var node = new GameObject("Racer Reaction", typeof(RectTransform), typeof(CanvasGroup));
        node.layer = canvas.gameObject.layer;
        bubble = (RectTransform)node.transform;
        bubble.SetParent(canvas.transform, false);
        bubble.anchorMin = bubble.anchorMax = bubble.pivot = new Vector2(.5f, .5f);
        bubble.sizeDelta = Size;
        visibility = node.GetComponent<CanvasGroup>();
        visibility.interactable = visibility.blocksRaycasts = false;
        graphic = node.AddComponent<RacerReactionGraphic>();
        graphic.raycastTarget = false;

        var caption = new GameObject("Reaction Text", typeof(RectTransform));
        caption.layer = node.layer;
        var textRect = (RectTransform)caption.transform;
        textRect.SetParent(bubble, false);
        textRect.anchorMin = textRect.anchorMax = textRect.pivot = new Vector2(.5f, .5f);
        textRect.sizeDelta = Size;
        label = caption.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = 33;
        RallyMenuTheme.FitText(label, 33);
        label.fontStyle = FontStyles.Normal;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.raycastTarget = false;
        node.SetActive(false);
    }

    public void Refresh(bool visible)
    {
        if (!visible || !animator || !animator.isActiveAndEnabled || !camera || !head)
        {
            bubble.gameObject.SetActive(false);
            return;
        }

        var state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
        int stateHash = state.fullPathHash;
        bool excited = stateHash == RacerIdleVariations.OriginalIdle;
        float elapsed = state.normalizedTime * state.length;
        var target = camera.WorldToViewportPoint(head.position);
        bool inView = target.z > 0 && target.x > 0 && target.x < 1 && target.y > 0 && target.y < 1;
        if ((!excited && stateHash != RacerIdleVariations.DwarfIdle) ||
            elapsed <= AppearAt || elapsed >= HideAt || !inView)
        {
            bubble.gameObject.SetActive(false);
            return;
        }

        // Work in the existing Canvas's design units so the tail tracks the
        // helmet at different aspect ratios (and in offscreen previews).
        var canvasSize = canvas.rect.size;
        var anchor = Vector2.Scale(new Vector2(target.x - .5f, target.y - .5f), canvasSize);
        const float sideOffset = 97f;
        const float edge = 18f;
        float maxX = Mathf.Max(0f, (canvasSize.x - Size.x) * .5f - edge);
        bool placeLeft = anchor.x + sideOffset > maxX;
        float maxY = Mathf.Max(0f, (canvasSize.y - Size.y) * .5f - edge);
        float fadeIn = Ease((elapsed - AppearAt) / .18f);
        float fadeOut = Ease((elapsed - HideAt + .34f) / .34f);
        float scale = Mathf.Lerp(.86f, 1.035f, fadeIn) - .035f * Ease((elapsed - AppearAt - .18f) / .15f);
        bubble.anchoredPosition = new Vector2(
            Mathf.Clamp(anchor.x + (placeLeft ? -sideOffset : sideOffset), -maxX, maxX),
            Mathf.Clamp(anchor.y + 117f + 6f * fadeOut, -maxY, maxY));
        bubble.localScale = new Vector3(scale, scale, 1f);
        visibility.alpha = fadeIn * (1f - fadeOut);
        graphic.SetStyle(excited, placeLeft);
        if (shownState != stateHash)
        {
            label.text = excited ? "LET'S GO!" : "HEH HEH!";
            label.color = excited ? new Color32(163, 26, 52, 255) : new Color32(41, 30, 53, 255);
            shownState = stateHash;
        }
        bubble.gameObject.SetActive(true);
    }

    private static float Ease(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }
}
