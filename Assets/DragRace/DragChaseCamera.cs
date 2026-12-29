using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ChasingHorizon.Drag
{
    [RequireComponent(typeof(Camera))]
    public sealed class DragChaseCamera : MonoBehaviour
    {
        public DragRace race;
        [Header("Chase boom")]
        [Min(4)] public float distance = 4.95f;
        [Min(1)] public float height = 1.49f;
        [Range(0, 15)] public float pitch = 4.35f;
        [Range(0, 23)] public float stagingAngle = 16f;
        [Range(35, 80)] public float gridFov = 54;
        [Range(40, 95)] public float speedFov = 65;
        public float speedPullback = .02f, accelerationPullback = .36f;
        [Range(1, 4)] public float springHz = 2.35f;
        [Range(.4f, 1)] public float damping = .62f;
        [Header("Look around")]
        [Tooltip("Degrees per second at full right stick.")]
        [Range(60, 360)] public float stickSpeed = 215;
        [Tooltip("Degrees per pixel of mouse movement.")]
        [Range(.01f, .6f)] public float mouseSensitivity = .18f;
        [Header("Shift and road feedback")]
        [Range(0, .4f)] public float shiftDip = .075f;
        [Range(0, 5)] public float shiftZoom = 1.55f;
        [Range(.1f, .6f)] public float zoomInSeconds = .28f;
        [Range(.2f, 1)] public float zoomOutSeconds = .52f;
        [Range(0, 2)] public float shake = 1;
        [Header("Peripheral speed effects")]
        [Tooltip("Exposure in milliseconds. Zero disables motion blur independently of the lines.")]
        [Range(0, 35)] public float shutterMs = 23;
        [Range(0, 1)] public float speedLineOpacity = .68f;
        [Min(0)] public float speedLineOnsetKmh = 85;
        [Min(1)] public float speedLineFullKmh = 200;
        public Shader motionBlur;
        private Vector3 anchor, velocity;
        private Vector2 look, lookTarget, lookRate;
        private float swing;
        private bool manualLook;
        private bool mouseCaptured;
        private float speedBlend, speedRate, load, shiftAge, push, startPush;
        private int lastGear;
        private Camera lens;
        private DragMotionPass motion;

        private void OnEnable()
        {
            lens = GetComponent<Camera>();
            if (motionBlur) motion = new DragMotionPass(motionBlur);
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
        }

        private void OnDisable()
        {
            ReleaseMouse();
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            motion?.Dispose();
            motion = null;
        }

        private void BeforeCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != lens || motion == null) return;
            var drive = race.drive;
            // The shutter projects a forward vanishing point. Fade it out
            // before the point leaves the frame on side and rear views.
            float forward = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.80f, .98f, transform.forward.z));
            if (forward <= 0) return;
            float travel = drive.Speed * shutterMs * .001f * Mathf.InverseLerp(12, 85, drive.Kmh) * forward;
            float air = Mathf.InverseLerp(speedLineOnsetKmh, Mathf.Max(speedLineOnsetKmh + 1, speedLineFullKmh), drive.Kmh);
            float opacity = speedLineOpacity * Mathf.SmoothStep(0, 1, air) * forward;
            if (travel <= 0 && opacity <= 0) return;
            motion.SetExposure(race.TrackPosition, race.Clearance, travel, drive.Distance, opacity);
            lens.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(motion);
        }

        public void Snap()
        {
            if (!lens) lens = GetComponent<Camera>();
            MenuSettings.ResetCameraHistory(lens);
            speedBlend = speedRate = load = push = startPush = 0;
            lastGear = race.drive.Gear;
            shiftAge = zoomInSeconds + zoomOutSeconds;
            anchor = velocity = Vector3.zero;
            look = lookTarget = lookRate = Vector2.zero;
            manualLook = false;
            Frame();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) ReleaseMouse();
        }

        private void ReleaseMouse()
        {
            if (!mouseCaptured) return;
            Cursor.lockState = CursorLockMode.None;
            mouseCaptured = false;
        }

        private void UpdateLook(float dt)
        {
            bool driving = race.drive.State == Stage.Countdown || race.drive.State == Stage.Green;
            // Batch replays feed virtual devices without a focused window.
            bool canLook = driving && !TrackSceneLoader.IsLoading && (Application.isFocused || Application.isBatchMode);
            var stick = canLook && Gamepad.current != null ? Gamepad.current.rightStick.ReadValue() : Vector2.zero;
            Vector2 mouse = Vector2.zero;
            if (canLook && Mouse.current != null)
            {
                // Lock hides the pointer. Ignore menu motion and cursor warps
                // on the first frame of capture or after resuming.
                if (Application.isBatchMode || (mouseCaptured && Cursor.lockState == CursorLockMode.Locked))
                    mouse = Mouse.current.delta.ReadValue();
                else
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    mouseCaptured = true;
                }
            }
            else ReleaseMouse();

            // The Input System already applies a radial stick deadzone. Mouse
            // delta is a distance for this frame, while the stick sets a rate.
            bool usingStick = stick.sqrMagnitude > .0025f;
            if (usingStick || mouse.sqrMagnitude >= 1)
            {
                manualLook = true;
                Vector2 delta = usingStick ? stick * (stickSpeed * dt) : mouse * mouseSensitivity;
                lookTarget.x = Mathf.Clamp(lookTarget.x + delta.x, -180, 180);
                lookTarget.y = Mathf.Clamp(lookTarget.y - delta.y * .55f, -11, 48);
            }
            look = Vector2.SmoothDamp(look, lookTarget, ref lookRate, .055f, Mathf.Infinity, dt);
        }

        private void LateUpdate()
        {
            var drive = race.drive;
            float dt = Time.deltaTime;
            if (race.IsPaused || dt <= 0)
            {
                ReleaseMouse();
                return;
            }
            UpdateLook(dt);
            speedBlend = Mathf.SmoothDamp(speedBlend, Mathf.Clamp01(drive.Kmh / drive.topSpeedKmh), ref speedRate, .32f);
            // Only a completed gear selection triggers the lens. Its recovery
            // continues past clutch engagement, independent of shift duration.
            if (drive.Gear != lastGear)
            {
                lastGear = drive.Gear;
                // A quick second shift picks up the current framing.
                startPush = push;
                shiftAge = 0;
            }
            shiftAge += dt;
            push = shiftAge < zoomInSeconds
                ? Mathf.SmoothStep(startPush, 1, shiftAge / zoomInSeconds)
                : Mathf.SmoothStep(1, 0, (shiftAge - zoomInSeconds) / zoomOutSeconds);

            // Bridge the short torque cut instead of stacking a second, fast
            // zoom on top of the lens movement when the drivetrain unloads.
            if (drive.Braking || shiftAge > drive.shiftSeconds + .1f)
            {
                float g = Mathf.Clamp(drive.Acceleration / 9.81f, -1, 1);
                load = Mathf.Lerp(load, g > 0 ? g : .38f * g, 1 - Mathf.Exp(-dt * 9));
            }
            var target = new Vector3(drive.LaneOffset, -.10f * load + .04f * push,
                -accelerationPullback * load + shiftDip * push);
            // Spring only the displacement from steady travel. The arm can
            // overshoot on launch and gear changes without any high-speed lag.
            float omega = 2 * Mathf.PI * springHz;
            int steps = Mathf.CeilToInt(dt * 120);
            float step = dt / steps;
            for (int i = 0; i < steps; i++)
            {
                velocity += ((target - anchor) * (omega * omega) - velocity * (2 * damping * omega)) * step;
                anchor += velocity * step;
            }
            Frame();
        }

        private void Frame()
        {
            var drive = race.drive;
            float travel = drive.Distance;
            // Stop the launch sweep as soon as the player takes control.
            float staged = 1 - Mathf.SmoothStep(0, 1, Mathf.Sqrt(travel / 7.5f));
            if (!manualLook) swing = stagingAngle * staged;
            float speed = speedBlend;
            lens.fieldOfView = Mathf.Lerp(gridFov, speedFov, speed) + load * 1.35f - shiftZoom * push;

            // Road joints follow distance; faster wind buffeting follows time.
            // Use actual road speed so every car feels the same at 200 km/h.
            float rumble = Mathf.InverseLerp(1, 10, drive.WheelSlip);
            float engine = drive.Throttle * Mathf.InverseLerp(3500, drive.redline, drive.Rpm);
            float vibration = shake * (.24f * engine + .85f * rumble + .32f * push);
            float road = shake * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(45, 235, drive.Kmh));
            float clock = Time.timeSinceLevelLoad;
            float gust = road * (.75f + .5f * Noise(clock * 1.6f, 4.3f));
            float lateral = Noise(clock * 13, 17) * vibration + Noise(clock * 9, 61.2f) * gust;
            float vertical = Noise(clock * 17, 53) * vibration + Noise(travel * .16f, 31.7f) * road;
            float sway = Noise(travel * .037f, 9.4f) * road;
            float bob = Noise(travel * .064f, 42.2f) * road;
            float heading = swing + look.x;
            var offset = BoomOffset(heading, staged, out float elevation);
            offset += Quaternion.Euler(0, heading, 0) * new Vector3(.065f * sway + .036f * lateral,
                .042f * bob + .032f * vertical, .025f * gust * Noise(clock * 6, 13.2f));
            offset.x += anchor.x - drive.LaneOffset;
            float tilt = pitch + elevation - 1.6f * speed + anchor.y * 7 + vertical * .17f + bob * .13f;
            float yaw = heading + swing * .19f - sway * .54f - lateral * .17f;
            float bank = lateral * .21f + sway * .35f - drive.Yaw * .32f;
            transform.SetPositionAndRotation(race.TrackPosition + offset, Quaternion.Euler(tilt, yaw, bank));
        }

        private Vector3 BoomOffset(float heading, float staged, out float elevation)
        {
            float lift = Mathf.Max(0, race.Clearance.y - 1.45f);
            float extra = Mathf.Max(0, race.Clearance.z - 2.5f);
            float pivot = race.Clearance.y * .55f;
            float arm = distance + extra + lift + speedPullback * speedBlend + .18f * staged - anchor.z;
            float rise = height + lift + .09f * speedBlend + anchor.y - pivot;

            // The strip furniture is procedural, with no colliders to cast
            // against. Lift low side views over the barriers.
            float side = Mathf.Abs(Mathf.Sin(heading * Mathf.Deg2Rad));
            float minimum = Mathf.SmoothStep(.45f, 1.3f, Mathf.InverseLerp(.45f, .7f, side));
            elevation = Mathf.Max(look.y, Mathf.Atan2(minimum - pivot - rise, arm) * Mathf.Rad2Deg);
            var offset = Quaternion.Euler(elevation, heading, 0) * new Vector3(0, rise, -arm);

            // Only shorten the boom if it passes the starting lights at (0,4).
            // A full side view on the grid still needs room for the whole car.
            var origin = race.TrackPosition;
            if (origin.x + offset.x < .9f)
            {
                float crossing = origin.z + offset.z * Mathf.Min(1, origin.x / -offset.x);
                float clear = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1, 3.5f, Mathf.Abs(crossing - 4)));
                offset *= Mathf.Lerp((origin.x - .9f) / -offset.x, 1, clear);
            }
            offset.y += pivot;
            return offset;
        }

        private static float Noise(float phase, float seed) => 2f * Mathf.PerlinNoise(phase, seed) - 1f;
    }
}
