using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(100)]
public sealed class RacingChaseCamera : MonoBehaviour
{
    [SerializeField] private ArcadeCarController target;
    [Header("Chase framing")]
    [SerializeField, Min(0.5f)] private float distance = 4.5f;
    [SerializeField, Min(0f)] private float height = 1.65f;
    [SerializeField, Min(0f)] private float lookHeight = 0.45f;
    [SerializeField, Min(0f)] private float lookAhead = 2f;
    [SerializeField, Min(0.01f)] private float positionSmoothTime = 0.18f;
    [SerializeField, Min(0.01f)] private float verticalSmoothTime = 0.32f;
    [SerializeField, Min(0.01f)] private float yawSmoothTime = 0.38f;
    [SerializeField, Min(0.01f)] private float lookSmoothTime = 0.16f;
    [Header("Inertia and drift")]
    [Tooltip("Blend between the car's nose and its actual direction of travel during a slide.")]
    [SerializeField, Range(0f, 1f)] private float velocityHeadingInfluence = 0.45f;
    [SerializeField, Min(0f)] private float velocityLookAhead = 0.09f;
    [SerializeField, Range(0f, 3f)] private float cornerBank = 1.2f;
    [SerializeField, Range(0f, 1f)] private float accelerationMovement = 0.55f;
    [Header("Sense of speed")]
    [SerializeField, Range(30f, 100f)] private float baseFieldOfView = 60f;
    [SerializeField, Range(30f, 110f)] private float fastFieldOfView = 76f;
    [SerializeField, Min(1f)] private float fullEffectSpeed = 140f;
    [SerializeField, Min(0f)] private float extraDistanceAtSpeed = 1.25f;
    [Header("Obstacles")]
    [SerializeField] private LayerMask obstacleLayers = ~0;
    [SerializeField, Min(0.05f)] private float collisionRadius = 0.25f;
    [SerializeField, Min(0.01f)] private float obstacleReturnTime = 0.35f;

    [Header("Free look (V toggles, mouse orbits around the car)")]
    [Tooltip("Degrees per mouse pixel. Mouse delta is already per-frame; no delta-time multiplier is needed.")]
    [SerializeField, Range(0.01f, 1f)] private float mouseSensitivity = 0.15f;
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

    public ArcadeCarController Target => target;
    public bool IsFreeLooking => freeLook;

    private void Awake()
    {
        view = GetComponent<Camera>();
        view.nearClipPlane = 0.1f;
    }

    private void OnEnable()
    {
        initialized = false;
    }

    public void SetTarget(ArcadeCarController car)
    {
        if (target != car)
            SetFreeLook(false);
        target = car;
        SnapToTarget();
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
        if (keyboard != null && keyboard.vKey.wasPressedThisFrame)
        {
            SetFreeLook(!freeLook);
            return; // Ignore mouse delta from before this toggle/cursor capture.
        }
        if (!freeLook)
            return;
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
            ApplyMouseLook(mouse.delta.ReadValue());
    }

    public void SetFreeLook(bool enabled)
    {
        if (freeLook == enabled || (enabled && target == null))
            return;
        if (!initialized)
            SnapToTarget();
        if (enabled)
        {
            // Start from the current camera side/elevation, not a preset angle.
            Vector3 offset = transform.position - CollisionOrigin();
            orbitYaw = Mathf.Atan2(-offset.x, -offset.z) * Mathf.Rad2Deg;
            orbitPitch = Mathf.Clamp(Mathf.Atan2(offset.y, new Vector2(offset.x, offset.z).magnitude)
                * Mathf.Rad2Deg, minimumOrbitPitch, maximumOrbitPitch);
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

    private void ApplyMouseLook(Vector2 delta)
    {
        orbitYaw = Mathf.Repeat(orbitYaw + delta.x * mouseSensitivity, 360f);
        orbitPitch = Mathf.Clamp(orbitPitch - delta.y * mouseSensitivity, minimumOrbitPitch, maximumOrbitPitch);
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

    private void ReleaseCursor()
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
        ReleaseCursor();
        freeLook = false;
        initialized = false;
    }

    public void SnapToTarget()
    {
        if (target == null)
            return;
        if (view == null)
            view = GetComponent<Camera>();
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
    }

    private void UpdateCamera(float dt)
    {
        if (target == null)
            return;
        if (!initialized)
            SnapToTarget();
        if (dt <= 0f)
            return;

        // A damped anchor absorbs bumps, while a separate yaw spring lets the
        // car rotate within the frame instead of dragging the camera rigidly.
        Vector3 carPosition = target.transform.position;
        Vector3 planarVelocity = target.Body == null ? Vector3.zero
            : Vector3.ProjectOnPlane(target.Body.linearVelocity, Vector3.up);
        // Compensate steady travel so damping doesn't leave the camera tens of
        // metres behind at race speed. Changes in velocity still have inertia.
        carPosition += planarVelocity * (positionSmoothTime * 0.85f);
        float yVelocity = followVelocity.y;
        float y = Mathf.SmoothDamp(followPosition.y, carPosition.y, ref yVelocity, verticalSmoothTime, Mathf.Infinity, dt);
        followPosition = Vector3.SmoothDamp(followPosition, carPosition, ref followVelocity,
            positionSmoothTime, Mathf.Infinity, dt);
        followPosition.y = y;
        followVelocity.y = yVelocity;
        yaw = freeLook ? orbitYaw : Mathf.SmoothDampAngle(yaw, GetTargetYaw(), ref yawVelocity, yawSmoothTime, Mathf.Infinity, dt);
        heading = Quaternion.Euler(0f, yaw, 0f);
        float blend = 1f - Mathf.Exp(-4f * dt);
        speedEffect = Mathf.Lerp(speedEffect, SpeedEffect(), blend);
        accelerationOffset = Mathf.Lerp(accelerationOffset,
            Mathf.Clamp(target.LocalAcceleration.z / 10f, -1f, 1f) * accelerationMovement, blend);
        float desiredBank = -Mathf.Clamp(target.LocalAcceleration.x / 12f, -1f, 1f) * cornerBank;
        bank = Mathf.Lerp(bank, desiredBank, 1f - Mathf.Exp(-3f * dt));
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
            lookPoint += planarVelocity * lookSmoothTime;
            smoothLookPoint = Vector3.SmoothDamp(smoothLookPoint, lookPoint, ref lookVelocity, lookSmoothTime, Mathf.Infinity, dt);
        }
        float transition = modeTransitionRemaining > 0f ? 1f - Mathf.Exp(-12f * dt) : 1f;
        modeTransitionRemaining = Mathf.Max(0f, modeTransitionRemaining - dt);
        desiredPosition = Vector3.Lerp(transform.position, desiredPosition, transition);
        transform.position = AvoidObstacles(desiredPosition, dt, false);
        Quaternion rotation = Quaternion.LookRotation(smoothLookPoint - transform.position, Vector3.up);
        if (!freeLook)
            rotation *= Quaternion.Euler(accelerationOffset * 0.65f, 0f, bank);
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
        return carYaw + offset * velocityHeadingInfluence * Mathf.InverseLerp(3f, 15f, velocity.magnitude);
    }

    private float SpeedEffect()
    {
        return Mathf.Clamp01(target.SpeedKmh / fullEffectSpeed);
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
            - forward * (distance + extraDistanceAtSpeed * speedEffect + accelerationOffset);
        lookPoint = target.transform.position + Vector3.up * lookHeight + forward * lookAhead;
        if (target.Body != null)
            lookPoint += Vector3.ClampMagnitude(Vector3.ProjectOnPlane(target.Body.linearVelocity, Vector3.up) * velocityLookAhead, 3f);
        lookPoint += heading * Vector3.right * (target.CameraSteeringInput * speedEffect * 0.4f);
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
            if (obstacle.transform.IsChildOf(target.transform))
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
