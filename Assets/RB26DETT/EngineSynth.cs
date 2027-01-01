using System;
using System.Threading;

namespace RB26DETT
{
    // Independent targets written by the test bench. No Unity objects, locks
    // or shared mutable filter state on the mixer thread.
    internal sealed class Controls
    {
        public readonly EngineProfile Six = EngineProfile.InlineSix();
        public readonly EngineProfile Eight = EngineProfile.CrossPlaneV8();
        public readonly EngineProfile Hemi = EngineProfile.SuperchargedHemi();
        public readonly EngineProfile Ten = EngineProfile.CommonPinV10();
        public readonly EngineProfile Four = EngineProfile.InlineFour();
        public readonly EngineProfile Blacktop = EngineProfile.Blacktop();
        public readonly EngineProfile Gt3 = EngineProfile.FlatSix();
        public volatile EngineProfile Profile;

        public Controls() => Profile = Six;

        public volatile bool Running, Brake;
        public volatile BenchMode Mode;
        private int shiftRequest;

        public void RequestShift(int direction)
        {
            if (!Running || (Mode != BenchMode.Auto && Mode != BenchMode.Manual)) return;
            Mode = BenchMode.Manual;
            Interlocked.Exchange(ref shiftRequest, direction);
        }

        public int TakeShift() => Volatile.Read(ref shiftRequest) == 0 ? 0 : Interlocked.Exchange(ref shiftRequest, 0);

        public const float DefaultLoad = .65f;
        public volatile float Throttle, ManualRpm = 900f, Load = DefaultLoad, Master = 0.75f;
    }

    internal sealed class EngineSynth
    {
        public volatile float CurrentRpm, BoostBar, Pedal, TurboReleaseLevel;
        public volatile float SpeedKmh;
        public volatile int Gear;
        public volatile bool Shifting, ShiftBlocked;

        private readonly Controls input;
        private readonly LiveEngine live;
        private readonly bool freeRoam;
        private EngineProfile engine;
        private float profileFade = 1f, profileGain = 1f, separation;
        private readonly BenchGearbox gearbox = new BenchGearbox();
        private readonly float rate, dt, gainStep, dcCut, turbineCut, pipeCut, airCut, subCut;
        private readonly Decimator left = new Decimator(), right = new Decimator();
        private readonly Pipe front, rear, tail, rightTail;
        private LowPass bankDC;
        private Mode bankRumble;
        private LowPass muffled, outlet;
        private Mode exhaustThroat, intakeTrumpet;
        private float stackGain, camAdvance, intakeFlap;
        private readonly float mufflerCut, outletCut;
        private float exhaustValve, startFlare;
        private LowPass turbineA, turbineB, exhaustDC, intakeDC, blockDC, air, ventAir, turbulence;
        private LowPass subLeft, subRight;
        private Mode silencer, body, collector, plenum, runner, head, block, valve, chain;
        private Mode compressorA, compressorB, bypass, vent, breath;
        private TurboRelease turboRelease;
        private float releaseGain, valvePedal;
        private TwinScrew supercharger;
        private Pulse ignition, valveSeat;
        // A cross-plane crank can fire twice into the same bank in 90°.
        // Independent ports let the earlier blowdown ring through the next one.
        private readonly Cylinder[] cylinders = new Cylinder[10];
        private struct Cylinder
        {
            public bool FirstBank;
            public float Charge;
            public Pulse Blowdown, Front, Suction;
            public Pulse Reversion;
            public Mode Stack;
        }

        private uint seed = 0x67bac125;
        private int firing, controlClock;
        private double angle;
        private float firingGap = 1f;
        private float rpm, speed, pedal, load, fuel, rotation, effort, speedDrift, driftTarget, airFlow;
        private float spoolA, spoolB, boost, previousPedal, discharge, lift, flutter, flutterVelocity, wastegate;
        private float length, reflection, plenumHz, edge, variation;
        private float exhaustGain, intakeGain, combustionGain, chargerGain, mechanicalGain, master;
        private float tailSamples, tailStep, collectorSamples, mixFade;
        private const int ControlPeriod = 32;

        public EngineSynth(int sampleRate, Controls controls, LiveEngine live = null)
        {
            this.live = live;
            freeRoam = live != null && live.FreeRoam;
            input = controls;
            rate = 2f * sampleRate;
            dt = ControlPeriod / rate;
            gainStep = LowPass.Coefficient(12f, rate);
            dcCut = LowPass.Coefficient(28f, rate);
            subCut = LowPass.Coefficient(12f, rate);
            turbineCut = LowPass.Coefficient(3400f, rate);
            pipeCut = LowPass.Coefficient(1350f, rate);
            airCut = LowPass.Coefficient(7800f, rate);
            mufflerCut = LowPass.Coefficient(490f, rate);
            outletCut = LowPass.Coefficient(2600f, rate);
            front = new Pipe(rate, 0.004f);
            rear = new Pipe(rate, 0.004f);
            tail = new Pipe(rate, 0.025f);
            rightTail = new Pipe(rate, 0.025f);
            SetProfile(controls.Profile);
            breath.Tune(2350f, 0.85f, rate);
            bypass.Tune(5100f, 0.85f, rate);
        }

        private void SetProfile(EngineProfile profile)
        {
            engine = profile;
            bool inline = engine.Turbocharged || engine.QuadThrottles;
            front.Clear();
            rear.Clear();
            tail.Clear();
            rightTail.Clear();
            bankDC = default;
            bankRumble = default;
            muffled = outlet = default;
            exhaustThroat = default;
            exhaustThroat.Tune(engine.IsFlatSix ? 1080f : engine.IsV10 ? 1240f : engine.TwinScroll ? 940f : 790f, 1.3f, rate);
            intakeTrumpet = default;
            stackGain = camAdvance = intakeFlap = 0f;
            if (engine.IsV10) intakeTrumpet.Tune(730f, 2.1f, rate);
            exhaustValve = startFlare = 0f;
            firing %= engine.Order.Length;
            angle /= firingGap;
            firingGap = engine.GapBefore(firing);
            angle *= firingGap;
            for (int i = 0; i < cylinders.Length; i++)
            {
                cylinders[i] = default;
                // Both the divided turbo manifold and the 4-2-1 header pair
                // 1/4 and 2/3 so the pulses in each branch are 360° apart.
                cylinders[i].FirstBank = engine.Order.Length == 4 ? i == 0 || i == 3
                    : engine.IsV8 ? (i & 1) == 0 : i < engine.Order.Length / 2;
            }
            ignition = valveSeat = default;
            spoolA = spoolB = boost = discharge = lift = flutter = flutterVelocity = wastegate = 0f;
            compressorA = compressorB = vent = default;
            turbineA = turbineB = ventAir = default;
            // Initialize during construction as well as on live switches, so
            // the first HEMI selection doesn't initialize DSP types in Render.
            supercharger.Reset(rate);
            turboRelease.Reset(rate, engine.TwinScroll);
            previousPedal = valvePedal = pedal;
            length = engine.Length;
            reflection = engine.Reflection;
            plenumHz = engine.PlenumHz;
            edge = engine.Edge;
            variation = engine.Variation;
            tailSamples = 0f;
            if (engine.IsFlatSix)
            {
                block.Tune(665f, 2.1f, rate);
                head.Tune(2270f, 3.5f, rate);
                valve.Tune(4880f, 3.1f, rate);
                chain.Tune(1940f, 1.9f, rate);
                return;
            }
            block.Tune(engine.IsV10 ? 820f : inline ? 740f : 510f, 2.3f, rate);
            head.Tune(engine.IsV10 ? 2480f : inline ? 2140f : 1670f, 3.8f, rate);
            valve.Tune(engine.IsV10 ? 4650f : inline ? 4100f : 3250f, 3.3f, rate);
            chain.Tune(engine.IsV10 ? 1820f : inline ? 1550f : 1160f, 1.6f, rate);
        }

        private float Noise()
        {
            uint x = seed;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            seed = x;
            return (int)x * (1f / 2147483648f);
        }

        private static float Unit(float x) => Math.Max(0f, Math.Min(1f, x));

        private static float Smooth(float value, float target, float step)
        {
            float result = value + (target - value) * step;
            return result < 1e-12f ? 0f : result;
        }

        private static float Ramp(float x)
        {
            x = Unit(x);
            return x * x * (3f - 2f * x);
        }

        // Time-based control, independent of Update, mixer buffer size and FPS.
        private void AdvanceEngine()
        {
            // Switch geometry only at zero gain. The crank, driver controls
            // and roller keep their state, including when comparing at fixed RPM.
            EngineProfile requested = input.Profile;
            if (requested != engine)
            {
                profileFade = rpm == 0f ? 0f : Math.Max(0f, profileFade - dt / 0.035f);
                if (profileFade == 0f) SetProfile(requested);
            }
            else profileFade = Math.Min(1f, profileFade + dt / 0.055f);
            profileGain = Ramp(profileFade);

            bool running = input.Running;
            BenchMode mode = running ? input.Mode : BenchMode.Neutral;
            load = Smooth(load, input.Load, dt / (freeRoam ? .032f : .070f));
            bool hold = mode == BenchMode.RpmHold;
            if (live == null) AdvanceBench(running, mode, hold);
            else
            {
                // Interpolate between vehicle samples without running the roller,
                // its shift scheduler, idle drift or a second crank simulation.
                if (freeRoam)
                {
                    // Only the audio crank varies between firings. Keep the
                    // mean pitch coupled to the wheels through shifts and lift.
                    speedDrift += (driftTarget - speedDrift) * (dt / .045f);
                    float flutterRpm = speedDrift * (.32f - .23f * speed) * (1 - .65f * load);
                    float target = live.Rpm + Math.Max(-8f, Math.Min(8f, flutterRpm));
                    rpm = Smooth(rpm, Math.Min(engine.Redline, target), dt / .014f);
                    pedal = Smooth(pedal, input.Throttle, dt / .012f);
                }
                else if (live.UseBenchTurbos)
                {
                    // Follow the roller's crank response through the shift.
                    rpm += dt * Math.Max(-19000f, Math.Min(14000f, (live.Rpm - rpm) * 34f));
                    pedal = Smooth(pedal, input.Throttle, dt / .022f);
                }
                else
                {
                    rpm = Smooth(rpm, live.Rpm, dt / .012f);
                    pedal = Smooth(pedal, input.Throttle, dt / .016f);
                }
            }
            AdvanceCombustion(running, hold);
        }

        private void AdvanceBench(bool running, BenchMode mode, bool hold)
        {
            gearbox.Advance(engine, dt, mode, input.TakeShift(), running ? input.Throttle : 0f, input.Brake,
                rpm, load, boost);
            pedal = Smooth(pedal, gearbox.Throttle, dt / 0.022f);
            speedDrift += (driftTarget - speedDrift) * (dt / 0.085f);
            float target = hold ? input.ManualRpm : engine.Idle + (engine.Redline - engine.Idle) * pedal + speedDrift;
            float rise = engine.Turbocharged ? 4200f + 2350f * boost : 3650f;
            if (engine.Supercharged) rise += 1750f * boost;
            rise *= 1f - 0.53f * load;
            float fall = 1250f + 0.39f * rpm;
            if (engine.IsFlatSix)
            {
                rise = 8650f * (1f - 0.45f * load);
                fall = 2000f + 0.61f * rpm;
            }
            else if (engine.QuadThrottles)
            {
                rise = 6900f * (1f - 0.43f * load);
                fall = 1600f + 0.52f * rpm;
            }
            else if (engine.IsV10)
            {
                rise = 7500f * (1f - 0.46f * load);
                fall = 1850f + 0.54f * rpm;
            }
            float delta = (target - rpm) * (hold ? 5.8f : 3.9f);
            if (mode == BenchMode.WhineTest)
            {
                // A loaded dyno sweep with a repeatable rolling floor. The
                // pedal still controls actual boost; no scripted sound events.
                const float floorRpm = 4050f;
                float pullTarget = floorRpm + (engine.Redline - 200f - floorRpm) * pedal;
                // Recover the baseline between successive short pedal taps.
                delta = (pullTarget - rpm) * (pullTarget < rpm ? 13f : 4.8f);
                rise = rpm < 4000f ? 4600f : 2600f - 800f * load;
                fall = 3600f;
            }
            if (gearbox.Gear != 0)
            {
                float idle = speedDrift * (1f - Ramp((gearbox.TargetRpm - engine.Idle) / 350f));
                delta = (gearbox.TargetRpm + idle - rpm) * 34f;
                rise = rpm < 800f ? rise : 14000f;
                fall = 19000f;
            }
            if (engine.Supercharged)
            {
                // A brief fast idle on ignition only. No launch torque or
                // added revs when selecting the profile on a running bench.
                if (running && rpm < 250f) startFlare = 1f;
                else startFlare = Smooth(startFlare, 0f, dt / 0.31f);
                if (running && !hold && mode != BenchMode.WhineTest)
                {
                    float flare = 870f * startFlare * (1f - Ramp(pedal * 3f)) * (1f - Ramp(gearbox.SpeedKmh / 4f));
                    delta += (gearbox.Gear == 0 ? 3.9f : 34f) * flare;
                }
            }
            if (!running)
                rpm = Math.Max(0f, rpm - dt * (1650f + rpm * 0.62f));
            else
                rpm = Math.Min(engine.Redline, rpm + dt * Math.Max(-fall, Math.Min(rise, delta)));
        }

        private void AdvanceCombustion(bool running, bool hold)
        {
            speed = rpm / engine.Redline;
            rotation = Ramp(rpm / 460f);
            float overrun = !hold ? Ramp((rpm - 1450f) / 950f) * (1f - Ramp(pedal * 12f)) : 0f;
            float firingStrength = running ? Ramp((rpm - 230f) / 400f) * (1f - 0.68f * overrun) : 0f;
            if (live != null && live.Cut) firingStrength = 0f;
            fuel = Smooth(fuel, firingStrength, dt / 0.045f);
            // A fixed-speed dyno needs some sustaining torque even with the
            // test pedal released. Ease that charge in/out on a mode change.
            float sustain = hold ? 0.34f * speed * load : 0f;
            float demand = pedal * (0.33f + 0.67f * load) + (1f - pedal) * sustain;
            effort = Smooth(effort, demand, dt / 0.015f);
            if (engine.Turbocharged) AdvanceTurbos(running);
            else if (engine.IsFlatSix)
            {
                // The bypass opens earlier under load. The intake resonance
                // flap follows RPM, so a shift cut doesn't close both at once.
                float opening = Ramp((rpm - 3400f) / 3200f + 0.75f * effort);
                exhaustValve = Smooth(exhaustValve, opening, dt / (opening > exhaustValve ? 0.065f : 0.19f));
                intakeFlap = Smooth(intakeFlap, Ramp((rpm - 4900f) / 1450f), dt / 0.065f);
            }
            else if (engine.QuadThrottles)
            {
                // Advance the intake cam under midrange load, then return
                // to later valve closing as the engine approaches peak power.
                float advance = Ramp((rpm - 1800f) / 1100f) * (1f - Ramp((rpm - 6000f) / 900f));
                camAdvance = Smooth(camAdvance, advance * Ramp(pedal * 2f), dt / 0.055f);
            }
            else if (engine.IsV10)
            {
                float opening = Ramp((speed - 0.30f) * 1.8f + 0.68f * effort - 0.18f);
                exhaustValve = Smooth(exhaustValve, opening, dt / (opening > exhaustValve ? 0.075f : 0.21f));
            }
            else if (engine.Supercharged)
            {
                boost = supercharger.Advance(rpm, pedal, effort, dt, rate);
                // The Hellcat's dual active exhaust progressively bypasses the
                // mufflers under load. Keep the valves open across short cuts.
                float opening = Ramp(1.2f * effort + 0.42f * speed + startFlare - 0.19f);
                exhaustValve = Smooth(exhaustValve, opening, dt / (opening > exhaustValve ? 0.065f : 0.24f));
            }
            // One displacement every two revolutions, scaled by intake capacity.
            airFlow = engine.Litres * rpm / 120f * (1f + boost)
                / (engine.IsFlatSix ? 300f : engine.IsV10 ? 360f : engine.IsV8 ? 280f : 170f);
            TunePipes();
            mixFade += (rotation - mixFade) * dt / 0.060f;
        }

        private void AdvanceTurbos(bool running)
        {
            // The test bench can supply the valve separately. Free Roam
            // supplies actual shaft speed and pressure from the drivetrain.
            bool benchTurbos = live != null && live.UseBenchTurbos;
            valvePedal = benchTurbos ? Smooth(valvePedal, live.TurboThrottle, dt / .022f) : pedal;
            float shaft, targetBoost;
            if (engine.TwinScroll)
            {
                // One low-inertia rotor fed by both scrolls. The wastegate
                // diverts hot gas around the wheel as pressure builds.
                // The live drivetrain already models rotor inertia; interpolate
                // its shaft speed rather than spooling a second turbo here.
                float drive = live != null ? live.Shaft : Ramp((rpm - 1050f) / 2350f) * effort;
                spoolA = Smooth(spoolA, drive, dt / (live != null ? .018f : drive > spoolA ? .19f : .39f));
                shaft = spoolA;
                float limit = 1f - 0.12f * Ramp((rpm - 5650f) / 1850f);
                targetBoost = shaft * limit * pedal;
                wastegate = Smooth(wastegate, Ramp((boost - 0.51f) / 0.36f) * pedal, dt / 0.045f);
                compressorA.Tune(720f + 2650f * shaft, 46f, rate);
            }
            else
            {
                bool external = live != null && !benchTurbos;
                float drive = external ? live.Shaft : Ramp((rpm - 1200f) / 3000f) * effort;
                spoolA = Smooth(spoolA, drive, dt / (freeRoam ? .018f : drive > spoolA ? 0.29f : 0.52f));
                spoolB = Smooth(spoolB, drive, dt / (freeRoam ? .024f : drive > spoolB ? 0.33f : 0.57f));
                shaft = external ? live.Shaft : 0.5f * (spoolA + spoolB);
                targetBoost = 0.86f * shaft * (0.45f + 0.55f * valvePedal) * valvePedal;
                compressorA.Tune(940f + 2120f * spoolA, 58f, rate);
                compressorB.Tune(987f + 2150f * spoolB, 52f, rate);
            }

            // A rapid pressure differential across the closing butterflies
            // vents stored charge. Rotor speed decays more slowly than boost.
            previousPedal = Smooth(previousPedal, valvePedal, dt / 0.105f);
            float drop = previousPedal - valvePedal;
            turboRelease.Advance(valvePedal, drop, boost, shaft, live?.Shifting ?? gearbox.Shifting, running, dt, rate);
            float opening = Ramp((drop - 0.055f) * 4f);
            lift = Smooth(lift, opening, dt / (opening > lift ? 0.009f : 0.085f));
            float jet = boost * lift * Ramp((boost - 0.025f) / 0.12f);
            discharge = Smooth(discharge, jet, dt / (jet > discharge ? 0.008f : 0.115f));
            boost = live != null && !benchTurbos ? Smooth(boost, live.Boost, dt / .018f)
                : Smooth(boost, targetBoost, dt / (0.105f - 0.055f * lift));
            // Damped valve diaphragm response, driven only by a release.
            float omega = 92f + 105f * shaft;
            flutterVelocity += dt * omega * ((lift - flutter) - 0.21f * flutterVelocity);
            flutter += dt * omega * flutterVelocity;
            if (Math.Abs(flutter) + Math.Abs(flutterVelocity) < 1e-12f) flutter = flutterVelocity = 0f;
            vent.Tune(1020f + 2800f * discharge, 1.65f, rate);
        }

        private void TunePipes()
        {
            float follow = dt / 0.105f;
            length += (engine.Length - length) * follow;
            reflection = Smooth(reflection, engine.Reflection, follow);
            plenumHz += (engine.PlenumHz - plenumHz) * follow;
            edge = Smooth(edge, engine.Edge, follow);
            variation = Smooth(variation, engine.Variation, follow);
            separation = Smooth(separation, engine.Separation, follow);
            float soundSpeed = 421f + 36f * speed + 38f * effort;
            float fundamental = soundSpeed / (2f * length);
            if (tailSamples == 0f) tailSamples = rate / fundamental;
            tailStep = (rate / fundamental - tailSamples) / ControlPeriod;
            float collectorLength = engine.IsV10 ? 0.81f : engine.Supercharged ? 1.26f : engine.IsV8 ? 1.58f : 0.98f;
            if (engine.QuadThrottles) collectorLength = 1.23f;
            if (engine.IsFlatSix) collectorLength = 0.72f;
            collectorSamples = rate * collectorLength / (soundSpeed + 98f);
            silencer.Tune(1.22f * fundamental, 1.75f, rate);
            body.Tune(2.27f * fundamental, 2f, rate);
            if (engine.IsFlatSix)
            {
                bankRumble.Tune(1.12f * fundamental, 1.25f, rate);
                collector.Tune(560f + 120f * effort, 1.8f, rate);
                plenum.Tune(plenumHz * (0.84f + 0.36f * intakeFlap), 2.1f, rate);
                runner.Tune(plenumHz * (1.72f + 0.73f * intakeFlap), 2.7f, rate);
                intakeTrumpet.Tune(3.65f * plenumHz, 2.1f, rate);
                return;
            }
            collector.Tune((engine.IsV10 ? 635f : engine.IsV8 ? 338f : 477f) + 94f * effort, 1.65f, rate);
            if (engine.IsV8) bankRumble.Tune((engine.Supercharged ? 1.17f : 1.45f) * fundamental, 1.35f, rate);
            plenum.Tune(plenumHz, 2.3f, rate);
            float runnerRatio = engine.IsV10 ? 2.1f + 0.92f * Ramp((speed - 0.48f) * 4f) : 2.45f;
            runner.Tune(runnerRatio * plenumHz, 2.9f, rate);
            if (engine.QuadThrottles)
            {
                // Separate runner resonances and a shared third mode at
                // the bellmouths. The resonance slider tunes all four.
                for (int i = 0; i < 4; i++)
                    cylinders[i].Stack.Tune(plenumHz * (0.985f + 0.01f * i), 3.2f, rate);
                intakeTrumpet.Tune(3f * plenumHz, 2.2f, rate);
            }
        }

        // Keep each cylinder's burn energy until its exhaust valve opens.
        private void Fire(float overshoot)
        {
            int[] order = engine.Order;
            int count = order.Length;
            int cylinder = order[firing];
            // With a 180° firing gap the four's exhaust opens before the next
            // ignition. Schedule it now rather than starting a burst 50° late.
            bool sameFiring = count == 4;
            int exhaustCylinder = sameFiring ? cylinder : order[(firing + count - 1) % count];
            // Four V10 gaps are always 288°: peak induction begins about
            // 72° into the intake stroke regardless of the bank firing next.
            int intakeCylinder = order[(firing + (engine.IsV10 ? 4 : count / 2)) % count];
            firing = (firing + 1) % count;
            float wobble = variation * (1.1f - 0.74f * speed);
            if (firing == 0 || speed < 0.18f) driftTarget = Noise() * (95f + 180f * speed) * variation;
            float burn = engine.Balance[cylinder] * (1f + 0.24f * wobble * Noise());
            float pressure = fuel * burn * (0.33f + 0.62f * effort + 0.30f * boost);
            if (engine.Supercharged) pressure *= 1f + 0.76f * startFlare * (1f - pedal);
            cylinders[cylinder].Charge = pressure;
            float interval = rate * engine.SecondsPerFiringAtOneRpm / Math.Max(300f, rpm);
            float jitter = interval * (0.009f + 0.007f * wobble * Noise()) - overshoot;
            float burnTime = 0.00215f - 0.00103f * speed - 0.00028f * effort;
            if (engine.IsV10) burnTime *= 0.80f;
            if (engine.IsFlatSix) burnTime *= 0.88f;
            ignition.Fire(jitter, rate * burnTime, pressure);
            valveSeat.Fire(interval * 0.37f - overshoot, rate * 0.00051f,
                rotation * (0.83f + 0.17f * Noise()));

            ref Cylinder outlet = ref cylinders[exhaustCylinder];
            float exhaust = outlet.Charge + 0.065f * rotation;
            // Exhaust opens ~130° after ignition. Subtract the actual gap
            // just crossed so the V10 blowdowns preserve their uneven spacing.
            float crossover = !outlet.FirstBank && (engine.IsV8 || engine.TwinTurbo) ? 0.17f : 0f;
            float travel = rate * (engine.Primaries[exhaustCylinder] + crossover) / (510f + 68f * effort);
            float elapsed = sameFiring ? 0f : firingGap;
            float arrival = interval * (130f * count / 720f - elapsed) + travel + jitter;
            firingGap = engine.GapBefore(firing);
            float bite = edge * (0.26f + 0.54f * effort + 0.20f * speed);
            float width = rate * (0.0061f - 0.00295f * speed) * (1f + 0.065f * wobble * Noise());
            if (engine.IsV8)
            {
                width *= engine.Supercharged ? 1.27f - 0.28f * exhaustValve : 1.23f;
                exhaust *= 1.13f;
            }
            else if (engine.IsV10)
            {
                width *= 0.87f - 0.19f * speed;
                bite *= 0.78f + 0.54f * exhaustValve;
            }
            else if (engine.IsFlatSix)
            {
                width *= 1.02f - 0.25f * speed;
                bite *= 0.74f + 0.51f * exhaustValve;
            }
            else if (engine.QuadThrottles)
            {
                width *= 0.93f - 0.12f * speed;
                bite *= 0.85f + 0.40f * speed;
            }
            outlet.Blowdown.Fire(arrival, width, exhaust * (1f - 0.42f * bite));
            outlet.Front.Fire(arrival, width * 0.28f, exhaust * (0.16f + 1.05f * bite));
            ref Cylinder inlet = ref cylinders[intakeCylinder];
            float suction = rotation * (0.21f + 0.79f * pedal) * engine.Balance[intakeCylinder];
            if (engine.IsFlatSix)
            {
                // Six butterflies. The pressure return at valve closing
                // follows crank angle plus the round trip up a short runner.
                float opening = jitter + interval * 0.045f;
                inlet.Suction.Fire(opening, interval * 1.56f, suction * (1f + 0.08f * wobble * Noise()));
                // Late closing (~30° past bottom dead centre) keeps the
                // return distinct from the next pair of exhaust fronts.
                inlet.Reversion.Fire(opening + interval * 1.75f + rate * 0.00124f,
                    interval * 0.42f, -0.68f * suction);
            }
            else if (engine.QuadThrottles)
            {
                // The pressure wave reflects back up each short runner when
                // its intake valves close. Keep it tied to that cylinder.
                float opening = jitter + interval * (0.12f - 0.10f * camAdvance);
                inlet.Suction.Fire(opening, interval * 1.12f, suction * (1f + 0.085f * wobble * Noise()));
                inlet.Reversion.Fire(opening + interval * 1.09f, interval * 0.36f, -0.62f * suction);
            }
            else inlet.Suction.Fire(jitter, interval * 1.42f, suction * (1f + 0.085f * wobble * Noise()));
        }

        private static float Protect(float x, float knee, float headroom)
        {
            // Linear throughout the normal mix range, smooth knee on peaks.
            float excess = Math.Abs(x) - knee;
            if (excess <= 0f) return x;
            float shaped = knee + excess / (1f + excess / headroom);
            return x < 0f ? -shaped : shaped;
        }

        private void Tick(out float l, out float r)
        {
            if (controlClock == 0) AdvanceEngine();
            controlClock = (controlClock + 1) % ControlPeriod;
            double step = rpm / ((double)engine.SecondsPerFiringAtOneRpm * rate);
            angle += step;
            if (angle >= firingGap)
            {
                angle -= firingGap;
                Fire((float)(angle / step));
            }

            float gas = Noise(), wind = Noise(), metal = Noise();
            float p = 0f, q = 0f, suction = 0f, stacks = 0f, returning = 0f;
            bool itb = engine.QuadThrottles, boxer = engine.IsFlatSix;
            for (int i = 0; i < engine.Order.Length; i++)
            {
                ref Cylinder port = ref cylinders[i];
                float pulse = port.Blowdown.Tick() + port.Front.Tick();
                if (port.FirstBank) p += pulse;
                else q += pulse;
                float draw = port.Suction.Tick();
                suction += draw;
                if (itb)
                {
                    float reflectionWave = port.Reversion.Tick();
                    stacks += port.Stack.Tick(draw + reflectionWave);
                    returning += reflectionWave;
                }
                else if (boxer) returning += port.Reversion.Tick();
            }
            float manifoldA = front.Tick(p, collectorSamples, 0.33f, turbineCut);
            float manifoldB = rear.Tick(q, collectorSamples * (boxer ? 1.018f : 1.095f), 0.36f, turbineCut);
            float flow = (0.07f + 0.15f * speed + 0.12f * effort) * (p + q);
            float turbulenceWave = turbulence.Tick(flow * gas + rotation * speed * (0.018f + effort * 0.047f) * wind, turbineCut);
            tailSamples += tailStep;
            float pipe, bankSide = 0f;
            if (itb)
            {
                // The 4-2-1 header feeds both secondaries into one tailpipe.
                float merge = manifoldA + manifoldB;
                float rasp = exhaustThroat.Tick(merge + turbulenceWave);
                pipe = tail.Tick(merge + (0.14f + 0.48f * effort) * rasp + turbulenceWave,
                    tailSamples, reflection, pipeCut);
            }
            else if (engine.TwinScroll)
            {
                float merge = manifoldA + manifoldB;
                float wheel = turbineA.Tick(merge, turbineCut);
                float rasp = exhaustThroat.Tick(merge + turbulenceWave);
                pipe = tail.Tick(wheel + (0.10f + 0.42f * wastegate) * rasp + turbulenceWave,
                    tailSamples, reflection, pipeCut);
            }
            else if (engine.TwinTurbo)
            {
                float merge = turbineA.Tick(manifoldA, turbineCut) + 0.88f * turbineB.Tick(manifoldB, turbineCut);
                pipe = tail.Tick(merge + turbulenceWave, tailSamples, reflection, pipeCut);
            }
            else if (boxer)
            {
                // Alternating banks: each collector sees 240° spacing. The
                // shared rear box couples the two paths, but its offset outlet
                // retains some 1.5-order sound even in a mono downmix.
                float a = tail.Tick(manifoldA, tailSamples, reflection, pipeCut);
                float b = rightTail.Tick(manifoldB, tailSamples * 1.035f, reflection, pipeCut);
                float difference = a - b;
                difference -= bankDC.Tick(difference, dcCut);
                float growl = bankRumble.Tick(difference);
                pipe = 0.74f * (a + b) + (0.36f - 0.24f * exhaustValve) * growl + 0.75f * turbulenceWave;
                bankSide = separation * (0.37f * difference + 0.32f * growl);
            }
            else if (engine.IsV10)
            {
                // Five equal-spaced pulses per bank per cycle. Preserve their
                // 2.5-order growl to the sides and 5th-order howl in the sum.
                float a = tail.Tick(manifoldA, tailSamples, reflection, pipeCut);
                float b = rightTail.Tick(manifoldB, tailSamples * 1.025f, reflection, pipeCut);
                float difference = a - b;
                bankSide = separation * 0.48f * (difference - bankDC.Tick(difference, dcCut));
                pipe = 0.72f * (a + b) + 0.75f * turbulenceWave;
            }
            else
            {
                // Odd/even headers have 90/180/270° gaps. A small crossover
                // couples two unequal tailpipes without erasing their cadence.
                float a = tail.Tick(0.88f * manifoldA + 0.12f * manifoldB, tailSamples, reflection, pipeCut);
                float b = rightTail.Tick(0.88f * manifoldB + 0.12f * manifoldA, tailSamples * 1.065f, reflection, pipeCut);
                float difference = a - b;
                difference -= bankDC.Tick(difference, dcCut);
                float rumble = bankRumble.Tick(difference);
                float bankWeight = engine.Supercharged ? 0.67f - 0.21f * exhaustValve : 0.34f;
                pipe = (0.68f * a + 0.78f * b + bankWeight * rumble) * (1f + 0.32f * speed * effort) + turbulenceWave;
                bankSide = separation * (0.44f * difference + 0.42f * rumble);
            }
            float wave = pipe - exhaustDC.Tick(pipe, dcCut);
            // Break up the repeated exhaust pulse with flow noise from the
            // same manifold. Keep the quieter closed-throttle coast distinct.
            if (freeRoam) wave += turbulenceWave * (.25f + .64f * effort);
            float note = 0.71f * wave + 0.76f * silencer.Tick(wave) + 0.49f * body.Tick(wave)
                + (0.19f + 0.34f * effort) * collector.Tick(wave);
            if (itb)
            {
                // Let the small silencer roll off the low firing order under
                // load, leaving the header harmonics and induction audible.
                note -= muffled.Tick(note, mufflerCut) * (0.47f * speed * pedal);
            }
            else if (engine.TwinScroll)
            {
                // At high flow the broad downpipe resonance can mask the
                // sharper wastegate pulses. Dampen the low end progressively.
                note -= muffled.Tick(note, mufflerCut) * (0.38f * speed * wastegate);
            }
            else if (boxer)
            {
                float quiet = muffled.Tick(note, mufflerCut);
                float bypass = exhaustThroat.Tick(manifoldA + manifoldB + turbulenceWave);
                note = quiet * (1f - 0.38f * exhaustValve) + (note - quiet) * (0.38f + 0.54f * exhaustValve)
                    + bypass * (0.09f + exhaustValve * (0.24f + 0.47f * effort));
            }
            else if (engine.IsV10)
            {
                // The flaps expose the sharp collector fronts at high load.
                // Both paths ring continuously through a throttle transition.
                float quiet = muffled.Tick(note, mufflerCut);
                float howl = exhaustThroat.Tick(manifoldA + manifoldB + turbulenceWave);
                note = quiet * (1f - 0.44f * exhaustValve) + (note - quiet) * (0.36f + 0.64f * exhaustValve)
                    + howl * (0.12f + 0.57f * exhaustValve);
            }
            else if (engine.Supercharged)
            {
                float quiet = muffled.Tick(note, mufflerCut);
                float direct = outlet.Tick(note, outletCut);
                // With the valve open, the sharp leading edges also reach
                // the outlet through the straight path, bypassing the can.
                float bark = exhaustThroat.Tick(manifoldA + 0.88f * manifoldB + turbulenceWave);
                note = quiet + (direct - quiet) * (0.26f + 0.81f * exhaustValve)
                    + bark * (0.11f + 0.82f * exhaustValve);
            }

            float drawWave = boxer ? suction + returning : suction;
            float vacuum = drawWave - intakeDC.Tick(drawWave, dcCut);
            float rush = air.Tick(wind, airCut) * (0.28f * suction + 0.24f * speed * pedal);
            float induction = (0.29f * vacuum + plenum.Tick(vacuum) + 0.64f * runner.Tick(vacuum)
                + 0.52f * rush + 0.48f * breath.Tick(rush)) * (0.44f + 0.52f * airFlow);
            if (boxer)
            {
                float bark = intakeTrumpet.Tick(returning + 0.20f * rush);
                induction += bark * pedal * (0.60f + 1.85f * effort + 0.95f * intakeFlap);
            }
            else if (engine.IsV10)
            {
                // The open stacks emphasize the combined induction pulses as
                // the fifth order approaches the short-runner resonance.
                float trumpet = intakeTrumpet.Tick(vacuum + 0.14f * rush);
                induction += trumpet * (0.35f + 2.7f * speed * speed * effort);
            }

            float burn = ignition.Tick();
            float impact = burn * (1f + (0.2f + 0.35f * effort) * metal);
            impact -= blockDC.Tick(impact, dcCut);
            float casing = 0.37f * impact + block.Tick(impact) + 0.69f * head.Tick(impact);
            float tap = valveSeat.Tick();
            float gear = valve.Tick(tap * (1f + metal)) + chain.Tick(tap + metal * (0.047f + speed * 0.14f));

            // Turbulence excites a narrow tracking mode per compressor.
            float boostSound = 0f, boostSide = 0f;
            chargerGain = Smooth(chargerGain, engine.Charger, gainStep);
            if (engine.Turbocharged)
            {
                float whistleA = compressorA.Tick(gas) * spoolA;
                float hiss = ventAir.Tick(Noise(), airCut);
                float dump = discharge * (1.15f + 0.55f * (flutter - lift));
                float turbo = bypass.Tick(hiss) * (0.16f * boost + dump) + vent.Tick(hiss) * dump * 1.8f;
                if (engine.TwinScroll)
                    boostSound = chargerGain * (0.61f * turbo + 1.42f * whistleA);
                else
                {
                    float whistleB = compressorB.Tick(wind) * spoolB;
                    boostSound = chargerGain * (0.68f * turbo + 0.56f * (whistleA + whistleB));
                    boostSide = 0.08f * chargerGain * (whistleA - whistleB);
                }
                releaseGain = Smooth(releaseGain, engine.ReleaseFx ? 1f : 0f, gainStep);
                if (freeRoam)
                {
                    // Keep the valve release distinct from the steady whistle.
                    boostSound *= .63f;
                    boostSide *= .63f;
                }
                boostSound += chargerGain * releaseGain * turboRelease.Tick(wind, hiss);
            }
            else if (engine.Supercharged)
                boostSound = chargerGain * supercharger.Tick(suction, Noise());

            exhaustGain = Smooth(exhaustGain, engine.Exhaust, gainStep);
            intakeGain = Smooth(intakeGain, engine.Intake, gainStep);
            combustionGain = Smooth(combustionGain, engine.Combustion, gainStep);
            mechanicalGain = Smooth(mechanicalGain, engine.Mechanical, gainStep);
            master = Smooth(master, input.Master, gainStep);
            float exhaust = note * exhaustGain * 0.66f;
            float intake = induction * intakeGain * 0.40f;
            if (freeRoam)
            {
                exhaust *= 1.12f;
                intake *= .56f + .36f * effort;
                if (engine.Supercharged) boostSound *= .69f;
            }
            if (itb)
            {
                stackGain = Smooth(stackGain, engine.Stacks, gainStep);
                // The short return from the valve excites the mouth directly,
                // without first being attenuated by the lower runner mode.
                float bark = intakeTrumpet.Tick(returning + 0.24f * rush);
                float opening = pedal * (0.34f + 0.40f * speed + 0.26f * effort);
                intake += stackGain * opening * (1.18f * stacks + 1.15f * bark);
            }
            float mech = gear * mechanicalGain * 0.14f;
            float center = exhaust + intake + casing * combustionGain * 0.26f + mech;
            float side = 0.15f * (intake - mech) + boostSide + bankSide * exhaustGain * 0.66f;
            float trim = 1.12f - 0.24f * effort;
            // Leave space for the blower under load. Keep its envelope out
            // of the exhaust compensation so it doesn't swell on lift.
            if (engine.Supercharged) trim *= 1f - 0.30f * boost;
            float gain = master * mixFade * profileGain;
            center = center * trim + boostSound * (engine.Supercharged ? 0.94f : trim);
            side *= trim;
            float x = Protect((center + side) * gain, 0.65f, 0.26f);
            float y = Protect((center - side) * gain, 0.65f, 0.26f);
            l = x - subLeft.Tick(x, subCut);
            r = y - subRight.Tick(y, subCut);
        }

        public void Render(float[] data, int channels)
        {
            if (!input.Running && rpm == 0f && mixFade < 0.00001f)
            {
                Array.Clear(data, 0, data.Length);
                return;
            }
            var road = live?.Road;
            for (int i = 0; i < data.Length; i += channels)
            {
                Tick(out float l0, out float r0);
                Tick(out float l1, out float r1);
                // Mix the road at device rate, inside the final peak guard.
                float l = left.PushPair(l0, l1);
                float r = right.PushPair(r0, r1);
                if (road != null) road.Add(ref l, ref r, master);
                l = Protect(l, 0.91f, 0.065f);
                r = Protect(r, 0.91f, 0.065f);
                data[i] = channels == 1 ? (l + r) * 0.5f : l;
                if (channels > 1) data[i + 1] = r;
                for (int ch = 2; ch < channels; ch++) data[i + ch] = 0f;
            }
            CurrentRpm = rpm;
            BoostBar = boost;
            TurboReleaseLevel = turboRelease.Flow * releaseGain * chargerGain;
            Pedal = pedal;
            Gear = gearbox.Gear;
            SpeedKmh = gearbox.SpeedKmh;
            Shifting = gearbox.Shifting;
            ShiftBlocked = gearbox.Blocked;
        }
    }
}
