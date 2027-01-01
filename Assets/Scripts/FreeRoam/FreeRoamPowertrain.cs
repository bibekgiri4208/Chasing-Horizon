using ChasingHorizon.Drag;
using static UnityEngine.Mathf;

// Drag Race gearing drives the tachometer, sound and visual weight transfer.
// Wheel torque shapes arcade acceleration within the island's speed limits.
internal sealed class FreeRoamPowertrain : ICarPowertrain
{
    internal const float ReverseKmh = 34f;
    internal readonly DragDrive Spec;
    internal float TopSpeedKmh { get; }
    internal float Pedal { get; private set; }
    internal float Brake { get; private set; }
    internal float SoundThrottle { get; private set; }
    internal float SoundLoad => Load;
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
    // Signed load released by the clutch. A downshift unloads the front
    // under braking. Handbrake and airborne torque cuts aren't gear changes.
    internal float ShiftRelease => IsShifting && !IsUnloaded ? shiftLoad * (1 - ShiftTorque) : 0;
    public bool ClutchSlipping => IsUnloaded || IsShifting || Rpm > CoupledRpm + 100;
    public bool IsUnloaded { get; private set; }
    public bool IsRevLimiterActive { get; private set; }
    private float shiftStart, shiftLeft, shiftLoad, cooldown, reverseHold, pedalVelocity, intake, clutchCut;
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
        shiftStart = shiftLeft = shiftLoad = cooldown = reverseHold = pedalVelocity = 0;
        Pedal = Brake = intake = SoundThrottle = clutchCut = 0;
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
        float brakeRequest = both ? brake : Gear < 0 ? gas : brake;
        // A trigger sets pressure, a key builds it over a short travel.
        // Drop it immediately on direction changes so reverse can't drag.
        Brake = brakeRequest > 0 ? MoveTowards(Brake, brakeRequest, dt * 9f) : 0;
        float request = Gear < 0 ? -brake : gas;
        // Ease into and out of a pedal press. Release faster than take-up,
        // and cancel all residual drive immediately when the driver brakes.
        if (Brake > .01f)
            Pedal = pedalVelocity = 0;
        else
        {
            if ((request - Pedal) * pedalVelocity < 0) pedalVelocity = 0;
            float response = Abs(request) < Abs(Pedal) ? .072f : Gear < 0 ? .16f : .145f;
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
        // Capture the load before the cut, so lifting mid-shift doesn't
        // abruptly cancel the motion. Fade out low-speed coast downshifts.
        shiftLoad = downshift ? -Lerp(.22f, .72f, Max(Brake, demand)) * InverseLerp(4, 12, speed) : Pedal;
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
        // Keep a short intake tail without sustaining power after a lift.
        intake = Max(demand, intake * Exp(-dt / .115f));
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
            // Carry a third of wheel RPM through the slipping clutch even
            // in a tall first gear. Match both RPM and slope at full lock.
            float launch = Spec.idle + Spec.redline * .13f * intake;
            // Ignore tiny wheel motion as the suspension settles at rest.
            float coupled = demand == 0 && Abs(speed) < .1f ? 0 : CoupledRpm;
            float t = coupled / (2 * launch);
            float target = t < 1 ? launch + coupled * (2 - t + 2 * t * t) / 6 : coupled;
            Rpm = MoveTowards(Rpm, target, dt * (target > Rpm ? 9100 : 11500));
        }
        Rpm = Min(Rpm, Spec.redline);
        IsRevLimiterActive = !IsShifting && Rpm >= Spec.redline - (IsRevLimiterActive ? 160 : 0);
        float engagement = SmoothStep(0, 1, InverseLerp(Spec.idle, Spec.idle + 650, Rpm));
        Load = IsRevLimiterActive ? 0 : demand * ShiftTorque * engagement;
        float request = Gear < 0 ? brake : gas;
        // The butterflies close ahead of the wheels unloading. Let a downshift
        // blip open them even with the driver's foot off the accelerator.
        float valve = IsShifting ? throttle : Min(throttle, request);
        float torque = Spec.AvailableTorque(Rpm, valve, Load, dt);
        SoundThrottle = IsShifting ? throttle : Max(valve, intake * .24f);
        EngineTorqueNm = torque * power * Load;
        // Compress factory wheel forces for arcade driving, then apply the
        // upgrade once so its percentage gain stays the same in each gear.
        float wheelPull = .88f * torque * GearRatio * FinalDrive / (Spec.massKg * Spec.tyreRadius);
        float pull = acceleration * power * (.72f + .60f * wheelPull / (4f + wheelPull));
        // Cushion the clutch closing so a gear change never steps the speed.
        float cut = IsShifting && !downshift ? 1 - ShiftTorque : 0;
        clutchCut = Lerp(clutchCut, cut, 1 - Exp(-dt / (cut > clutchCut ? .072f : .085f)));
        float drive = Gear < 0 ? -reverseAcceleration : pull * (1 - .72f * clutchCut);
        float taper = 1 - .32f * pace * pace;
        DriveAcceleration = unloaded || IsRevLimiterActive ? 0 :
            drive * demand * Max(0, taper) * (1 - InverseLerp(.94f, 1, pace));
    }
}
