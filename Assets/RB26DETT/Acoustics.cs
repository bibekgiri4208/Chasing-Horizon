using System;

namespace RB26DETT
{
    // All state in these filters belongs to one audio renderer.
    internal struct LowPass
    {
        private float value;

        public static float Coefficient(float hz, float rate)
        {
            return 1f - (float)Math.Exp(-2.0 * Math.PI * hz / rate);
        }

        public float Tick(float x, float coefficient)
        {
            // A sub-audible bias keeps long tails out of slow subnormal math.
            value += coefficient * ((x + 1e-20f) - value);
            return value;
        }
    }

    // Unity-peak bandpass from a trapezoidal state-variable filter. Retuning
    // changes the integrator rates without resetting the stored energy.
    internal struct Mode
    {
        private float a, b, c, damping, band, low;

        public void Tune(float hz, float q, float rate)
        {
            float g = (float)Math.Tan(Math.PI * Math.Min(hz / rate, 0.42f));
            damping = 1f / q;
            a = 1f / (1f + g * (g + damping));
            b = g * a;
            c = g * b;
        }

        public float Tick(float x)
        {
            float d = (x + 1e-20f) - low;
            float v = a * band + b * d;
            float w = low + b * band + c * d;
            band = 2f * v - band;
            low = 2f * w - low;
            return v * damping;
        }
    }

    internal sealed class Pipe
    {
        private readonly float[] history;
        private readonly int mask;
        private int head;
        private LowPass loss;

        public Pipe(float rate, float maxSeconds)
        {
            int size = 2;
            while (size < rate * maxSeconds + 2) size *= 2;
            history = new float[size];
            mask = size - 1;
        }

        public void Clear()
        {
            Array.Clear(history, 0, history.Length);
            loss = default;
        }

        // Fractional round trip. The open end inverts pressure; the wall
        // and turbine losses attenuate the bright part of each return.
        public float Tick(float incident, float samples, float reflection, float cutoff)
        {
            int n = (int)samples;
            int index = head - n;
            float p = history[index & mask];
            float returned = p + (samples - n) * (history[(index - 1) & mask] - p);
            float wave = incident - reflection * loss.Tick(returned, cutoff);
            history[head] = wave;
            head = (head + 1) & mask;
            return wave;
        }
    }

    internal struct Pulse
    {
        private float position, step, scale;

        // Fractional onset preserves sub-sample crank timing. The compact
        // pressure kernel and its first derivative vanish at both ends.
        public void Fire(float delaySamples, float widthSamples, float amplitude)
        {
            step = 1f / widthSamples;
            position = -delaySamples * step;
            scale = 89.89849f * amplitude;
        }

        public float Tick()
        {
            float t = position;
            if (t >= 1f || step == 0f) return 0f;
            position += step;
            if (t <= 0f) return 0f;
            float u = 1f - t;
            float v = t * u * u * u;
            return scale * v * v;
        }
    }

    // 39-tap Blackman-windowed half-band FIR. The zero taps are skipped;
    // the symmetric nonzero taps are evaluated only on output samples.
    internal sealed class Decimator
    {
        private readonly float[] samples = new float[64];
        private readonly float[] taps = new float[10];
        private int head;

        public Decimator()
        {
            for (int i = 0; i < taps.Length; i++)
            {
                double d = (2 * i + 1) * Math.PI;
                double window = 0.42 + 0.5 * Math.Cos(d / 20) + 0.08 * Math.Cos(d / 10);
                taps[i] = (float)(window * Math.Sin(d / 2) / d);
            }
        }

        public float PushPair(float first, float second)
        {
            samples[head] = first;
            samples[head + 1] = second;
            int center = head - 18;
            head = (head + 2) & 63;
            float y = 0.5f * samples[center & 63];
            for (int i = 0; i < taps.Length; i++)
            {
                int offset = 2 * i + 1;
                y += taps[i] * (samples[(center - offset) & 63] + samples[(center + offset) & 63]);
            }
            return y;
        }
    }
}
