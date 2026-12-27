using System;

namespace RB26DETT
{
    internal enum BenchMode { Auto, Manual, Neutral, RpmHold }

    // Audio-clock model of a loaded roller, local to this test bench.
    // Speed is the continuous state; a gear change never rescales it.
    internal sealed class BenchGearbox
    {
        private static readonly float[] Ratios = { 0f, 3.827f, 2.360f, 1.685f, 1.312f, 1f, 0.793f };
        private const float FinalDrive = 3.545f, Radius = 0.326f;
        private const float RpmPerMetreSecond = FinalDrive * 60f / (2f * (float)Math.PI * Radius);
        private double velocity;
        private EngineProfile engine;
        private float shiftTime, duration, startRpm, autoDelay, blockedTime;
        private bool down;

        public int Gear { get; private set; }
        public float SpeedKmh => (float)velocity * 3.6f;
        public bool Shifting => shiftTime > 0f;
        public bool Blocked => blockedTime > 0f;
        public float TargetRpm { get; private set; }
        public float Throttle { get; private set; }

        private float CoupledRpm(int gear) => (float)velocity * RpmPerMetreSecond * Ratios[gear];

        private static float Ease(float x)
        {
            x = Math.Min(1f, Math.Max(0f, x));
            return x * x * (3f - 2f * x);
        }

        private int AutomaticShift(float throttle)
        {
            float rpm = CoupledRpm(Gear);
            float scale = engine.Redline / 8000f;
            float up = (3100f + 4500f * throttle) * scale;
            if (Gear < 6 && rpm > up) return 1;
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
            shiftTime = duration = down ? 0.32f : 0.27f;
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
            if (mode == BenchMode.Neutral || mode == BenchMode.RpmHold)
            {
                velocity = 0;
                Gear = 0;
                shiftTime = autoDelay = blockedTime = 0f;
                return;
            }

            if (Gear == 0) Gear = 1;
            autoDelay = Math.Max(0f, autoDelay - dt);
            blockedTime = Math.Max(0f, blockedTime - dt);
            if (brake) Throttle = 0f;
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
                float torque = engine.TwinTurbo
                    ? (196f + 46f * Ease((rpm - 1100f) / 2900f) - 36f * Ease((rpm - 5800f) / 2200f))
                        * (1f + 0.88f * boost)
                    : 395f + 145f * Ease((rpm - 850f) / 3450f) - 84f * Ease((rpm - 4700f) / 1900f);
                float drive = Throttle * torque * Ease((rpm - engine.Idle + 250f) / 900f);
                float drag = (1f - Throttle) * (24f + rpm * 0.007f) * Ease(speed / 3f);
                force = (drive - drag) * Ratios[Gear] * FinalDrive * 0.88f / Radius;
            }
            float resistance = 140f + 0.22f * speed * speed;
            float inertia = (engine.TwinTurbo ? 770f : 1250f) + 440f * load;
            float acceleration = (force - resistance) / inertia - (brake ? 7.5f : 0f);
            float maxSpeed = engine.Redline / (RpmPerMetreSecond * Ratios[Gear]);
            velocity = Math.Max(0.0, Math.Min(maxSpeed, velocity + acceleration * dt));
            float matched = Math.Max(engine.Idle, CoupledRpm(Gear));

            if (Shifting)
            {
                // Unload the driveline, match crank speed, then reapply the
                // driver's pedal. This same cut drives compressor discharge.
                float t = 1f - shiftTime / duration;
                float match = Ease((t - 0.10f) / 0.72f);
                TargetRpm = startRpm + (matched - startRpm) * match;
                float blip = down ? Ease((matched - startRpm) / 1550f) * Ease((t - 0.09f) / 0.20f)
                    * (1f - Ease((t - 0.42f) / 0.30f)) : 0f;
                Throttle = blip + Throttle * Ease((t - 0.72f) / 0.28f);
                shiftTime = Math.Max(0f, shiftTime - dt);
            }
            else
            {
                // Allow clutch slip while launching, then follow the roller.
                TargetRpm = Math.Max(matched, engine.Idle + 1550f * Throttle);
            }
        }
    }
}
