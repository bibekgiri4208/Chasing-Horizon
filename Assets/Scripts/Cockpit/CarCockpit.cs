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
    private DriverLeg leftLeg, rightLeg;
    private DriverControls controls;
    private Material cabin;
    private float follow, breath;
    private Vector3 head, headVelocity, look, lookVelocity;
    private float lens;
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
        // Positive front steer is right; viewed from the seat this is clockwise.
        wheel.localRotation = Quaternion.Euler(columnTilt, 0, -car.FrontWheelAngle * steeringRatio);
        // The rim and palms react immediately. Shoulders and elbows carry
        // through a change of direction, and lean under braking and cornering.
        float turn = Mathf.Clamp(car.FrontWheelAngle / 42f, -1, 1);
        follow = dt == 0 ? turn : Mathf.Lerp(follow, turn, 1 - Mathf.Exp(-11f * dt));
        breath = dt == 0 ? 0 : Mathf.Repeat(breath + dt * 2.3f, Mathf.PI * 2);
        MoveHead(car, view, dt);
        Vector3 sway = head * .6f + Vector3.up * (.002f * Mathf.Sin(breath));
        var steering = steeringArm.OnWheel(wheel, turn, follow);
        steeringArm.Solve(steering, follow, sway);
        var rim = consoleArm.OnWheel(wheel, turn, follow);
        var palm = controls.Animate(rim, car.Gear, car.IsHandbraking, dt);
        consoleArm.Solve(palm, follow, sway, controls);
        leftLeg.Press(car.BrakePedal, dt);
        rightLeg.Press(car.AcceleratorPedal, dt);
        cabin.SetMatrix("_WorldToSeat", seat.worldToLocalMatrix);
        cabin.SetVector("_SteeringPalm", steering.position);
        cabin.SetVector("_ConsolePalm", palm.position);
        speed.localRotation = Needle(car.SpeedKmh / car.TopSpeedKmh);
        rpm.localRotation = Needle(car.EngineRpm / car.RedlineRpm);
    }

    private void MoveHead(ArcadeCarController car, Camera view, float dt)
    {
        if (car.FreeRoam)
        {
            // Suspension and road grade still move the chassis. Keep the
            // visual clutch spring and simulated head bob out of this view.
            car.AlignCockpitToChassis(seat, eye);
            view.transform.SetPositionAndRotation(seat.position, seat.rotation * Quaternion.Euler(pitch, 0, 0));
            view.fieldOfView = fieldOfView;
            return;
        }
        // Only carry relative motion between frames. The seat already follows
        // suspension travel, banked roads, resets and floating-origin shifts.
        float pace = Mathf.SmoothStep(0, 1, car.SpeedKmh / 95f);
        if (dt <= 0)
        {
            head = headVelocity = look = lookVelocity = Vector3.zero;
            lens = pace;
        }
        else
        {
            Vector3 load = Vector3.ClampMagnitude(car.LocalAcceleration * .09f, 1.35f);
            float support = Mathf.Clamp01(car.GroundedFraction * 2);
            float forward = Mathf.InverseLerp(3, 23, car.ForwardSpeedKmh) * support;
            float slip = Mathf.Clamp(car.SlipAngle, -42, 42);
            float yawRate = car.Body ? Vector3.Dot(car.Body.angularVelocity, car.transform.up) : 0;
            // Lead the curve, then look along the path in a slide. Using the
            // tyre angle here would whip the view backwards on countersteer.
            float yaw = Mathf.Lerp(Mathf.Clamp(yawRate * 3, -4, 4), slip * .26f,
                Mathf.InverseLerp(4, 23, Mathf.Abs(slip))) * forward;
            Vector3 offset = new(-.014f * load.x + yaw * .0008f,
                -.006f * load.y + .001f * Mathf.Sin(breath), -.016f * load.z * support);
            Vector3 angles = new(-.72f * load.z * support + .24f * load.y, yaw, -1.45f * load.x);
            head = Vector3.SmoothDamp(head, offset, ref headVelocity, .115f, Mathf.Infinity, dt);
            look = Vector3.SmoothDamp(look, angles, ref lookVelocity, .18f, Mathf.Infinity, dt);
            lens = Mathf.Lerp(lens, pace, 1 - Mathf.Exp(-3.5f * dt));
        }
        view.transform.SetPositionAndRotation(seat.TransformPoint(head),
            seat.rotation * Quaternion.Euler(pitch + look.x, look.y, look.z));
        view.fieldOfView = fieldOfView + lens * 3.5f;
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
        cabin = new Material(trim) { hideFlags = HideFlags.DontSave };
        var interior = new CockpitInterior(seat, cabin, fascia, wheelCentre, halfWidth, windshieldDepth);
        interior.Dashboard(columnTilt, bodyColor.linear * 1.6f, out speed, out rpm);
        leftLeg = interior.Leg(-1);
        rightLeg = interior.Leg(1);
        controls = interior.Console();
        wheel = interior.SteeringWheel(rimRadius);
        int side = eye.x > 0 ? 1 : -1;
        steeringArm = new DriverArm(seat, wheel, side, rimRadius, gripRise, racer, cabin);
        consoleArm = new DriverArm(seat, wheel, -side, rimRadius, gripRise, racer, cabin);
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
        CoreUtils.Destroy(cabin);
    }
}
