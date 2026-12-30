using System;
using static RB26DETT.BenchShift;

namespace RB26DETT
{
    internal enum BenchMode { Auto, Manual, Neutral, RpmHold, WhineTest }

    // Shared shift timing for the test roller and cars using its shift sound.
    public static class BenchShift
    {
        public static float Duration(bool down) => down ? 0.32f : 0.27f;

        public static (float rpm, float pedal, float blip) Evaluate(bool down, float t, float startRpm, float matched)
        {
            float match = Ease((t - 0.10f) / 0.72f);
            float blip = down ? Ease((matched - startRpm) / 1550f) * Ease((t - 0.09f) / 0.20f)
                * (1f - Ease((t - 0.42f) / 0.30f)) : 0f;
            return (startRpm + (matched - startRpm) * match, Ease((t - 0.72f) / 0.28f), blip);
        }

        internal static float Ease(float x)
        {
            x = Math.Min(1f, Math.Max(0f, x));
            return x * x * (3f - 2f * x);
        }
    }

    // Audio-clock model of a loaded roller, local to this test bench.
    // Speed is the continuous state; a gear change never rescales it.
    internal sealed class BenchGearbox
    {
        private static readonly float[] Ratios = { 0f, 3.827f, 2.360f, 1.685f, 1.312f, 1f, 0.793f };
        private const float FinalDrive = 3.545f, Radius = 0.326f;
        private const float RpmPerMetreSecond = FinalDrive * 60f / (2f * (float)Math.PI * Radius);
        private double velocity;
        private EngineProfile engine;
        private float shiftTime, duration, startRpm, autoDelay, blockedTime, launchPedal, shiftPedal;
        private bool down;

        public int Gear { get; private set; }
        public float SpeedKmh => (float)velocity * 3.6f;
        public bool Shifting => shiftTime > 0f;
        public bool Blocked => blockedTime > 0f;
        public float TargetRpm { get; private set; }
        public float Throttle { get; private set; }

        private float CoupledRpm(int gear) => (float)velocity * RpmPerMetreSecond * Ratios[gear];

        private int AutomaticShift(float throttle)
        {
            float rpm = CoupledRpm(Gear);
            float scale = engine.Redline / 8000f;
            float up = (3100f + 4500f * shiftPedal) * scale;
            // The 1.6 L runs out of tractive effort before the usual fifth-
            // gear shift point. Land sixth near its midrange torque peak.
            if (engine.QuadThrottles && Gear == 5) up = Math.Min(up, 7100f);
            if (Gear < 6 && throttle > 0.05f && rpm > up) return 1;
            // Hysteresis also prevents a kickdown straight after an upshift.
            if (Gear > 1 && rpm < (1850f + 2150f * throttle) * scale && CoupledRpm(Gear - 1) < up - 500f)
                return -1;
            return 0;
        }

        private void BeginShift(int direction, float rpm)
        {
            int next = Gear + direction;
            if (next < 1 || next > 6) return;
            if (CoupledRpm(next) > engine.Redline - 100f)
            {
                blockedTime = 0.75f;
                return;
            }
            down = direction < 0;
            startRpm = rpm;
            Gear = next;
            shiftTime = duration = BenchShift.Duration(down);
            autoDelay = duration + 0.28f;
            blockedTime = 0f;
        }

        public void Advance(EngineProfile profile, float dt, BenchMode mode, int request, float throttle, bool brake,
            float rpm, float load, float boost)
        {
            if (engine != profile)
            {
                engine = profile;
                // Keep the roller moving if the new engine has a lower limit.
                while (Gear > 0 && Gear < 6 && CoupledRpm(Gear) > engine.Redline) Gear++;
                shiftTime = autoDelay = blockedTime = 0f;
            }
            Throttle = throttle;
            if (mode == BenchMode.Neutral || mode == BenchMode.RpmHold || mode == BenchMode.WhineTest)
            {
                velocity = 0;
                Gear = 0;
                launchPedal = shiftPedal = 0f;
                shiftTime = autoDelay = blockedTime = 0f;
                return;
            }

            if (Gear == 0) Gear = 1;
            autoDelay = Math.Max(0f, autoDelay - dt);
            blockedTime = Math.Max(0f, blockedTime - dt);
            if (brake) Throttle = 0f;
            // Don't collapse the upshift threshold on a momentary lift and
            // immediately kick back down on the next throttle pulse.
            shiftPedal = Math.Max(Throttle, shiftPedal - dt * 0.65f);
            if (!Shifting)
            {
                if (mode == BenchMode.Auto) request = autoDelay > 0f ? 0 : AutomaticShift(Throttle);
                if (request != 0) BeginShift(request, rpm);
            }

            float speed = (float)velocity;
            float force = 0f;
            if (!Shifting)
            {
                // Simplified torque curve, driveline loss and engine braking.
                float torque;
                if (engine.IsV10)
                    torque = 312f + 248f * Ease((rpm - 850f) / 5650f) - 68f * Ease((rpm - 6700f) / 2000f);
                else if (engine.IsFlatSix)
                {
                    // Peak torque at 6100 rpm, then carry power past 8000.
                    float top = Math.Max(0f, (rpm - 6100f) / 2900f);
                    torque = 247f + 223f * Ease((rpm - 900f) / 5200f) - 74f * top * top;
                }
                else if (engine.QuadThrottles)
                    torque = 98f + 64f * Ease((rpm - 900f) / 4300f) - 21f * Ease((rpm - 5500f) / 2700f);
                else if (engine.TwinScroll)
                    torque = (155f + 52f * Ease((rpm - 900f) / 2600f) - 42f * Ease((rpm - 5000f) / 2500f))
                        * (1f + 0.87f * boost);
                else if (engine.TwinTurbo)
                    torque = (196f + 46f * Ease((rpm - 1100f) / 2900f) - 36f * Ease((rpm - 5800f) / 2200f))
                        * (1f + 0.88f * boost);
                else
                    torque = 395f + 145f * Ease((rpm - 850f) / 3450f) - 84f * Ease((rpm - 4700f) / 1900f);
                if (engine.Supercharged) torque *= 1f + 0.80f * boost;
                float drive = Throttle * torque * Ease((rpm - engine.Idle + 250f) / 900f);
                float drag = (1f - Throttle) * (24f + rpm * 0.007f) * Ease(speed / 3f);
                force = (drive - drag) * Ratios[Gear] * FinalDrive * 0.88f / Radius;
            }
            float resistance = 140f + 0.22f * speed * speed;
            float rollerMass = engine.Supercharged ? 1600f : engine.Turbocharged ? 770f :
                engine.QuadThrottles ? 620f : engine.IsFlatSix ? 1110f : 1250f;
            float inertia = rollerMass + 440f * load;
            if (engine.Supercharged)
            {
                // Reflect the crank, flywheel and blower inertia onto the roller.
                // This matters most in first, where the torque multiplication is highest.
                float gearing = Ratios[Gear] * FinalDrive / Radius;
                inertia += 0.36f * gearing * gearing;
            }
            float acceleration = (force - resistance) / inertia - (brake ? 7.5f : 0f);
            float maxSpeed = engine.Redline / (RpmPerMetreSecond * Ratios[Gear]);
            velocity = Math.Max(0.0, Math.Min(maxSpeed, velocity + acceleration * dt));
            float coupled = CoupledRpm(Gear);
            launchPedal += (Throttle - launchPedal) * dt / 0.095f;
            if (launchPedal < 1e-10f) launchPedal = 0f;
            // Slip adds to the rising roller RPM rather than imposing a fixed
            // launch RPM. Taper it over enough travel to keep the slope positive.
            float freeRpm = engine.Idle + 640f * launchPedal;
            float slip = freeRpm * (1f - Ease(coupled / (2.6f * freeRpm)));
            float matched = coupled + slip;

            if (Shifting)
            {
                // Unload the driveline, match crank speed, then reapply the
                // driver's pedal. This same cut drives compressor discharge.
                var shift = BenchShift.Evaluate(down, 1f - shiftTime / duration, startRpm, matched);
                TargetRpm = shift.rpm;
                Throttle = shift.blip + Throttle * shift.pedal;
                shiftTime = Math.Max(0f, shiftTime - dt);
            }
            else TargetRpm = matched;
        }
    }
}
