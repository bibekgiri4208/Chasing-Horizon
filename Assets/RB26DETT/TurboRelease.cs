using System;

namespace RB26DETT
{
    // Additional lift-off pressure waves. The continuous compressor
    // whistle and original bypass hiss are mixed independently in EngineSynth.
    internal struct TurboRelease
    {
        private bool armed, shiftCut;
        private float strength, age, pressure, rotor, surgePhase, pitchStep;
        private float flow, airFlow, noiseScale, coastTime;
        public float Flow => flow;
        private double phase;
        private Pulse packet;
        private Mode throat, lip, rush;

        public void Reset(float rate, bool twinScroll)
        {
            this = default;
            coastTime = twinScroll ? 0.36f : 0.56f;
            noiseScale = (float)Math.Sqrt(rate / 96000f);
            lip.Tune(3850f, 3.2f, rate);
            rush.Tune(6350f, 1.4f, rate);
        }

        private static float Ease(float x)
        {
            x = Math.Max(0f, Math.Min(1f, x));
            return x * x * (3f - 2f * x);
        }

        public void Advance(float pedal, float drop, float boost, float shaft, bool shifting, bool running,
            float dt, float rate)
        {
            // Trigger once per rapid closure. A slow roll-off or a low-RPM
            // blip still gets the normal bypass sound without a surge train.
            if (pedal > 0.62f) armed = true;
            if (armed && pedal < 0.45f)
            {
                armed = false;
                float drive = Ease((boost - 0.14f) / 0.49f) * Ease((drop - 0.20f) / 0.28f);
                if (running && drive > 0f)
                {
                    strength = drive;
                    shiftCut = false;
                    pressure = 0.76f + 0.4f * boost;
                    rotor = 0.62f + 0.5f * shaft;
                    age = surgePhase = 0f;
                }
            }
            if (strength == 0f) return;
            // Include a manual shift made just after the driver lifts.
            if (shifting && age < 0.11f) shiftCut = true;

            // Two time scales: the valve unloads quickly, then the spinning
            // compressors sustain a lower note while the throttle stays shut.
            age += dt;
            pressure -= pressure * dt / 0.074f;
            rotor -= rotor * dt / coastTime;
            float reopen = running ? Ease((pedal - 0.08f) / 0.42f) : 1f;
            strength -= strength * reopen * dt / 0.018f;
            float end = shiftCut ? 1f - Ease((age - 0.115f) / 0.080f)
                                 : Ease((rotor - 0.065f) / 0.14f);
            if (end <= 0f || strength < 0.0001f)
            {
                strength = flow = airFlow = 0f;
                return;
            }

            // Shift cuts have only the short falling "oof". On a sustained
            // lift, the bypass opens first, then flow reversals break up the
            // note. The air at the inlet lip leads each rounded pressure peak.
            float surge = shiftCut ? 0f : Ease((age - 0.16f) / 0.20f);
            surgePhase += dt * (15f - 9f * rotor);
            if (surgePhase >= 1f) surgePhase -= 1f;
            float jet = Ease(surgePhase / 0.15f) * (1f - Ease((surgePhase - 0.15f) / 0.52f));
            float body = Ease(surgePhase / 0.38f) * (1f - Ease((surgePhase - 0.38f) / 0.55f));
            float level = strength * end * Ease(age / 0.014f);
            flow = level * (0.56f + 0.44f * rotor) * (1f + surge * (body - 0.81f));
            airFlow = level * surge * (0.14f + 0.86f * jet) * noiseScale;
            float hz = 185f + 245f * rotor + 285f * pressure + surge * (90f * jet - 46f * body);
            pitchStep = hz / rate;
            throat.Tune(hz, 3.3f, rate);
        }

        public float Tick(float wind, float hiss)
        {
            // Excite the inlet with finite pressure packets, not a gated
            // whistle. Keep phase and filter energy across successive lifts.
            phase += pitchStep;
            if (phase >= 1.0)
            {
                phase -= 1.0;
                float period = 1f / pitchStep;
                packet.Fire(-(float)phase * period, 0.92f * period, flow * (1f + 0.12f * wind));
            }
            float note = throat.Tick(packet.Tick() + 0.54f * flow * wind * noiseScale);
            float air = lip.Tick(airFlow * hiss) + 0.52f * rush.Tick(airFlow * wind);
            return 0.93f * note + 0.43f * air;
        }
    }
}
