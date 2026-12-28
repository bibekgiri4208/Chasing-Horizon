using System;

namespace RB26DETT
{
    // Only the scalar targets cross threads. Loops, filters and gain envelopes
    // belong to one mixer and continue through engine cuts and gear changes.
    public sealed class RoadNoise
    {
        private readonly int rate;
        private readonly Loop scrub, squeal;
        private readonly float fade, attack, release, gustCut;
        private volatile float targetWheelHz, targetRoll, targetSpin, targetWind, rushHz;
        private float wheelHz, roll, spin, wind;
        private int clock;
        private uint seed = 0x1f3d5b79;
        private Mode tread, rumble, pressure, rush, crosswind;
        private LowPass gust;

        public RoadNoise(int sampleRate, (float[] samples, int rate) scrubClip, (float[] samples, int rate) squealClip)
        {
            rate = sampleRate;
            scrub = new Loop(scrubClip, rate);
            squeal = new Loop(squealClip, rate);
            fade = LowPass.Coefficient(6, rate);
            attack = LowPass.Coefficient(18, rate);
            release = LowPass.Coefficient(2.8f, rate);
            gustCut = LowPass.Coefficient(2, rate);
            rumble.Tune(118, 1.1f, rate);
            pressure.Tune(195, .8f, rate);
            crosswind.Tune(850, .85f, rate);
        }

        // Speeds in m/s. Slip within the tyre's grip range is normal rolling.
        public void Follow(float speed, float treadSpeed, float radius, float spinSpeed,
            float rollingLevel, float spinLevel, float windLevel)
        {
            targetWheelHz = treadSpeed / (2f * (float)Math.PI * radius);
            targetRoll = rollingLevel * (float)Math.Sqrt(Math.Min(1f, treadSpeed / 70f));
            targetSpin = spinLevel * Math.Min(1f, spinSpeed / 8f);
            float air = Math.Clamp((speed * 3.6f - 30f) / 220f, 0f, 1f);
            rushHz = 750f + 900f * air;
            targetWind = windLevel * air * (.25f + .75f * air);
        }

        internal void Add(ref float left, ref float right, float master)
        {
            if (targetRoll + targetSpin + targetWind == 0 && roll + spin + wind < .00001f) return;
            wheelHz += fade * (targetWheelHz - wheelHz);
            roll += fade * (targetRoll - roll);
            spin += (targetSpin > spin ? attack : release) * (targetSpin - spin);
            wind += fade * (targetWind - wind);

            // The tread block passing frequency rises with wheel rotation.
            // Retune at control rate, keeping filter history across buffers.
            if ((clock++ & 63) == 0)
            {
                tread.Tune(95f + 27f * wheelHz, 3.2f, rate);
                rush.Tune(rushHz, .9f, rate);
            }
            float road = Noise();
            float grain = scrub.Next(.46f + .012f * wheelHz);
            float tyres = roll * (.85f * rumble.Tick(road) + .55f * tread.Tick(road) + .26f * grain);
            if (spin > .00001f)
                tyres += spin * (.44f * grain + .6f * squeal.Next(.88f + .006f * wheelHz));

            // Common body pressure with a wider, brighter rush past the sides.
            float air = Noise();
            float swell = 1f + Math.Clamp(gust.Tick(Noise(), gustCut) * 17f, -.25f, .25f);
            float centre = tyres + wind * swell * (1.55f * pressure.Tick(air) + .4f * rush.Tick(air));
            float side = wind * .67f * crosswind.Tick(Noise());
            left += master * (centre + side);
            right += master * (centre - side);
        }

        private float Noise()
        {
            seed ^= seed << 13;
            seed ^= seed >> 17;
            seed ^= seed << 5;
            return (int)seed * (1f / 2147483648f);
        }

        private sealed class Loop
        {
            private readonly float[] samples;
            private readonly float step;
            private double cursor;

            public Loop((float[] samples, int rate) clip, int outputRate)
            {
                samples = clip.samples;
                step = (float)clip.rate / outputRate;
            }

            public float Next(float pitch)
            {
                if (samples == null) return 0;
                int i = (int)cursor;
                int next = i + 1 == samples.Length ? 0 : i + 1;
                float value = samples[i] + (samples[next] - samples[i]) * (float)(cursor - i);
                cursor += step * pitch;
                if (cursor >= samples.Length) cursor -= samples.Length;
                return value;
            }
        }
    }
}
