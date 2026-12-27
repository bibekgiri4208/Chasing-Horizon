using UnityEngine;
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
            RenderPipelineManager.beginCameraRendering -= BeforeCamera;
            motion?.Dispose();
            motion = null;
        }

        private void BeforeCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != lens || motion == null) return;
            var drive = race.drive;
            float travel = drive.Speed * shutterMs * .001f * Mathf.InverseLerp(12, 85, drive.Kmh);
            float air = Mathf.InverseLerp(speedLineOnsetKmh, Mathf.Max(speedLineOnsetKmh + 1, speedLineFullKmh), drive.Kmh);
            float opacity = speedLineOpacity * Mathf.SmoothStep(0, 1, air);
            if (travel <= 0 && opacity <= 0) return;
            motion.SetExposure(race.Vehicle.position, race.Clearance, travel, drive.Distance, opacity);
            lens.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(motion);
        }

        public void Snap()
        {
            if (!lens) lens = GetComponent<Camera>();
            speedBlend = speedRate = load = push = startPush = 0;
            lastGear = race.drive.Gear;
            shiftAge = zoomInSeconds + zoomOutSeconds;
            anchor = velocity = Vector3.zero;
            Frame();
        }

        private void LateUpdate()
        {
            var drive = race.drive;
            float dt = Time.deltaTime;
            if (race.IsPaused || dt <= 0) return;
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
            // Start off the rear quarter, sweep in behind the car as it
            // launches, and stay there even when it slows in the runoff.
            float staged = 1 - Mathf.SmoothStep(0, 1, Mathf.Sqrt(travel / 7.5f));
            float swing = stagingAngle * staged;
            float speed = speedBlend;
            lens.fieldOfView = Mathf.Lerp(gridFov, speedFov, speed) + load * 1.35f - shiftZoom * push;

            // Most shake is translation, not rotation of the horizon. A
            // loaded engine, wheelspin and the road each have a different pace.
            float rumble = Mathf.InverseLerp(1, 10, drive.WheelSlip);
            float engine = drive.Throttle * Mathf.InverseLerp(3500, drive.redline, drive.Rpm);
            float vibration = shake * (.24f * engine + .85f * rumble + .32f * push);
            float road = speed * speed * shake;
            float clock = Time.timeSinceLevelLoad;
            float lateral = Noise(clock * 13, 17) * vibration + Noise(travel * .13f, 61) * road;
            float vertical = Noise(clock * 17, 53) * vibration + Noise(travel * .18f, 31) * road;
            float sway = Noise(travel * .014f, 9) * speed * shake;
            float bob = Noise(travel * .021f, 42) * speed * shake;
            float lift = Mathf.Max(0, race.Clearance.y - 1.45f);
            float extra = Mathf.Max(0, race.Clearance.z - 2.5f);
            var offset = Quaternion.Euler(0, swing, 0) * new Vector3(0, height + lift + .09f * speed,
                -distance - extra - lift - speedPullback * speed - .18f * staged);
            offset += anchor + new Vector3(.067f * sway + .027f * lateral - drive.LaneOffset,
                .035f * bob + .024f * vertical, 0);
            float tilt = pitch - 1.6f * speed + anchor.y * 7 + vertical * .11f;
            float yaw = swing * 1.19f - sway * .48f - lateral * .10f;
            float bank = lateral * .16f + sway * .2f - drive.Yaw * .32f;
            transform.SetPositionAndRotation(race.Vehicle.position + offset, Quaternion.Euler(tilt, yaw, bank));
        }

        private static float Noise(float phase, float seed) => 2f * Mathf.PerlinNoise(phase, seed) - 1f;
    }
}
