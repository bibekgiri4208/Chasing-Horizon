using UnityEngine;

// Presentation only: panels still switch and receive focus immediately.
// All motion uses unscaled time and restores the exact authored transforms.
[DisallowMultipleComponent]
public sealed class MenuPanelMotion : MonoBehaviour
{
    private const float Duration = .32f;
    private RectTransform rect;
    private CanvasGroup group;
    private Vector2 origin;
    private float started, restAlpha;
    private bool configured, navigationStack, revealing;

    public static void Attach(GameObject panel, bool navigation = false)
    {
        if (!panel) return;
        var motion = panel.GetComponent<MenuPanelMotion>();
        if (!motion) motion = panel.AddComponent<MenuPanelMotion>();
        motion.Initialize();
        motion.navigationStack = navigation;
        motion.configured = true;
        if (panel.activeInHierarchy) motion.Reveal();
    }

    private void Initialize()
    {
        if (rect) return;
        rect = (RectTransform)transform;
        origin = rect.anchoredPosition;
        group = GetComponent<CanvasGroup>();
        if (!group) group = gameObject.AddComponent<CanvasGroup>();
        restAlpha = group.alpha;
    }

    private void OnEnable()
    {
        if (configured) Reveal();
    }

    private void Reveal()
    {
        Initialize();
        started = Time.unscaledTime;
        revealing = true;
        group.alpha = 0f;
        rect.anchoredPosition = origin + Vector2.left * 28f;
        RevealControls(gameObject, navigationStack);
    }

    public static void RevealControls(GameObject root, bool navigation = false)
    {
        if (!root) return;
        var controls = root.GetComponentsInChildren<MenuButtonMotion>(true);
        for (int i = 0; i < controls.Length; i++)
        {
            // Stagger siblings, not the entire tree: palettes and category
            // lists each get their own short cascade, including runtime rows.
            int order = 0;
            Transform row = controls[i].transform;
            for (int j = 0; j < row.GetSiblingIndex(); j++)
                if (row.parent.GetChild(j).GetComponent<MenuButtonMotion>()) order++;
            controls[i].ConfigureEntrance(Mathf.Min(navigation ? .18f : .12f, order * (navigation ? .045f : .025f)));
        }
    }

    private void LateUpdate()
    {
        if (!revealing) return;
        float t = Mathf.Clamp01((Time.unscaledTime - started) / Duration);
        float eased = 1f - Mathf.Pow(1f - t, 3f);
        rect.anchoredPosition = origin + Vector2.left * (28f * (1f - eased));
        group.alpha = restAlpha * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 1.4f));
        if (t >= 1f) Restore();
    }

    private void OnDisable() => Restore();

    private void Restore()
    {
        revealing = false;
        if (rect) rect.anchoredPosition = origin;
        if (group) group.alpha = restAlpha;
    }
}
