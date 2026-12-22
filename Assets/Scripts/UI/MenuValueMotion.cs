using TMPro;
using UnityEngine;

// Briefly soften a changed caption/value without moving text or touching its
// font, material, color or layout. Parent locked/disabled alpha still applies.
[DisallowMultipleComponent]
public sealed class MenuValueMotion : MonoBehaviour
{
    private TMP_Text label;
    private string previous;
    private float changedAt;
    private bool revealing;

    public static void Attach(TMP_Text target)
    {
        if (target && !target.GetComponent<MenuValueMotion>())
            target.gameObject.AddComponent<MenuValueMotion>();
    }

    private void Awake() => label = GetComponent<TMP_Text>();

    private void OnEnable()
    {
        if (!label) label = GetComponent<TMP_Text>();
        previous = label ? label.text : null;
        revealing = false;
    }

    private void LateUpdate()
    {
        if (!label) return;
        if (label.text != previous)
        {
            previous = label.text;
            changedAt = Time.unscaledTime;
            revealing = true;
        }
        if (!revealing) return;
        float t = Mathf.Clamp01((Time.unscaledTime - changedAt) / .18f);
        label.canvasRenderer.SetAlpha(Mathf.Lerp(.5f, 1f, Mathf.SmoothStep(0f, 1f, t)));
        if (t >= 1f) revealing = false;
    }

    private void OnDisable()
    {
        revealing = false;
        if (label) label.canvasRenderer.SetAlpha(1f);
    }
}
