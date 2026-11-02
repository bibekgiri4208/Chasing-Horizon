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
    [SerializeField, Min(1f)] private float topSpeed = 180f;
    [SerializeField, Min(1f)] private float reverseSpeed = 35f;
    [SerializeField, Min(0f)] private float motorTorque = 1900f;
    [SerializeField, Min(0f)] private float brakeTorque = 6500f;
    [SerializeField, Range(1f, 50f)] private float steeringAngle = 32f;
    [SerializeField, Range(1f, 20f)] private float highSpeedSteeringAngle = 7f;
    [SerializeField, Min(0f)] private float steeringResponse = 65f;
    [SerializeField] private Vector3 centerOfMass = new Vector3(0f, -0.12f, 0.05f);

    [Header("Power delivery")]
    [SerializeField, Min(0.1f)] private float throttleResponse = 3f;
    [SerializeField, Range(0f, 1f)] private float rearDriveBias = 0.72f;
    [SerializeField, Range(0f, 1f)] private float tractionControl = 0.45f;
    [SerializeField, Min(0f)] private float engineBraking = 140f;
    [SerializeField, Min(0.01f)] private float gearShiftTime = 0.18f;
    [SerializeField, Min(0f)] private float aerodynamicDrag = 0.45f;

    [Header("Cornering and drift")]
    [SerializeField, Min(1f)] private float steeringReturnSpeed = 110f;
    [SerializeField, Min(1f)] private float corneringAcceleration = 18f;
    [SerializeField, Range(0f, 1f)] private float counterSteerAssist = 0.3f;
    [SerializeField, Range(0f, 0.5f)] private float powerOversteer = 0.18f;
    [SerializeField, Min(0.05f)] private float gripRecoveryTime = 0.55f;
    [SerializeField, Range(0.5f, 0.8f)] private float frontBrakeBias = 0.62f;
    [SerializeField, Range(0f, 1f)] private float bodyLean = 1f;

    [Header("Suspension and grip")]
    [SerializeField, Min(0.01f)] private float suspensionTravel = 0.18f;
    [SerializeField, Min(1f)] private float suspensionSpring = 32000f;
    [SerializeField, Min(0f)] private float suspensionDamper = 4000f;
    [SerializeField, Min(0f)] private float antiRollForce = 3800f;
    [SerializeField, Min(0f)] private float downforce = 2.2f;
    [SerializeField, Range(0.1f, 1f)] private float handbrakeGrip = 0.42f;

    [Header("Camera")]
    [Tooltip("Automatically makes the scene's Main Camera follow this car.")]
    [SerializeField] private bool followWithMainCamera = true;

    private sealed class Wheel
    {
        public Transform visual;
        public WheelCollider collider;
        public Quaternion modelRotation;
        public Vector3 centerOffset;
        public float sidewaysStiffness;
    }

    private readonly Wheel[] wheels = new Wheel[4];
    private Rigidbody body;
    private Vector3 spawnPosition;
    private Quaternion spawnRotation;
    private float throttle;
    private float steering;
    private float currentSteering;
    private bool handbrake;
    private float smoothThrottle;
    private float smoothBrake;
    private float rearGrip = 1f;
    private float shiftTimer;
    private float wheelbase;
    private float trackWidth;
    private Vector3 previousVelocity;
    private Quaternion bodyRestRotation;
    private Quaternion bodyLeanRotation = Quaternion.identity;
    private static readonly float[] GearSpeedFractions = { 0.24f, 0.43f, 0.64f, 0.83f, 1f };

    public float SpeedKmh => body == null ? 0f : body.linearVelocity.magnitude * 3.6f;
    public Rigidbody Body => body;
    public int Gear { get; private set; } = 1;
    public float EngineRpm { get; private set; } = 1000f;
    public float SlipAngle { get; private set; }
    public float SteeringInput => steering;
    public float ThrottleInput => smoothThrottle;
    public Vector3 LocalAcceleration { get; private set; }
    public float GroundedFraction { get; private set; }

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
        bodyRestRotation = carBody.localRotation;
        previousVelocity = body.linearVelocity;
        body.centerOfMass = centerOfMass;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.solverIterations = 12;
        body.solverVelocityIterations = 4;

        // Fit the chassis only, not the wheels. A box is stable and inexpensive.
        Bounds chassis = GetMeshBounds(carBody);
        BoxCollider chassisCollider = GetComponent<BoxCollider>();
        chassisCollider.center = chassis.center;
        chassisCollider.size = Vector3.Scale(chassis.size, new Vector3(0.92f, 0.85f, 0.94f));

        // Physics wheels are separate, unrotated siblings of the visual wheels.
        // In particular, FL/RL's authored 180-degree rotation must NOT affect physics.
        wheels[0] = CreateWheel(frontLeft);
        wheels[1] = CreateWheel(frontRight);
        wheels[2] = CreateWheel(rearLeft);
        wheels[3] = CreateWheel(rearRight);
        wheelbase = Mathf.Abs(wheels[0].collider.transform.localPosition.z - wheels[2].collider.transform.localPosition.z);
        trackWidth = Mathf.Abs(wheels[0].collider.transform.localPosition.x - wheels[1].collider.transform.localPosition.x);
        wheels[0].collider.ConfigureVehicleSubsteps(5f, 12, 15);
    }

    private void Start()
    {
        if (!followWithMainCamera || Camera.main == null)
            return;

        RacingChaseCamera chase = Camera.main.GetComponent<RacingChaseCamera>();
        if (chase == null)
            chase = Camera.main.gameObject.AddComponent<RacingChaseCamera>();
        chase.SetTarget(this);
    }

    private Wheel CreateWheel(Transform visual)
    {
        Bounds bounds = GetMeshBounds(visual);
        GameObject wheelObject = new GameObject(visual.name + " Physics");
        wheelObject.layer = gameObject.layer;
        wheelObject.transform.SetParent(transform, false);
        // At target compression the wheel should sit at the original mesh center.
        wheelObject.transform.localPosition = bounds.center + Vector3.up * suspensionTravel * 0.5f;
        WheelCollider wheelCollider = wheelObject.AddComponent<WheelCollider>();
        wheelCollider.radius = Mathf.Max(0.05f, Mathf.Max(bounds.extents.y, bounds.extents.z));
        wheelCollider.mass = 20f;
        wheelCollider.suspensionDistance = suspensionTravel;
        wheelCollider.forceAppPointDistance = 0.1f;
        wheelCollider.wheelDampingRate = 0.5f;
        JointSpring spring = wheelCollider.suspensionSpring;
        spring.spring = suspensionSpring;
        spring.damper = suspensionDamper;
        spring.targetPosition = 0.5f;
        wheelCollider.suspensionSpring = spring;

        WheelFrictionCurve forward = wheelCollider.forwardFriction;
        forward.extremumSlip = 0.4f;
        forward.extremumValue = 1f;
        forward.asymptoteSlip = 0.8f;
        forward.asymptoteValue = 0.5f;
        forward.stiffness = 1.5f;
        wheelCollider.forwardFriction = forward;
        WheelFrictionCurve sideways = wheelCollider.sidewaysFriction;
        sideways.extremumSlip = 0.2f;
        sideways.extremumValue = 1f;
        sideways.asymptoteSlip = 0.5f;
        sideways.asymptoteValue = 0.75f;
        sideways.stiffness = visual == frontLeft || visual == frontRight ? 1.7f : 1.6f;
        wheelCollider.sidewaysFriction = sideways;

        return new Wheel
        {
            visual = visual,
            collider = wheelCollider,
            modelRotation = Quaternion.Inverse(transform.rotation) * visual.rotation,
            centerOffset = Quaternion.Inverse(visual.rotation) * (transform.TransformPoint(bounds.center) - visual.position),
            sidewaysStiffness = sideways.stiffness
        };
    }

    private Bounds GetMeshBounds(Transform model)
    {
        // Mesh-space bounds work even when the imported mesh is not CPU-readable
        // or its pivot is not centered. Include the rim children as well.
        Bounds result = new Bounds(transform.InverseTransformPoint(model.position), Vector3.zero);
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
                point = transform.InverseTransformPoint(filter.transform.TransformPoint(point));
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
        throttle = 0f;
        steering = 0f;
        handbrake = false;
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            throttle = ((keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) ? 1f : 0f)
                - ((keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) ? 1f : 0f);
            steering = ((keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) ? 1f : 0f)
                - ((keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) ? 1f : 0f);
            handbrake = keyboard.spaceKey.isPressed;
            if (keyboard.rKey.wasPressedThisFrame)
                ResetCar();
        }

        Gamepad gamepad = Gamepad.current;
        if (gamepad != null)
        {
            float triggerInput = gamepad.rightTrigger.ReadValue() - gamepad.leftTrigger.ReadValue();
            float stickInput = gamepad.leftStick.x.ReadValue();
            if (Mathf.Abs(triggerInput) > Mathf.Abs(throttle))
                throttle = triggerInput;
            if (Mathf.Abs(stickInput) > Mathf.Abs(steering))
                steering = stickInput;
            handbrake |= gamepad.buttonEast.isPressed;
            if (gamepad.selectButton.wasPressedThisFrame)
                ResetCar();
        }
    }

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        Vector3 localVelocity = transform.InverseTransformDirection(body.linearVelocity);
        float forwardSpeed = localVelocity.z;
        float speed = Mathf.Abs(forwardSpeed);
        Vector3 acceleration = Vector3.ClampMagnitude((body.linearVelocity - previousVelocity) / dt, 35f);
        previousVelocity = body.linearVelocity;
        LocalAcceleration = Vector3.Lerp(LocalAcceleration, transform.InverseTransformDirection(acceleration), 1f - Mathf.Exp(-8f * dt));
        SlipAngle = Mathf.Atan2(localVelocity.x, Mathf.Max(1f, speed)) * Mathf.Rad2Deg;
        int grounded = 0;
        foreach (Wheel wheel in wheels)
            if (wheel.collider.isGrounded)
                grounded++;
        GroundedFraction = grounded * 0.25f;

        float speedFraction = Mathf.Clamp01(SpeedKmh / topSpeed);
        float steerLimit = Mathf.Lerp(steeringAngle, highSpeedSteeringAngle, speedFraction);
        // Keep full parking lock but stop keyboard input demanding impossible
        // lateral acceleration at speed. Inner/outer wheels use Ackermann geometry.
        float corneringLimit = Mathf.Atan2(corneringAcceleration * wheelbase, speed * speed) * Mathf.Rad2Deg + 2f;
        steerLimit = Mathf.Min(steerLimit, corneringLimit);
        float shapedSteering = Mathf.Lerp(steering, steering * Mathf.Abs(steering), speedFraction * 0.65f);
        float counterSteer = forwardSpeed > 4f && grounded >= 2
            ? Mathf.Clamp(SlipAngle * counterSteerAssist, -10f, 10f) * Mathf.InverseLerp(4f, 12f, forwardSpeed) : 0f;
        float desiredSteering = Mathf.Clamp(shapedSteering * steerLimit + counterSteer, -steeringAngle, steeringAngle);
        float response = Mathf.Abs(steering) < 0.05f ? steeringReturnSpeed : Mathf.Lerp(steeringResponse, steeringResponse * 0.5f, speedFraction);
        currentSteering = Mathf.MoveTowards(currentSteering, desiredSteering, response * dt);

        bool changingDirection = throttle * forwardSpeed < -0.5f;
        float requestedThrottle = changingDirection ? 0f : throttle;
        smoothThrottle = Mathf.MoveTowards(smoothThrottle, requestedThrottle,
            (Mathf.Abs(requestedThrottle) > Mathf.Abs(smoothThrottle) ? throttleResponse : throttleResponse * 2f) * dt);
        smoothBrake = Mathf.MoveTowards(smoothBrake, changingDirection ? Mathf.Abs(throttle) : 0f, dt * 7f);
        float engineTorque = UpdatePowertrain(speed * 3.6f, dt);
        float speedLimit = throttle >= 0f ? topSpeed : reverseSpeed;
        float limiter = 1f - Mathf.InverseLerp(speedLimit * 0.92f, speedLimit, speed * 3.6f);
        float drive = changingDirection ? 0f : smoothThrottle * engineTorque * limiter;
        float powerSlide = powerOversteer * Mathf.Clamp01(smoothThrottle) * Mathf.InverseLerp(4f, 18f, speed)
            * Mathf.InverseLerp(3f, 18f, Mathf.Abs(SlipAngle));
        float targetGrip = handbrake && speed > 2f ? handbrakeGrip : 1f - powerSlide;
        rearGrip = Mathf.MoveTowards(rearGrip, targetGrip, dt / (handbrake ? 0.12f : gripRecoveryTime));

        for (int i = 0; i < wheels.Length; i++)
        {
            Wheel wheel = wheels[i];
            bool rear = i >= 2;
            float driveShare = (rear ? rearDriveBias : 1f - rearDriveBias) * 0.5f;
            float wheelDrive = drive * driveShare;
            float wheelBrake = smoothBrake * brakeTorque * (rear ? 1f - frontBrakeBias : frontBrakeBias) * 0.5f;
            if (wheel.collider.GetGroundHit(out WheelHit hit))
            {
                // Progressive traction control / ABS, rather than instant grip clamps.
                float spin = Mathf.InverseLerp(0.35f, 1.2f, Mathf.Abs(hit.forwardSlip));
                wheelDrive *= 1f - spin * tractionControl;
                wheelBrake *= 1f - Mathf.InverseLerp(0.65f, 1.5f, Mathf.Abs(hit.forwardSlip)) * 0.65f;
            }
            wheel.collider.steerAngle = rear ? 0f : GetAckermannAngle(currentSteering, i == 0);
            wheel.collider.motorTorque = rear && handbrake ? 0f : wheelDrive;
            if (Mathf.Abs(throttle) < 0.05f)
                wheelBrake += engineBraking * driveShare;
            wheel.collider.brakeTorque = rear && handbrake ? brakeTorque * 0.45f : wheelBrake;
            WheelFrictionCurve friction = wheel.collider.sidewaysFriction;
            friction.stiffness = wheel.sidewaysStiffness * (rear ? rearGrip : 1f);
            wheel.collider.sidewaysFriction = friction;
        }

        ApplyAntiRoll(wheels[0].collider, wheels[1].collider);
        ApplyAntiRoll(wheels[2].collider, wheels[3].collider);
        if (grounded > 0)
            body.AddForce(-transform.up * (downforce * body.linearVelocity.sqrMagnitude));
        body.AddForce(-body.linearVelocity * (aerodynamicDrag * body.linearVelocity.magnitude));
    }

    private float UpdatePowertrain(float speedKmh, float dt)
    {
        shiftTimer = Mathf.Max(0f, shiftTimer - dt);
        if (smoothThrottle < -0.05f)
        {
            Gear = 1;
            EngineRpm = Mathf.Lerp(1000f, 6500f, Mathf.Clamp01(speedKmh / reverseSpeed));
            return motorTorque * 0.7f;
        }

        if (shiftTimer <= 0f)
        {
            int previousGear = Gear;
            if (Gear < GearSpeedFractions.Length && speedKmh > topSpeed * GearSpeedFractions[Gear - 1] * 0.92f)
                Gear++;
            else if (Gear > 1 && speedKmh < topSpeed * GearSpeedFractions[Gear - 2] * 0.68f)
                Gear--;
            if (previousGear != Gear)
                shiftTimer = gearShiftTime;
        }
        float revFraction = Mathf.Clamp01(speedKmh / (topSpeed * GearSpeedFractions[Gear - 1]));
        EngineRpm = Mathf.Lerp(1000f, 7000f, revFraction);
        float torqueBand = 0.72f + Mathf.Sin(revFraction * Mathf.PI) * 0.28f;
        float gearing = Mathf.Lerp(1.15f, 0.55f, (Gear - 1f) / (GearSpeedFractions.Length - 1f));
        float shiftPower = Mathf.Lerp(1f, 0.2f, Mathf.Clamp01(shiftTimer / gearShiftTime));
        return motorTorque * torqueBand * gearing * shiftPower;
    }

    private float GetAckermannAngle(float angle, bool left)
    {
        if (Mathf.Abs(angle) < 0.1f)
            return angle;
        float radius = wheelbase / Mathf.Tan(Mathf.Abs(angle) * Mathf.Deg2Rad);
        bool inner = angle > 0f ? !left : left;
        return Mathf.Sign(angle) * Mathf.Atan2(wheelbase, Mathf.Max(0.1f, radius + (inner ? -1f : 1f) * trackWidth * 0.5f)) * Mathf.Rad2Deg;
    }

    private void ApplyAntiRoll(WheelCollider left, WheelCollider right)
    {
        bool leftGrounded = left.GetGroundHit(out WheelHit leftHit);
        bool rightGrounded = right.GetGroundHit(out WheelHit rightHit);
        float leftTravel = leftGrounded
            ? Mathf.Clamp01((-left.transform.InverseTransformPoint(leftHit.point).y - left.radius) / left.suspensionDistance) : 1f;
        float rightTravel = rightGrounded
            ? Mathf.Clamp01((-right.transform.InverseTransformPoint(rightHit.point).y - right.radius) / right.suspensionDistance) : 1f;
        float force = (leftTravel - rightTravel) * antiRollForce;
        if (leftGrounded)
            body.AddForceAtPosition(left.transform.up * -force, left.transform.position);
        if (rightGrounded)
            body.AddForceAtPosition(right.transform.up * force, right.transform.position);
    }

    private void LateUpdate()
    {
        Quaternion lean = Quaternion.Euler(
            Mathf.Clamp(-LocalAcceleration.z * 0.16f, -2f, 2f) * bodyLean,
            0f, Mathf.Clamp(LocalAcceleration.x * 0.22f, -3f, 3f) * bodyLean);
        bodyLeanRotation = Quaternion.Slerp(bodyLeanRotation, lean, 1f - Mathf.Exp(-6f * Time.deltaTime));
        carBody.localRotation = bodyRestRotation * bodyLeanRotation;
        foreach (Wheel wheel in wheels)
        {
            wheel.collider.GetWorldPose(out Vector3 position, out Quaternion rotation);
            // Apply model orientation AFTER the physics spin/steer, preserving the
            // mirrored left wheels without reversing their world-space rolling axis.
            rotation *= wheel.modelRotation;
            wheel.visual.SetPositionAndRotation(position - rotation * wheel.centerOffset, rotation);
        }
    }

    private void OnDisable()
    {
        throttle = steering = currentSteering = 0f;
        smoothThrottle = smoothBrake = 0f;
        handbrake = false;
        foreach (Wheel wheel in wheels)
        {
            if (wheel == null || wheel.collider == null)
                continue;
            wheel.collider.motorTorque = 0f;
            wheel.collider.brakeTorque = brakeTorque;
        }
    }

    public void ResetCar()
    {
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        Vector3 resetPosition = spawnPosition + Vector3.up * 0.35f;
        body.position = resetPosition;
        body.rotation = spawnRotation;
        // Update the interpolated transform immediately, before snapping the camera.
        transform.SetPositionAndRotation(resetPosition, spawnRotation);
        currentSteering = 0f;
        throttle = steering = smoothThrottle = smoothBrake = shiftTimer = 0f;
        handbrake = false;
        rearGrip = 1f;
        Gear = 1;
        EngineRpm = 1000f;
        SlipAngle = GroundedFraction = 0f;
        previousVelocity = LocalAcceleration = Vector3.zero;
        bodyLeanRotation = Quaternion.identity;
        carBody.localRotation = bodyRestRotation;
        foreach (Wheel wheel in wheels)
        {
            wheel.collider.motorTorque = 0f;
            wheel.collider.brakeTorque = brakeTorque;
            wheel.collider.steerAngle = 0f;
            WheelFrictionCurve friction = wheel.collider.sidewaysFriction;
            friction.stiffness = wheel.sidewaysStiffness;
            wheel.collider.sidewaysFriction = friction;
        }
        body.WakeUp();
        if (Camera.main != null && Camera.main.TryGetComponent(out RacingChaseCamera chase) && chase.Target == this)
            chase.SnapToTarget();
    }
}
