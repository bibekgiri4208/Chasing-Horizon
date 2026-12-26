using System;

// Pure drivetrain state. The controller applies DriveAcceleration; audio reads
// Rpm and Load from this SAME step. No time/speed-to-pitch curve lives in audio.
public sealed class ArcadePowertrain
{
    public const float IdleRpm = 1800f;
    public const float RedlineRpm = 6500f;

    [Serializable]
    public sealed class Settings
    {
        public float[] forwardRatios = { 3.5f, 2.22f, 1.63f, 1.22f, 1f, .88f };
        // Road speed at redline in direct drive (fifth), before overdrive.
        public float gearedSpeedKmh = 85f;
        public float peakTorqueNm = 160f;
        public float efficiency = 0.9f;
        public float upshiftRpm = 6200f;
        public float downshiftRpm = 2600f;
        public float shiftDuration = 0.28f;
        public float minimumShiftTorque = 0.25f;
        public float launchSlipRpm = 600f;
        public float freeRevRiseRate = 4400f;
        public float freeRevFallRate = 4500f;
        public float freeRevLimit = 6200f;
        public float freeRevLimiterDrop = 350f;
    }

    public struct Input
    {
        public float deltaTime;
        public float forwardSpeedMps;
        // Powered rear-axle slip in m/s; only affects coupling and gear selection,
        // not vehicle direction, speed limiting or available acceleration.
        public float drivenSlipMps;
        public bool drifting;
        public float throttle;
        public float wheelRadius;
        public float mass;
        public float accelerationLimit;
        // Zero preserves compatibility with callers predating upgrades.
        public float powerMultiplier;
        public float topSpeedKmh;
        public float reverseSpeedKmh;
        public bool driftBrake;
        public bool unloaded;
        public bool burnout;
    }

    private readonly Settings settings;
    private float shiftElapsed;
    private float shiftStartRpm;
    private float shiftCooldown;
    private float pedalTime;
    private float driftHold, overrevTime, bogTime, cruiseTime;
    private bool matchingAfterBrake;
    private bool initialized;

    public int Gear { get; private set; } = 1;
    public float Rpm { get; private set; } = IdleRpm;
    public float Load { get; private set; }
    public float WheelRpm { get; private set; }
    public float GearRatio { get; private set; }
    public float FinalDrive { get; private set; }
    public float CoupledRpm { get; private set; }
    public float DriveAcceleration { get; private set; }
    public float EngineTorqueNm { get; private set; }
    public float ShiftTorque { get; private set; } = 1f;
    public bool IsShifting { get; private set; }
    public bool ClutchSlipping { get; private set; }
    public bool IsUnloaded { get; private set; }
    public bool IsRevLimiterActive { get; private set; }

    public ArcadePowertrain(Settings settings)
    {
        this.settings = settings ?? new Settings();
        ValidateRatios(this.settings.forwardRatios);
    }

    public void Step(Input input)
    {
        float dt = Clamp(input.deltaTime, 0f, 0.1f);
        float radius = Math.Max(0.05f, input.wheelRadius);
        float topSpeed = Math.Max(1f, input.topSpeedKmh) / 3.6f;
        float reverseSpeed = Math.Max(1f, input.reverseSpeedKmh) / 3.6f;
        float demand = Clamp(Math.Abs(input.throttle), 0f, 1f);
        if (input.throttle * input.forwardSpeedMps < -0.5f)
            demand = 0f; // Opposite pedal is a brake request, never reverse power at speed.
        float speed = Math.Abs(input.forwardSpeedMps);
        bool disconnected = input.unloaded || input.driftBrake;
        float treadSpeed = speed + (input.forwardSpeedMps > 0f && !disconnected ? Math.Max(0f, input.drivenSlipMps) : 0f);
        WheelRpm = treadSpeed / (2f * (float)Math.PI * radius) * 60f;
        // The compact tracks govern road speed well below the mechanical limit.
        // Don't shorten every gear (and pin the motor at redline) to fit the cap.
        float gearedSpeed = Math.Max(topSpeed, settings.gearedSpeedKmh / 3.6f);
        // Adding an overdrive must not retune the launch or any lower gear.
        FinalDrive = RedlineRpm * 2f * (float)Math.PI * radius / (60f * gearedSpeed);
        bool reverse = input.forwardSpeedMps < -0.5f || (speed < 0.5f && input.throttle < 0f);
        IsUnloaded = input.unloaded;
        DriveAcceleration = EngineTorqueNm = 0f;
        shiftCooldown = Math.Max(0f, shiftCooldown - dt);
        // Bridge a quick lift or steering reversal while linking corners.
        driftHold = input.drifting || input.driftBrake ? .35f : Math.Max(0f, driftHold - dt);
        if (reverse || input.burnout || speed < .5f) driftHold = 0f;
        if (disconnected || input.burnout || reverse || speed < .5f)
            overrevTime = bogTime = cruiseTime = 0f;
        // A fresh full-pedal press passes through light throttle while the
        // controller takes up drive. Don't mistake that ramp for cruising.
        pedalTime = demand > .01f && !disconnected && !input.burnout
            ? Math.Min(.25f, pedalTime + dt) : 0f;

        if (input.burnout)
        {
            matchingAfterBrake = false;
            // The brakes hold the chassis while first gear drives the spinning
            // rear axle. Use the same RPM/limiter response as a free rev, but
            // keep the engine loaded for the exhaust mix.
            Gear = 1;
            GearRatio = settings.forwardRatios[0];
            IsShifting = false;
            ShiftTorque = 0f;
            initialized = true;
            UpdateRevLimit(dt, Clamp(input.throttle, 0f, 1f));
            float takeUp = Clamp((Rpm - IdleRpm) / 1400f, 0f, 1f);
            WheelRpm = Rpm * takeUp / (GearRatio * FinalDrive);
            CoupledRpm = WheelRpm * GearRatio * FinalDrive;
            ClutchSlipping = takeUp < 1f;
            return;
        }

        if (!initialized)
        {
            Gear = reverse ? -1 : 1;
            while (Gear > 0 && Gear < settings.forwardRatios.Length
                && WheelRpm * settings.forwardRatios[Gear - 1] * FinalDrive > settings.upshiftRpm)
                Gear++;
            initialized = true;
        }

        if (reverse != (Gear < 0))
        {
            Gear = reverse ? -1 : 1;
            IsShifting = false;
            shiftCooldown = 0.2f;
        }
        GearRatio = Gear < 0
            ? RedlineRpm * 2f * (float)Math.PI * radius / (60f * reverseSpeed * FinalDrive)
            : settings.forwardRatios[Gear - 1];
        CoupledRpm = WheelRpm * GearRatio * FinalDrive;

        if (disconnected)
        {
            IsShifting = false;
            ShiftTorque = 0f;
            ClutchSlipping = true;
            matchingAfterBrake = input.driftBrake;
            if (input.driftBrake)
            {
                // The rear wheels are locked. Hold the selected gear and use
                // its rolling RPM as a rev-match target, not a neutral rev.
                IsRevLimiterActive = false;
                Load = 0f;
                float sync = Math.Min(RecoveryRpm, Math.Max(CoupledRpm, IdleRpm + settings.launchSlipRpm));
                ApproachRpm(Lerp(IdleRpm, sync, demand), dt);
            }
            else
                UpdateRevLimit(dt, demand);
            return;
        }
        IsRevLimiterActive = false;

        if (Gear > 1 && treadSpeed < .5f)
        {
            // A hard stop can cross several downshift points within one shift.
            Gear = 1;
            IsShifting = false;
            shiftCooldown = 0f;
        }
        else if (!IsShifting && shiftCooldown <= 0f && Gear > 0)
        {
            int nextGear = SelectGear(dt, demand, speed / topSpeed);
            if (nextGear != Gear)
                BeginShift(nextGear);
        }

        GearRatio = Gear < 0 ? GearRatio : settings.forwardRatios[Gear - 1];
        CoupledRpm = WheelRpm * GearRatio * FinalDrive;
        float slip = demand * Math.Max(0f, settings.launchSlipRpm);
        float takeUpProgress = Clamp(CoupledRpm / (IdleRpm + slip), 0f, 1f);
        float launchRpm = IdleRpm + slip * Lerp(.35f, 1f, takeUpProgress);
        float targetRpm = Clamp(Math.Max(launchRpm, CoupledRpm), IdleRpm, RedlineRpm);
        ClutchSlipping = CoupledRpm < launchRpm || CoupledRpm > RedlineRpm;
        ShiftTorque = 1f;
        if (IsShifting)
        {
            matchingAfterBrake = false;
            shiftElapsed += dt;
            float progress = Clamp(shiftElapsed / Math.Max(0.05f, settings.shiftDuration), 0f, 1f);
            // Unload first, match shaft speeds, then bring the clutch back in.
            float match = Clamp((progress - .1f) / .8f, 0f, 1f);
            float blend = match * match * (3f - 2f * match);
            Rpm = Lerp(shiftStartRpm, targetRpm, blend);
            ShiftTorque = Lerp(1f, Clamp(settings.minimumShiftTorque, 0f, 1f), (float)Math.Sin(progress * Math.PI));
            ClutchSlipping = true;
            if (progress >= 1f)
            {
                IsShifting = false;
                ShiftTorque = 1f;
                ClutchSlipping = CoupledRpm < launchRpm || CoupledRpm > RedlineRpm;
                Rpm = targetRpm;
            }
        }
        else if (matchingAfterBrake)
        {
            // Reconnect progressively, particularly after a lift mid-slide.
            ApproachRpm(targetRpm, dt, 2f);
            matchingAfterBrake = Rpm != targetRpm;
            ClutchSlipping |= matchingAfterBrake;
        }
        else if (ClutchSlipping)
            Rpm = MoveTowards(Rpm, targetRpm, settings.freeRevFallRate * dt);
        else
            Rpm = targetRpm; // Locked clutch: exact wheel RPM x gear x final drive.

        float ratio = GearRatio * FinalDrive;
        float mass = Math.Max(1f, input.mass);
        float efficiency = Clamp(settings.efficiency, 0.1f, 1f);
        float limit = Math.Max(0f, input.accelerationLimit);
        float power = input.powerMultiplier > 0f ? input.powerMultiplier : 1f;
        float availableForce = Math.Max(0f, settings.peakTorqueNm) * power * demand * ratio * efficiency / radius;
        float requestedForce = Math.Min(availableForce, mass * limit * demand);
        float speedCap = Gear < 0 ? reverseSpeed : topSpeed;
        float headroom = Clamp((speedCap - speed) / (speedCap * 0.08f), 0f, 1f);
        float wheelForce = requestedForce * ShiftTorque * headroom;
        DriveAcceleration = (Gear < 0 ? -1f : 1f) * wheelForce / mass;
        EngineTorqueNm = wheelForce * radius / (ratio * efficiency);
        Load = limit > 0f ? Clamp(Math.Abs(DriveAcceleration) / limit, 0f, 1f) : 0f;
    }

    private int SelectGear(float dt, float demand, float roadSpeedFraction)
    {
        bool canUpshift = Gear < settings.forwardRatios.Length;
        if (driftHold > 0f)
        {
            // Let wheelspin change RPM without a torque cut on every spike.
            // Only intervene for sustained over-rev or a bogged hairpin exit.
            cruiseTime = 0f;
            float high = Math.Min(RedlineRpm - 300f, settings.upshiftRpm + 450f);
            overrevTime = CoupledRpm >= high ? overrevTime + dt : 0f;
            bogTime = CoupledRpm < IdleRpm + 450f && demand > .1f ? bogTime + dt : 0f;
            if (canUpshift && overrevTime >= .16f) return Gear + 1;
            if (Gear > 1 && bogTime >= .32f &&
                WheelRpm * settings.forwardRatios[Gear - 2] * FinalDrive < settings.upshiftRpm * .90f)
                return Gear - 1;
            return Gear;
        }
        overrevTime = bogTime = 0f;

        // Keep the original pedal-sensitive pulls. At the road governor a
        // sustained light pedal can settle into sixth without a rush of shifts.
        float upshift = settings.upshiftRpm * (pedalTime < .25f ? 1f : Lerp(.73f, 1f, demand));
        float downshift = settings.downshiftRpm + 800f * demand;
        bool cruising = canUpshift && settings.forwardRatios[Gear] < 1f && roadSpeedFraction >= .97f
            && demand > .01f && demand <= .35f
            && WheelRpm * settings.forwardRatios[Gear] * FinalDrive > downshift + 150f;
        cruiseTime = cruising ? cruiseTime + dt : 0f;
        if (canUpshift && (CoupledRpm >= upshift || cruiseTime >= 2f)) return Gear + 1;
        if (Gear > 1 && CoupledRpm < downshift &&
            WheelRpm * settings.forwardRatios[Gear - 2] * FinalDrive < upshift * .90f)
            return Gear - 1;
        return Gear;
    }

    private void BeginShift(int nextGear)
    {
        overrevTime = bogTime = cruiseTime = 0f;
        shiftStartRpm = Rpm;
        shiftElapsed = 0f;
        shiftCooldown = Math.Max(0.05f, settings.shiftDuration) + 0.2f;
        Gear = nextGear;
        IsShifting = true;
    }

    private float FreeRevCeiling => Clamp(settings.freeRevLimit, IdleRpm + 1000f, RedlineRpm);
    private float RecoveryRpm => Clamp(FreeRevCeiling - settings.freeRevLimiterDrop, IdleRpm, FreeRevCeiling);

    private void ApproachRpm(float target, float dt, float response = 1f)
    {
        float rate = target > Rpm ? settings.freeRevRiseRate : settings.freeRevFallRate;
        Rpm = MoveTowards(Rpm, target, Math.Max(0f, rate) * response * dt);
    }

    private void UpdateRevLimit(float dt, float demand)
    {
        float ceiling = FreeRevCeiling;
        float recovery = RecoveryRpm;
        if (demand < 0.95f)
            IsRevLimiterActive = false;
        else if (Rpm >= ceiling - 1f)
            IsRevLimiterActive = true;
        else if (Rpm <= recovery + 1f)
            IsRevLimiterActive = false;
        float target = IsRevLimiterActive ? recovery : Lerp(IdleRpm, ceiling, demand);
        ApproachRpm(target, dt);
        Load = IsRevLimiterActive ? 0f : demand;
    }

    public void Reset()
    {
        Gear = 1;
        Rpm = IdleRpm;
        Load = WheelRpm = CoupledRpm = DriveAcceleration = EngineTorqueNm = 0f;
        GearRatio = settings.forwardRatios[0];
        FinalDrive = shiftElapsed = shiftStartRpm = shiftCooldown = pedalTime = 0f;
        driftHold = overrevTime = bogTime = cruiseTime = 0f;
        ShiftTorque = 1f;
        IsShifting = ClutchSlipping = IsUnloaded = IsRevLimiterActive = false;
        initialized = matchingAfterBrake = false;
    }

    private static void ValidateRatios(float[] ratios)
    {
        if (ratios == null || ratios.Length == 0)
            throw new ArgumentException("At least one forward gear is required.");
        for (int i = 0; i < ratios.Length; i++)
            if (float.IsNaN(ratios[i]) || float.IsInfinity(ratios[i]) || ratios[i] <= 0f || (i > 0 && ratios[i] >= ratios[i - 1]))
                throw new ArgumentException("Forward ratios must be positive and strictly decreasing.");
    }

    private static float Clamp(float value, float min, float max) => Math.Max(min, Math.Min(max, value));
    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    private static float MoveTowards(float value, float target, float delta)
        => value < target ? Math.Min(value + delta, target) : Math.Max(value - delta, target);
}
