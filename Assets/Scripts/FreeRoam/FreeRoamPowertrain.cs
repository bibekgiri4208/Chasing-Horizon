using ChasingHorizon.Drag;
using static UnityEngine.Mathf;

// Drag Race gears drive the tachometer and sound. Free Roam acceleration
// stays predictable across cars, including through the short first gears.
internal sealed class FreeRoamPowertrain : ICarPowertrain
{
    internal const float ReverseKmh = 24f;
    internal readonly DragDrive Spec;
    private readonly float topSpeedKmh;
    internal float Pedal { get; private set; }
    internal float Brake { get; private set; }
    internal float Throttle { get; private set; }
    public int Gear { get; private set; }
    public float Rpm { get; private set; }
    public float Load { get; private set; }
    public float WheelRpm { get; private set; }
    public float GearRatio => Spec.ratios[Max(0, Gear - 1)];
    public float FinalDrive { get; }
    public float CoupledRpm => WheelRpm * GearRatio * FinalDrive;
    public float DriveAcceleration { get; private set; }
    public float EngineTorqueNm { get; private set; }
    public float ShiftTorque { get; private set; }
    public bool IsShifting => shiftLeft > 0;
    public bool ClutchSlipping => IsUnloaded || IsShifting || Rpm > CoupledRpm + 100;
    public bool IsUnloaded { get; private set; }
    public bool IsRevLimiterActive { get; private set; }
    private float shiftStart, shiftLeft, cooldown, reverseHold;

    internal FreeRoamPowertrain(GarageCar vehicle, float topSpeedKmh)
    {
        Spec = DragRace.FactoryDrive(vehicle);
        this.topSpeedKmh = topSpeedKmh;
        // Spread the available gears over the shorter island speed range.
        FinalDrive = Spec.redline * 2 * PI * Spec.tyreRadius * 3.6f / (60 * Spec.ratios[^1] * topSpeedKmh);
        Reset();
    }

    public void Reset()
    {
        Spec.Reset();
        Gear = 1;
        Rpm = Spec.idle;
        shiftStart = shiftLeft = cooldown = reverseHold = 0;
        Pedal = Brake = Throttle = Load = WheelRpm = DriveAcceleration = EngineTorqueNm = 0;
        ShiftTorque = 1;
        IsUnloaded = IsRevLimiterActive = false;
    }

    private void SelectGear(float speed, float gas, float brake, float dt)
    {
        // Brake to a stop first. A short hold separates a stop from backing up.
        bool both = gas > .1f && brake > .1f;
        reverseHold = !both && brake > .08f && Abs(speed) < .35f ? reverseHold + dt : 0;
        if (Gear > 0 && reverseHold >= .28f || Gear < 0 && !both && gas > .05f && speed > -.35f)
        {
            Gear = Gear < 0 ? 1 : -1;
            shiftLeft = cooldown = reverseHold = 0;
        }
        Brake = both ? brake : Gear < 0 ? gas : brake;
        float request = Gear < 0 ? -brake : gas;
        float response = Abs(request) < Abs(Pedal) ? 7 : 2;
        Pedal = Brake > .01f ? 0 : MoveTowards(Pedal, request, dt * response);

        cooldown = Max(0, cooldown - dt);
        shiftLeft = Max(0, shiftLeft - dt);
        if (IsShifting || Gear < 0 || IsUnloaded) return;
        // Shift at lower rpm when cruising. Check the destination rpm for
        // kickdown so a wide ratio step cannot immediately undo an upshift.
        float demand = Brake > 0 ? 0 : gas;
        float up = Lerp(.53f, .90f, demand) * Spec.redline;
        int next = Gear;
        if (Gear < Spec.ratios.Length && CoupledRpm > up &&
            (cooldown == 0 || CoupledRpm > Spec.redline))
            next++;
        else if (Gear > 1 && (cooldown == 0 || CoupledRpm < Spec.idle * 1.25f) &&
            CoupledRpm < Lerp(.24f, .54f, demand) * Spec.redline &&
            WheelRpm * Spec.ratios[Gear - 2] * FinalDrive < up * .91f)
            next--;
        if (next == Gear) return;
        Gear = next;
        shiftStart = Rpm;
        shiftLeft = Spec.shiftSeconds;
        cooldown = shiftLeft + .34f;
    }

    internal void Step(float dt, float speed, float gas, float brake, bool unloaded, float acceleration, float power)
    {
        IsUnloaded = unloaded;
        WheelRpm = Abs(speed) * 60f / (2 * PI * Spec.tyreRadius);
        SelectGear(speed, gas, brake, dt);
        float demand = Abs(Pedal);
        float limit = Gear < 0 ? ReverseKmh : topSpeedKmh;
        float pace = Abs(speed) * 3.6f / limit;
        Throttle = demand;
        ShiftTorque = 1;
        if (unloaded)
        {
            float target = Lerp(Spec.idle, Spec.redline + 100, demand);
            Rpm = MoveTowards(Rpm, IsRevLimiterActive ? Spec.redline - 350 : target, dt * 8500);
            ShiftTorque = 0;
        }
        else if (IsShifting)
        {
            float t = 1 - shiftLeft / Spec.shiftSeconds;
            float blip = Clamp01((CoupledRpm - shiftStart) / 1800) * Sin(t * PI);
            ShiftTorque = InverseLerp(.62f, 1, t);
            Throttle = Max(blip, demand * ShiftTorque);
            Rpm = SmoothStep(shiftStart, Max(Spec.idle, CoupledRpm), t);
        }
        else
        {
            float launch = Spec.idle + Spec.redline * .17f * demand;
            Rpm = MoveTowards(Rpm, Max(launch, CoupledRpm), dt * 9500);
        }
        Rpm = Min(Rpm, Spec.redline);
        IsRevLimiterActive = !IsShifting && Rpm >= Spec.redline - (IsRevLimiterActive ? 160 : 0);
        Spec.powerMultiplier = power;
        float torque = Spec.AvailableTorque(Rpm, Throttle, Load, dt);
        float engagement = InverseLerp(Spec.idle, Spec.idle + 550, Rpm);
        Load = IsRevLimiterActive ? 0 : demand * ShiftTorque * engagement;
        EngineTorqueNm = torque * Load;
        float pull = Gear < 0 ? -2.8f : acceleration * power * Lerp(.83f, 1, Abs(speed) / 10);
        float taper = 1 - .4f * pace * pace;
        DriveAcceleration = unloaded ? 0 : pull * demand * Lerp(.85f, 1, ShiftTorque)
            * Max(0, taper) * (1 - InverseLerp(.94f, 1, pace));
    }
}
