using System;

namespace RB26DETT
{
    // Belt-driven positive-displacement blower. The bypass changes the pressure
    // across the rotors, but the rotors keep turning even on a closed throttle.
    internal struct TwinScrew
    {
        private const float DriveRatio = 2.36f;
        // The pulley drives the slow, five-lobe rotor. The mating three-lobe
        // rotor turns 5/3 as fast, so both share the same pocket frequency.
        private const int PocketsPerTurn = 5;
        private double phase, increment;
        private int pocket;
        private float amplitude, boost, shaftRpm, whineDrive;
        private Pulse compression, expansion;
        private Mode port, mesh, housing, leakage;

        public void Reset(float rate)
        {
            this = default;
            housing.Tune(2050f, 1.9f, rate);
            leakage.Tune(3700f, 1.1f, rate);
        }

        public float Advance(float rpm, float pedal, float effort, float dt, float rate)
        {
            // One-way pulley: take up immediately on acceleration but let the
            // screws coast briefly through a fast drop in crank speed.
            shaftRpm = Math.Max(rpm * DriveRatio, shaftRpm * (1f - dt / 0.34f));
            if (shaftRpm < 1f) shaftRpm = 0f;
            float pocketHz = shaftRpm * (PocketsPerTurn / 60f);
            increment = pocketHz / rate;
            port.Tune(Math.Max(60f, pocketHz), 8.5f, rate);
            mesh.Tune(Math.Max(120f, 2f * pocketHz), 5f, rate);

            // Approximate 11.6 psi at full load. Opening the bypass on lift
            // equalizes pressure faster than the manifold fills on tip-in.
            float sealedFraction = Math.Min(1f, Math.Max(0f, (pedal - 0.15f) / 0.85f));
            float fill = Math.Min(1f, Math.Max(0f, (rpm - 650f) / 1550f));
            float target = 0.80f * sealedFraction * fill * (0.42f + 0.58f * effort);
            boost += (target - boost) * dt / (target > boost ? 0.047f : 0.023f);
            if (boost < 1e-10f) boost = 0f;
            // Bypass flow and housing vibration outlast manifold pressure.
            // A second tip-in picks up the existing envelope and rotor phase.
            float excitation = 0.24f * effort * sealedFraction + 0.91f * boost;
            whineDrive += (excitation - whineDrive) * dt / (excitation > whineDrive ? 0.024f : 0.086f);
            if (whineDrive < 1e-10f) whineDrive = 0f;
            float rotorSpeed = shaftRpm / (6200f * DriveRatio);
            amplitude = (0.008f + whineDrive) * (0.22f + 0.78f * rotorSpeed);
            return boost;
        }

        public float Tick(float suction, float noise)
        {
            phase += increment;
            if (phase >= 1.0)
            {
                phase -= 1.0;
                float period = (float)(1.0 / increment);
                float onset = -(float)phase * period;
                // Each trapped pocket opens into the outlet, then unloads.
                // Plenum suction and leakage vary the strength of each packet.
                // Small clearance variations repeat at both rotor speeds.
                pocket = (pocket + 1) % 15;
                float clearance = (pocket % 5 - 2) * 0.009f + (pocket % 3 - 1) * 0.014f;
                float pressure = 0.97f + clearance + 0.07f * suction + 0.022f * noise;
                compression.Fire(onset, period * 0.45f, pressure);
                expansion.Fire(onset + period * (0.22f + 0.05f * whineDrive), period * 0.59f, -0.76f * pressure);
            }
            float wave = compression.Tick() + expansion.Tick();
            // Favor the lobe passage note over its octave. The octave softens
            // as the bypass opens, leaving a cleaner descending tail.
            float whine = 0.09f * wave + 1.72f * port.Tick(wave)
                + (0.11f + 0.14f * whineDrive) * mesh.Tick(wave) + 0.18f * housing.Tick(wave);
            return amplitude * (0.45f * whine + 0.12f * leakage.Tick(noise));
        }
    }
}
