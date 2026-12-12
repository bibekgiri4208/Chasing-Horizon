using UnityEngine;

[DisallowMultipleComponent]
public sealed class ShrineLanternDrift : MonoBehaviour
{
    [SerializeField] private Vector3 travel = new Vector3(.35f, .55f, .18f);
    [SerializeField, Min(.1f)] private float period = 16f;
    [SerializeField] private float phase;
    [SerializeField] private float sway = 7f;

    private Vector3 anchor;
    private Quaternion upright;
    private float startTime;
    private bool hanging;

    public void SetMotion(Vector3 distance, float seconds, float offset, float degrees)
    {
        travel = distance;
        period = seconds;
        phase = offset;
        sway = degrees;
    }

    private void Awake()
    {
        anchor = transform.localPosition;
        Vector3 forward = Vector3.ProjectOnPlane(transform.localRotation * Vector3.forward, Vector3.up);
        upright = Quaternion.LookRotation(forward, Vector3.up);
        hanging = travel.sqrMagnitude < .000001f;
        startTime = Time.unscaledTime;
    }

    private void LateUpdate()
    {
        float elapsed = Time.unscaledTime - startTime;
        float drift = elapsed * (2f * Mathf.PI / period);
        float swing = elapsed * (hanging ? 1.84f : 1.22f) * (1f + .12f * Mathf.Sin(phase));
        float pitch = sway * Mathf.Sin(swing + phase);
        float roll = sway * (.88f * Mathf.Sin(swing * .81f + phase * 1.31f + 1.4f) +
            .23f * Mathf.Sin(swing * 1.38f + phase));
        if (hanging)
        {
            var rotation = Quaternion.Euler(pitch, 0f, roll) * upright;
            // Paper geometry runs from y = 0 to 1. Move the base around its top
            // so the hanging cord and the upper rim stay joined.
            Vector3 top = Vector3.up * transform.localScale.y;
            transform.SetLocalPositionAndRotation(anchor + top - rotation * top, rotation);
            return;
        }

        float wake = Mathf.SmoothStep(0f, 1f, elapsed / 1.5f);
        Vector3 floatOffset = Vector3.Scale(travel, new Vector3(
            Mathf.Sin(drift * .82f + phase),
            .74f * Mathf.Sin(drift + phase + .6f) + .26f * Mathf.Sin(swing * .86f + phase),
            Mathf.Sin(drift * .61f + phase * 1.13f + 2f)));
        float yaw = 14f * Mathf.Sin(drift * .74f + phase + 1.1f);
        var lean = Quaternion.Euler(pitch * 1.58f, 0f, roll * 1.58f);
        transform.SetLocalPositionAndRotation(anchor + floatOffset * wake,
            lean * Quaternion.Euler(0f, yaw, 0f) * upright);
    }
}
