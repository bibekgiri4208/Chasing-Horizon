using System;
using System.Collections.Generic;

internal static class Program
{
    private static int Main()
    {
        try
        {
            foreach (float dt in new[] { 0.01f, 0.02f, 1f / 30f })
            {
                Idle(dt);
                LockedClutch(dt);
                PoweredRearAxle(dt);
                Burnout(dt);
                LaunchAndShifts(dt);
                TrackGearing(dt);
                DriftShifts(dt);
                DriftHandbrake(dt);
                Reverse(dt);
                Unloaded(dt);
                TorqueActuallyDrives(dt);
                EngineUpgrades(dt);
            }
            InvalidRatios();
            Console.WriteLine("All drivetrain checks passed.");
            return 0;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static ArcadePowertrain.Input Input(float dt, float speed, float throttle)
        => new ArcadePowertrain.Input
        {
            deltaTime = dt, forwardSpeedMps = speed, throttle = throttle,
            wheelRadius = 0.2f, mass = 1100f, accelerationLimit = 3.2f,
            topSpeedKmh = 90f, reverseSpeedKmh = 18f
        };

    private static void EngineUpgrades(float dt)
    {
        // Exercise both the acceleration-limited launch and the torque-limited
        // higher gears: increasing only one of these would hide the upgrade.
        foreach (float speed in new[] { 0f, 8f, 16f, 23f })
        {
            var stock = new ArcadePowertrain(new ArcadePowertrain.Settings());
            var turbo = new ArcadePowertrain(new ArcadePowertrain.Settings());
            var input = Input(dt, speed, 1f);
            stock.Step(input);
            input.powerMultiplier = 1.12f;
            input.accelerationLimit *= 1.12f;
            turbo.Step(input);
            Near(turbo.DriveAcceleration, stock.DriveAcceleration * 1.12f, .0001f,
                "Turbo must provide 12% more powered acceleration");
            Near(turbo.EngineTorqueNm, stock.EngineTorqueNm * 1.12f, .001f,
                "Reported engine torque must include Turbo");
            Near(turbo.Rpm, stock.Rpm, .001f, "Turbo must not fake RPM");
        }
        var capped = new ArcadePowertrain(new ArcadePowertrain.Settings());
        var cap = Input(dt, 90f / 3.6f, 1f);
        cap.powerMultiplier = 1.12f;
        cap.accelerationLimit *= 1.12f;
        capped.Step(cap);
        Near(capped.DriveAcceleration, 0, .0001f, "Turbo must preserve the speed cap");
        cap.throttle = 0;
        cap.forwardSpeedMps = 0;
        capped.Step(cap);
        Near(capped.DriveAcceleration, 0, .0001f, "Turbo must not propel an idling car");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Near(float a, float b, float epsilon, string message)
        => Check(Math.Abs(a - b) <= epsilon, message + $": {a} != {b}");

    private static void Invariants(ArcadePowertrain model, ArcadePowertrain.Input input)
    {
        Check(!float.IsNaN(model.Rpm) && !float.IsNaN(model.DriveAcceleration), "Non-finite output");
        Check(model.Rpm >= ArcadePowertrain.IdleRpm && model.Rpm <= ArcadePowertrain.RedlineRpm, "RPM outside limits");
        Check(Math.Abs(model.DriveAcceleration) <= input.accelerationLimit + 0.001f, "Acceleration exceeds chosen cap");
        Check(model.Load >= 0f && model.Load <= 1f, "Invalid load");
        float treadSpeed = Math.Abs(input.forwardSpeedMps) + (input.unloaded || input.driftBrake ? 0f : input.drivenSlipMps);
        float wheelRpm = treadSpeed / (2f * (float)Math.PI * input.wheelRadius) * 60f;
        Near(model.WheelRpm, wheelRpm, 0.001f, "Wheel RPM not derived from actual road speed/radius");
        Near(model.CoupledRpm, wheelRpm * model.GearRatio * model.FinalDrive, 0.01f, "Wrong physical ratio");
        if (!model.ClutchSlipping && !model.IsShifting && !model.IsUnloaded)
            Near(model.Rpm, model.CoupledRpm, 0.01f, "Locked engine and road speed disagree");
        float torqueForce = model.EngineTorqueNm * model.GearRatio * model.FinalDrive * 0.9f / input.wheelRadius;
        Near(Math.Abs(model.DriveAcceleration) * input.mass, torqueForce, 0.01f, "Movement does not use reported engine torque");
        if (!model.IsUnloaded)
            Near(model.Load, Math.Abs(model.DriveAcceleration) / input.accelerationLimit, 0.0001f, "Audio load and driving force disagree");
    }

    private static void Idle(float dt)
    {
        var model = new ArcadePowertrain(new ArcadePowertrain.Settings());
        for (int i = 0; i < 200; i++) model.Step(Input(dt, 0f, 0f));
        Near(model.Rpm, ArcadePowertrain.IdleRpm, 0.01f, "Unstable idle");
        Near(model.DriveAcceleration, 0f, 0f, "Idle generates propulsion");
        Check(model.Gear == 1 && model.Load == 0f && !model.IsRevLimiterActive, "Idle state wrong");
    }

    private static void LockedClutch(float dt)
    {
        foreach (float kmh in new[] { 12f, 24f, 40f, 60f, 85f })
        {
            var model = new ArcadePowertrain(new ArcadePowertrain.Settings());
            var input = Input(dt, kmh / 3.6f, 0.7f);
            for (int i = 0; i < Math.Ceiling(3f / dt); i++) model.Step(input);
            Check(!model.ClutchSlipping && !model.IsShifting, "Cannot settle into a locked gear at " + kmh);
            Invariants(model, input);
            float rpm = model.Rpm;
            input.throttle = 0f;
            model.Step(input);
            Near(model.Rpm, rpm, 0.01f, "Lifting throttle changes locked engine RPM without a speed/gear change");
            Near(model.DriveAcceleration, 0f, 0f, "Lift still drives wheels");
        }
    }

    private static void LaunchAndShifts(float dt)
    {
        var model = new ArcadePowertrain(new ArcadePowertrain.Settings());
        float speed = 0f, throttle = 0f, zeroTo60 = -1f;
        float smallestShiftForce = 3.2f;
        var gears = new HashSet<int>();
        for (int i = 0; i < Math.Ceiling(14f / dt); i++)
        {
            throttle = Math.Min(1f, throttle + 10f * dt);
            var input = Input(dt, speed, throttle);
            model.Step(input);
            Invariants(model, input);
            gears.Add(model.Gear);
            if (model.IsShifting) smallestShiftForce = Math.Min(smallestShiftForce, model.DriveAcceleration);
            speed += model.DriveAcceleration * dt;
            if (zeroTo60 < 0f && speed * 3.6f >= 60f) zeroTo60 = (i + 1) * dt;
            Check(speed * 3.6f <= 90.01f, "Powertrain exceeds speed cap");
        }
        Check(gears.SetEquals(new[] { 1, 2, 3, 4, 5, 6 }), "Did not use all six forward gears");
        Check(smallestShiftForce < 1.2f, "Shift affects sound but not movement");
        Check(zeroTo60 > 5f && zeroTo60 < 6f, "Rocket/sluggish acceleration returned: " + zeroTo60);
        Check(speed * 3.6f > 89f, "Cannot reach top speed");
        Console.WriteLine($"dt={dt:F4}: 0-60={zeroTo60:F2}s; gears=1..6; min shift acceleration={smallestShiftForce:F2}; cap={speed * 3.6f:F1}");
    }

    private static void TrackGearing(float dt)
    {
        var model = new ArcadePowertrain(new ArcadePowertrain.Settings());
        var input = Input(dt, 20f / 3.6f, 0f);
        input.topSpeedKmh = 54f;
        model.Step(input);
        for (int i = 0; i < Math.Ceiling(.6f / dt); i++)
        {
            input.throttle = Math.Min(1f, input.throttle + 5f * dt);
            model.Step(input);
            Check(model.Gear == 1, "Throttle take-up caused an early economy shift");
        }
        input.throttle = .25f;
        for (int i = 0; i < Math.Ceiling(2f / dt); i++) model.Step(input);
        Check(model.Gear == 2 && !model.IsShifting, "Light pedal did not settle into a taller gear");
        input.forwardSpeedMps = 0f;
        input.throttle = 0f;
        model.Step(input);
        Check(model.Gear == 1 && !model.IsShifting, "Hard stop left a pending shift");
    }

    private static void DriftShifts(float dt)
    {
        var model = new ArcadePowertrain(new ArcadePowertrain.Settings());
        var input = Input(dt, 30f / 3.6f, 1f);
        input.topSpeedKmh = 54f;
        void Run(float seconds)
        {
            for (int i = 0; i < Math.Ceiling(seconds / dt); i++)
            {
                model.Step(input);
                Invariants(model, input);
            }
        }
        Run(.5f);
        Check(model.Gear == 2, "Unexpected approach gear");
        input.drifting = true;
        float entry = model.Rpm;
        input.drivenSlipMps = 2.6f;
        Run(.09f);
        Check(model.Gear == 2 && !model.IsShifting && model.Rpm > entry + 350f && model.Rpm < ArcadePowertrain.RedlineRpm,
            "Short wheelspin should raise RPM without shifting");
        input.drivenSlipMps = 0;
        input.throttle = .15f;
        Run(.6f);
        input.drifting = false;
        Run(.2f);
        Check(model.Gear == 2 && !model.IsShifting, "Lift or direction change caused an economy shift");
        input.drifting = true;
        input.throttle = 1f;
        input.drivenSlipMps = 2.6f;
        Run(.8f);
        Check(model.Gear == 3 && !model.IsShifting && model.Rpm < 5600f,
            "Sustained over-rev failed to shift safely");
        input.drivenSlipMps = 0;
        input.forwardSpeedMps = 16f / 3.6f;
        Run(.2f);
        Check(model.Gear == 3, "Brief apex speed dip caused a downshift");
        Run(.7f);
        Check(model.Gear == 2 && !model.IsShifting, "Sustained bog must allow a safe downshift");
        input.forwardSpeedMps = 30f / 3.6f;
        input.throttle = .15f;
        input.drifting = false;
        Run(1f);
        Check(model.Gear == 3, "Normal automatic shifting did not resume after the slide");
        model.Reset();
        input.forwardSpeedMps = 54f / 3.6f;
        input.throttle = 1f;
        Run(3f);
        Check(model.Gear == 4 && model.Rpm < 5300f, "Road governor should hold fourth below the limiter");
        input.throttle = .2f;
        Run(1f);
        Check(model.Gear == 5, "Overdrive engaged before a settled cruise");
        Run(3f);
        Check(model.Gear == 6 && !model.IsShifting, "Sixth unavailable at light cruise");
    }

    private static void DriftHandbrake(float dt)
    {
        var model = new ArcadePowertrain(new ArcadePowertrain.Settings());
        var input = Input(dt, 30f / 3.6f, 1f);
        input.topSpeedKmh = 54f;
        model.Step(input);
        float entry = model.Rpm;
        input.driftBrake = true;
        input.drivenSlipMps = 2.6f;
        for (int i = 0; i < Math.Ceiling(1f / dt); i++)
        {
            input.forwardSpeedMps -= 1.5f * dt;
            model.Step(input);
            Invariants(model, input);
            Check(model.Gear == 2 && !model.IsShifting && !model.IsRevLimiterActive &&
                model.Rpm <= entry && model.DriveAcceleration == 0f, "Handbrake flared or drove the locked axle");
        }
        Check(model.Rpm < entry - 500f, "Handbrake RPM did not follow the slowing car");
        input.throttle = 0f;
        for (int i = 0; i < Math.Ceiling(.7f / dt); i++) model.Step(input);
        Near(model.Rpm, ArcadePowertrain.IdleRpm, .01f, "Lifting during a slide should let revs fall");
        input.driftBrake = false;
        input.drivenSlipMps = 0f;
        input.throttle = 1f;
        for (int i = 0; i < Math.Ceiling(.5f / dt); i++)
        {
            float before = model.Rpm;
            model.Step(input);
            Invariants(model, input);
            Check(Math.Abs(model.Rpm - before) <= 9000f * dt && model.DriveAcceleration > 0f,
                "Releasing the handbrake snapped RPM or delayed propulsion");
        }
        Near(model.Rpm, model.CoupledRpm, .01f, "Clutch did not reconnect after handbrake");
    }

    private static void PoweredRearAxle(float dt)
    {
        var model = new ArcadePowertrain(new ArcadePowertrain.Settings());
        var input = Input(dt, 8f, 1f);
        input.topSpeedKmh = 54f;
        input.drivenSlipMps = 2.6f;
        for (int i = 0; i < Math.Ceiling(2f / dt); i++) model.Step(input);
        float treadSpeed = model.WheelRpm * 2f * (float)Math.PI * input.wheelRadius / 60f;
        Near(treadSpeed, 10.6f, .001f, "Powered rear slip is missing from the shaft speed");
        Near(model.Rpm, model.WheelRpm * model.GearRatio * model.FinalDrive, .02f, "Drift RPM and wheel speed disagree");
        input.forwardSpeedMps = input.topSpeedKmh / 3.6f - 1f;
        model.Step(input);
        Check(model.DriveAcceleration > 0f, "Wheelspin incorrectly triggered the road speed limiter");
        input.unloaded = true;
        model.Step(input);
        Check(model.DriveAcceleration == 0f, "Slip added propulsion with the clutch open");
    }

    private static void Reverse(float dt)
    {
        var model = new ArcadePowertrain(new ArcadePowertrain.Settings());
        var opposed = Input(dt, 10f, -1f);
        model.Step(opposed);
        Check(model.Gear > 0 && model.DriveAcceleration == 0f, "Reverse power applied before braking");
        model.Reset();
        float speed = 0f;
        for (int i = 0; i < Math.Ceiling(5f / dt); i++)
        {
            var input = Input(dt, speed, -1f);
            model.Step(input);
            Invariants(model, input);
            speed += model.DriveAcceleration * dt;
        }
        Check(model.Gear == -1 && speed * 3.6f < -17.9f && speed * 3.6f > -18.01f, "Reverse gear/cap wrong");
    }

    private static void Burnout(float dt)
    {
        var model = new ArcadePowertrain(new ArcadePowertrain.Settings());
        var input = Input(dt, 0f, 1f);
        input.topSpeedKmh = 54f;
        input.burnout = true;
        bool sawCut = false;
        for (int i = 0; i < Math.Ceiling(2f / dt); i++)
        {
            model.Step(input);
            sawCut |= model.IsRevLimiterActive;
            Near(model.DriveAcceleration, 0f, 0f, "Burnout propels a held chassis");
            Check(model.Gear == 1 && !model.IsShifting && !model.IsUnloaded, "Burnout leaves first gear");
        }
        float treadSpeed = model.WheelRpm * (2f * (float)Math.PI * input.wheelRadius / 60f);
        Check(sawCut && treadSpeed > 2.5f, "Rear wheels did not spin up on the limiter");
        Near(model.Rpm, model.CoupledRpm, .01f, "Spinning rear axle not coupled to the engine");
        input.burnout = false;
        model.Step(input);
        Check(model.DriveAcceleration > 0f && model.WheelRpm == 0f && !model.IsRevLimiterActive,
            "Releasing the brake did not return to normal launch");
    }

    private static void Unloaded(float dt)
    {
        var model = new ArcadePowertrain(new ArcadePowertrain.Settings());
        var input = Input(dt, 0f, 1f);
        input.unloaded = true;
        bool sawCut = false;
        for (int i = 0; i < Math.Ceiling(3f / dt); i++)
        {
            model.Step(input);
            Invariants(model, input);
            sawCut |= model.IsRevLimiterActive;
            Check(model.DriveAcceleration == 0f, "Disconnected clutch drives car");
        }
        Check(sawCut && model.Rpm >= 5849f && model.Rpm <= 6201f, "Unloaded limiter failed");
        input.throttle = 0f;
        for (int i = 0; i < Math.Ceiling(2f / dt); i++) model.Step(input);
        Near(model.Rpm, ArcadePowertrain.IdleRpm, 0.01f, "Unloaded release does not return to idle");
        model.Reset();
        Check(model.Gear == 1 && model.Load == 0f && !model.IsShifting && !model.IsRevLimiterActive, "Reset retains gearbox state");
    }

    private static void TorqueActuallyDrives(float dt)
    {
        var strong = new ArcadePowertrain(new ArcadePowertrain.Settings());
        var weak = new ArcadePowertrain(new ArcadePowertrain.Settings { peakTorqueNm = 5f });
        var input = Input(dt, 2f, 1f);
        strong.Step(input); weak.Step(input);
        Check(weak.DriveAcceleration < strong.DriveAcceleration * 0.5f, "Engine torque is still cosmetic");
    }

    private static void InvalidRatios()
    {
        foreach (float[] ratios in new[] { new float[0], new[] { 1f, 2f }, new[] { 1f, 0f } })
        {
            bool rejected = false;
            try { new ArcadePowertrain(new ArcadePowertrain.Settings { forwardRatios = ratios }); }
            catch (ArgumentException) { rejected = true; }
            Check(rejected, "Invalid ratios were silently accepted");
        }
    }
}
