using System;
using UnityEngine;
using Motor = RB26DETT.LiveEngine.Model;

namespace ChasingHorizon.Drag
{
    public enum Stage { Countdown, Green, Foul, Finished }
    public enum ShiftGrade { None, Early, Perfect, Late }

    // Longitudinal AWD model. Distance is the nose's displacement from the beam.
    // The crank, driven tyres and chassis have separate inertias; clutch slip
    // and tyre slip transfer torque between them, even during a standing start.
    [Serializable]
    public sealed class DragDrive
    {
        public const int Finish = 1000;
        private const float RadToRpm = 60f / (2f * Mathf.PI);

        [Header("Longitudinal dynamics")]
        [Min(500)] public float massKg = 1540;
        [Range(100, 280)] public float topSpeedKmh = 250;
        [Min(.1f)] public float tyreRadius = .326f;
        [Range(.5f, 1.6f)] public float grip = 1.03f;
        [Min(.1f)] public float dragArea = .68f;
        [Range(8, 12)] public float braking = 10.5f;
        [Header("Engine / full-load torque (Nm vs RPM)")]
        [SerializeField] internal Motor engine;
        public bool IsTwinTurboSix => engine == Motor.TwinTurboSix;
        public AnimationCurve torque = new AnimationCurve(new Keyframe(900, 235), new Keyframe(2800, 420),
            new Keyframe(4800, 550), new Keyframe(6400, 520), new Keyframe(7500, 460), new Keyframe(8000, 390));
        [Range(600, 1200)] public float idle = 900;
        [Range(5000, 9000)] public float redline = 8000;
        public float powerMultiplier { get; set; } = 1;
        [Range(.1f, .5f)] public float crankInertia = .27f;
        [Range(.1f, .7f)] public float spoolSeconds = .29f;
        [Header("Manual transmission")]
        public float[] ratios = { 3.827f, 2.36f, 1.685f, 1.312f, 1f, .793f };
        [Range(2.5f, 5)] public float finalDrive = 3.545f;
        [Range(.1f, .6f)] public float shiftSeconds = .25f;
        [Range(.1f, .7f)] public float clutchSeconds = .27f;
        [Range(600, 1300)] public float clutchNm = 910;
        [Range(150, 800)] public float shiftWindow = 420;
        [Header("Chassis / sprung mass")]
        [Range(.8f, 3.5f)] public float suspensionHz = 2.15f;
        [Range(.3f, 1)] public float suspensionDamping = .53f;
        [Range(0, 2.5f)] public float pitchPerG = 1.7f;
        [Range(0, .25f)] public float launchSquirm = .12f;
        [Header("Starting tree")]
        [Min(.3f)] public float stagingSeconds = 1.5f;
        [Range(.3f, 1)] public float amberSeconds = .5f;

        public Stage State { get; private set; }
        public int Lamps => State == Stage.Countdown ?
            Mathf.Clamp(1 + Mathf.FloorToInt((countdown - stagingSeconds) / amberSeconds), 0, 3) : 0;
        public float Speed { get; private set; }
        public float Kmh => Speed * 3.6f;
        public float Acceleration { get; private set; }
        public float Distance { get; private set; }
        public float WheelAngle { get; private set; }
        public float TreadSpeed { get; private set; }
        public float WheelSlip => TreadSpeed - Speed;
        private float GripSlip => .72f + .07f * Speed;
        public float SpinSpeed => Mathf.Max(0, WheelSlip - GripSlip);
        public bool Spinning => SpinSpeed > 0;
        public int Gear { get; private set; } = 1;
        public bool Shifting => shiftLeft > 0;
        public float ShiftProgress => 1f - shiftLeft / shiftSeconds;
        public bool Limiting { get; private set; }
        public float Rpm { get; private set; }
        public float Throttle { get; private set; }
        public float Load { get; private set; }
        public float Boost { get; private set; }
        public float Shaft { get; private set; }
        public bool Braking { get; private set; }
        public float Elapsed => (float)elapsed;
        public float Reaction { get; private set; }
        public float TrapKmh { get; private set; }
        public ShiftGrade Grade { get; private set; }
        public float ShiftTarget { get; private set; }
        public float PerfectShiftLow => ShiftTarget - shiftWindow;
        public float PerfectShiftHigh => ShiftTarget + 90;
        public bool CanPerfectShift => State == Stage.Green && Reaction >= 0 && CanUpshift &&
            !Shifting && !Spinning && clutch >= .95f && !Limiting && limiterTime <= 0 &&
            Rpm >= PerfectShiftLow && Rpm <= PerfectShiftHigh;
        public bool CanUpshift => Gear < ratios.Length;
        public float Pitch => attitude.x;
        public float Roll => attitude.y;
        public float LaneOffset => attitude.z;
        public float Yaw => Mathf.Atan2(attitudeRate.z, Mathf.Max(14f, Speed)) * Mathf.Rad2Deg;

        private double elapsed;
        private Vector3 attitude, attitudeRate;
        private float countdown, pedal, clutch, shiftLeft, shiftStart, gradeLeft, limiterTime;
        private bool down;
        private float Gearing(int gear) => Mathf.Max(.1f, ratios[gear - 1]) * finalDrive / tyreRadius;

        public static DragDrive Syclone() => new DragDrive
        {
            engine = Motor.SuperchargedHemi,
            massKg = 1665, tyreRadius = .335f, dragArea = .87f,
            idle = 725, redline = 6200, crankInertia = .35f, spoolSeconds = .12f,
            ratios = new[] { 3.06f, 1.63f, 1f, .70f }, finalDrive = 3.42f,
            clutchNm = 1100, shiftWindow = 320,
            torque = new AnimationCurve(new Keyframe(725, 300), new Keyframe(2000, 580),
                new Keyframe(3500, 830), new Keyframe(4500, 881), new Keyframe(5300, 790), new Keyframe(6200, 660))
        };

        public static DragDrive RedCoupe() => new DragDrive
        {
            massKg = 1460, tyreRadius = .328f, dragArea = .66f,
            ratios = new[] { 3.483f, 2.015f, 1.391f, 1f, .762f }, finalDrive = 4.083f
        };

        public static DragDrive Tofu86() => new DragDrive
        {
            engine = Motor.Blacktop, idle = 850, redline = 8200,
            massKg = 970, tyreRadius = .3145f, dragArea = .62f, crankInertia = .16f,
            ratios = new[] { 3.587f, 2.022f, 1.384f, 1f, .861f }, finalDrive = 4.3f,
            clutchNm = 620,
            torque = new AnimationCurve(new Keyframe(850, 98), new Keyframe(5200, 162),
                new Keyframe(5500, 162), new Keyframe(8200, 141))
        };

        public static DragDrive CrossPlaneV8(bool bmwM3) => new DragDrive
        {
            engine = Motor.CrossPlaneV8, idle = 750, redline = 6600,
            massKg = bmwM3 ? 1580 : 1210, tyreRadius = bmwM3 ? .3258f : .354f,
            dragArea = bmwM3 ? .68f : .64f, crankInertia = .31f,
            ratios = bmwM3 ? new[] { 4.055f, 2.396f, 1.582f, 1.192f, 1f, .872f }
                : new[] { 2.97f, 2.1f, 1.46f, 1f, .8f, .63f },
            finalDrive = bmwM3 ? 3.46f : 3.73f,
            torque = new AnimationCurve(new Keyframe(750, 395), new Keyframe(2500, 480),
                new Keyframe(4300, 540), new Keyframe(5400, 520), new Keyframe(6600, 456))
        };

        public static DragDrive TurboFour(bool peugeot) => new DragDrive
        {
            engine = Motor.TurboFour, idle = 800, redline = 7500,
            massKg = peugeot ? 1140 : 1400, tyreRadius = peugeot ? .308f : .33f,
            dragArea = peugeot ? .65f : .72f, crankInertia = .22f, spoolSeconds = .19f,
            ratios = new[] { 2.928f, 1.95f, 1.407f, 1.031f, .761f },
            finalDrive = peugeot ? 4.1f : 4.529f,
            torque = new AnimationCurve(new Keyframe(800, 290), new Keyframe(2400, 345),
                new Keyframe(3500, 387), new Keyframe(5000, 387), new Keyframe(7500, 308))
        };

        public static DragDrive DodgeViper() => new DragDrive
        {
            engine = Motor.CommonPinV10, idle = 850, redline = 8700,
            massKg = 1510, tyreRadius = .349f, dragArea = .7f, crankInertia = .30f,
            ratios = new[] { 3.31f, 2.28f, 1.72f, 1.34f, 1.08f, .88f }, finalDrive = 3.91f,
            torque = new AnimationCurve(new Keyframe(850, 312), new Keyframe(3200, 412),
                new Keyframe(5300, 530), new Keyframe(6600, 560), new Keyframe(8700, 492))
        };

        public static DragDrive Porsche911() => new DragDrive
        {
            engine = Motor.FlatSix, idle = 900, redline = 9000,
            massKg = 1418, tyreRadius = .3437f, dragArea = .69f, crankInertia = .23f,
            ratios = new[] { 3.75f, 2.38f, 1.72f, 1.34f, 1.11f, .96f }, finalDrive = 3.97f,
            // Match the GT3 bench's quadratic torque falloff above 6100 RPM.
            torque = new AnimationCurve(new Keyframe(900, 247), new Keyframe(6100, 470),
                new Keyframe(9000, 396, -148f / 2900f, 0))
        };

        public void Reset()
        {
            State = Stage.Countdown;
            Gear = 1;
            Grade = ShiftGrade.None;
            Rpm = idle;
            Reaction = -1;
            elapsed = 0;
            attitude = attitudeRate = Vector3.zero;
            countdown = Distance = Speed = Acceleration = TrapKmh = WheelAngle = 0;
            pedal = Throttle = Load = Boost = Shaft = TreadSpeed = clutch = shiftLeft = gradeLeft = limiterTime = 0;
            Limiting = Braking = false;
            FindShiftPoint();
        }

        // Shift where the next gear first offers at least as much wheel torque.
        private void FindShiftPoint()
        {
            ShiftTarget = redline - 120;
            if (!CanUpshift) return;
            float step = Gearing(Gear + 1) / Gearing(Gear);
            for (float r = redline * .7f; r < ShiftTarget; r += 25)
                if (torque.Evaluate(r * step) * step >= torque.Evaluate(r)) ShiftTarget = r;
        }

        private void Shift(int direction)
        {
            int next = Gear + direction;
            if (Shifting || next < 1 || next > ratios.Length ||
                Speed * Gearing(next) * RadToRpm > redline - 60) return;
            down = direction < 0;
            // Free revs or spinning tyres cannot turn a short shift into a perfect one.
            if (down) Grade = ShiftGrade.None;
            else if (Spinning || clutch < .95f || Rpm < PerfectShiftLow) Grade = ShiftGrade.Early;
            else if (Limiting || limiterTime > 0 || Rpm > PerfectShiftHigh) Grade = ShiftGrade.Late;
            else Grade = ShiftGrade.Perfect;
            gradeLeft = .78f;
            shiftStart = Rpm;
            shiftLeft = shiftSeconds;
            clutch = 0;
            Gear = next;
            FindShiftPoint();
        }

        public void Advance(float seconds, bool gas, bool brake, int shift)
            => Advance(seconds, gas ? 1f : 0, brake ? 1f : 0, shift);

        public void Advance(float seconds, float gas, float brake, int shift)
        {
            if (seconds <= 0) return;
            gas = Mathf.Clamp01(gas);
            brake = Mathf.Clamp01(brake);
            // The tree holds the car automatically. Only a driver who takes
            // over with the brake can jump the start by releasing under power.
            if (State == Stage.Countdown && Braking && brake <= 0 && gas > 0) State = Stage.Foul;
            if (State == Stage.Green && Reaction >= 0 && shift != 0) Shift(Math.Sign(shift));
            // Bound tyre relaxation at low speed independently of render FPS.
            int steps = Mathf.CeilToInt(seconds * 1000);
            if (steps == 0) return;
            float dt = seconds / steps;
            for (int i = 0; i < steps; ++i) Step(dt, gas, brake);
        }

        private void Step(float dt, float gas, float brake)
        {
            if (State == Stage.Countdown)
            {
                countdown += dt;
                float green = stagingSeconds + 3 * amberSeconds;
                if (countdown >= green)
                {
                    State = Stage.Green;
                    elapsed = countdown - green - dt;
                }
            }
            bool racing = State == Stage.Green;
            bool stopped = State == Stage.Finished || State == Stage.Foul;
            if (racing && Reaction < 0 && brake <= 0 && gas > 0) Reaction = Mathf.Max(0, Elapsed);
            bool held = Reaction < 0;
            float brakeForce = stopped ? 1 : brake;
            Braking = brakeForce > 0;
            pedal = Mathf.MoveTowards(pedal, !stopped && (held || brake <= 0) ? gas : 0, dt * 10);
            gradeLeft -= dt;
            if (gradeLeft <= 0) Grade = ShiftGrade.None;

            float ratio = Gearing(Gear);
            float coupled = TreadSpeed * ratio * RadToRpm;
            Throttle = pedal;
            if (Shifting)
            {
                float t = ShiftProgress;
                float blip = down ? Mathf.Clamp01((coupled - shiftStart) / 1400) * Mathf.Sin(t * Mathf.PI) : 0;
                Throttle = Mathf.Max(blip, pedal * Mathf.InverseLerp(.72f, 1, t));
                Rpm = Mathf.SmoothStep(shiftStart, Mathf.Clamp(coupled, idle, redline), Mathf.InverseLerp(.06f, .94f, t));
                shiftLeft = Mathf.Max(0, shiftLeft - dt);
            }
            if (Rpm >= redline) Limiting = true;
            if (Rpm < redline - 125 || Shifting) Limiting = false;
            if (Limiting && !held && !Spinning) limiterTime = .25f;
            else limiterTime = Mathf.Max(0, limiterTime - dt);
            float available = AvailableTorque(Rpm, Throttle, Load, dt);
            float drive = Limiting ? 0 : available * Throttle;
            float drag = (22 + .007f * Rpm) * (Limiting ? 1 : 1 - Throttle);
            float transmitted = 0;
            if (!Shifting)
            {
                if (!held)
                {
                    clutch = Mathf.MoveTowards(clutch, 1, dt / (Speed < 5 ? clutchSeconds : .08f));
                    float capacity = clutchNm * clutch * Mathf.InverseLerp(idle, idle + 700, Mathf.Max(coupled, Rpm));
                    float sync = (Rpm - coupled) / RadToRpm * crankInertia / .018f;
                    transmitted = Mathf.Clamp(drive - drag + sync, -capacity, capacity);
                }
                Rpm = Mathf.Max(idle, Rpm + (drive - drag - transmitted) * dt * RadToRpm / crankInertia);
            }
            Load = Mathf.Clamp01(transmitted / Mathf.Max(1, available));
            if (held)
            {
                UpdateChassis(0, dt);
                if (racing) elapsed += dt;
                return;
            }

            // Peak grip near 7% slip, falling toward kinetic grip on a spun launch.
            float slip = WheelSlip / GripSlip;
            float magnitude = Mathf.Abs(slip);
            float friction = magnitude < 1 ? magnitude * (2 - magnitude) : .72f + .28f / magnitude;
            float force = Mathf.Sign(slip) * friction * massKg * grip * 9.81f;
            float resistance = massKg * .14f + .6125f * dragArea * Speed * Speed;
            float previous = Speed;
            Speed = Mathf.Clamp(Speed + dt * ((force - resistance) / massKg - brakeForce * braking), 0, topSpeedKmh / 3.6f);
            TreadSpeed = Mathf.Max(0, TreadSpeed + dt * ((transmitted * ratio * .90f - force) / 52f - brakeForce * braking));
            WheelAngle = (WheelAngle + dt * TreadSpeed * Mathf.Rad2Deg / tyreRadius) % 360;
            float acceleration = (Speed - previous) / dt;
            Acceleration += (acceleration - Acceleration) * dt / .085f;
            UpdateChassis(acceleration, dt);
            float travel = (previous + Speed) * .5f * dt;
            Distance += travel;
            if (!racing) return;
            if (Distance < Finish) elapsed += dt;
            else
            {
                float fraction = Mathf.Clamp01(1 - (Distance - Finish) / travel);
                elapsed += dt * fraction;
                TrapKmh = Mathf.Lerp(previous, Speed, fraction) * 3.6f;
                State = Stage.Finished;
            }
        }

        // Free Roam's automatic shifts drive sound and gauges. Drag Race
        // retains its own manual clutch and shift timing.
        public float AutomaticShiftSeconds(bool down) => IsTwinTurboSix ? RB26DETT.BenchShift.Duration(down) : shiftSeconds;

        public (float rpm, float pedal, float blip) AutomaticShift(bool down, float t, float start, float target)
        {
            if (IsTwinTurboSix) return RB26DETT.BenchShift.Evaluate(down, t, start, target);
            float phase = Mathf.Sin(t * Mathf.PI);
            return (Mathf.SmoothStep(start, target, t), 1 - .8f * phase * phase,
                Mathf.Clamp01((target - start) / 1800) * phase);
        }

        // Free Roam shares the dyno and induction response, while its tyres
        // and automatic gearbox run independently of the starting tree.
        public float AvailableTorque(float rpm, float throttle, float load, float dt)
        {
            float available = torque.Evaluate(rpm) * powerMultiplier;
            if (engine is Motor.TwinTurboSix or Motor.TurboFour or Motor.SuperchargedHemi)
            {
                bool four = engine == Motor.TurboFour;
                float spool = four ? Mathf.InverseLerp(1050, 3400, rpm) : Mathf.InverseLerp(1300, 4300, rpm);
                float demand = spool * throttle * (.33f + .67f * load);
                Shaft += (demand - Shaft) * dt / (demand > Shaft ? spoolSeconds : four ? .39f : .55f);
                Boost += (.86f * Shaft * throttle - Boost) * dt / (throttle < .5f ? .065f : .105f);
                available *= (1 + Boost) / 1.86f;
            }
            return available;
        }

        private void UpdateChassis(float acceleration, float dt)
        {
            // Integrate the shell independently of the tyre contact patches.
            // Unloading the clutch removes the pitch moment; the suspension
            // carries its angular velocity through the cut and subsequent bite.
            float g = Mathf.Clamp(acceleration / 9.81f, -1, 1);
            float spin = Mathf.InverseLerp(1.5f, 10, WheelSlip);
            float torqueRoll = Load * Throttle + .32f * (Throttle - Load) * (Rpm / redline);
            float omega = 2 * Mathf.PI * suspensionHz;
            var target = new Vector3(-pitchPerG * g, .45f * torqueRoll + .28f * spin,
                launchSquirm * spin);
            // A slower lateral response lets the lane assist catch the car
            // gently when the driven wheels regain grip.
            float lateral = 5f;
            Vector3 response = omega * omega * (target - attitude) - 2 * suspensionDamping * omega * attitudeRate;
            response.z = lateral * lateral * (target.z - attitude.z) - 1.35f * lateral * attitudeRate.z;
            attitudeRate += response * dt;
            attitude += attitudeRate * dt;
        }
    }
}
