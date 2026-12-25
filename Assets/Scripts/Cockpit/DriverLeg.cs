using UnityEngine;

// Two-foot racing stance. The ball of each boot follows its hinged pedal;
// the ankle rolls and the knee straightens without scaling either limb.
internal sealed class DriverLeg
{
    internal static readonly Vector3 Pad = new(0, -.069f, -.027f);
    internal static readonly Vector3 Ankle = new(0, -.063f, -.052f);
    internal const float Thigh = .227f, Shin = .108f;
    private readonly Transform pedal, boot, thigh, shin;
    private readonly Vector3 pole;
    private readonly Quaternion stance;
    private float pressure, velocity;

    internal DriverLeg(int side, Transform pedal, Transform boot, Transform thigh, Transform shin)
    {
        this.pedal = pedal;
        this.boot = boot;
        this.thigh = thigh;
        this.shin = shin;
        pole = new Vector3(side * .36f, 1, 0);
        // Relax the toes away from the column, pivoting at the ball of
        // the foot so the pedal contact stays centred during ankle flex.
        stance = Quaternion.AngleAxis(-side * 11f, Vector3.forward);
    }

    internal void Press(float input, float dt)
    {
        if (dt <= 0)
        {
            pressure = input;
            velocity = 0;
        }
        else pressure = Mathf.SmoothDamp(pressure, input, ref velocity, .065f, Mathf.Infinity, dt);

        pedal.localRotation = Quaternion.Euler(-24f * pressure, 0, 0);
        Vector3 contact = pedal.localPosition + pedal.localRotation * Pad;
        Quaternion flex = Quaternion.AngleAxis(12f * pressure, Vector3.right) * stance;
        boot.SetLocalPositionAndRotation(contact, flex);
        Vector3 ankle = contact + flex * Ankle;
        Vector3 hip = thigh.localPosition;
        Vector3 axis = ankle - hip;
        float d = axis.magnitude;
        axis /= d;
        Vector3 bend = Vector3.ProjectOnPlane(pole, axis).normalized;
        float along = Mathf.Clamp((Thigh*Thigh - Shin*Shin + d*d) / (2*d), -Thigh, Thigh);
        Vector3 knee = hip + axis*along + bend*Mathf.Sqrt(Mathf.Max(0, Thigh*Thigh - along*along));
        thigh.localRotation = Quaternion.LookRotation(knee - hip, bend);
        shin.SetLocalPositionAndRotation(knee, Quaternion.LookRotation(ankle - knee, bend));
    }
}
