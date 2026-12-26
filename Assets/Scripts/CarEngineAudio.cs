using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[DefaultExecutionOrder(50)]
[RequireComponent(typeof(ArcadeCarController))]
public sealed class CarEngineAudio : MonoBehaviour
{
    [SerializeField] private EngineSimulationProfile engineProfile;
    [SerializeField, Range(0f, 1f)] private float masterVolume = .85f;
    [Header("Player-car presence")]
    [SerializeField] private bool playerCarMix = true;
    [SerializeField, Range(0f, 1f)] private float playerEngineDirectMix = .26f;
    [SerializeField, Range(0f, 1f), InspectorName("Effects Direct Mix")] private float playerDirectMix = .22f;
    [SerializeField, Min(1f)] private float playerFullVolumeRadius = 12f;
    [SerializeField, Range(0f, 1f)] private float spatialBlend = 1f;
    [SerializeField] private Vector3 engineEmitterOffset = new Vector3(0f, .35f, .45f);

    [Header("Drift effects")]
    [SerializeField] private AudioClip tireScrubLoop;
    [SerializeField] private AudioClip tireSquealLoop;
    [SerializeField, Range(0f, 1f)] private float tireRollVolume = .065f;
    [SerializeField, Range(0f, 1f)] private float tireScrubVolume = .28f;
    [SerializeField, Range(0f, 10f)] private float loopCrossfadeMs = 3f;
    [SerializeField] private AudioClip handbrakeDetonation;
    [SerializeField, Range(0f, 1f)] private float handbrakeDetonationVolume = .56f;

    // One common bus trim, applied AFTER the Web Audio gains. In particular,
    // the 458's 2.5x power and 1.8x limiter must not hit AudioSource's 1.0 cap.
    private const float EngineTrim = .25f;
    private const float TransmissionTrim = .35f;
    private readonly List<AudioSource> sources = new List<AudioSource>(12);
    private readonly List<AudioClip> preparedTires = new List<AudioClip>(2);
    private AudioSource idle, onLow, onHigh, offLow, offHigh, limiter, transmissionOn, transmissionOff;
    private AudioSource rollSource, scrubSource, squealSource, handbrakeDetonationSource;
    private ArcadeCarController car;
    private bool started, paused, downshift, cutting, handbrakeDetonationPlayed;
    private int resetRevision, previousGear;
    private float shiftRemaining, sinceCut, roadRedlineTime, throttle, audibleRpm;

    internal float HandbrakeDetonationRemaining { get; private set; }
    internal int HandbrakeDetonationSequence { get; private set; }
    public float Rpm => car ? car.EngineRpm : ArcadeCarController.IdleEngineRpm;
    public int Gear => car ? car.Gear : 1;

    private void Awake()
    {
        car = GetComponent<ArcadeCarController>();
        if (engineProfile && engineProfile.IsComplete)
        {
            idle = CreateEngineSource("Idle", engineProfile.idle);
            onLow = CreateEngineSource("On low", engineProfile.onLow.clip);
            onHigh = CreateEngineSource("On high", engineProfile.onHigh.clip);
            offLow = CreateEngineSource("Off low", engineProfile.offLow.clip);
            offHigh = CreateEngineSource("Off high", engineProfile.offHigh.clip);
            limiter = CreateEngineSource("Limiter", engineProfile.limiter.clip);
            Vector3 gearbox = new Vector3(0f, .15f, 0f);
            transmissionOn = CreateSource("Transmission on", engineProfile.transmissionOn.clip, gearbox);
            transmissionOff = CreateSource("Transmission off", engineProfile.transmissionOff.clip, gearbox);
        }
        else
            Debug.LogError("Assign a complete engine simulation profile.", this);

        Vector3 axle = new Vector3(0f, .1f, -.75f);
        scrubSource = CreateSource("Rear tire scrub", PrepareTireLoop(tireScrubLoop), axle);
        if (scrubSource && tireRollVolume > 0f)
        {
            // Use only the low tread noise for normal rolling contact. Keep
            // the unfiltered slide and squeal on their existing rear emitters.
            rollSource = CreateSource("Rolling tires", scrubSource.clip, new Vector3(0f, .05f, 0f));
            rollSource.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 780f;
        }
        squealSource = CreateSource("Rear tire squeal", PrepareTireLoop(tireSquealLoop), axle);
        handbrakeDetonationSource = CreateSource("Drift handbrake detonation", handbrakeDetonation,
            new Vector3(.35f, .15f, -1.1f), false);
    }

    private AudioSource CreateEngineSource(string label, AudioClip clip)
    {
        var source = CreateSource(label, clip, engineEmitterOffset);
        // The chase listener sits roughly 2.8 m behind the exhaust. Let the
        // sound follow it across the frame as the car rotates under the camera.
        if (playerCarMix)
        {
            source.spatialBlend = 1f - playerEngineDirectMix;
            source.spread = 32f;
            source.minDistance = Mathf.Min(source.minDistance, 2.75f);
            source.bypassListenerEffects = false;
            source.bypassReverbZones = false;
        }
        return source;
    }

    private AudioSource CreateSource(string label, AudioClip clip, Vector3 offset, bool loop = true)
    {
        if (!clip) return null;
        var emitter = new GameObject("Vehicle Audio - " + label);
        emitter.transform.SetParent(transform, false);
        emitter.transform.localPosition = offset;
        var source = emitter.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.clip = clip;
        source.volume = 0f;
        source.dopplerLevel = 0f;
        source.spatialBlend = playerCarMix ? 1f - playerDirectMix : spatialBlend;
        source.minDistance = playerCarMix ? Mathf.Max(1f, playerFullVolumeRadius) : 5f;
        source.maxDistance = 80f;
        source.rolloffMode = playerCarMix ? AudioRolloffMode.Logarithmic : AudioRolloffMode.Linear;
        source.priority = playerCarMix ? 32 : 96;
        source.bypassListenerEffects = playerCarMix;
        source.bypassReverbZones = true;
        sources.Add(source);
        return source;
    }

    private void ResetSoundState()
    {
        resetRevision = car.ResetRevision;
        previousGear = Gear;
        audibleRpm = Rpm;
        throttle = shiftRemaining = roadRedlineTime = 0f;
        sinceCut = float.PositiveInfinity;
        cutting = downshift = handbrakeDetonationPlayed = false;
        HandbrakeDetonationRemaining = 0f;
        if (handbrakeDetonationSource) handbrakeDetonationSource.Stop();
    }

    private void Update()
    {
        if (!car || !car.isActiveAndEnabled)
        {
            if (started) StopEngine();
            return;
        }
        if (!started)
        {
            ResetSoundState();
            started = true;
        }
        bool shouldPause = Time.timeScale == 0f;
        if (shouldPause != paused)
        {
            foreach (var source in sources)
            {
                if (shouldPause) source.Pause();
                else source.UnPause();
            }
            paused = shouldPause;
        }
        if (!paused) UpdateSound(Time.deltaTime);
    }

    private void UpdateSound(float dt)
    {
        if (car.ResetRevision != resetRevision) ResetSoundState();
        if (onLow) UpdateEngine(dt);
        UpdateHandbrakeDetonation();
        float slip = car.RearScrub;
        float bite = squealSource ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.18f, .9f, slip)) : 0f;
        float maxSpeed = car.ForwardSpeedKmh < -.5f ? car.ReverseSpeedKmh : car.TopSpeedKmh;
        float speed = Mathf.Clamp01(Mathf.Abs(car.ForwardSpeedKmh) / Mathf.Max(1f, maxSpeed));
        float response = 1f - Mathf.Exp(-32f * dt);
        float rolling = Mathf.InverseLerp(1f, car.TopSpeedKmh, Mathf.Abs(car.ForwardSpeedKmh));
        PlayLoop(rollSource, tireRollVolume * rolling * car.GroundedFraction * (1f - slip),
            .32f + .32f * rolling, response);
        PlayLoop(scrubSource, tireScrubVolume * slip * (1f - .45f * bite), .86f + .18f * speed, response);
        PlayLoop(squealSource, tireScrubVolume * slip * bite, .84f + .19f * slip + .10f * speed, response);
    }

    private void UpdateEngine(float dt)
    {
        int gear = Gear;
        if (car.IsShifting && gear != previousGear)
        {
            // Zg.changeGear briefly selects neutral. The controller supplies
            // the actual RPM drop/rise, not the simulator's gear ratios.
            downshift = gear > 0 && gear < previousGear;
            shiftRemaining = engineProfile.shiftTimeMs * .001f;
        }
        previousGear = gear;
        bool neutral = car.IsShifting && shiftRemaining > 0f;
        shiftRemaining = Mathf.Max(0f, shiftRemaining - dt);
        bool freeRev = car.IsEngineUnloaded || car.IsBurningOut;
        float pedal = car.IsBraking && !car.IsBurningOut ? 0f : Mathf.Abs(car.DriveInput);
        // A held pedal still asks for power at the governor, but the wheels
        // aren't receiving launch torque. Follow the actual clutch dip too.
        float load = freeRev ? pedal : Mathf.Min(pedal, car.EngineLoad);
        float demand = Mathf.Lerp(pedal, load, .55f);
        float transfer = car.IsShifting && !downshift ? car.ShiftTorque : 1f;
        demand = Mathf.Min(demand, pedal * transfer);
        throttle = neutral && downshift ? .8f : Mathf.MoveTowards(throttle, demand, 12f * dt);

        float rpm = Rpm;
        float ceiling = freeRev ? car.FreeRevLimitRpm : ArcadeCarController.MaxEngineRpm;
        // A traction break can momentarily max out the coupled shaft speed.
        // Give the automatic time to catch it before playing a hard cut.
        roadRedlineTime = !freeRev && !car.IsShifting && rpm >= ceiling ? roadRedlineTime + dt : 0f;
        bool limiterEnabled = freeRev || car.IsRevLimiterActive || roadRedlineTime >= .2f;
        float limiterInput = limiterEnabled ? Mathf.Clamp01(rpm / ceiling) * engineProfile.limiterRpm : 0f;
        bool cut = car.IsRevLimiterActive || (limiterEnabled && rpm >= ceiling);
        // The free-rev controller can cycle every 160 ms. Don't retrigger a
        // 150 ms Procar hold before the throttle has had a chance to reopen.
        float hold = engineProfile.limiterMs * .001f;
        sinceCut += dt;
        if (cut && !cutting && sinceCut >= hold + .1f) sinceCut = 0f;
        cutting = cut;
        if (cut || sinceCut < hold)
            throttle = 0f;
        else
        {
            // Qg.integrate runs 20 substeps. At the controller's fixed RPM
            // (1 - fraction)^.05 applied 20 times reduces to 1 - fraction.
            float soft = Mathf.InverseLerp(engineProfile.softLimiterRpm, engineProfile.limiterRpm, limiterInput);
            throttle *= (1f - soft) * Mathf.Pow(Mathf.Clamp01(sinceCut / .1f), 20f);
        }

        float response = 1f - Mathf.Exp(-55f * dt);
        audibleRpm = Mathf.Lerp(audibleRpm, rpm, 1f - Mathf.Exp(-45f * dt));
        bool disconnected = neutral || car.IsEngineUnloaded || car.IsHandbraking;
        var mix = engineProfile.Evaluate(audibleRpm, throttle, disconnected ? 0 : gear, limiterInput);
        // Keep the bank's tuning at 5000 RPM, but make the firing frequencies
        // track the crank 1:1. A 30% shaft speed drop must sound like a 30%
        // drop, including when both recording bands are audible together.
        const float referenceRpm = 5000f;
        float crank = audibleRpm / referenceRpm * Mathf.Pow(2f, (referenceRpm - audibleRpm) / 6000f);
        float clutchGain = Mathf.Lerp(.62f, 1f, transfer);
        float powerGain = clutchGain * Mathf.Lerp(.82f, 1f, load);
        // Substitute idle for the closed-throttle layer only. Opening the
        // pedal brings in the loaded take immediately, even at clutch slip.
        const float idleRpm = ArcadeCarController.IdleEngineRpm;
        float takeUp = Mathf.InverseLerp(idleRpm, 2700f, audibleRpm);
        float angle = Mathf.SmoothStep(0f, 1f, takeUp) * (.5f * Mathf.PI);
        float idleLevel = takeUp >= 1f || throttle >= 1f ? 0f :
            Mathf.Cos(angle) * Mathf.Cos(throttle * .5f * Mathf.PI) * engineProfile.idleGain;
        PlayLoop(idle, EngineTrim * idleLevel, 1f + .5f * takeUp, response);
        PlayEngine(onLow, mix.onLow, response, powerGain, crank);
        PlayEngine(onHigh, mix.onHigh, response, powerGain, crank);
        PlayEngine(offLow, mix.offLow, response, clutchGain * Mathf.Sin(angle), crank);
        PlayEngine(offHigh, mix.offHigh, response, clutchGain, crank);
        PlayEngine(limiter, mix.limiter, 1f - Mathf.Exp(-70f * dt));
        // First is selected even at a stop. The gearbox only turns as the
        // wheels take up drive; free revs must not spin up the whine.
        float coupling = TransmissionTrim * transfer * Mathf.SmoothStep(0f, 1f, car.CoupledEngineRpm / idleRpm);
        PlayEngine(transmissionOn, mix.transmissionOn, response, coupling);
        PlayEngine(transmissionOff, mix.transmissionOff, response, coupling);
    }

    private void PlayEngine(AudioSource source, EngineSimulationProfile.Voice voice, float response,
        float gain = 1f, float pitchScale = 1f)
        => PlayLoop(source, voice.gain * EngineTrim * gain, voice.pitch * pitchScale, response);

    private void PlayLoop(AudioSource source, float gain, float pitch, float response)
    {
        if (!source) return;
        float target = masterVolume * gain;
        float current = source.volume;
        float next = Mathf.Lerp(current, target, response);
        if (next < .00001f && target < .00001f)
        {
            if (current > 0f)
            {
                source.volume = 0f;
                source.Stop();
            }
            return;
        }
        source.pitch = pitch;
        if (current == 0f)
        {
            // Do not spend a real voice on a silent band, or replay the same
            // attack on every lift. Enter the shared circular PCM at DSP time.
            var clip = source.clip;
            source.timeSamples = (int)(AudioSettings.dspTime * clip.frequency % clip.samples);
            // Start inaudibly. Ramp an already playing source on the next tick
            // rather than starting at a nonzero sample at the target gain.
            source.volume = .00001f;
            source.Play();
            return;
        }
        source.volume = next;
    }

    private void UpdateHandbrakeDetonation()
    {
        if (!handbrakeDetonationSource) return;
        HandbrakeDetonationRemaining = Mathf.Max(0f, HandbrakeDetonationRemaining - Time.unscaledDeltaTime);
        if (!car.IsHandbraking)
        {
            handbrakeDetonationPlayed = false;
            return;
        }
        if (handbrakeDetonationPlayed || !car.IsArcadeDrifting || car.SpeedKmh < 5f || car.GroundedFraction < .5f)
            return;
        handbrakeDetonationPlayed = true;
        handbrakeDetonationSource.volume = masterVolume * handbrakeDetonationVolume;
        handbrakeDetonationSource.PlayOneShot(handbrakeDetonation);
        HandbrakeDetonationRemaining = handbrakeDetonation.length / handbrakeDetonationSource.pitch;
        HandbrakeDetonationSequence++;
    }

    // Only the original tire effects need runtime edge smoothing. Simulator
    // recordings are loop-prepared offline and shared directly across cars.
    private AudioClip PrepareTireLoop(AudioClip clip)
    {
        if (!clip || loopCrossfadeMs <= 0f || clip.samples < 4) return clip;
        int frames = clip.samples, channels = clip.channels;
        int overlap = Mathf.Clamp(Mathf.RoundToInt(clip.frequency * loopCrossfadeMs * .001f), 1, frames / 4);
        float[] input = new float[frames * channels];
        if (!clip.GetData(input, 0)) return clip;
        float[] output = (float[])input.Clone();
        for (int pass = 0; pass < 4; pass++)
        {
            for (int frame = -overlap; frame < overlap; frame++)
            {
                int edge = frame < 0 ? -frame - 1 : frame;
                float strength = 1f - Mathf.SmoothStep(0f, 1f, edge / (float)overlap);
                for (int channel = 0; channel < channels; channel++)
                {
                    int index = (frame + frames) % frames * channels + channel;
                    int before = (frame + frames - 1) % frames * channels + channel;
                    int after = (frame + frames + 1) % frames * channels + channel;
                    float smoothed = .25f * input[before] + .5f * input[index] + .25f * input[after];
                    output[index] = Mathf.Lerp(input[index], smoothed, strength);
                }
            }
            (input, output) = (output, input);
        }
        var prepared = AudioClip.Create(clip.name + " (smoothed seam)", frames, channels, clip.frequency, false);
        prepared.SetData(input, 0);
        preparedTires.Add(prepared);
        return prepared;
    }

    private void StopEngine()
    {
        foreach (var source in sources)
        {
            if (!source) continue;
            source.Stop();
            source.volume = 0f;
        }
        HandbrakeDetonationRemaining = 0f;
        started = paused = false;
    }

    private void OnDisable() => StopEngine();

    private void OnDestroy()
    {
        foreach (var source in sources)
            if (source) Release(source.gameObject);
        foreach (var clip in preparedTires)
            if (clip) Release(clip);
    }

    private static void Release(Object owned)
    {
        if (Application.isPlaying) Destroy(owned);
        else DestroyImmediate(owned);
    }
}
