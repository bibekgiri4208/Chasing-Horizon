using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(100)]
public sealed class RacingChaseCamera : MonoBehaviour
{
    [SerializeField] private ArcadeCarController target;
    [Header("Chase framing")]
    [SerializeField, Min(0.5f)] private float distance = 3.6f;
    [SerializeField, Min(0f)] private float height = 1.1f;
    [SerializeField, Min(0f)] private float lookHeight = 0.5f;
    [SerializeField, Min(0f)] private float lookAhead = 1.8f;
    [SerializeField, Min(0.01f)] private float positionSmoothTime = 0.14f;
    [SerializeField, Min(0.01f)] private float verticalSmoothTime = 0.28f;
    [SerializeField, Min(0.01f)] private float yawSmoothTime = 0.26f;
    [SerializeField, Min(0.01f)] private float lookSmoothTime = 0.12f;
    [Header("Inertia and drift")]
    [Tooltip("Blend between the car's nose and its actual direction of travel during a slide.")]
    [SerializeField, Range(0f, 1f)] private float velocityHeadingInfluence = 0.5f;
    [Tooltip("Follow the slide's travel direction more than the nose, so the car rotates visibly inside the frame.")]
    [SerializeField, Range(0f, 1f)] private float driftHeadingInfluence = 0.88f;
    [SerializeField, Min(0.01f)] private float driftYawSmoothTime = 0.2f;
    [SerializeField, Min(0.01f)] private float driftSmoothTime = 0.24f;
    [SerializeField, Range(0f, 1f)] private float driftSideOffset = 0.3f;
    [SerializeField, Min(0f)] private float driftExtraDistance = 0.2f;
    [SerializeField, Min(0f)] private float velocityLookAhead = 0.055f;
    [Tooltip("Overall strength of roll, pitch and sideways sway. Zero keeps a level horizon.")]
    [SerializeField, Range(0f, 1f)] private float motionStrength = 1f;
    [SerializeField, Range(0f, 6f)] private float cornerBank = 0.5f;
    [SerializeField, Range(0f, 8f)] private float driftBank = 3.6f;
    [SerializeField, Range(0f, 10f)] private float maximumBank = 2f;
    [SerializeField, Min(0.01f)] private float bankSmoothTime = 0.3f;
    [SerializeField, Range(0f, 3f)] private float accelerationPitch = 1.6f;
    [SerializeField, Range(0f, 1f)] private float accelerationMovement = 0.45f;
    [Header("Sense of speed")]
    [SerializeField, Range(30f, 100f)] private float baseFieldOfView = 60f;
    [SerializeField, Range(30f, 110f)] private float fastFieldOfView = 68f;
    [SerializeField, Min(1f)] private float fullEffectSpeed = 90f;
    [SerializeField, Min(0f)] private float extraDistanceAtSpeed = 0.35f;
    [SerializeField, Range(0f, 1f)] private float speedVibration = .72f;
    [SerializeField, Range(0f, 1f)] private float speedBlur = .85f;
    [Header("Obstacles")]
    [SerializeField] private LayerMask obstacleLayers = ~0;
    [SerializeField, Min(0.05f)] private float collisionRadius = 0.25f;
    [SerializeField, Min(0.01f)] private float obstacleReturnTime = 0.35f;

    [Header("Free look (V / Y toggles, mouse / right stick orbits)")]
    [Tooltip("Degrees per mouse pixel. Mouse delta is already per-frame; no delta-time multiplier is needed.")]
    [SerializeField, Range(0.01f, 1f)] private float mouseSensitivity = 0.15f;
    [Tooltip("Orbit speed in degrees per second at full right-stick deflection.")]
    [SerializeField, Min(0f)] private float rightStickOrbitSpeed = 160f;
    [SerializeField, Range(0f, 45f)] private float minimumOrbitPitch = 5f;
    [SerializeField, Range(45f, 85f)] private float maximumOrbitPitch = 70f;

    private readonly RaycastHit[] obstacleHits = new RaycastHit[32];
    private Camera view;
    private Vector3 followPosition;
    private Vector3 followVelocity;
    private Vector3 smoothLookPoint;
    private Vector3 lookVelocity;
    private float yaw;
    private float yawVelocity;
    private float speedEffect;
    private float bank;
    private float bankVelocity;
    private float pitch;
    private float roadAim;
    private float driftBlend, driftBlendVelocity;
    private float driftSide, driftSideVelocity;
    private float accelerationOffset;
    private float armLength;
    private float armVelocity;
    private Quaternion heading = Quaternion.identity;
    private bool initialized;
    private bool freeLook;
    private float orbitYaw;
    private float orbitPitch;
    private float modeTransitionRemaining;
    private bool cursorCaptured;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private bool firstPerson;
    private CarCockpit cockpit;

    public ArcadeCarController Target => target;
    public bool IsFreeLooking => freeLook;
    public bool IsFirstPerson => cockpit && cockpit.IsConfigured && !freeLook;
    internal Vector4 SpeedExposure { get; private set; }

    private void Awake()
    {
        view = GetComponent<Camera>();
        firstPerson = MenuSettings.FirstPerson;
        view.nearClipPlane = 0.1f;
        // Preserve Unity's SRP lamp-source glows and HDR particle highlights.
        // Nearby brake-light illumination comes from the prefab's Unity Lights.
        view.allowHDR = true;
        var cameraData = view.GetUniversalAdditionalCameraData();
        cameraData.renderPostProcessing = true;
        // Tire smoke uses scene depth to soften intersections with the road/car,
        // including on pipeline quality levels that disable depth by default.
        cameraData.requiresDepthTexture = true;
    }

    private void OnEnable()
    {
        initialized = false;
    }

    public void ShiftWorldOrigin(Vector3 offset)
    {
        MenuSettings.ResetCameraHistory(view);
        followPosition -= offset;
        smoothLookPoint -= offset;
        transform.position -= offset;
    }

    public void SetTarget(ArcadeCarController car)
    {
        if (target != car)
        {
            ReleaseCursor();
            freeLook = false;
            LeaveCockpit();
        }
        target = car;
        SnapToTarget();
    }

    public void SetFirstPerson(bool enabled)
    {
        firstPerson = enabled;
        ReleaseCursor();
        freeLook = false;
        SnapToTarget();
    }

    private void LeaveCockpit()
    {
        if (cockpit) cockpit.Hide();
        cockpit = null;
        if (view) view.nearClipPlane = .1f;
    }

    private void Update()
    {
        if (target == null || !Application.isFocused || Time.timeScale <= 0f)
        {
            ReleaseCursor();
            return;
        }
        ReadLookInput();
    }

    private void ReadLookInput()
    {
        Keyboard keyboard = Keyboard.current;
        Gamepad gamepad = Gamepad.current;
        bool gamepadToggle = gamepad != null && gamepad.buttonNorth.wasPressedThisFrame;
        if (gamepadToggle || (keyboard != null && keyboard.vKey.wasPressedThisFrame))
        {
            SetFreeLook(!freeLook, captureMouse: !gamepadToggle);
            return; // Ignore look input from before the toggle.
        }
        if (!freeLook)
            return;

        // The Input System's right stick already applies its stick deadzone.
        if (gamepad != null)
            ApplyOrbitLook(gamepad.rightStick.ReadValue() * (rightStickOrbitSpeed * Time.deltaTime));

        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            ReleaseCursor();
            return;
        }
        // Unity's editor can also release the cursor itself on Escape.
        if (cursorCaptured && Cursor.lockState != CursorLockMode.Locked)
            ReleaseCursor();
        Mouse mouse = Mouse.current;
        if (mouse == null)
            return;
        if (!cursorCaptured && mouse.leftButton.wasPressedThisFrame)
        {
            CaptureCursor();
            return;
        }
        if (cursorCaptured)
            ApplyOrbitLook(mouse.delta.ReadValue() * mouseSensitivity);
    }

    public void SetFreeLook(bool enabled) => SetFreeLook(enabled, captureMouse: true);

    private void SetFreeLook(bool enabled, bool captureMouse)
    {
        if (freeLook == enabled || (enabled && target == null))
            return;
        if (!initialized)
            SnapToTarget();
        if (firstPerson)
        {
            // Free look still orbits the exterior. Cut past the roof in both
            // directions rather than interpolating through the driver's seat.
            freeLook = enabled;
            SnapToTarget();
            if (enabled && captureMouse) CaptureCursor();
            if (!enabled) ReleaseCursor();
            return;
        }
        if (enabled)
        {
            // Start from the current camera side/elevation, not a preset angle.
            Vector3 offset = transform.position - CollisionOrigin();
            orbitYaw = Mathf.Atan2(-offset.x, -offset.z) * Mathf.Rad2Deg;
            orbitPitch = Mathf.Clamp(Mathf.Atan2(offset.y, new Vector2(offset.x, offset.z).magnitude)
                * Mathf.Rad2Deg, minimumOrbitPitch, maximumOrbitPitch);
            if (captureMouse)
                CaptureCursor();
        }
        else
        {
            yaw = orbitYaw;
            yawVelocity = 0f;
            ReleaseCursor();
        }
        freeLook = enabled;
        modeTransitionRemaining = 0.4f;
    }

    private void ApplyOrbitLook(Vector2 degrees)
    {
        orbitYaw = Mathf.Repeat(orbitYaw + degrees.x, 360f);
        orbitPitch = Mathf.Clamp(orbitPitch - degrees.y, minimumOrbitPitch, maximumOrbitPitch);
    }

    private void CaptureCursor()
    {
        if (cursorCaptured)
            return;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        cursorCaptured = true;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    internal void ReleaseCursor()
    {
        if (!cursorCaptured)
            return;
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
        cursorCaptured = false;
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
            ReleaseCursor();
    }

    private void OnDisable()
    {
        SpeedExposure = Vector4.zero;
        LeaveCockpit();
        ReleaseCursor();
        freeLook = false;
        initialized = false;
    }

    public void SnapToTarget()
    {
        SpeedExposure = Vector4.zero;
        if (target == null)
            return;
        if (view == null)
            view = GetComponent<Camera>();
        MenuSettings.ResetCameraHistory(view);
        if (firstPerson && !freeLook && isActiveAndEnabled)
        {
            if (!cockpit) cockpit = target.GetComponentInChildren<CarCockpit>();
            if (IsFirstPerson)
            {
                view.nearClipPlane = .04f;
                cockpit.Pose(target, view, 0f);
                initialized = true;
                return;
            }
        }
        LeaveCockpit();
        driftBlend = driftBlendVelocity = driftSide = driftSideVelocity = 0f;
        bankVelocity = pitch = roadAim = 0f;
        yaw = GetTargetYaw();
        orbitYaw = yaw;
        orbitPitch = Mathf.Clamp(Mathf.Atan2(height - lookHeight, distance) * Mathf.Rad2Deg, minimumOrbitPitch, maximumOrbitPitch);
        modeTransitionRemaining = 0f;
        heading = Quaternion.Euler(0f, yaw, 0f);
        yawVelocity = bank = accelerationOffset = armVelocity = 0f;
        followPosition = target.transform.position;
        followVelocity = lookVelocity = Vector3.zero;
        speedEffect = SpeedEffect();
        GetFraming(out Vector3 desiredPosition, out Vector3 lookPoint);
        smoothLookPoint = lookPoint;
        armLength = Vector3.Distance(CollisionOrigin(), desiredPosition);
        transform.position = AvoidObstacles(desiredPosition, 0f, true);
        transform.rotation = Quaternion.LookRotation(lookPoint - transform.position, Vector3.up);
        view.fieldOfView = Mathf.Lerp(baseFieldOfView, fastFieldOfView, SpeedEffect());
        initialized = true;
    }

    private void LateUpdate()
    {
        UpdateCamera(Time.deltaTime);
        SpeedExposure = Vector4.zero;
        if (!target || !target.FreeRoam || !target.Body || freeLook || Time.deltaTime <= 0f) return;
        var velocity = target.Body.linearVelocity;
        velocity.y = 0;
        float speed = velocity.magnitude;
        float strength = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(75, 190, speed * 3.6f));
        if (strength <= 0) return;

        // A short, frame-rate independent exposure for passing scenery.
        // Project the actual travel direction so the streaks follow a slide.
        var travel = transform.InverseTransformDirection(velocity / speed);
        float focus = .5f / Mathf.Tan(.5f * view.fieldOfView * Mathf.Deg2Rad);
        SpeedExposure = new Vector4(focus * travel.x / view.aspect, focus * travel.y,
            travel.z, strength * speedBlur);

        // Each pose is rebuilt by the chase or cockpit camera. Keep vibration
        // out of the tracking springs, collision probe and the car's physics.
        float t = (float)(Time.timeAsDouble % 100) * (2f * Mathf.PI);
        float shake = strength * speedVibration * motionStrength * (IsFirstPerson ? .55f : 1f)
            * Mathf.Lerp(.28f, 1f, target.GroundedFraction);
        transform.localRotation *= Quaternion.Euler(shake * new Vector3(
            .17f * Mathf.Sin(8.51f*t) + .083f * Mathf.Sin(13.73f*t),
            .094f * Mathf.Sin(6.37f*t) + .052f * Mathf.Sin(11.11f*t),
            .13f * Mathf.Sin(5.29f*t)));
    }

    private void UpdateCamera(float dt)
    {
        if (target == null)
            return;
        if (!initialized)
            SnapToTarget();
        if (dt <= 0f)
            return;
        if (cockpit)
        {
            if (cockpit.IsConfigured) cockpit.Pose(target, view, dt);
            else SnapToTarget();
            return;
        }

        // A damped anchor absorbs bumps, while a separate yaw spring lets the
        // car rotate within the frame instead of dragging the camera rigidly.
        Vector3 carPosition = target.transform.position;
        Vector3 planarVelocity = target.Body == null ? Vector3.zero
            : Vector3.ProjectOnPlane(target.Body.linearVelocity, Vector3.up);
        // Compensate steady travel so damping doesn't leave the camera tens of
        // metres behind at race speed. Changes in velocity still have inertia.
        carPosition += planarVelocity * positionSmoothTime;
        float yVelocity = followVelocity.y;
        float y = Mathf.SmoothDamp(followPosition.y, carPosition.y, ref yVelocity, verticalSmoothTime, Mathf.Infinity, dt);
        if (target.FreeRoam)
        {
            // Filter centimetres of suspension travel only. Follow the rendered
            // car directly in flight, with no spring velocity left on landing.
            float travel = .04f * target.GroundedFraction;
            y = Mathf.Clamp(y, carPosition.y - travel, carPosition.y + travel);
            if (travel == 0f) yVelocity = 0f;
        }
        followPosition = Vector3.SmoothDamp(followPosition, carPosition, ref followVelocity,
            positionSmoothTime, Mathf.Infinity, dt);
        followPosition.y = y;
        followVelocity.y = yVelocity;
        UpdateDriftFraming(planarVelocity, dt);
        float headingSmoothTime = Mathf.Lerp(yawSmoothTime, driftYawSmoothTime, driftBlend);
        yaw = freeLook ? orbitYaw : Mathf.SmoothDampAngle(yaw, GetTargetYaw(), ref yawVelocity, headingSmoothTime, Mathf.Infinity, dt);
        heading = Quaternion.Euler(0f, yaw, 0f);
        float blend = 1f - Mathf.Exp(-4f * dt);
        speedEffect = Mathf.Lerp(speedEffect, SpeedEffect(), blend);
        float support = Mathf.Clamp01(target.GroundedFraction * 2f);
        float motion = freeLook ? 0f : motionStrength * support;
        float longitudinalAcceleration = Mathf.Clamp(target.LocalAcceleration.z / 10f, -1f, 1f) * motion;
        accelerationOffset = Mathf.Lerp(accelerationOffset, longitudinalAcceleration * accelerationMovement, blend);
        pitch = Mathf.Lerp(pitch, -longitudinalAcceleration * accelerationPitch, blend);
        // Bank from measured cornering force in CAMERA space, not steering input
        // or the car body's visual roll. Countersteering must not flip the horizon.
        Vector3 worldAcceleration = target.transform.TransformDirection(target.LocalAcceleration);
        float cornerForce = Vector3.Dot(worldAcceleration, heading * Vector3.right);
        float cornerWeight = Mathf.InverseLerp(2f, 10f, planarVelocity.magnitude);
        float desiredBank = Mathf.Clamp(-Mathf.Clamp(cornerForce / 14f, -1f, 1f) * cornerBank * cornerWeight
            + driftSide * driftBank, -maximumBank, maximumBank) * motion;
        bank = Mathf.SmoothDamp(bank, desiredBank, ref bankVelocity, bankSmoothTime, Mathf.Infinity, dt);
        GetFraming(out Vector3 desiredPosition, out Vector3 lookPoint);
        if (freeLook)
        {
            // Keep the car centred; no automatic heading, look-ahead or banking
            // fights the mouse while looking sideways/backwards.
            smoothLookPoint = lookPoint;
            lookVelocity = Vector3.zero;
        }
        else
        {
            smoothLookPoint = Vector3.SmoothDamp(smoothLookPoint, lookPoint + planarVelocity * lookSmoothTime,
                ref lookVelocity, lookSmoothTime, Mathf.Infinity, dt);
            if (target.FreeRoam)
            {
                // Share the height anchor so the camera and aim cannot lag by
                // different amounts. Tilt gently with the road, never the fall.
                Vector3 lead = lookPoint - CollisionOrigin();
                float rise = -Vector3.Dot(target.FreeRoam.RoadNormal, lead);
                roadAim = Mathf.Lerp(roadAim, Mathf.Clamp(.65f * rise, -.35f, .35f), 1f - Mathf.Exp(-7f * dt));
                smoothLookPoint.y = followPosition.y + lookHeight + roadAim;
                lookVelocity.y = 0f;
            }
        }
        float transition = modeTransitionRemaining > 0f ? 1f - Mathf.Exp(-12f * dt) : 1f;
        modeTransitionRemaining = Mathf.Max(0f, modeTransitionRemaining - dt);
        desiredPosition = Vector3.Lerp(transform.position, desiredPosition, transition);
        transform.position = AvoidObstacles(desiredPosition, dt, false);
        Quaternion rotation = Quaternion.LookRotation(smoothLookPoint - transform.position, Vector3.up);
        if (!freeLook)
            rotation *= Quaternion.Euler(pitch, 0f, bank);
        transform.rotation = Quaternion.Slerp(transform.rotation, rotation, transition);
        view.fieldOfView = Mathf.Lerp(baseFieldOfView, fastFieldOfView, speedEffect);
    }

    private float GetTargetYaw()
    {
        Vector3 forward = Vector3.ProjectOnPlane(target.transform.forward, Vector3.up);
        float carYaw = forward.sqrMagnitude > 0.001f ? Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg : yaw;
        if (target.Body == null)
            return carYaw;
        Vector3 velocity = Vector3.ProjectOnPlane(target.Body.linearVelocity, Vector3.up);
        // Do not swing the camera around to the front when reversing. At large
        // drift angles keep enough of the nose's heading to show the whole car.
        if (Vector3.Dot(velocity, forward) < 1f)
            return carYaw;
        float travelYaw = Mathf.Atan2(velocity.x, velocity.z) * Mathf.Rad2Deg;
        float offset = Mathf.Clamp(Mathf.DeltaAngle(carYaw, travelYaw), -70f, 70f);
        float influence = Mathf.Lerp(velocityHeadingInfluence, driftHeadingInfluence, driftBlend);
        return carYaw + offset * influence * Mathf.InverseLerp(3f, 15f, velocity.magnitude);
    }

    private void UpdateDriftFraming(Vector3 velocity, float dt)
    {
        // Read actual slip rather than a button: works for both assisted drifts
        // and natural slides. Reverse, standstill and jumps fade back to neutral.
        float forwardSpeed = Vector3.Dot(velocity, target.transform.forward);
        float weight = Mathf.InverseLerp(3f, 10f, forwardSpeed) * Mathf.Clamp01(target.GroundedFraction * 2f);
        float slip = target.SlipAngle;
        float amount = Mathf.InverseLerp(8f, 32f, Mathf.Abs(slip)) * weight;
        float side = Mathf.Clamp(slip / 35f, -1f, 1f) * amount;
        driftBlend = Mathf.SmoothDamp(driftBlend, amount, ref driftBlendVelocity, driftSmoothTime, Mathf.Infinity, dt);
        driftSide = Mathf.SmoothDamp(driftSide, side, ref driftSideVelocity, driftSmoothTime, Mathf.Infinity, dt);
    }

    private float SpeedEffect()
    {
        // Falling/landing should not pump the lens as if the car accelerated.
        Vector3 velocity = target.Body == null ? Vector3.zero : target.Body.linearVelocity;
        return Mathf.Clamp01(Vector3.ProjectOnPlane(velocity, Vector3.up).magnitude * 3.6f / Mathf.Max(1f, fullEffectSpeed));
    }

    private void GetFraming(out Vector3 position, out Vector3 lookPoint)
    {
        if (freeLook)
        {
            float range = distance + extraDistanceAtSpeed * speedEffect;
            float radius = Mathf.Sqrt(range * range + (height - lookHeight) * (height - lookHeight));
            position = followPosition + Vector3.up * lookHeight
                + Quaternion.Euler(orbitPitch, orbitYaw, 0f) * (Vector3.back * radius);
            lookPoint = CollisionOrigin();
            return;
        }
        Vector3 forward = heading * Vector3.forward;
        position = followPosition + Vector3.up * (height - accelerationOffset * 0.12f)
            - forward * (distance + extraDistanceAtSpeed * speedEffect + accelerationOffset + driftBlend * driftExtraDistance)
            + heading * Vector3.right * (driftSide * driftSideOffset * motionStrength);
        // A shorter aim lead during a slide keeps the sideways car readable.
        lookPoint = target.transform.position + Vector3.up * lookHeight + forward * (lookAhead * Mathf.Lerp(1f, 0.65f, driftBlend));
        if (target.Body != null)
            lookPoint += Vector3.ClampMagnitude(Vector3.ProjectOnPlane(target.Body.linearVelocity, Vector3.up) * velocityLookAhead, 3f);
        // Countersteering catches the slide; it should not jerk the camera's aim
        // away from the travel direction when the steering changes sign.
        lookPoint += heading * Vector3.right * (target.CameraSteeringInput * speedEffect * 0.4f * (1f - driftBlend));
    }

    private Vector3 CollisionOrigin()
    {
        return target.transform.position + Vector3.up * lookHeight;
    }

    private Vector3 AvoidObstacles(Vector3 desiredPosition, float dt, bool snap)
    {
        Vector3 origin = CollisionOrigin();
        Vector3 offset = desiredPosition - origin;
        float length = offset.magnitude;
        if (length < 0.001f)
            return desiredPosition;

        Vector3 direction = offset / length;
        int count = Physics.SphereCastNonAlloc(origin, collisionRadius, direction, obstacleHits, length,
            obstacleLayers, QueryTriggerInteraction.Ignore);
        float safeDistance = length;
        for (int i = 0; i < count; i++)
        {
            Collider obstacle = obstacleHits[i].collider;
            // A struck reflector becomes solid debris. It must still hit the
            // ground, but must not collapse the camera arm into the car.
            if (obstacle.transform.IsChildOf(target.transform) ||
                obstacle.GetComponentInParent<AlpineRoadsidePost>())
                continue;
            safeDistance = Mathf.Min(safeDistance, Mathf.Max(0.05f, obstacleHits[i].distance - 0.1f));
        }
        // Retract immediately for safety; ease back out after the obstacle is
        // gone, rather than popping between short and full camera distances.
        if (snap || safeDistance < armLength)
        {
            armLength = safeDistance;
            armVelocity = 0f;
        }
        else
            armLength = Mathf.SmoothDamp(armLength, safeDistance, ref armVelocity, obstacleReturnTime, Mathf.Infinity, dt);
        return origin + direction * armLength;
    }
}
