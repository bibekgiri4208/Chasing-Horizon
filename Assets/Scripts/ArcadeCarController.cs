using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
public sealed class ArcadeCarController : MonoBehaviour
{
    [Header("Model")]
    [SerializeField] private Transform carBody;
    [SerializeField] private Transform frontLeft;
    [SerializeField] private Transform frontRight;
    [SerializeField] private Transform rearLeft;
    [SerializeField] private Transform rearRight;

    [Header("Driving")]
    [Tooltip("Forward speed in km/h. Tuned for the compact car and playable corner sizes.")]
    [SerializeField, Min(1f)] private float topSpeed = 90f;
    [SerializeField, Min(1f)] private float reverseSpeed = 18f;
    [Tooltip("Maximum powered acceleration in m/s². Gear shifts can briefly reduce it, never boost it.")]
    [SerializeField, Min(0.1f)] private float acceleration = 3.2f;
    [SerializeField, Min(0.1f)] private float brakingDeceleration = 16f;
    [SerializeField, Min(0f)] private float coastingDeceleration = 1.5f;
    [SerializeField, Min(0.1f)] private float throttleResponse = 10f;
    [SerializeField] private Vector3 centerOfMass = new Vector3(0f, -0.12f, 0.05f);

    [Header("Stationary tire grip")]
    [Tooltip("Catch idle creep below this road-relative speed (m/s). Higher-speed coasting is unchanged.")]
    [SerializeField, Min(0f)] private float idleHoldSpeed = .25f;
    [Tooltip("Maximum static tire acceleration on gentle slopes. Zero disables idle hold.")]
    [SerializeField, Min(0f)] private float idleHoldAcceleration = 6f;

    [Header("Arcade steering")]
    [SerializeField, Range(1f, 50f)] private float steeringAngle = 34f;
    [SerializeField, Range(1f, 30f)] private float highSpeedSteeringAngle = 18f;
    [Tooltip("Steering input response per second. Full keyboard lock takes about 0.1 seconds.")]
    [SerializeField, Min(0.1f)] private float steeringResponse = 10f;
    [SerializeField, Min(0.1f)] private float steeringReturnSpeed = 12f;
    [Tooltip("Maximum turn rate in degrees/second at low and high speed, not a tire-slip limit.")]
    [SerializeField, Min(1f)] private float turnRate = 95f;
    [SerializeField, Min(1f)] private float highSpeedTurnRate = 65f;
    [SerializeField, Min(0.1f)] private float turnResponse = 10f;
    [Tooltip("How quickly sideways motion is removed while gripping the road (per second).")]
    [SerializeField, Min(0.1f)] private float lateralGrip = 12f;
    [SerializeField, Min(1f)] private float maxCorneringAcceleration = 40f;
    [SerializeField, Min(0.1f)] private float driftGrip = 2f;
    [SerializeField, Min(0.05f)] private float gripRecoveryTime = 0.3f;

    [Header("Easy arcade drift (opt-in per car)")]
    [Tooltip("Power-steering drifts with automatic countersteer and momentum-preserving path grip. Off keeps the original handling.")]
    [SerializeField] private bool arcadeDrift;
    [Tooltip("Tap handbrake while turning to break traction; hold throttle and steer to carry the slide.")]
    [SerializeField] private bool handbrakeDriftEntry;
    [Tooltip("Extra rear tire surface speed at full throttle and slip (m/s).")]
    [SerializeField, Range(0f, 6f)] private float poweredWheelSlip = 2.6f;
    [SerializeField, Min(5f)] private float driftMinimumSpeed = 22f;
    [SerializeField, Range(0.1f, 0.9f)] private float driftSteeringThreshold = 0.3f;
    [SerializeField, Range(10f, 50f)] private float driftMaximumAngle = 36f;
    [SerializeField, Range(0.3f, 1.2f)] private float driftPathTurnScale = 0.85f;
    [SerializeField, Min(0.1f)] private float driftYawAssist = 4f;
    [SerializeField, Min(0.1f)] private float driftEntryRate = 3.5f;
    [SerializeField, Min(0.1f)] private float driftExitRate = 1.8f;
    [SerializeField, Min(0f)] private float driftHandbrakeDeceleration = 3f;
    [Tooltip("Target pace at full steering lock in an assisted slide (km/h). Zero disables drift speed management.")]
    [SerializeField, Min(0f)] private float tightDriftSpeed;
    [Tooltip("Maximum speed scrub in an assisted slide, in m/s².")]
    [SerializeField, Min(0f)] private float driftSpeedScrub = 3.5f;
    [Tooltip("Smooths opposite-direction drift transfers only; initial entry and held slides stay responsive.")]
    [SerializeField, Range(0.1f, 0.7f)] private float driftDirectionChangeTime = 0.3f;

    [Header("Visual body momentum (does not change grip or driving forces)")]
    [SerializeField, Range(0f, 1f)] private float bodyLean = 1f;
    [SerializeField, Min(0f)] private float bodyPitchPerAcceleration = 0.4f;
    [SerializeField, Min(0f)] private float bodyRollPerAcceleration = 0.29f;
    [SerializeField, Range(0f, 6f)] private float bodyMaxPitch = 1.6f;
    [SerializeField, Range(0f, 6f)] private float bodyMaxRoll = 2.5f;
    [Tooltip("Outward shift at axle height, in metres at maximum body roll.")]
    [SerializeField, Range(0f, .015f)] private float bodyMaxSway = .007f;
    [Tooltip("Fraction of the pitch load retained during sustained acceleration/braking; the rest reacts to load changes.")]
    [SerializeField, Range(0f, 1f)] private float bodySustainedPitch = .5f;
    [Tooltip("Combined pitch, roll and heave travel at the wheel arches in metres.")]
    [SerializeField, Range(0f, .04f)] private float bodyMaximumVisualTravel = .032f;
    [Tooltip("Visual compression allowed above the authored wheel centres, in metres (X: front, Y: rear). Use smaller values for tucked tires.")]
    [SerializeField] private Vector2 bodyArchAllowance = new Vector2(.014f, .014f);
    [Tooltip("Small extra compression on bumps/landing, in metres per m/s². Wheel suspension is unchanged.")]
    [SerializeField, Min(0f)] private float bodyHeavePerAcceleration = 0.0007f;
    [SerializeField, Range(0f, 0.03f)] private float bodyMaxHeave = 0.006f;
    [SerializeField, Range(0.5f, 5f)] private float bodySpringFrequency = 1.9f;
    [Tooltip("Near 1 settles firmly; lower values give more rebound. This is not a physics suspension setting.")]
    [SerializeField, Range(0.4f, 0.95f)] private float bodySpringDamping = 0.64f;

    [Header("Suspension")]
    [Tooltip("Full spring travel in metres. The authored wheel centre is halfway along this travel.")]
    [SerializeField, Min(0.01f)] private float suspensionTravel = 0.18f;
    [SerializeField, Min(1f)] private float suspensionSpring = 32000f;
    [SerializeField, Min(0f)] private float suspensionDamper = 4000f;
    [Tooltip("Compression/rebound damping multipliers. Rebound should settle the car without holding a wheel off the road.")]
    [SerializeField, Range(0f, 2f)] private float compressionDamping = 0.9f;
    [SerializeField, Range(0f, 2f)] private float reboundDamping = 1.1f;
    [Tooltip("Maximum upward travel from the authored wheel centres, in metres: FL, FR, RL, RR. Tune conservatively against the original fenders across the entire steering/camber envelope.")]
    [SerializeField] private Vector4 maximumCompression = new Vector4(.035f, .035f, .035f, .035f);
    [Tooltip("Maximum droop below the authored centres, in metres: FL, FR, RL, RR. Limited to half the spring travel.")]
    [SerializeField] private Vector4 maximumExtension = new Vector4(.09f, .09f, .09f, .09f);
    [Tooltip("Distance before the compression limit where the quadratic progressive bump spring begins.")]
    [SerializeField, Min(0.001f)] private float bumpStopRange = .025f;
    [Tooltip("Additional spring rate at the end of the progressive bump stop (N/m). Zero disables the progressive spring, not the travel limit.")]
    [SerializeField, Min(0f)] private float bumpStopSpring = 180000f;
    [Tooltip("Maximum upward force per wheel, as a multiple of the entire vehicle weight. Includes the physical end stop.")]
    [SerializeField, Range(1f, 4f)] private float maximumSuspensionLoad = 2f;
    [SerializeField, Min(0f)] private float antiRollForce = 3800f;
    [SerializeField, Min(0f)] private float downforce = 2.2f;
    [SerializeField] private LayerMask groundLayers = ~0;

    [Header("Suspension presentation")]
    [Tooltip("Exponential smoothing time in seconds, after physics interpolation. Zero uses interpolation only.")]
    [SerializeField, Range(0f, .1f)] private float suspensionSmoothingTime = .025f;
    [Tooltip("Maximum visual error from the physical contact/travel target (metres). Keeps smoothing from making tires float or sink into the road.")]
    [SerializeField, Range(0f, .02f)] private float maximumVisualSuspensionError = .006f;
    [Tooltip("Draw physical travel, compression/bump limits and actual raycast contacts when this car is selected.")]
    [SerializeField] private bool suspensionGizmos;

    [Header("Wheel-coupled drivetrain")]
    [SerializeField] private ArcadePowertrain.Settings drivetrain = new ArcadePowertrain.Settings();

    [Header("Camera")]
    [Tooltip("Automatically makes the scene's Main Camera follow this car.")]
    [SerializeField] private bool followWithMainCamera = true;

    private sealed class Wheel
    {
        public Transform visual;
        public Quaternion modelRotation;
        public Vector3 localSpinAxis;
        public Vector3 centerOffset;
        public Vector3 localMount;
        public Vector3 localRestCenter;
        public float radius;
        public float width;
        public float suspensionLength;
        public float previousLength, visualLength;
        public float minimumLength, maximumLength;
        public float previousSteer, steer;
        public float suspensionForce;
        public float spinAngle;
        public float lastSpinStep;
        public float spinRate;
        public bool grounded;
        public RaycastHit hit;
    }

    private readonly Wheel[] wheels = new Wheel[4];
    private readonly RaycastHit[] groundHits = new RaycastHit[16];
    private Rigidbody body;
    private Vector3 spawnPosition;
    private Quaternion spawnRotation;
    private float throttle;
    private float accelerator, serviceBrake;
    private bool BothPedals => accelerator > .18f && serviceBrake > .18f;
    private float steering;
    private float currentSteering;
    private bool handbrake;
    private float smoothThrottle;
    private float grip = 1f;
    private bool driftEngaged;
    private float driftEntryBuffer, driftReleaseGrace, rearSlipSpeed;
    private float driftBlend;
    private bool driftTransferring;
    private float driftTargetAngle, driftPathYaw, driftPathYawVelocity, driftPathSteering;
    private float wheelbase;
    private float trackWidth;
    private float drivenWheelRadius;
    private ArcadePowertrain arcadePowertrain;
    private ICarPowertrain powertrain;
    internal FreeRoamCarController FreeRoam { get; set; }
    internal VehicleWater Water { get; private set; }
    internal void BindWater(FreeRoamWorld surface)
    {
        Water?.Dispose();
        Water = new VehicleWater(this, surface);
    }

    internal Vector3 WaterProbe(int index, out Vector3 restBottom)
    {
        var wheel = wheels[index];
        Vector3 mount = PhysicsMount(wheel), up = body.rotation * Vector3.up;
        restBottom = mount - up * (suspensionTravel * .5f + wheel.radius);
        return wheel.grounded ? wheel.hit.point :
            mount - up * wheel.suspensionLength - Vector3.up * wheel.radius;
    }
    private Vector3 previousVelocity;
    private Vector3 bodyRestPosition;
    private Quaternion bodyRestRotation;
    private Bounds chassisBounds;
    internal Bounds ChassisBounds => chassisBounds;
    internal Bounds InkBounds { get; private set; }
    internal static readonly System.Collections.Generic.HashSet<ArcadeCarController> RunningCars = new();
    private Transform bodyLenses;
    private Vector3 bodyLensesRestPosition;
    private Quaternion bodyLensesRestRotation;
    private bool bodyPoseInitialized;
    // Pitch (degrees), heave (metres), roll (degrees), and their spring velocities.
    private Vector3 bodyMotion;
    private Vector3 bodyMotionVelocity;
    private float sustainedAcceleration;
    private Vector3 bodyPivot;

    public float SpeedKmh => body == null ? 0f : body.linearVelocity.magnitude * 3.6f;
    public Rigidbody Body => body;
    // The supplied continuous loops are high-RPM recordings. A rally-style fast
    // idle avoids stretching them down to an unnatural quarter-speed rumble.
    public const float IdleEngineRpm = ArcadePowertrain.IdleRpm;
    public const float MaxEngineRpm = ArcadePowertrain.RedlineRpm;
    public float RedlineRpm => FreeRoam ? FreeRoam.Powertrain.Spec.redline : MaxEngineRpm;
    public int Gear => powertrain == null ? 1 : powertrain.Gear;
    public float EngineRpm => powertrain == null ? IdleEngineRpm : powertrain.Rpm;
    public float ForwardSpeedKmh { get; private set; }
    public float EngineLoad => powertrain == null ? 0f : powertrain.Load;
    public bool IsBraking { get; private set; }
    public bool IsEngineUnloaded => powertrain != null && powertrain.IsUnloaded;
    public bool IsRevLimiterActive => powertrain != null && powertrain.IsRevLimiterActive;
    public bool IsShifting => powertrain != null && powertrain.IsShifting;
    public float ShiftTorque => powertrain == null ? 1f : powertrain.ShiftTorque;
    public bool IsClutchSlipping => powertrain != null && powertrain.ClutchSlipping;
    public float WheelRpm => powertrain == null ? 0f : powertrain.WheelRpm;
    public float CoupledEngineRpm => powertrain == null ? 0f : powertrain.CoupledRpm;
    public float OverallGearRatio => powertrain == null ? 0f : powertrain.GearRatio * powertrain.FinalDrive;
    public float DriveAcceleration => powertrain == null ? 0f : powertrain.DriveAcceleration;
    public float EngineTorqueNm => powertrain == null ? 0f : powertrain.EngineTorqueNm;
    public float DrivenWheelRadius => drivenWheelRadius;
    public float SlipAngle { get; private set; }
    public float SteeringInput => steering;
    // Mean of the two rendered Ackermann angles, including assisted countersteer.
    public float FrontWheelAngle { get; private set; }
    public float CameraSteeringInput => Mathf.Lerp(FreeRoam ? FreeRoam.Steering : steering, driftPathSteering, driftBlend);
    public float ThrottleInput => smoothThrottle;
    // Keep the two trigger positions independent for the driver's feet, even
    // when the drivetrain combines them for a burnout or switches to reverse.
    public float AcceleratorPedal => accelerator;
    public float BrakePedal => serviceBrake;
    public float DriveInput => IsBurningOut ? accelerator : throttle;
    public bool IsHandbraking => handbrake;
    public bool IsBurningOut { get; private set; }
    public float BurnoutSlipMps => IsBurningOut
        ? Mathf.Max(0f, WheelRpm * (2f * Mathf.PI * drivenWheelRadius / 60f) - ForwardSpeedKmh / 3.6f)
        : 0f;
    public float TopSpeedKmh => FreeRoam ? FreeRoam.TopSpeedKmh : topSpeed;
    public float ReverseSpeedKmh => reverseSpeed;
    public int ResetRevision { get; private set; }
    public Vector3 LocalAcceleration { get; private set; }
    public float GroundedFraction { get; private set; }
    public bool IsArcadeDrifting => arcadeDrift && driftBlend > 0.5f && Mathf.Abs(SlipAngle) > 10f;
    public float RearScrub { get; private set; }
    // Render-only camber; never changes suspension, grip or drivetrain geometry.
    public int VisualTune { get; set; }
    public int EngineUpgrade { get; set; }
    public float EnginePowerMultiplier => GarageEngines.Power(EngineUpgrade);

    // Read-only suspension telemetry for visuals; effects never run their own
    // wheel raycasts or change the controller's grip/driving forces.
    public readonly struct WheelContact
    {
        public readonly Vector3 point, normal, velocity;
        public readonly float width, load;
        public readonly Collider surface;

        public WheelContact(Vector3 point, Vector3 normal, Vector3 velocity, float width, float load, Collider surface)
        {
            this.point = point;
            this.normal = normal;
            this.velocity = velocity;
            this.width = width;
            this.load = load;
            this.surface = surface;
        }
    }

    // Indices: front left/right = 0/1, rear left/right = 2/3.
    public bool TryGetWheelContact(int index, out WheelContact contact)
    {
        contact = default;
        if (body == null || index < 0 || index >= wheels.Length)
            return false;
        Wheel wheel = wheels[index];
        if (wheel == null || !wheel.grounded || wheel.hit.collider == null)
            return false;
        Vector3 velocity = body.GetPointVelocity(wheel.hit.point);
        if (wheel.hit.rigidbody != null)
            velocity -= wheel.hit.rigidbody.GetPointVelocity(wheel.hit.point);
        contact = new WheelContact(wheel.hit.point, wheel.hit.normal,
            Vector3.ProjectOnPlane(velocity, wheel.hit.normal), wheel.width, wheel.suspensionForce, wheel.hit.collider);
        return true;
    }

    // Call after this controller's LateUpdate. Effects need the interpolated,
    // rendered tire position, not the suspension ray hit from a physics step ago.
    public bool TryGetWheelVisualContact(int index, out Vector3 point, out float radius)
    {
        point = default;
        radius = 0f;
        if (index < 0 || index >= wheels.Length)
            return false;
        Wheel wheel = wheels[index];
        if (wheel == null || wheel.visual == null || !wheel.grounded || wheel.hit.collider == null)
            return false;
        Vector3 center = wheel.visual.position + wheel.visual.rotation * wheel.centerOffset;
        radius = wheel.radius;
        point = center - wheel.hit.normal * radius;
        return true;
    }

    public bool TryGetWheelVisualContact(int index, out Vector3 point, out float radius, out Vector3 forward)
    {
        forward = Vector3.zero;
        if (!TryGetWheelVisualContact(index, out point, out radius)) return false;
        Wheel wheel = wheels[index];
        // The rendered axle follows steering and camber, but rolling around it doesn't change it.
        Vector3 axle = wheel.visual.rotation * wheel.localSpinAxis;
        forward = Vector3.Cross(axle, wheel.hit.normal).normalized;
        return forward != Vector3.zero;
    }

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        if (carBody == null || frontLeft == null || frontRight == null || rearLeft == null || rearRight == null)
        {
            Debug.LogError("Assign the car body and all four wheel meshes on the car controller.", this);
            enabled = false;
            return;
        }

        spawnPosition = transform.position;
        spawnRotation = transform.rotation;
        bodyRestPosition = carBody.localPosition;
        bodyRestRotation = carBody.localRotation;
        // The coupe's inset lamps are authored alongside, not under, its body.
        bodyLenses = transform.Find("Inset rally lenses");
        if (bodyLenses)
        {
            bodyLensesRestPosition = bodyLenses.localPosition;
            bodyLensesRestRotation = bodyLenses.localRotation;
        }
        bodyPoseInitialized = true;
        previousVelocity = body.linearVelocity;
        body.centerOfMass = centerOfMass;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.solverIterations = 12;
        body.solverVelocityIterations = 4;
        // Speed is controlled below in acceleration units, not by an additional
        // speed-dependent Rigidbody drag curve.
        body.linearDamping = 0f;

        // Fit the chassis only, not the wheels. A box is stable and inexpensive.
        chassisBounds = GetMeshBounds(carBody);
        Bounds chassis = chassisBounds;
        BoxCollider chassisCollider = GetComponent<BoxCollider>();
        chassisCollider.center = chassis.center;
        chassisCollider.size = Vector3.Scale(chassis.size, new Vector3(0.92f, 0.85f, 0.94f));

        // Suspension geometry is in car-root space, independent of mirrored mesh rotations.
        wheels[0] = CreateWheel(frontLeft, 0);
        wheels[1] = CreateWheel(frontRight, 1);
        wheels[2] = CreateWheel(rearLeft, 2);
        wheels[3] = CreateWheel(rearRight, 3);
        // Keep weight transfer centred between the axles even on offset imports.
        bodyPivot = (wheels[0].localRestCenter + wheels[1].localRestCenter
            + wheels[2].localRestCenter + wheels[3].localRestCenter) * .25f;
        wheelbase = Mathf.Abs(wheels[0].localMount.z - wheels[2].localMount.z) * transform.lossyScale.z;
        trackWidth = Mathf.Abs(wheels[0].localMount.x - wheels[1].localMount.x) * transform.lossyScale.x;
        drivenWheelRadius = (wheels[2].radius + wheels[3].radius) * 0.5f;
        if (FreeRoam)
        {
            powertrain = FreeRoam.Powertrain;
            reverseSpeed = FreeRoamPowertrain.ReverseKmh;
            return;
        }
        try
        {
            powertrain = arcadePowertrain = new ArcadePowertrain(drivetrain);
        }
        catch (System.ArgumentException error)
        {
            Debug.LogError("Invalid drivetrain: " + error.Message, this);
            enabled = false;
        }
    }

    private void OnEnable() => RunningCars.Add(this);

    // Lamp and exhaust mounts are authored in the car root's resting frame.
    private Quaternion BodyTilt => carBody.localRotation * Quaternion.Inverse(bodyRestRotation);
    internal Quaternion RenderedBodyRotation => transform.rotation * BodyTilt;

    internal void AlignCockpitToChassis(Transform seat, Vector3 eye)
    {
        // Keep the interior and eye together as the external shell pitches.
        Vector3 origin = bodyRestPosition + bodyRestRotation * Vector3.Scale(eye, carBody.localScale);
        seat.SetPositionAndRotation(transform.TransformPoint(origin), transform.rotation * bodyRestRotation);
    }

    internal Vector3 BodyMountPoint(Vector3 restPoint) =>
        transform.TransformPoint(carBody.localPosition + BodyTilt * (restPoint - bodyRestPosition));

    internal void GetHeadlightMounts(out Vector3 centre, out Vector3 halfSpan, out Quaternion rotation)
    {
        Vector3 nose = chassisBounds.center;
        nose.z = chassisBounds.max.z;
        nose.y -= chassisBounds.size.y * .13f;
        centre = BodyMountPoint(nose);
        rotation = RenderedBodyRotation;
        halfSpan = transform.TransformVector(BodyTilt * Vector3.right * (chassisBounds.size.x * .315f));
    }

    private void Start()
    {
        // Measure once after the kit and wheel fitment. Allow room for
        // steering, sprung body roll and suspension extension in motion.
        if (CarInkRegion.Measure(transform, out var bounds))
        {
            bounds.Expand(new Vector3(.4f, .5f, .4f));
            InkBounds = bounds;
        }
        if (!followWithMainCamera || Camera.main == null)
            return;

        RacingChaseCamera chase = Camera.main.GetComponent<RacingChaseCamera>();
        if (chase == null)
            chase = Camera.main.gameObject.AddComponent<RacingChaseCamera>();
        chase.SetTarget(this);
    }

    private Wheel CreateWheel(Transform visual, int index)
    {
        Bounds bounds = GetMeshBounds(visual);
        Bounds modelBounds = GetMeshBounds(visual, visual);
        // Tires are thinnest along their axle. Determine that axis in the
        // wheel's own frame: some imports use X, others Y (Tofu86), and the
        // authored rotation can include both mirroring and drift camber.
        Vector3 size = modelBounds.size;
        Vector3 localSpinAxis = size.x <= size.y && size.x <= size.z ? Vector3.right
            : size.y <= size.z ? Vector3.up : Vector3.forward;
        if (Vector3.Dot(visual.TransformDirection(localSpinAxis), transform.right) < 0f)
            localSpinAxis = -localSpinAxis;
        float restLength = suspensionTravel * .5f;
        float minLength = restLength - Mathf.Clamp(maximumCompression[index], 0f, restLength);
        float maxLength = restLength + Mathf.Clamp(maximumExtension[index], 0f, restLength);
        return new Wheel
        {
            visual = visual,
            modelRotation = Quaternion.Inverse(transform.rotation) * visual.rotation,
            localSpinAxis = localSpinAxis,
            centerOffset = Quaternion.Inverse(visual.rotation) * (transform.TransformPoint(bounds.center) - visual.position),
            localMount = bounds.center + Vector3.up * (restLength / transform.lossyScale.y),
            localRestCenter = bounds.center,
            radius = Mathf.Max(0.05f, Mathf.Max(bounds.extents.y, bounds.extents.z)) * transform.lossyScale.y,
            width = Mathf.Max(0.04f, Mathf.Min(size.x, Mathf.Min(size.y, size.z))
                * visual.TransformVector(localSpinAxis).magnitude),
            minimumLength = minLength,
            maximumLength = maxLength,
            suspensionLength = restLength,
            previousLength = restLength,
            visualLength = restLength
        };
    }

    private Bounds GetMeshBounds(Transform model, Transform referenceFrame = null)
    {
        // Mesh-space bounds work even when the imported mesh is not CPU-readable
        // or its pivot is not centered. Include the rim children as well.
        if (referenceFrame == null)
            referenceFrame = transform;
        Bounds result = new Bounds(referenceFrame.InverseTransformPoint(model.position), Vector3.zero);
        bool hasBounds = false;
        foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>())
        {
            if (filter.sharedMesh == null)
                continue;
            Bounds mesh = filter.sharedMesh.bounds;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 point = mesh.center + Vector3.Scale(mesh.extents, new Vector3(
                    (corner & 1) == 0 ? -1f : 1f,
                    (corner & 2) == 0 ? -1f : 1f,
                    (corner & 4) == 0 ? -1f : 1f));
                point = referenceFrame.InverseTransformPoint(filter.transform.TransformPoint(point));
                if (!hasBounds)
                {
                    result = new Bounds(point, Vector3.zero);
                    hasBounds = true;
                }
                else
                    result.Encapsulate(point);
            }
        }
        return result;
    }

    private void Update()
    {
        throttle = accelerator = serviceBrake = 0f;
        steering = 0f;
        handbrake = false;
        if (Time.timeScale <= 0f) return;
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            accelerator = keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed ? 1f : 0f;
            serviceBrake = keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed ? 1f : 0f;
            steering = ((keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) ? 1f : 0f)
                - ((keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) ? 1f : 0f);
            handbrake = keyboard.spaceKey.isPressed;
            if (keyboard.spaceKey.wasPressedThisFrame) driftEntryBuffer = .22f;
            if (keyboard.rKey.wasPressedThisFrame)
                ResetCar();
        }

        Gamepad gamepad = Gamepad.current;
        if (gamepad != null)
        {
            accelerator = Mathf.Max(accelerator, gamepad.rightTrigger.ReadValue());
            serviceBrake = Mathf.Max(serviceBrake, gamepad.leftTrigger.ReadValue());
            float stickInput = gamepad.leftStick.x.ReadValue();
            if (Mathf.Abs(stickInput) > Mathf.Abs(steering))
                steering = stickInput;
            handbrake |= gamepad.buttonEast.isPressed;
            if (gamepad.buttonEast.wasPressedThisFrame) driftEntryBuffer = .22f;
            if (gamepad.selectButton.wasPressedThisFrame)
                ResetCar();
        }
        // At speed the foot brake wins; the two pedals never command reverse.
        throttle = BothPedals ? -serviceBrake : accelerator - serviceBrake;
    }

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        Vector3 localVelocity = transform.InverseTransformDirection(body.linearVelocity);
        Vector3 measuredAcceleration = Vector3.ClampMagnitude((body.linearVelocity - previousVelocity) / dt, 35f);
        previousVelocity = body.linearVelocity;
        LocalAcceleration = Vector3.Lerp(LocalAcceleration, transform.InverseTransformDirection(measuredAcceleration), 1f - Mathf.Exp(-8f * dt));
        SlipAngle = Mathf.Atan2(localVelocity.x, Mathf.Max(1f, Mathf.Abs(localVelocity.z))) * Mathf.Rad2Deg;

        int grounded = 0;
        Vector3 groundNormal = Vector3.zero;
        Vector3 surfaceVelocity = Vector3.zero;
        foreach (Wheel wheel in wheels)
        {
            UpdateSuspension(wheel);
            if (wheel.grounded)
            {
                grounded++;
                groundNormal += wheel.hit.normal;
                if (wheel.hit.rigidbody != null)
                    surfaceVelocity += wheel.hit.rigidbody.GetPointVelocity(wheel.hit.point);
            }
        }
        GroundedFraction = grounded * 0.25f;
        groundNormal = grounded > 0 ? groundNormal.normalized : transform.up;
        if (grounded > 0)
            surfaceVelocity /= grounded;

        Water?.Step(dt);
        currentSteering = Mathf.MoveTowards(currentSteering, steering,
            (Mathf.Abs(steering) < 0.01f ? steeringReturnSpeed : steeringResponse) * dt * (Water?.Steering ?? 1f));
        grip = Mathf.MoveTowards(grip, handbrake ? 0f : 1f, dt / (handbrake ? 0.12f : gripRecoveryTime));
        UpdateArcadeDrift(grounded, groundNormal, surfaceVelocity, dt);
        if (FreeRoam)
        {
            FreeRoam.Step(groundNormal, surfaceVelocity, dt, driftBlend, rearSlipSpeed);
            ForwardSpeedKmh = FreeRoam.ForwardSpeed * 3.6f;
            smoothThrottle = FreeRoam.Powertrain.Pedal;
            IsBraking = FreeRoam.Powertrain.Brake > 0f;
            UpdateRearSlip(dt);
        }
        else
        {
            UpdatePowertrain(dt, groundNormal, surfaceVelocity);
            if (grounded > 0) ApplyDriving(groundNormal, surfaceVelocity, grounded, dt);
        }
        if (grounded > 0)
        {
            float aeroLoad = Mathf.Min(downforce * body.linearVelocity.sqrMagnitude, body.mass * Physics.gravity.magnitude * 0.5f);
            body.AddForce(-groundNormal * (aeroLoad * GroundedFraction));
        }

        ApplyAntiRoll(wheels[0], wheels[1]);
        ApplyAntiRoll(wheels[2], wheels[3]);
        ApplyIdleHold(groundNormal, surfaceVelocity, grounded, dt);
        UpdateWheelSpin(dt);
    }

    private void ApplyIdleHold(Vector3 normal, Vector3 surfaceVelocity, int grounded, float dt)
    {
        // Static grip only: never interfere with pedals, a slide, a landing,
        // partial support, or a wall/very steep slope. Handbrake parking is OK.
        if (grounded < 3 || idleHoldAcceleration <= 0f || idleHoldSpeed <= 0f ||
            accelerator > .01f || serviceBrake > .01f || Mathf.Abs(throttle) > .01f ||
            driftBlend > .05f || Vector3.Dot(normal, Vector3.up) < .766f) return;
        Vector3 relative = body.linearVelocity - surfaceVelocity;
        Vector3 planar = Vector3.ProjectOnPlane(relative, normal);
        if (planar.sqrMagnitude > idleHoldSpeed * idleHoldSpeed ||
            Mathf.Abs(Vector3.Dot(relative, normal)) > .4f ||
            Mathf.Abs(Vector3.Dot(body.angularVelocity, normal)) > .3f) return;

        // Account for ALL forces already submitted this tick, including the
        // suspension and anti-roll forces. Cancelling gravity alone can push
        // the car uphill when those forces already support a banked surface.
        Vector3 acceleration = body.GetAccumulatedForce(dt) / body.mass;
        if (body.useGravity) acceleration += Physics.gravity;
        Vector3 correction = -planar / dt - Vector3.ProjectOnPlane(acceleration, normal);
        body.AddForce(Vector3.ClampMagnitude(correction, idleHoldAcceleration), ForceMode.Acceleration);
        // Do not freeze/teleport the Rigidbody: suspension, impacts, moving
        // ground and vertical motion must remain physically responsive.
    }

    private void UpdateSuspension(Wheel wheel)
    {
        Vector3 up = body.rotation * Vector3.up;
        // Physics must use the non-interpolated Rigidbody pose. LateUpdate uses
        // the rendered transform instead, so both histories share the same clock.
        Vector3 mount = PhysicsMount(wheel);
        wheel.previousLength = wheel.suspensionLength;
        int count = Physics.RaycastNonAlloc(mount, -up, groundHits,
            wheel.maximumLength + wheel.radius / .25f, groundLayers, QueryTriggerInteraction.Ignore);
        wheel.grounded = false;
        wheel.hit = default;
        wheel.suspensionLength = wheel.maximumLength;
        wheel.suspensionForce = 0f;
        float nearest = float.PositiveInfinity;
        float contactLength = wheel.maximumLength;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = groundHits[i];
            float alignment = Vector3.Dot(hit.normal, up);
            if (hit.collider.attachedRigidbody == body || hit.collider.transform.IsChildOf(transform) ||
                hit.distance >= nearest || alignment < .25f)
                continue;
            // Plane/sphere support, rather than subtracting radius along the
            // strut: on a bank the old calculation buried the tire in the road.
            float length = hit.distance - wheel.radius / alignment;
            if (length > wheel.maximumLength)
                continue;
            nearest = hit.distance;
            contactLength = length;
            wheel.hit = hit;
            wheel.grounded = true;
        }
        if (!wheel.grounded)
            return;

        wheel.suspensionLength = Mathf.Clamp(contactLength, wheel.minimumLength, wheel.maximumLength);
        Vector3 contactVelocity = wheel.hit.rigidbody == null ? Vector3.zero
            : wheel.hit.rigidbody.GetPointVelocity(wheel.hit.point);
        // The normal projection measures strut velocity relative to a slope or
        // moving platform, without differentiating noisy ray lengths on landing.
        float alignmentAtContact = Mathf.Max(.25f, Vector3.Dot(wheel.hit.normal, up));
        float suspensionSpeed = Vector3.Dot(body.GetPointVelocity(mount) - contactVelocity,
            wheel.hit.normal) / alignmentAtContact;
        float compression = suspensionTravel - contactLength;
        float sprungMass = body.mass * .25f;
        float dt = Time.fixedDeltaTime;
        float damper = suspensionDamper * (suspensionSpeed < 0f ? compressionDamping : reboundDamping);
        // Exponential velocity damping cannot reverse a corner's velocity in a
        // single tick. Retain the authored spring/ride height and force units.
        float stableDamper = sprungMass * (1f - Mathf.Exp(-damper * dt / sprungMass)) / dt;
        float bumpRange = Mathf.Min(bumpStopRange, wheel.maximumLength - wheel.minimumLength);
        float bump = Mathf.Max(0f, wheel.minimumLength + bumpRange - contactLength);
        float bumpForce = bumpStopSpring * bump * Mathf.Clamp01(bump / Mathf.Max(.001f, bumpRange));
        float springForce = Mathf.Max(0f, compression * suspensionSpring + bumpForce - suspensionSpeed * stableDamper);
        // A predictive unilateral end stop acts on the BODY, not just the mesh.
        // It arrests compression before the next step crosses the fender limit;
        // penetration recovery is bounded, so a curb cannot launch the chassis.
        float allowedSpeed = (contactLength - wheel.minimumLength) / dt;
        float stopForce = sprungMass * Mathf.Max(0f, -Mathf.Max(-2f, allowedSpeed) - suspensionSpeed) / dt;
        wheel.suspensionForce = Mathf.Clamp(Mathf.Max(springForce, stopForce),
            0f, body.mass * Physics.gravity.magnitude * maximumSuspensionLoad);
        Vector3 force = up * wheel.suspensionForce;
        body.AddForceAtPosition(force, mount);
        if (wheel.hit.rigidbody != null && !wheel.hit.rigidbody.isKinematic)
            wheel.hit.rigidbody.AddForceAtPosition(-force, wheel.hit.point);
    }

    private Vector3 PhysicsMount(Wheel wheel) =>
        body.position + body.rotation * Vector3.Scale(wheel.localMount, transform.lossyScale);

    private void UpdateArcadeDrift(int grounded, Vector3 normal, Vector3 surfaceVelocity, float dt)
    {
        if (!arcadeDrift || grounded < 2)
        {
            driftEngaged = false;
            driftBlend = 0f;
            driftReleaseGrace = driftEntryBuffer = 0f;
            ResetDriftTransfer();
            return;
        }
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, normal).normalized;
        float forwardSpeed = Vector3.Dot(body.linearVelocity - surfaceVelocity, forward);
        float speedThreshold = driftMinimumSpeed / 3.6f * (driftEngaged ? 0.65f : 1f);
        float steerThreshold = driftSteeringThreshold * (driftEngaged ? 0.45f : 1f);
        bool kick = handbrake || driftEntryBuffer > 0f;
        if (kick) steerThreshold = Mathf.Min(steerThreshold, 0.10f);
        bool askingForSlide = Mathf.Abs(steering) >= steerThreshold && (throttle > 0.1f || kick);
        // Briefly crossing neutral between steering directions does not require
        // a second kick. A deliberate lift, sustained neutral, or braking ends it.
        if (askingForSlide) driftReleaseGrace = .15f;
        else driftReleaseGrace = Mathf.Max(0f, driftReleaseGrace - dt);
        driftEngaged = forwardSpeed >= speedThreshold && throttle >= -0.05f &&
            (askingForSlide && (!handbrakeDriftEntry || kick || driftEngaged) ||
             handbrakeDriftEntry && driftEngaged && driftReleaseGrace > 0f);
        driftEntryBuffer = Mathf.Max(0f, driftEntryBuffer - dt);
        driftBlend = Mathf.MoveTowards(driftBlend, driftEngaged ? 1f : 0f,
            (driftEngaged ? driftEntryRate : driftExitRate) * dt);
    }

    private void ApplyDriving(Vector3 normal, Vector3 surfaceVelocity, int grounded, float dt)
    {
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, normal).normalized;
        Vector3 right = Vector3.Cross(normal, forward).normalized;
        Vector3 velocity = body.linearVelocity - surfaceVelocity;
        float forwardSpeed = Vector3.Dot(velocity, forward);
        float lateralSpeed = Vector3.Dot(velocity, right);
        float support = Mathf.Clamp01(grounded * 0.5f);
        Vector3 planarVelocity = Vector3.ProjectOnPlane(velocity, normal);
        bool assisted = arcadeDrift && forwardSpeed > 0.5f;
        Vector3 driveDirection = assisted ? planarVelocity.normalized : forward;

        float gravityAlongRoad = Vector3.Dot(Physics.gravity, driveDirection);
        float driveAcceleration;
        if (IsBraking)
            driveAcceleration = -Mathf.Clamp(forwardSpeed / dt + gravityAlongRoad,
                -brakingDeceleration * Mathf.Abs(throttle), brakingDeceleration * Mathf.Abs(throttle));
        else if (Mathf.Abs(throttle) > 0.01f)
            driveAcceleration = powertrain.DriveAcceleration * (Water?.Drive ?? 1f);
        else
            driveAcceleration = -Mathf.Clamp(forwardSpeed / dt + gravityAlongRoad, -coastingDeceleration, coastingDeceleration);

        if (handbrake)
        {
            float handbrakeDeceleration = assisted ? Mathf.Lerp(6f, driftHandbrakeDeceleration, driftBlend) : 6f;
            driveAcceleration = -Mathf.Clamp(forwardSpeed / dt + gravityAlongRoad,
                -handbrakeDeceleration, handbrakeDeceleration);
        }

        if (assisted && tightDriftSpeed > 0f && driftBlend > 0f)
        {
            // Use road speed, not nose speed: a sideways car is still moving fast.
            // Arc width sets the pace; the entry/exit blend keeps a steering tap
            // from abruptly braking the car. Never add throttle to reach the target.
            float tightness = Mathf.SmoothStep(0f, 1f, Mathf.Abs(currentSteering)) * driftBlend;
            float pace = Mathf.Lerp(topSpeed, Mathf.Min(tightDriftSpeed, topSpeed), tightness) / 3.6f;
            float paceAcceleration = (pace - planarVelocity.magnitude) / 0.8f - gravityAlongRoad;
            driveAcceleration = Mathf.Min(driveAcceleration, Mathf.Max(-driftSpeedScrub, paceAcceleration));
        }

        // Brake overspeed (including downhill travel) instead of snapping velocity.
        float speedForLimit = assisted ? planarVelocity.magnitude : forwardSpeed;
        float excess = speedForLimit > TopSpeedKmh / 3.6f ? speedForLimit - TopSpeedKmh / 3.6f
            : forwardSpeed < -reverseSpeed / 3.6f ? forwardSpeed + reverseSpeed / 3.6f : 0f;
        if (excess != 0f)
        {
            float correction = -Mathf.Clamp(excess / dt + gravityAlongRoad, -brakingDeceleration, brakingDeceleration);
            // The cap may add braking, never replace stronger driver braking
            // with a tiny correction or apply throttle to hold speed uphill.
            driveAcceleration = excess > 0f
                ? Mathf.Min(driveAcceleration, Mathf.Min(0f, correction))
                : Mathf.Max(driveAcceleration, Mathf.Max(0f, correction));
        }
        body.AddForce(driveDirection * (driveAcceleration * support), ForceMode.Acceleration);

        float wetGrip = Water?.Grip ?? 1f;
        float tireResponse = Mathf.Lerp(driftGrip, lateralGrip, grip) * wetGrip;
        float speedFraction = Mathf.Clamp01(Mathf.Abs(forwardSpeed) * 3.6f / topSpeed);
        float lockAngle = Mathf.Lerp(steeringAngle, highSpeedSteeringAngle, speedFraction);
        float yawLimit = Mathf.Lerp(turnRate, highSpeedTurnRate, speedFraction) * Mathf.Deg2Rad;
        float targetYaw = forwardSpeed * Mathf.Tan(currentSteering * lockAngle * Mathf.Deg2Rad) / Mathf.Max(0.1f, wheelbase);
        targetYaw = Mathf.Clamp(targetYaw, -yawLimit, yawLimit);

        if (assisted)
        {
            float speed = planarVelocity.magnitude;
            float noseAngle = -Mathf.Atan2(lateralSpeed, forwardSpeed);
            float pathYawRange = yawLimit * driftPathTurnScale * Mathf.Clamp01(forwardSpeed / 4f);
            float pathYaw = currentSteering * pathYawRange;
            float steerMagnitude = Mathf.Abs(currentSteering);
            float desiredAngle = Mathf.Lerp(driftMaximumAngle * 0.4f, driftMaximumAngle, steerMagnitude);
            if (handbrake) desiredAngle += 8f;
            desiredAngle *= Mathf.Sign(currentSteering) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(steerMagnitude / 0.2f));
            UpdateDriftTransfer(ref desiredAngle, ref pathYaw, noseAngle, pathYawRange, dt);
            float curveYaw = Mathf.Lerp(noseAngle * tireResponse, pathYaw * wetGrip, driftBlend);
            float limit = maxCorneringAcceleration * wetGrip / speed;
            curveYaw = Mathf.Clamp(curveYaw, -limit, limit);

            // Redirect road momentum through an acceleration, rather than
            // deleting sideways velocity or adding a hidden drift speed boost.
            // The exact rotation preserves planar speed even at larger timesteps.
            Vector3 curvedVelocity = Quaternion.AngleAxis(curveYaw * dt * Mathf.Rad2Deg, normal) * planarVelocity;
            body.AddForce((curvedVelocity - planarVelocity) * (support / dt), ForceMode.Acceleration);

            float assistedYaw = pathYaw + (desiredAngle * Mathf.Deg2Rad - noseAngle) * driftYawAssist;
            targetYaw = Mathf.Lerp(targetYaw, assistedYaw, driftBlend);
            // Automatic countersteer catches over-rotation and makes left/right
            // transitions forgiving; it never rotates/teleports the Transform.
            targetYaw = Mathf.Clamp(targetYaw, -140f * Mathf.Deg2Rad, 140f * Mathf.Deg2Rad);
        }
        else
        {
            float lateralAcceleration = -lateralSpeed * (1f - Mathf.Exp(-tireResponse * dt)) / dt;
            lateralAcceleration = Mathf.Clamp(lateralAcceleration, -maxCorneringAcceleration * wetGrip, maxCorneringAcceleration * wetGrip);
            body.AddForce(right * (lateralAcceleration * support), ForceMode.Acceleration);
        }

        if (grounded >= 2)
        {
            float yawRate = Vector3.Dot(body.angularVelocity, normal);
            float yawAcceleration = (targetYaw * (Water?.Steering ?? 1f) - yawRate) * (1f - Mathf.Exp(-turnResponse * dt)) / dt;
            float yawAccelerationLimit = assisted && driftTransferring ? 6f : 12f;
            body.AddTorque(normal * Mathf.Clamp(yawAcceleration, -yawAccelerationLimit, yawAccelerationLimit), ForceMode.Acceleration);
        }
    }

    internal float IslandDriftAngle(float steer, float nose, float yawRange, ref float pathYaw, float dt)
    {
        // The driver can trim the rear angle with throttle during a slide.
        float angle = driftMaximumAngle * Mathf.Lerp(.42f, 1, Mathf.Abs(steer));
        angle *= Mathf.Lerp(.55f, 1, Mathf.Clamp01(FreeRoam.Powertrain.Pedal));
        if (handbrake) angle += 15f;
        angle *= Mathf.Sign(steer) * Mathf.SmoothStep(0, 1, Mathf.Abs(steer) / .2f);
        UpdateDriftTransfer(ref angle, ref pathYaw, nose, yawRange, dt);
        return angle * Mathf.Deg2Rad;
    }

    private void UpdateDriftTransfer(ref float desiredAngle, ref float pathYaw, float noseAngle, float pathYawRange, float dt)
    {
        if (!driftEngaged || driftBlend < 0.5f)
            driftTransferring = false;
        else if (!driftTransferring && steering * driftTargetAngle < 0f
            && Mathf.Abs(steering) >= driftSteeringThreshold * 0.45f && Mathf.Abs(noseAngle) > 5f * Mathf.Deg2Rad)
        {
            driftTransferring = true;
            driftPathYawVelocity = 0f;
        }

        if (driftTransferring)
        {
            float requestedAngle = desiredAngle;
            float requestedPathYaw = pathYaw;
            // Swing the rear across progressively instead of replacing a
            // positive slip target with a negative one in a few keyboard ticks.
            driftTargetAngle = Mathf.MoveTowards(driftTargetAngle, requestedAngle,
                driftMaximumAngle / driftDirectionChangeTime * dt);
            // Let the chassis unwind before pulling its travel direction into
            // the other corner. Otherwise the whole car appears to sidestep.
            float release = 1f;
            if (noseAngle * requestedPathYaw < 0f)
                release = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Abs(noseAngle) * Mathf.Rad2Deg / 12f));
            driftPathYaw = Mathf.SmoothDamp(driftPathYaw, requestedPathYaw * release,
                ref driftPathYawVelocity, driftDirectionChangeTime * 0.75f, Mathf.Infinity, dt);
            desiredAngle = driftTargetAngle;
            pathYaw = driftPathYaw;
            if (Mathf.Abs(driftTargetAngle - requestedAngle) < 0.1f
                && Mathf.Abs(noseAngle * Mathf.Rad2Deg - requestedAngle) < 5f
                && Mathf.Abs(driftPathYaw - requestedPathYaw) < 0.015f)
                driftTransferring = false;
        }
        else
        {
            driftTargetAngle = desiredAngle;
            driftPathYaw = pathYaw;
            driftPathYawVelocity = 0f;
        }
        driftPathSteering = pathYawRange > 0.0001f ? Mathf.Clamp(pathYaw / pathYawRange, -1f, 1f) : currentSteering;
    }

    private void ResetDriftTransfer()
    {
        driftTransferring = false;
        driftTargetAngle = driftPathYaw = driftPathYawVelocity = driftPathSteering = 0f;
    }

    private void UpdateWheelSpin(float dt)
    {
        float rollingSteering = GetRollingSteering();
        float scrub = 0f;
        for (int i = 0; i < wheels.Length; i++)
        {
            Wheel wheel = wheels[i];
            float angle = i < 2 ? GetAckermannAngle(rollingSteering, i == 0) : 0f;
            Vector3 forward = transform.rotation * Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
            if (wheel.grounded)
            {
                Vector3 travel = body.GetPointVelocity(wheel.hit.point);
                if (wheel.hit.rigidbody != null) travel -= wheel.hit.rigidbody.GetPointVelocity(wheel.hit.point);
                forward = Vector3.ProjectOnPlane(forward, wheel.hit.normal).normalized;
                float rollingSpeed = Vector3.Dot(travel, forward);
                if (i >= 2)
                {
                    float sideways = Mathf.Abs(Vector3.Dot(travel, Vector3.Cross(wheel.hit.normal, forward)));
                    if (!(wheel.hit.collider is TerrainCollider))
                    {
                        scrub = Mathf.Max(scrub, Mathf.InverseLerp(1.4f, 4.5f, sideways) *
                            Mathf.InverseLerp(5f, 22f, Mathf.Atan2(sideways, Mathf.Max(.5f, Mathf.Abs(rollingSpeed))) * Mathf.Rad2Deg));
                        scrub = Mathf.Max(scrub, Mathf.InverseLerp(.8f, 3.3f, BurnoutSlipMps));
                    }
                    rollingSpeed = handbrake ? 0f : IsBurningOut
                        ? WheelRpm * (2f * Mathf.PI * drivenWheelRadius / 60f)
                        : rollingSpeed + rearSlipSpeed;
                }
                wheel.spinRate = rollingSpeed / wheel.radius * Mathf.Rad2Deg;
            }
            else if (handbrake && i >= 2) wheel.spinRate = 0f;
            else wheel.spinRate *= Mathf.Exp(-.4f * dt);
            wheel.lastSpinStep = wheel.spinRate * dt;
            wheel.spinAngle = Mathf.Repeat(wheel.spinAngle + wheel.lastSpinStep, 360f);
            wheel.previousSteer = wheel.steer;
            wheel.steer = i < 2 ? GetRenderedFrontAngle(i == 0) : 0f;
        }
        RearScrub = scrub;
    }

    private void UpdatePowertrain(float dt, Vector3 groundNormal, Vector3 surfaceVelocity)
    {
        Vector3 normal = GroundedFraction > 0f ? groundNormal : Vector3.up;
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, normal).normalized;
        float forwardSpeed = Vector3.Dot(body.linearVelocity - surfaceVelocity, forward);
        ForwardSpeedKmh = forwardSpeed * 3.6f;
        float roadSpeed = Vector3.ProjectOnPlane(body.linearVelocity - surfaceVelocity, normal).magnitude;
        IsBurningOut = BothPedals && !handbrake && wheels[2].grounded && wheels[3].grounded
            && (wheels[0].grounded || wheels[1].grounded) && roadSpeed < (IsBurningOut ? 1.5f : .9f);
        IsBraking = BothPedals || throttle * forwardSpeed < -0.5f;
        if (IsBraking || throttle * smoothThrottle < 0f)
            smoothThrottle = 0f;
        smoothThrottle = Mathf.MoveTowards(smoothThrottle, IsBraking ? 0f : throttle, throttleResponse * dt);
        UpdateRearSlip(dt);
        arcadePowertrain.Step(new ArcadePowertrain.Input
        {
            deltaTime = dt,
            forwardSpeedMps = forwardSpeed,
            drivenSlipMps = rearSlipSpeed,
            throttle = IsBurningOut ? accelerator : IsBraking || Mathf.Abs(throttle) < 0.01f ? 0f : smoothThrottle,
            wheelRadius = drivenWheelRadius,
            mass = body.mass,
            accelerationLimit = acceleration * EnginePowerMultiplier,
            powerMultiplier = EnginePowerMultiplier,
            topSpeedKmh = topSpeed,
            reverseSpeedKmh = reverseSpeed,
            unloaded = GroundedFraction == 0f || handbrake,
            burnout = IsBurningOut
        });
    }

    private void UpdateRearSlip(float dt)
    {
        float slipTarget = arcadeDrift && !handbrake && !IsBraking && wheels[2].grounded && wheels[3].grounded
            ? poweredWheelSlip * driftBlend * Mathf.Max(0f, smoothThrottle) *
              Mathf.InverseLerp(4f, driftMaximumAngle, Mathf.Abs(SlipAngle)) : 0f;
        rearSlipSpeed = Mathf.MoveTowards(rearSlipSpeed, slipTarget, dt * (slipTarget > rearSlipSpeed ? 8f : 14f));
    }

    private float GetSpeedAdjustedSteeringLock() =>
        Mathf.Lerp(steeringAngle, highSpeedSteeringAngle, Mathf.Clamp01(SpeedKmh / topSpeed));

    private float GetRollingSteering()
    {
        float lockAngle = GetSpeedAdjustedSteeringLock();
        float inputAngle = FreeRoam ? FreeRoam.WheelAngle : currentSteering * lockAngle;
        if (!arcadeDrift) return inputAngle;
        float countersteer = Mathf.Clamp(SlipAngle * 0.85f + inputAngle * 0.25f, -lockAngle, lockAngle);
        return Mathf.Lerp(inputAngle, countersteer, driftBlend);
    }

    private float GetRenderedFrontAngle(bool left)
    {
        float lockAngle = GetSpeedAdjustedSteeringLock();
        float gripAngle = GetAckermannAngle(FreeRoam ? FreeRoam.WheelAngle : currentSteering * lockAngle, left);
        if (!arcadeDrift || driftBlend <= 0f) return gripAngle;

        // In a slide, both front tires mostly follow the direction of travel,
        // not the steering input the drift assist uses to request a path.
        // Reduce the inner/outer angle split only on the rendered wheels.
        float driftLock = Mathf.Lerp(lockAngle, steeringAngle, driftBlend);
        float countersteer = Mathf.Clamp(SlipAngle * 1.1f, -driftLock, driftLock);
        float driftAngle = Mathf.Lerp(countersteer, GetAckermannAngle(countersteer, left), 0.25f);
        return Mathf.Lerp(gripAngle, driftAngle, driftBlend);
    }

    private float GetAckermannAngle(float angle, bool left)
    {
        if (Mathf.Abs(angle) < 0.1f)
            return angle;
        float radius = wheelbase / Mathf.Tan(Mathf.Abs(angle) * Mathf.Deg2Rad);
        bool inner = angle > 0f ? !left : left;
        return Mathf.Sign(angle) * Mathf.Atan2(wheelbase, Mathf.Max(0.1f, radius + (inner ? -1f : 1f) * trackWidth * 0.5f)) * Mathf.Rad2Deg;
    }

    private void ApplyAntiRoll(Wheel left, Wheel right)
    {
        if (!left.grounded || !right.grounded)
            return;
        float force = (left.suspensionLength - right.suspensionLength) / suspensionTravel * antiRollForce;
        force = Mathf.Clamp(force, -right.suspensionForce * 0.5f, left.suspensionForce * 0.5f);
        Vector3 up = body.rotation * Vector3.up;
        body.AddForceAtPosition(-up * force, PhysicsMount(left));
        body.AddForceAtPosition(up * force, PhysicsMount(right));
    }

    private void LateUpdate()
    {
        Water?.Render();
        float renderFraction = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
        UpdateWheelVisuals(Time.deltaTime, renderFraction);
        UpdateBodyMotion(Time.deltaTime);
    }

    private void UpdateWheelVisuals(float dt, float renderFraction)
    {
        float frontAngle = 0f;
        for (int i = 0; i < wheels.Length; i++)
        {
            Wheel wheel = wheels[i];
            Vector3 mount = transform.TransformPoint(wheel.localMount);
            float target = Mathf.Lerp(wheel.previousLength, wheel.suspensionLength, renderFraction);
            float lower = wheel.minimumLength, upper = wheel.maximumLength;
            if (wheel.grounded && wheel.hit.collider != null)
            {
                // Reproject the last physical contact plane onto the interpolated
                // chassis. No independent visual raycast or invented wheel bounce.
                Vector3 point = wheel.hit.point;
                if (wheel.hit.rigidbody != null)
                    point += wheel.hit.rigidbody.GetPointVelocity(point) * (renderFraction * Time.fixedDeltaTime);
                float alignment = Mathf.Max(.25f, Vector3.Dot(transform.up, wheel.hit.normal));
                float planeLength = (Vector3.Dot(mount - point, wheel.hit.normal) - wheel.radius) / alignment;
                float contactTarget = Mathf.Clamp(planeLength, lower, upper);
                lower = Mathf.Max(lower, contactTarget - maximumVisualSuspensionError);
                upper = Mathf.Min(upper, contactTarget + maximumVisualSuspensionError);
            }
            target = Mathf.Clamp(target, lower, upper);
            float blend = suspensionSmoothingTime <= 0f ? 1f : 1f - Mathf.Exp(-dt / suspensionSmoothingTime);
            wheel.visualLength = Mathf.Clamp(Mathf.Lerp(wheel.visualLength, target, blend),
                Mathf.Max(lower, target - maximumVisualSuspensionError),
                Mathf.Min(upper, target + maximumVisualSuspensionError));
            Vector3 position = mount - transform.up * wheel.visualLength;
            float angle = Mathf.LerpAngle(wheel.previousSteer, wheel.steer, renderFraction);
            if (i < 2) frontAngle += angle;
            // Steer the complete authored wheel pose, then roll around its own
            // axle. Spinning around car-root X before the model rotation would
            // rotate camber through the rolling cycle and make tilted wheels wobble.
            Quaternion rotation = transform.rotation * Quaternion.Euler(0f, angle, 0f)
                * GarageTunes.WheelRotation(VisualTune, i) * wheel.modelRotation
                * Quaternion.AngleAxis(wheel.spinAngle - wheel.lastSpinStep * (1f - renderFraction), wheel.localSpinAxis);
            wheel.visual.SetPositionAndRotation(position - rotation * wheel.centerOffset, rotation);
        }
        FrontWheelAngle = frontAngle * .5f;
    }

    private void OnValidate()
    {
        suspensionTravel = Mathf.Max(.01f, suspensionTravel);
        suspensionSpring = Mathf.Max(1f, suspensionSpring);
        suspensionDamper = Mathf.Max(0f, suspensionDamper);
        bumpStopRange = Mathf.Max(.001f, bumpStopRange);
        bumpStopSpring = Mathf.Max(0f, bumpStopSpring);
        for (int i = 0; i < 4; i++)
        {
            maximumCompression[i] = Mathf.Clamp(maximumCompression[i], 0f, suspensionTravel * .5f);
            maximumExtension[i] = Mathf.Clamp(maximumExtension[i], 0f, suspensionTravel * .5f);
            if (wheels[i] == null) continue;
            wheels[i].localMount = wheels[i].localRestCenter
                + Vector3.up * (suspensionTravel * .5f / transform.lossyScale.y);
            wheels[i].minimumLength = suspensionTravel * .5f - maximumCompression[i];
            wheels[i].maximumLength = suspensionTravel * .5f + maximumExtension[i];
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (!suspensionGizmos) return;
        Transform[] visuals = { frontLeft, frontRight, rearLeft, rearRight };
        for (int i = 0; i < 4; i++)
        {
            if (visuals[i] == null) continue;
            Wheel wheel = wheels[i];
            float rest = suspensionTravel * .5f;
            Vector3 mount = wheel != null ? transform.TransformPoint(wheel.localMount)
                : transform.TransformPoint(GetMeshBounds(visuals[i]).center) + transform.up * rest;
            float min = wheel != null ? wheel.minimumLength : rest - Mathf.Clamp(maximumCompression[i], 0f, rest);
            float max = wheel != null ? wheel.maximumLength : rest + Mathf.Clamp(maximumExtension[i], 0f, rest);
            Vector3 compressed = mount - transform.up * min;
            Vector3 extended = mount - transform.up * max;
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(compressed, extended);
            Gizmos.DrawWireSphere(extended, .015f);
            Gizmos.color = Color.red;
            Gizmos.DrawLine(compressed - transform.right * .12f, compressed + transform.right * .12f);
            Gizmos.color = Color.yellow;
            Vector3 bump = mount - transform.up * (min + Mathf.Min(bumpStopRange, max - min));
            Gizmos.DrawLine(bump - transform.right * .09f, bump + transform.right * .09f);
            if (wheel == null) continue;
            Gizmos.color = Color.white;
            Gizmos.DrawWireSphere(mount - transform.up * wheel.visualLength, wheel.radius);
            if (!wheel.grounded) continue;
            Gizmos.color = Color.green;
            Gizmos.DrawSphere(wheel.hit.point, .018f);
            Gizmos.DrawLine(wheel.hit.point, wheel.hit.point + wheel.hit.normal * .2f);
        }
    }

    private void UpdateBodyMotion(float dt)
    {
        if (dt <= 0f)
            return;
        if (bodyLean <= 0f)
        {
            ResetBodyMotion();
            return;
        }

        // Squat under propulsion, dive when braking, lean outward in a corner. In flight the
        // mesh settles to neutral while the Rigidbody owns the jump's attitude.
        float support = GroundedFraction * bodyLean;
        float longitudinal = LocalAcceleration.z;
        if (driftBlend > 0f && body != null)
        {
            // A held slide has centripetal acceleration in body-local Z even
            // at constant speed. Don't mistake that for braking or propulsion.
            Vector3 localVelocity = transform.InverseTransformDirection(body.linearVelocity);
            float speed = new Vector2(localVelocity.x, localVelocity.z).magnitude;
            if (speed > 1f)
            {
                float alongMotion = (LocalAcceleration.x * localVelocity.x + LocalAcceleration.z * localVelocity.z) / speed;
                longitudinal = Mathf.Lerp(longitudinal, alongMotion * (localVelocity.z < 0f ? -1f : 1f), driftBlend);
            }
        }
        sustainedAcceleration = Mathf.Lerp(sustainedAcceleration, longitudinal, 1f - Mathf.Exp(-2f * dt));
        // Keep a little squat/dive while the load is held, with a stronger,
        // spring-damped response when accelerating, braking or releasing load.
        float pitchLoad = longitudinal - sustainedAcceleration * (1f - bodySustainedPitch);
        float pitchTarget = Mathf.Clamp(-pitchLoad * bodyPitchPerAcceleration, -bodyMaxPitch, bodyMaxPitch);
        if (FreeRoam)
        {
            // The shell also feels the initial clutch release before the
            // filtered road acceleration catches up. Retain wheel-arch limits.
            float release = FreeRoam.Powertrain.ShiftRelease;
            pitchTarget = Mathf.Lerp(pitchTarget, Mathf.Sign(release) * bodyMaxPitch, Mathf.Abs(release));
        }
        Vector3 target = new Vector3(
            pitchTarget,
            Mathf.Clamp(-LocalAcceleration.y * bodyHeavePerAcceleration, -bodyMaxHeave, 0f),
            Mathf.Clamp(LocalAcceleration.x * bodyRollPerAcceleration, -bodyMaxRoll, bodyMaxRoll)) * support;

        // Exact damped-spring step for a constant target; rebound and damping
        // remain stable even across a long render frame.
        float omega = 2f * Mathf.PI * Mathf.Max(0.1f, bodySpringFrequency);
        float damping = Mathf.Clamp(bodySpringDamping, 0.01f, 0.99f);
        float decayRate = damping * omega;
        float frequency = omega * Mathf.Sqrt(1f - damping * damping);
        float decay = Mathf.Exp(-decayRate * dt);
        float cosine = Mathf.Cos(frequency * dt);
        float sine = Mathf.Sin(frequency * dt);
        Vector3 displacement = bodyMotion - target;
        Vector3 velocity = bodyMotionVelocity;
        bodyMotion = target + decay * (displacement * cosine + (velocity + decayRate * displacement) * (sine / frequency));
        bodyMotionVelocity = decay * (velocity * cosine - (decayRate * velocity + omega * omega * displacement) * (sine / frequency));

        float pitch = Mathf.Clamp(bodyMotion.x, -bodyMaxPitch, bodyMaxPitch);
        float roll = Mathf.Clamp(bodyMotion.z, -bodyMaxRoll, bodyMaxRoll);
        float heave = Mathf.Clamp(bodyMotion.y, -bodyMaxHeave, 0f);
        float scale = LimitBodyTravel(pitch, roll, heave, out float lift);
        Quaternion tilt = Quaternion.Euler(pitch * scale, 0f, roll * scale);
        float sway = -bodyMaxSway * roll / Mathf.Max(.01f, bodyMaxRoll);
        Vector3 pivotOffset = bodyRestPosition - bodyPivot;
        Vector3 offset = tilt * pivotOffset - pivotOffset
            + new Vector3(sway * scale, heave * scale + lift, 0f);
        carBody.localRotation = tilt * bodyRestRotation;
        carBody.localPosition = bodyRestPosition + offset;
        if (bodyLenses)
        {
            bodyLenses.localPosition = bodyRestPosition + offset + tilt * (bodyLensesRestPosition - bodyRestPosition);
            bodyLenses.localRotation = tilt * bodyLensesRestRotation;
        }
    }

    private float LimitBodyTravel(float pitch, float roll, float heave, out float lift)
    {
        // Small-angle vertical drop across the body. Project it along and across
        // each rendered axle to include the shoulders of a steered/cambered tire.
        Vector3 slope = new Vector3(-roll, 0f, pitch) * Mathf.Deg2Rad;
        Vector4 drops = default, room = default;
        float scale = 1f;
        float maxLift = bodyMaximumVisualTravel * .5f;
        float bumpLift = maxLift * .4f * GroundedFraction * bodyLean;
        for (int i = 0; i < wheels.Length; i++)
        {
            Wheel wheel = wheels[i];
            Vector3 axle = wheel.visual.localRotation * wheel.localSpinAxis;
            float shoulder = Mathf.Abs(Vector3.Dot(slope, axle)) * wheel.width * .5f
                + Vector3.Cross(slope, axle).magnitude * wheel.radius;
            float drop = Vector3.Dot(slope, wheel.localRestCenter - bodyPivot) - heave;
            float travel = Mathf.Abs(drop) + shoulder;
            if (travel > bodyMaximumVisualTravel)
                scale = Mathf.Min(scale, bodyMaximumVisualTravel / travel);
            drops[i] = drop + shoulder;
            // Tight arches can run out of space before the physical bump stop.
            // At deep compression, absorb only part of the bump with shell lift.
            float allowance = Mathf.Max(0f, i < 2 ? bodyArchAllowance.x : bodyArchAllowance.y);
            float limit = Mathf.Max(wheel.minimumLength, suspensionTravel * .5f - allowance);
            room[i] = Mathf.Max(-bumpLift, wheel.visualLength - limit);
            if (drops[i] > room[i] + maxLift)
                scale = Mathf.Min(scale, (room[i] + maxLift) / drops[i]);
        }

        // A bump can use the last of the travel mid-turn. Let the shell ride
        // up slightly rather than snapping level or pushing a tire off the road.
        lift = 0f;
        for (int i = 0; i < wheels.Length; i++)
            lift = Mathf.Max(lift, drops[i] * scale - room[i]);
        return scale;
    }

    private void ResetBodyMotion()
    {
        bodyMotion = bodyMotionVelocity = Vector3.zero;
        sustainedAcceleration = 0f;
        if (carBody == null || !bodyPoseInitialized)
            return;
        carBody.localPosition = bodyRestPosition;
        carBody.localRotation = bodyRestRotation;
        if (bodyLenses)
            bodyLenses.SetLocalPositionAndRotation(bodyLensesRestPosition, bodyLensesRestRotation);
    }

    private void OnDestroy() => Water?.Dispose();

    private void OnDisable()
    {
        Water?.Clear();
        RunningCars.Remove(this);
        throttle = steering = currentSteering = 0f;
        accelerator = serviceBrake = 0f;
        IsBurningOut = IsBraking = false;
        smoothThrottle = 0f;
        handbrake = false;
        driftEngaged = false;
        driftBlend = 0f;
        driftEntryBuffer = driftReleaseGrace = rearSlipSpeed = RearScrub = 0f;
        ResetDriftTransfer();
        powertrain?.Reset();
        if (FreeRoam) FreeRoam.ResetHandling(false);
        ResetBodyMotion();
        foreach (Wheel wheel in wheels)
        {
            if (wheel == null) continue;
            wheel.previousLength = wheel.visualLength = wheel.suspensionLength;
            wheel.previousSteer = wheel.steer;
        }
    }

    // Endless courses move the recovery point forward before old chunks retire.
    // Existing scenes retain the spawn pose captured in Awake.
    public void SetRecoveryPose(Vector3 position, Quaternion rotation)
    {
        spawnPosition = position;
        spawnRotation = rotation;
    }

    public void ShiftWorldOrigin(Vector3 offset)
    {
        spawnPosition -= offset;
        body.position -= offset;
        transform.position = body.position;
        // Effects use this revision to break strokes/clear world-space smoke.
        ResetRevision++;
        foreach (Wheel wheel in wheels) { wheel.grounded = false; wheel.hit = default; }
        if (TryGetComponent(out TireSkidMarks marks)) marks.ClearForOriginShift();
        if (Camera.main != null && Camera.main.TryGetComponent(out RacingChaseCamera chase) && chase.Target == this)
            chase.ShiftWorldOrigin(offset);
    }

    public void ResetCar()
    {
        Water?.Clear();
        ResetRevision++;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        Vector3 resetPosition = spawnPosition + Vector3.up * 0.35f;
        body.position = resetPosition;
        body.rotation = spawnRotation;
        // Update the interpolated transform immediately, before snapping the camera.
        transform.SetPositionAndRotation(resetPosition, spawnRotation);
        FrontWheelAngle = currentSteering = 0f;
        throttle = steering = smoothThrottle = 0f;
        accelerator = serviceBrake = 0f;
        IsBurningOut = false;
        handbrake = false;
        grip = 1f;
        driftEngaged = false;
        driftBlend = 0f;
        driftEntryBuffer = driftReleaseGrace = rearSlipSpeed = RearScrub = 0f;
        ResetDriftTransfer();
        powertrain?.Reset();
        if (FreeRoam) FreeRoam.ResetHandling(true);
        ForwardSpeedKmh = 0f;
        IsBraking = false;
        SlipAngle = GroundedFraction = 0f;
        previousVelocity = LocalAcceleration = Vector3.zero;
        ResetBodyMotion();
        foreach (Wheel wheel in wheels)
        {
            wheel.grounded = false;
            wheel.hit = default;
            wheel.suspensionLength = wheel.previousLength = wheel.visualLength = wheel.maximumLength;
            wheel.previousSteer = wheel.steer = 0f;
            wheel.suspensionForce = wheel.spinAngle = wheel.spinRate = wheel.lastSpinStep = 0f;
        }
        body.WakeUp();
        if (Camera.main != null && Camera.main.TryGetComponent(out RacingChaseCamera chase) && chase.Target == this)
            chase.SnapToTarget();
    }
}
