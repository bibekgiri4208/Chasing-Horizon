using UnityEngine;
using UnityEngine.Rendering;

// Mounted on the sprung Car body. Build only after chassis fitting, and only
// for the camera's driver. The generated hierarchy has no physics components.
[DisallowMultipleComponent]
public sealed class CarCockpit : MonoBehaviour
{
    public enum Fascia { Rally, Classic, Sport, Utility }

    [Header("Driver's eye in body space (+X is right-hand drive)")]
    [SerializeField] private Vector3 eye = new(.21f, .6f, -.1f);
    [SerializeField] private float pitch = 11f;
    [SerializeField, Range(50, 90)] private float fieldOfView = 69f;
    [Header("Interior in eye space")]
    [SerializeField] private Fascia fascia;
    [SerializeField, Min(.45f)] private float halfWidth = .53f;
    [SerializeField, Min(.48f)] private float windshieldDepth = .57f;
    [SerializeField] private Vector3 wheelCentre = new(.024f, -.155f, .32f);
    [SerializeField] private float columnTilt = 16f;
    [SerializeField, Min(.08f)] private float rimRadius = .111f;
    [SerializeField, Range(0, 25)] private float gripRise = 12f;
    [Tooltip("Degrees of rim rotation per degree of average front steer.")]
    [SerializeField, Min(.1f)] private float steeringRatio = 1.8f;
    [SerializeField] private Material trim, racer;

    private Transform seat, wheel, speed, rpm;
    private DriverArm steeringArm, consoleArm;
    private DriverControls controls;
    private float follow, breath;
    private MeshRenderer shell, panelLines;
    private ShadowCastingMode shellShadows;
    private bool linesHidden;

    internal bool IsConfigured => isActiveAndEnabled && trim && racer;

    internal void Pose(ArcadeCarController car, Camera view, float dt)
    {
        if (!seat) Build();
        if (!seat.gameObject.activeSelf)
        {
            // Factory glass, A-pillars and wing mirrors are part of the same
            // mesh. Keep its shadows, but show only the inside window frames.
            if (shell)
            {
                shellShadows = shell.shadowCastingMode;
                shell.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
            if (panelLines)
            {
                linesHidden = panelLines.forceRenderingOff;
                panelLines.forceRenderingOff = true;
            }
            seat.gameObject.SetActive(true);
        }
        view.transform.SetPositionAndRotation(seat.position, seat.rotation * Quaternion.Euler(pitch, 0, 0));
        view.fieldOfView = fieldOfView;

        // Positive front steer is right; viewed from the seat this is clockwise.
        wheel.localRotation = Quaternion.Euler(columnTilt, 0, -car.FrontWheelAngle * steeringRatio);
        // The rim and palms react immediately. Shoulders and elbows carry
        // through a change of direction, and lean under braking and cornering.
        float turn = Mathf.Clamp(car.FrontWheelAngle / 42f, -1, 1);
        follow = dt == 0 ? turn : Mathf.Lerp(follow, turn, 1 - Mathf.Exp(-11f * dt));
        breath = dt == 0 ? 0 : Mathf.Repeat(breath + dt * 2.3f, Mathf.PI * 2);
        Vector3 sway = -.00045f * car.LocalAcceleration + Vector3.up * (.003f * Mathf.Sin(breath));
        steeringArm.Solve(steeringArm.OnWheel(wheel, turn, follow), follow, sway);
        var rim = consoleArm.OnWheel(wheel, turn, follow);
        var palm = controls.Animate(rim, car.Gear, car.IsHandbraking, dt);
        consoleArm.Solve(palm, follow, sway, controls.Reach, controls.Open);
        speed.localRotation = Needle(car.SpeedKmh / car.TopSpeedKmh);
        rpm.localRotation = Needle(car.EngineRpm / ArcadeCarController.MaxEngineRpm);
    }

    private static Quaternion Needle(float value) =>
        Quaternion.Euler(0, 0, Mathf.Lerp(125, -125, value));

    private void Build()
    {
        var body = transform.Find("Body") ?? transform;
        shell = body.GetComponent<MeshRenderer>();
        var lines = body.Find("Toon Panel Lines");
        if (lines) panelLines = lines.GetComponent<MeshRenderer>();
        var paint = new MaterialPropertyBlock();
        if (shell) shell.GetPropertyBlock(paint, 0);
        Color bodyColor = paint.HasColor(GarageLivery.PaintColor)
            ? paint.GetColor(GarageLivery.PaintColor) : new Color32(78, 85, 94, 255);
        seat = new GameObject("Cockpit").transform;
        seat.gameObject.SetActive(false);
        seat.SetParent(transform, false);
        seat.localPosition = eye;
        // Project the detailed interior inside the simplified outer shell.
        // Uniform scaling about the eye preserves perspective and IK reach.
        seat.localScale = Vector3.one * .56f;
        var interior = new CockpitInterior(seat, trim, fascia, wheelCentre, halfWidth, windshieldDepth);
        interior.Dashboard(columnTilt, bodyColor.linear * 1.6f, out speed, out rpm);
        controls = interior.Console();
        wheel = interior.SteeringWheel(rimRadius);
        int side = eye.x > 0 ? 1 : -1;
        steeringArm = new DriverArm(seat, wheel, side, rimRadius, gripRise, racer, false);
        consoleArm = new DriverArm(seat, wheel, -side, rimRadius, gripRise, racer, true);
    }

    internal void Hide()
    {
        if (!seat || !seat.gameObject.activeSelf) return;
        seat.gameObject.SetActive(false);
        if (shell) shell.shadowCastingMode = shellShadows;
        if (panelLines) panelLines.forceRenderingOff = linesHidden;
    }

    private void OnDisable() => Hide();

    private void OnDestroy()
    {
        if (seat) AlpineMesh.Release(seat.gameObject);
    }
}
