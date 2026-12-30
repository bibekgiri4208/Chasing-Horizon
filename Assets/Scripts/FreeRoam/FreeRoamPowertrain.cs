using ChasingHorizon.Drag;
using static UnityEngine.Mathf;

// Drag Race gearing drives the tachometer and sound. Arcade acceleration
// stays continuous through gear changes.
internal sealed class FreeRoamPowertrain : ICarPowertrain
{
    internal const float ReverseKmh = 34f;
    internal readonly DragDrive Spec;
    internal float TopSpeedKmh { get; }
    internal float Pedal { get; private set; }
    internal float Brake { get; private set; }
    internal float SoundThrottle { get; private set; }
    internal float TurboThrottle { get; private set; }
    internal float SoundLoad { get; private set; }
    public int Gear { get; private set; }
    public float Rpm { get; private set; }
    public float Load { get; private set; }
    public float WheelRpm { get; private set; }
    public float GearRatio => Spec.ratios[Max(0, Gear - 1)];
    public float FinalDrive => Spec.finalDrive;
    public float CoupledRpm => WheelRpm * GearRatio * FinalDrive;
    public float DriveAcceleration { get; private set; }
    public float EngineTorqueNm { get; private set; }
    public float ShiftTorque { get; private set; }
    public bool IsShifting => shiftLeft > 0;
    public bool ClutchSlipping => IsUnloaded || IsShifting || Rpm > CoupledRpm + 100;
    public bool IsUnloaded { get; private set; }
    public bool IsRevLimiterActive { get; private set; }
    private float shiftStart, shiftLeft, cooldown, reverseHold, pedalVelocity, intake;
    private bool downshift;

    internal FreeRoamPowertrain(GarageCar vehicle)
    {
        Spec = DragRace.FactoryDrive(vehicle);
        // Let every gear run to its normal shift point. Only taper out
        // the last of the drive at the car's top-gear redline.
        float wheelRpm = Spec.redline / (Spec.ratios[^1] * FinalDrive);
        TopSpeedKmh = wheelRpm * 2 * PI * Spec.tyreRadius * 3.6f / 60;
        Reset();
    }

    public void Reset()
    {
        Spec.Reset();
        Gear = 1;
        Rpm = Spec.idle;
        shiftStart = shiftLeft = cooldown = reverseHold = pedalVelocity = 0;
        Pedal = Brake = intake = SoundThrottle = TurboThrottle = SoundLoad = 0;
        Load = WheelRpm = DriveAcceleration = EngineTorqueNm = 0;
        ShiftTorque = 1;
        IsUnloaded = IsRevLimiterActive = false;
    }

    private void SelectGear(float speed, float gas, float brake, float dt)
    {
        // Brake to a stop first. A short hold separates a stop from backing up.
        bool both = gas > .1f && brake > .1f;
        // Rolling backwards down a slope must not lock the gearbox in first.
        reverseHold = !both && brake > .08f && speed < .35f ? reverseHold + dt : 0;
        if (Gear > 0 && reverseHold >= .18f || Gear < 0 && !both && gas > .05f && speed > -.35f)
        {
            Gear = Gear < 0 ? 1 : -1;
            shiftLeft = cooldown = reverseHold = 0;
        }
        Brake = both ? brake : Gear < 0 ? gas : brake;
        float request = Gear < 0 ? -brake : gas;
        // Ease into and out of a pedal press. Release faster than take-up,
        // and cancel all residual drive immediately when the driver brakes.
        if (Brake > .01f)
            Pedal = pedalVelocity = 0;
        else
        {
            if ((request - Pedal) * pedalVelocity < 0) pedalVelocity = 0;
            float response = Abs(request) < Abs(Pedal) ? .095f : Gear < 0 ? .16f : .245f;
            Pedal = SmoothDamp(Pedal, request, ref pedalVelocity, response, Infinity, dt);
        }

        cooldown = Max(0, cooldown - dt);
        shiftLeft = Max(0, shiftLeft - dt);
        if (IsShifting || Gear < 0 || IsUnloaded) return;
        // Shift at lower rpm when cruising. Check the destination rpm for
        // kickdown so a wide ratio step cannot immediately undo an upshift.
        float demand = Brake > 0 ? 0 : gas;
        float up = Lerp(.53f, Spec.IsTwinTurboSix ? .95f : .90f, Max(demand, intake)) * Spec.redline;
        int next = Gear;
        // Hold the current gear on lift. Still protect the engine on a
        // downhill overrun and allow downshifts as road speed falls.
        if (Gear < Spec.ratios.Length && (CoupledRpm > Spec.redline ||
            (demand > .05f && cooldown == 0 && CoupledRpm > up)))
            next++;
        else if (Gear > 1 && (cooldown == 0 || CoupledRpm < Spec.idle * 1.25f) &&
            CoupledRpm < Lerp(.24f, .54f, demand) * Spec.redline &&
            WheelRpm * Spec.ratios[Gear - 2] * FinalDrive < up * .91f)
            next--;
        if (next == Gear) return;
        downshift = next < Gear;
        Gear = next;
        shiftStart = Rpm;
        shiftLeft = Spec.AutomaticShiftSeconds(downshift);
        cooldown = shiftLeft + .34f;
    }

    internal void Step(float dt, float speed, float slip, float gas, float brake, bool unloaded,
        float acceleration, float reverseAcceleration, float power)
    {
        IsUnloaded = unloaded;
        WheelRpm = (Abs(speed) + slip) * 60f / (2 * PI * Spec.tyreRadius);
        SelectGear(speed, gas, brake, dt);
        float demand = Abs(Pedal);
        float limit = Gear < 0 ? ReverseKmh : TopSpeedKmh;
        float pace = Abs(speed) * 3.6f / limit;
        // The intake and exhaust settle more slowly than the drive pedal.
        // Keep this envelope out of traction, braking and boost calculations.
        intake = Max(demand, intake * Exp(-dt / .42f));
        float throttle = demand;
        ShiftTorque = 1;
        if (unloaded)
        {
            float target = Lerp(Spec.idle, Spec.redline + 100, demand);
            Rpm = MoveTowards(Rpm, IsRevLimiterActive ? Spec.redline - 350 : target, dt * 8500);
            ShiftTorque = 0;
        }
        else if (IsShifting)
        {
            float t = 1 - shiftLeft / Spec.AutomaticShiftSeconds(downshift);
            var shift = Spec.AutomaticShift(downshift, t, shiftStart, Max(Spec.idle, CoupledRpm));
            ShiftTorque = shift.pedal;
            throttle = Max(shift.blip, demand * ShiftTorque);
            Rpm = shift.rpm;
        }
        else
        {
            // Let the clutch slip as the car rolls away. This curve starts
            // at idle plus pedal lift and meets wheel RPM with matching slope
            // at twice that speed, so there's no fixed-pitch launch plateau.
            float launch = Spec.idle + Spec.redline * .09f * intake;
            // Ignore tiny wheel motion as the suspension settles at rest.
            float coupled = demand == 0 && Abs(speed) < .1f ? 0 : CoupledRpm;
            float target = coupled < 2 * launch ? launch + coupled * coupled / (4 * launch) : coupled;
            Rpm = MoveTowards(Rpm, target, dt * 6500);
        }
        Rpm = Min(Rpm, Spec.redline);
        IsRevLimiterActive = !IsShifting && Rpm >= Spec.redline - (IsRevLimiterActive ? 160 : 0);
        Spec.powerMultiplier = power;
        float torque = Spec.AvailableTorque(Rpm, throttle, Load, dt);
        float engagement = SmoothStep(0, 1, InverseLerp(Spec.idle, Spec.idle + 650, Rpm));
        Load = IsRevLimiterActive ? 0 : demand * ShiftTorque * engagement;
        // The valve closes on pedal lift or a shift cut, while there is still
        // pressure to vent. Drive torque and the engine note ease out separately.
        TurboThrottle = Min(throttle, Gear < 0 ? brake : gas);
        SoundThrottle = Max(throttle, intake * (IsShifting ? ShiftTorque : 1));
        SoundLoad = IsRevLimiterActive ? 0 : intake * ShiftTorque * engagement;
        EngineTorqueNm = torque * Load;
        // The automatic gearbox changes the sound and gauges. Keep road
        // acceleration continuous through the torque cut and clutch pickup.
        float pull = Gear < 0 ? -reverseAcceleration : acceleration * power * SmoothStep(1.08f, 1, Abs(speed) / 10);
        float taper = 1 - .4f * pace * pace;
        DriveAcceleration = unloaded ? 0 : pull * demand * Max(0, taper) * (1 - InverseLerp(.94f, 1, pace));
    }
}
