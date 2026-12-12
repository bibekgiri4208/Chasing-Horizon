using UnityEngine;

[DisallowMultipleComponent]
public sealed class ShrineLanternDrift : MonoBehaviour
{
    [SerializeField] private Vector3 travel = new Vector3(.35f, .55f, .18f);
    [SerializeField, Min(.1f)] private float period = 16f;
    [SerializeField] private float phase;
    [SerializeField] private float sway = 7f;

    private Vector3 anchor;
    private Quaternion restRotation;
    private float startTime;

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
        restRotation = transform.localRotation;
        startTime = Time.unscaledTime;
    }

    private void LateUpdate()
    {
        float angle = (Time.unscaledTime - startTime) * (2f * Mathf.PI / period);
        float Wave(float frequency, float offset) =>
            Mathf.Sin(angle * frequency + phase + offset) - Mathf.Sin(phase + offset);

        transform.localPosition = anchor + Vector3.Scale(travel,
            new Vector3(Wave(.73f, 1.1f), Wave(1f, 0f), Wave(.57f, 2.3f)));
        transform.localRotation = restRotation *
            Quaternion.Euler(sway * Wave(1.34f, .5f), sway * Wave(.68f, 1.6f), sway * Wave(1.13f, 0f));
    }
}
