using System;
using UnityEngine;

// Mark Easting, index-8bea84d0.js: Xg, zi.crossFade and Qg.applySounds.
// Immutable during playback: each vehicle owns its throttle, shift and cut state.
[CreateAssetMenu(menuName = "Chasing Horizon/Engine Simulation Profile")]
public sealed class EngineSimulationProfile : ScriptableObject
{
    [Serializable]
    public struct Sample
    {
        public AudioClip clip;
        public float rpm;
        [Min(0)] public float volume;
    }

    public Sample onLow, onHigh, offLow, offHigh;
    public Sample limiter;
    [Header("Optional transmission pair")]
    public Sample transmissionOn, transmissionOff;
    [Header("Reference engine")]
    public float softLimiterRpm = 8950f;
    public float limiterRpm = 9000f;
    [Min(0)] public int limiterMs;
    [Min(0)] public int shiftTimeMs = 50;
    [Header("In-game idle")]
    public AudioClip idle;
    [Range(0f, 1f)] public float idleGain = .5f;
    public const float IdleRpm = 1000f;
    public const float LowBandEndRpm = 3000f;

    public bool IsComplete => idle && onLow.clip && onHigh.clip && offLow.clip && offHigh.clip
        && limiter.clip && (bool)transmissionOn.clip == (bool)transmissionOff.clip
        && softLimiterRpm > 0f && softLimiterRpm <= limiterRpm;

    public readonly struct Voice
    {
        public readonly float gain, pitch;

        public Voice(float gain, float cents)
        {
            this.gain = gain;
            pitch = Mathf.Pow(2f, cents / 1200f);
        }
    }

    public struct Mix
    {
        public Voice onLow, onHigh, offLow, offHigh, limiter, transmissionOn, transmissionOff;
    }

    private static void CrossFade(float value, float min, float max, out float rising, out float falling)
    {
        float t = Mathf.InverseLerp(min, max, value);
        rising = t == 0f ? 0f : Mathf.Cos((1f - t) * .5f * Mathf.PI);
        falling = t == 1f ? 0f : Mathf.Cos(t * .5f * Mathf.PI);
    }

    private static Voice Engine(Sample sample, float rpm, float gain)
        => new Voice(gain * sample.volume, (rpm - sample.rpm) * .2f);

    // The vehicle adapter handles idle and limiter calibration separately.
    public Mix Evaluate(float rpm, float throttle, int gear, float limiterInputRpm)
    {
        CrossFade(rpm, LowBandEndRpm, 6500f, out float high, out float low);
        CrossFade(throttle, 0f, 1f, out float on, out float off);
        float limit = Mathf.InverseLerp(softLimiterRpm * .93f, limiterRpm, limiterInputRpm);
        return new Mix
        {
            onLow = Engine(onLow, rpm, on * low),
            offLow = Engine(offLow, rpm, off * low),
            onHigh = Engine(onHigh, rpm, on * high),
            offHigh = Engine(offHigh, rpm, off * high),
            limiter = new Voice(limit * limiter.volume, 0f),
            transmissionOn = new Voice(gear > 0 ? on * transmissionOn.volume : 0f, rpm * gear * .05f - 100f),
            transmissionOff = new Voice(gear > 0 ? off * transmissionOff.volume : 0f, rpm * gear * .035f - 800f)
        };
    }
}
