using System.Collections.Generic;
using UnityEngine;

// Reads the controller's engine state; never runs a second drivetrain or changes physics.
[DisallowMultipleComponent]
[DefaultExecutionOrder(50)]
[RequireComponent(typeof(ArcadeCarController))]
public sealed class CarEngineAudio : MonoBehaviour
{
    [Header("Vehicle identity (optional; legacy banks remain intact)")]
    [SerializeField] private EngineAudioProfile engineProfile;

    [Header("Continuous engine loops")]
    [SerializeField] private AudioClip frontLow;
    [SerializeField] private AudioClip frontMid;
    [SerializeField] private AudioClip frontHigh;
    [SerializeField] private AudioClip rearLow;
    [SerializeField] private AudioClip rearMid;
    [SerializeField] private AudioClip rearHigh;
    [Tooltip("Choose one recording bank. Do not mix two independently recorded engines.")]
    [SerializeField] private bool useRearBank;

    [Header("Race idle (separate from driving loops)")]
    [SerializeField] private AudioClip idleLoop;
    [SerializeField, Min(500f)] private float idleSampleRpm = 4210f;
    [Tooltip("Recording level trim, matched to the driving bank rather than a second idle-volume control.")]
    [SerializeField, Range(0f, 2f)] private float idleGain = 0.48f;
    [Tooltip("Gentle subsonic cut; keep below the engine's roughly 60 Hz idle firing tone.")]
    [SerializeField, Range(10f, 250f)] private float idleHighPassHz = 25f;
    [Tooltip("RPM range for the idle-to-driving blend. Throttle brings in the loaded recording earlier.")]
    [SerializeField] private Vector2 idleToDrivingRpm = new Vector2(1950f, 3300f);

    [Header("Effects (never used as engine/idle loops)")]
    [SerializeField] private AudioClip chatter;
    [SerializeField] private AudioClip whine;
    [SerializeField] private AudioClip tireScrubLoop;
    [Tooltip("Higher rubber resonance blended in as rear contact slip builds.")]
    [SerializeField] private AudioClip tireSquealLoop;
    [SerializeField, Range(0f, 1f)] private float tireScrubVolume = .28f;

    [Header("Drift exhaust")]
    [Tooltip("Optional dry tailpipe pulse. Set the recording RPM to match the source loop.")]
    [SerializeField] private AudioClip tailpipeLoop;
    [SerializeField, Min(500f)] private float tailpipeSampleRpm = 3000f;
    [SerializeField, Range(0f, 1f)] private float tailpipeVolume = .38f;
    [Tooltip("One full exhaust pop per handbrake press in a moving drift.")]
    [SerializeField] private AudioClip handbrakeDetonation;
    [SerializeField, Range(0f, 1f)] private float handbrakeDetonationVolume = .56f;

    [Header("Mix")]
    [SerializeField, Range(0f, 1f)] private float masterVolume = 0.85f;
    [SerializeField, Range(0f, 1f)] private float chatterVolume = 0.22f;
    [SerializeField, Range(0f, 1f)] private float whineVolume = 0.035f;
    [Tooltip("World-space blend when Player Car Mix is disabled.")]
    [SerializeField, Range(0f, 1f)] private float spatialBlend = 1f;
    [SerializeField, Range(0f, 1f)] private float idleVolume = 0.48f;
    [Tooltip("Unloaded revs should not have the full driving-load roar.")]
    [SerializeField, Range(0f, 1f)] private float unloadedVolume = 0.65f;
    [Tooltip("Gentle smoothing near loop boundaries in milliseconds. Length, pitch calibration and original WAVs are preserved.")]
    [SerializeField, Range(0f, 10f)] private float loopCrossfadeMs = 3f;

    [Header("Player-car presence")]
    [Tooltip("Keep the player car at full level throughout the camera orbit. Disable for NPC cars.")]
    [SerializeField] private bool playerCarMix = true;
    [Tooltip("Centred, unattenuated share of the player-car sound. The remainder follows the car's 3D emitter.")]
    [SerializeField, Range(0f, 1f)] private float playerDirectMix = .22f;
    [Tooltip("The chase camera can move within this radius without making the engine fade into the distance.")]
    [SerializeField, Min(1f)] private float playerFullVolumeRadius = 12f;
    [SerializeField] private Vector3 engineEmitterOffset = new Vector3(0f, 0.35f, 0.45f);

    [Header("Recording pitch calibration (not blend thresholds)")]
    [Tooltip("Native recording RPM, low / mid / high. Low and mid were recorded at nearly the same pitch.")]
    [SerializeField] private Vector3 frontSampleRpm = new Vector3(4200f, 4160f, 6120f);
    [SerializeField] private Vector3 rearSampleRpm = new Vector3(3500f, 4210f, 6190f);
    [Header("Timbre crossover RPM")]
    [SerializeField] private Vector2 lowToMidRpm = new Vector2(1800f, 3500f);
    [SerializeField] private Vector2 midToHighRpm = new Vector2(3800f, 5600f);

    private static readonly float[] FrontGain = { 0.82f, 0.67f, 0.61f };
    private static readonly float[] RearGain = { 0.81f, 0.48f, 0.49f };
    private readonly List<AudioSource> sources = new List<AudioSource>();
    private readonly Dictionary<AudioClip, AudioClip> loopClips = new Dictionary<AudioClip, AudioClip>();
    private readonly AudioSource[] engine = new AudioSource[3];
    private readonly AudioSource[] coast = new AudioSource[3];
    private readonly float[] bandWeights = new float[3];
    private ArcadeCarController car;
    private AudioSource whineSource;
    private AudioSource chatterSource;
    private AudioSource scrubSource;
    private AudioSource squealSource;
    private AudioSource tailpipeSource;
    private AudioSource handbrakeDetonationSource;
    private bool handbrakeDetonationPlayed;
    internal float HandbrakeDetonationRemaining { get; private set; }
    internal int HandbrakeDetonationSequence { get; private set; }
    private readonly AudioLowPassFilter[] exhaustFilters = new AudioLowPassFilter[3];
    private float exhaustOpening, poweredSlide, shiftCut;
    private bool releaseArmed;
    private AudioSource idleSource;
    private AudioHighPassFilter idleFilter;
    private float idleBlend;
    private float audioLoad;
    private AudioSource spoolSource;
    private AudioSource intakeSource;
    private float firingClock, sustainedLoad, ignitionCut, delayedCut, refire;
    private float spoolActivity;
    private float previousSpoolRpm;
    private AudioSource popSource;
    private bool profiled;
    private float audibleRpm;
    private float coastBlend;
    private float popDelay;
    private float popCooldown;
    private int pendingPops;
    private int popSequence;
    private int previousGear;
    private float lastDemand;
    private float chatterCooldown;
    private int resetRevision;
    private bool started;
    private bool paused;
    private bool spatialMixInitialized;
    private bool appliedPlayerMix;
    private float appliedDirectMix;
    private float appliedWorldBlend;
    private float appliedRadius;
    private Vector3 appliedEmitterOffset;

    public float Rpm => car == null ? ArcadeCarController.IdleEngineRpm : car.EngineRpm;
    public int Gear => car == null ? 1 : car.Gear;
    public float Boost { get; private set; }
    // Pre-master engine gain, useful for tuning without changing listener volume.
    public float EnginePresence { get; private set; }

    private void Awake()
    {
        car = GetComponent<ArcadeCarController>();
        if (car.FreeRoam)
        {
            car.FreeRoam.CreateAudio(tireScrubLoop, tireSquealLoop);
            enabled = false;
            return;
        }
        ApplyProfile();
        AudioClip[] clips = useRearBank
            ? new[] { rearLow, rearMid, rearHigh }
            : new[] { frontLow, frontMid, frontHigh };
        for (int i = 0; i < engine.Length; i++)
        {
            // Authored loops are already circular. Keep loaded/coast pairs in
            // sync and avoid allocating PCM copies for every car at startup.
            engine[i] = CreateSource("Engine " + i, clips[i], true, !profiled);
            if (tailpipeLoop != null || profiled)
            {
                exhaustFilters[i] = engine[i].gameObject.AddComponent<AudioLowPassFilter>();
                exhaustFilters[i].lowpassResonanceQ = 0.707f;
                exhaustFilters[i].cutoffFrequency = 2400f;
            }
        }
        if (profiled)
        {
            AudioClip[] coastClips = { engineProfile.coastLow, engineProfile.coastMid, engineProfile.coastHigh };
            for (int i = 0; i < coast.Length; i++)
                coast[i] = CreateSource("Engine coast " + i, coastClips[i], true, false);
            if (engineProfile.turbocharged)
                spoolSource = CreateSource("Turbo compressor", engineProfile.turboSpool, true, false);
            popSource = CreateSource("Exhaust overrun", null, false);
            if (engineProfile.intake)
                intakeSource = CreateSource("Intake", engineProfile.intake, true, false);
        }
        if (tailpipeLoop != null)
            // This loop is authored with an integral number of firing cycles.
            // Crossfading away samples would detune it against the engine bank.
            tailpipeSource = CreateSource("Tailpipe pulse", tailpipeLoop, true, false);
        if (handbrakeDetonation != null)
            handbrakeDetonationSource = CreateSource("Drift handbrake detonation", handbrakeDetonation, false);
        idleSource = CreateSource("Race idle", idleLoop, true, !profiled);
        idleFilter = idleSource.gameObject.AddComponent<AudioHighPassFilter>();
        idleFilter.cutoffFrequency = idleHighPassHz;
        idleFilter.highpassResonanceQ = 0.707f;
        idleSource.bypassEffects = false;
        whineSource = CreateSource("Transmission", whine, true);
        if (tireScrubLoop != null)
            scrubSource = CreateSource("Rear tire scrub", tireScrubLoop, true);
        if (tireSquealLoop != null)
            squealSource = CreateSource("Rear tire squeal", tireSquealLoop, true);
        chatterSource = CreateSource("Throttle-release chatter", null, false);
        ApplySpatialMix();
    }

    private void ApplyProfile()
    {
        if (engineProfile == null) return;
        // Incomplete profiles fall back as a whole, never to a half-silent bank.
        if (engineProfile.low == null || engineProfile.mid == null || engineProfile.high == null
            || engineProfile.idle == null || engineProfile.coastLow == null
            || engineProfile.coastMid == null || engineProfile.coastHigh == null)
        {
            Debug.LogWarning("Incomplete engine audio profile; using the original recordings.", this);
            return;
        }
        profiled = true;
        frontLow = engineProfile.low;
        frontMid = engineProfile.mid;
        frontHigh = engineProfile.high;
        frontSampleRpm = engineProfile.recordingRpm;
        useRearBank = false;
        idleLoop = engineProfile.idle;
        idleSampleRpm = engineProfile.idleRpm;
        idleGain = engineProfile.idleGain;
        idleHighPassHz = 28f;
        idleToDrivingRpm = engineProfile.idleCrossover;
        lowToMidRpm = engineProfile.lowToMid;
        midToHighRpm = engineProfile.midToHigh;
        // The old four-cylinder pulse must not run beneath a six-cylinder bank.
        tailpipeLoop = null;
        chatter = engineProfile.turbocharged ? engineProfile.boostRelease : null;
        chatterVolume = engineProfile.releaseVolume;
    }

    private AudioSource CreateSource(string label, AudioClip clip, bool loop, bool prepareSeam = true)
    {
        GameObject emitter = new GameObject("Vehicle Audio - " + label);
        emitter.transform.SetParent(transform, false);
        AudioSource source = emitter.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.clip = loop && prepareSeam ? PrepareLoop(clip) : clip;
        source.volume = 0f;
        source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.maxDistance = 80f;
        source.reverbZoneMix = 0f;
        source.bypassReverbZones = true;
        source.spatialize = false;
        source.spread = 0f;
        source.panStereo = 0f;
        sources.Add(source);
        return source;
    }

    private void ApplySpatialMix()
    {
        if (spatialMixInitialized && appliedPlayerMix == playerCarMix && appliedDirectMix == playerDirectMix
            && appliedWorldBlend == spatialBlend && appliedRadius == playerFullVolumeRadius && appliedEmitterOffset == engineEmitterOffset)
            return;

        foreach (AudioSource source in sources)
        {
            // A close, centred direct component keeps the player's motor attached
            // to the on-screen car while camera lag/orbit affects only the 3D share.
            source.spatialBlend = playerCarMix ? 1f - playerDirectMix : spatialBlend;
            source.minDistance = playerCarMix ? Mathf.Max(1f, playerFullVolumeRadius) : 5f;
            source.priority = playerCarMix ? 32 : 64;
            source.bypassListenerEffects = playerCarMix;
        }
        foreach (AudioSource source in engine)
            source.transform.localPosition = engineEmitterOffset;
        foreach (AudioSource source in coast)
            if (source != null) source.transform.localPosition = engineEmitterOffset;
        Vector3 intakePosition = profiled ? engineProfile.intakeOffset : engineEmitterOffset;
        if (spoolSource != null) spoolSource.transform.localPosition = intakePosition;
        if (popSource != null) popSource.transform.localPosition = new Vector3(.35f, .15f, -1.1f);
        idleSource.transform.localPosition = engineEmitterOffset;
        chatterSource.transform.localPosition = intakePosition;
        if (intakeSource) intakeSource.transform.localPosition = intakePosition;
        whineSource.transform.localPosition = new Vector3(0f, 0.15f, 0f);
        if (scrubSource != null) scrubSource.transform.localPosition = new Vector3(0f, .1f, -.75f);
        if (squealSource != null) squealSource.transform.localPosition = new Vector3(0f, .1f, -.75f);
        if (tailpipeSource != null) tailpipeSource.transform.localPosition = new Vector3(.35f, .15f, -1.1f);
        if (handbrakeDetonationSource != null)
            handbrakeDetonationSource.transform.localPosition = new Vector3(.35f, .15f, -1.1f);
        appliedPlayerMix = playerCarMix;
        appliedDirectMix = playerDirectMix;
        appliedWorldBlend = spatialBlend;
        appliedRadius = playerFullVolumeRadius;
        appliedEmitterOffset = engineEmitterOffset;
        spatialMixInitialized = true;
    }

    private AudioClip PrepareLoop(AudioClip original)
    {
        if (original == null || loopCrossfadeMs <= 0f)
            return original;
        if (loopClips.TryGetValue(original, out AudioClip prepared))
            return prepared;
        if (original.loadState != AudioDataLoadState.Loaded)
            original.LoadAudioData();
        if (original.samples < 4) return original;
        int overlap = Mathf.Clamp(Mathf.RoundToInt(original.frequency * loopCrossfadeMs * 0.001f), 1, original.samples / 4);
        float[] input = new float[original.samples * original.channels];
        if (!original.GetData(input, 0))
        {
            Debug.LogWarning("Cannot prepare engine loop: " + original.name + ". Use Decompress On Load.", this);
            return original;
        }
        // Treat the seam as a circular neighbourhood. Smooth only a few
        // milliseconds on each side; never shorten a calibrated recording or
        // replace its combustion texture with a generated waveform.
        int frames = original.samples;
        float[] output = (float[])input.Clone();
        for (int pass = 0; pass < 4; pass++)
        {
            for (int side = 0; side < 2; side++)
            {
                for (int edge = 0; edge < overlap; edge++)
                {
                    int frame = side == 0 ? edge : frames - 1 - edge;
                    float strength = 1f - Mathf.SmoothStep(0f, 1f, edge / (float)overlap);
                    for (int channel = 0; channel < original.channels; channel++)
                    {
                        int index = frame * original.channels + channel;
                        int before = ((frame + frames - 1) % frames) * original.channels + channel;
                        int after = ((frame + 1) % frames) * original.channels + channel;
                        float smoothed = .25f * input[before] + .5f * input[index] + .25f * input[after];
                        output[index] = Mathf.Lerp(input[index], smoothed, strength);
                    }
                }
            }
            float[] swap = input;
            input = output;
            output = swap;
        }
        prepared = AudioClip.Create(original.name + " (smoothed seam)", frames, original.channels, original.frequency, false);
        prepared.SetData(input, 0);
        loopClips.Add(original, prepared);
        return prepared;
    }

    private void OnEnable()
    {
        if (car != null)
            StartEngine();
    }

    private void StartEngine()
    {
        ApplySpatialMix();
        ResetSoundState();
        double startTime = AudioSettings.dspTime + 0.05;
        foreach (AudioSource source in sources)
            if (source.loop && source.clip != null)
            {
                source.timeSamples = 0;
                source.PlayScheduled(startTime);
            }
        started = true;
    }

    private void ResetSoundState()
    {
        Boost = lastDemand = chatterCooldown = spoolActivity = 0f;
        audioLoad = EnginePresence = 0f;
        exhaustOpening = poweredSlide = shiftCut = 0f;
        releaseArmed = false;
        audibleRpm = Rpm;
        firingClock = sustainedLoad = ignitionCut = delayedCut = refire = 0f;
        if (intakeSource) intakeSource.pitch = audibleRpm / Mathf.Max(500f, engineProfile.intakeRpm);
        previousSpoolRpm = Rpm;
        // Establish calibrated recording pitches before scheduled playback,
        // even if the first frame stalls.
        Vector3 nativeRpm = useRearBank ? rearSampleRpm : frontSampleRpm;
        for (int i = 0; i < engine.Length; i++)
        {
            engine[i].pitch = Mathf.Clamp(audibleRpm / Mathf.Max(500f, nativeRpm[i]), .15f, 3f);
            if (coast[i] != null) coast[i].pitch = engine[i].pitch;
        }
        idleSource.pitch = Mathf.Clamp(audibleRpm / Mathf.Max(500f, idleSampleRpm), .15f, 3f);
        coastBlend = 1f;
        popDelay = popCooldown = 0f;
        pendingPops = popSequence = 0;
        previousGear = Gear;
        idleBlend = idleSource.clip == null ? 0f : 1f;
        resetRevision = car.ResetRevision;
        foreach (AudioSource source in sources)
            source.volume = 0f;
        chatterSource.Stop();
        if (popSource != null) popSource.Stop();
        if (handbrakeDetonationSource != null) handbrakeDetonationSource.Stop();
        handbrakeDetonationPlayed = false;
        HandbrakeDetonationRemaining = 0f;
    }

    private void Update()
    {
        if (!car.isActiveAndEnabled)
        {
            if (started)
                StopEngine();
            return;
        }
        if (!started)
            StartEngine();
        ApplySpatialMix();
        bool shouldPause = Time.timeScale == 0f;
        if (shouldPause != paused)
        {
            foreach (AudioSource source in sources)
            {
                if (shouldPause) source.Pause();
                else source.UnPause();
            }
            paused = shouldPause;
        }
        if (!paused)
            UpdateSound(Time.deltaTime);
    }

    private void UpdateSound(float dt)
    {
        if (car.ResetRevision != resetRevision)
            ResetSoundState();
        UpdateHandbrakeDetonation();
        float load = car.EngineLoad;
        float demand = car.IsBraking && !car.IsBurningOut ? 0f : Mathf.Abs(car.DriveInput);
        float speed = Mathf.Abs(car.ForwardSpeedKmh);
        bool reverse = car.ForwardSpeedKmh < -0.5f;
        float limit = reverse ? car.ReverseSpeedKmh : car.TopSpeedKmh;
        float speedFraction = Mathf.Clamp01(speed / Mathf.Max(1f, limit));
        // Interpolate the controller's fixed-step RPM, not a second rev model.
        // Every pitched combustion layer uses this one value.
        audibleRpm = profiled
            ? Follow(audibleRpm, Rpm, 1f / Mathf.Max(.01f, engineProfile.rpmSmoothingSeconds), dt)
            : Rpm;
        float voiceRpm = profiled ? CombustionRpm(demand, speedFraction, dt) : audibleRpm;

        // Release once, and only after the moving car has built boost. No random,
        // periodic, idle, or fictitious gear-shift flutter.
        chatterCooldown = Mathf.Max(0f, chatterCooldown - dt);
        bool driftExhaust = tailpipeSource != null;
        if (profiled)
            UpdateProfileEffects(demand, load, speed, dt);
        else
        {
            // Hysteresis also recognises a gradual trigger release. Use the stored
            // pressure from the loaded run, before the closed throttle bleeds it off.
            if (driftExhaust && demand > .55f && Boost > .28f && !car.IsEngineUnloaded)
                releaseArmed = true;
            bool released = driftExhaust ? releaseArmed : lastDemand > .4f;
            if (!car.IsEngineUnloaded && !car.IsShifting && released && demand < 0.1f && Boost > 0.2f && speed > 5f && chatterCooldown <= 0f && chatter != null)
            {
                chatterSource.volume = masterVolume * chatterVolume;
                chatterSource.PlayOneShot(chatter, Boost);
                chatterCooldown = Mathf.Max(0.7f, chatter.length * 0.5f);
            }
            if (demand < .1f || car.IsEngineUnloaded) releaseArmed = false;
            float boostDrive = driftExhaust ? Mathf.Max(load, demand * .88f) : load;
            float targetBoost = boostDrive * Mathf.InverseLerp(2600f, 5500f, Rpm)
                * Mathf.InverseLerp(3f, 12f, speed) * car.GroundedFraction * (car.IsEngineUnloaded ? 0f : 1f);
            Boost = Mathf.MoveTowards(Boost, targetBoost, dt * (targetBoost > Boost ? 2.5f : 5f));
        }
        lastDemand = demand;
        if (car.IsEngineUnloaded || (speed < 1f && load < 0.1f))
            chatterSource.Stop();

        // Timbre selection is independent from pitch calibration. Adjacent clips
        // must represent the SAME RPM during a crossfade, not an octave apart.
        float lowToMid = Mathf.InverseLerp(lowToMidRpm.x, lowToMidRpm.y, voiceRpm);
        // A catching engine bites into the upper recording before settling.
        float colourRpm = voiceRpm + 390f * refire - 230f * ignitionCut;
        float midToHigh = Mathf.InverseLerp(midToHighRpm.x, midToHighRpm.y, colourRpm);
        if (profiled)
        {
            lowToMid = Mathf.SmoothStep(0f, 1f, lowToMid);
            midToHigh = Mathf.SmoothStep(0f, 1f, midToHigh);
        }
        // Start with equal-power weights for independent recording detail.
        bandWeights[0] = Mathf.Sqrt(1f - lowToMid);
        bandWeights[1] = Mathf.Sqrt(lowToMid * (1f - midToHigh));
        bandWeights[2] = Mathf.Sqrt(midToHigh);
        Vector3 sampleRpm = useRearBank ? rearSampleRpm : frontSampleRpm;
        float[] gain = useRearBank ? RearGain : FrontGain;
        float moving = Mathf.InverseLerp(0.5f, 5f, speed);
        // The speed governor limits wheel force, not the driver's pedal.
        // Don't fade to coast at full throttle or apply the shift cut twice.
        float shiftDepth = car.IsShifting ? 1f - car.ShiftTorque : 0f;
        float requestedLoad = Mathf.Max(load, demand);
        float loadResponse = requestedLoad > audioLoad ? 28f : 16f;
        audioLoad = Mathf.Lerp(audioLoad, requestedLoad, 1f - Mathf.Exp(-loadResponse * dt));
        float revPresence = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(
            ArcadeCarController.IdleEngineRpm, idleToDrivingRpm.y, Rpm));
        float overrun = Mathf.Lerp(idleVolume, .49f + .13f * revPresence, moving);
        float amplitude = Mathf.Lerp(overrun, .96f, audioLoad * Mathf.Lerp(.7f, 1f, revPresence));
        if (car.IsEngineUnloaded)
            amplitude *= Mathf.Lerp(1f, unloadedVolume, revPresence);
        EnginePresence = amplitude;

        // Bring the intake in as soon as the throttle opens, even while the
        // clutch is taking up drive. Keep a slower return to settled idle.
        float targetIdleBlend = idleSource.clip == null ? 0f
            : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(idleToDrivingRpm.x, idleToDrivingRpm.y, voiceRpm));
        if (profiled) targetIdleBlend *= 1f - .9f * audioLoad;
        idleBlend = idleSource.clip == null ? 0f
            : Follow(idleBlend, targetIdleBlend, targetIdleBlend < idleBlend ? 22f : 8f, dt);
        float drivingWeight = Mathf.Sqrt(1f - idleBlend);
        float idleWeight = Mathf.Sqrt(idleBlend);
        float bankGain = 1f;
        if (profiled)
        {
            // Coast is RPM-matched, with its own exhaust colour. Throttle/load
            // controls timbre, never a playback-rate jump or a recording switch.
            // Keep the engine present through the shift; briefly soften the
            // intake while the actual gear change supplies the pitch drop.
            exhaustOpening = audioLoad * (1f - .32f * shiftDepth);
            coastBlend = 1f - exhaustOpening;
            float cutTarget = car.IsRevLimiterActive ? .63f : .24f * shiftDepth;
            shiftCut = Follow(shiftCut, cutTarget, car.IsShifting ? 40f : 85f, dt);
            float revs = Mathf.InverseLerp(ArcadeCarController.IdleEngineRpm, ArcadeCarController.MaxEngineRpm, voiceRpm);
            float closed = Mathf.Lerp(engineProfile.closedThrottleCutoff.x, engineProfile.closedThrottleCutoff.y, revs);
            float open = Mathf.Lerp(engineProfile.openThrottleCutoff.x, engineProfile.openThrottleCutoff.y, revs);
            for (int i = 0; i < engine.Length; i++)
                exhaustFilters[i].cutoffFrequency = Mathf.Lerp(closed, open, exhaustOpening);
            bankGain = (1f - shiftCut) * (1f + .04f * sustainedLoad - .19f * ignitionCut + .14f * refire);
            // Only compensate for the common firing pulse, not the independent
            // intake and mechanical detail in the loaded recordings.
            float sum = idleWeight + drivingWeight * (bandWeights[0] + bandWeights[1] + bandWeights[2]);
            float trim = 1f / Mathf.Sqrt(.75f + .25f * sum * sum);
            drivingWeight *= trim;
            idleWeight *= trim;
        }
        if (driftExhaust)
        {
            float slideTarget = car.IsArcadeDrifting && !car.IsBraking
                ? car.RearScrub * demand * car.GroundedFraction : 0f;
            poweredSlide = Follow(poweredSlide, slideTarget, 8f, dt);
            // Opening changes the colour of the recordings. A fast coast sounds
            // different from holding full pedal at exactly the same speed/RPM.
            float opening = Mathf.Clamp01(.08f + .76f * demand + .16f * poweredSlide);
            exhaustOpening = Follow(exhaustOpening, opening, opening > exhaustOpening ? 15f : 9f, dt);
            float cutTarget = car.IsRevLimiterActive ? .52f : car.IsShifting ? .28f : 0f;
            shiftCut = Follow(shiftCut, cutTarget, cutTarget > shiftCut ? 40f : 18f, dt);
            float revs = Mathf.InverseLerp(ArcadeCarController.IdleEngineRpm, ArcadeCarController.MaxEngineRpm, Rpm);
            float cutoff = Mathf.Lerp(1450f + 1050f * revs, 4200f + 5500f * revs, exhaustOpening);
            for (int i = 0; i < exhaustFilters.Length; i++)
                exhaustFilters[i].cutoffFrequency = cutoff;
            // Leave room in the sum for the low exhaust pulses and tyre scrub.
            bankGain = (.94f - .08f * poweredSlide) * (1f - shiftCut);
            float body = .26f + .46f * exhaustOpening + .27f * poweredSlide;
            // At a settled stop, let the idle loop carry the motor instead of
            // layering a second set of slow tailpipe pulses over it.
            body *= Mathf.Lerp(.10f, 1f, Mathf.Max(moving, revPresence));
            SetVoice(tailpipeSource, tailpipeVolume * amplitude * body * (1f - shiftCut),
                Rpm / Mathf.Max(500f, tailpipeSampleRpm), dt);
        }
        for (int i = 0; i < engine.Length; i++)
        {
            float bandGain = profiled ? engineProfile.bandGain[i] : gain[i];
            float volume = amplitude * bankGain * bandWeights[i] * bandGain * drivingWeight;
            float pitch = voiceRpm / Mathf.Max(500f, sampleRpm[i]);
            // The on/off recordings are correlated derivatives. A linear
            // crossfade avoids the +3 dB bump of equal-power correlated layers.
            SetVoice(engine[i], volume * (profiled ? 1f - coastBlend : 1f), pitch, dt);
            if (profiled)
                SetVoice(coast[i], volume * coastBlend * engineProfile.coastGain, pitch, dt);
        }
        SetVoice(idleSource, amplitude * idleGain * idleWeight,
            voiceRpm / Mathf.Max(500f, idleSampleRpm), dt);
        if (idleFilter.cutoffFrequency != idleHighPassHz)
            idleFilter.cutoffFrequency = idleHighPassHz;

        // The short gearbox whine is an accent under torque, not a continuous
        // high-frequency whistle when the governor has backed off.
        float transmission = speedFraction * (reverse ? 1.5f : .65f) * load;
        SetVoice(whineSource, transmission * whineVolume, Mathf.Lerp(0.5f, 1.5f, speedFraction), dt);
        if (intakeSource)
        {
            float intakeDrive = Mathf.InverseLerp(2200f, 4600f, voiceRpm) * exhaustOpening * (1f - shiftCut);
            float resonance = 1f + .32f * sustainedLoad - .92f * ignitionCut + 1.15f * refire;
            SetVoice(intakeSource, engineProfile.intakeGain * amplitude * intakeDrive * resonance,
                voiceRpm / Mathf.Max(500f, engineProfile.intakeRpm), dt);
        }
        // Both layers follow measured rear contact slip, including during a lift.
        // Keep road grain underneath the higher rubber resonance in a held slide.
        float slip = car.RearScrub;
        float bite = squealSource == null ? 0f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.18f, .9f, slip));
        if (scrubSource != null)
            SetVoice(scrubSource, tireScrubVolume * slip * (1f - .45f * bite), .86f + .18f * speedFraction, dt);
        if (squealSource != null)
            SetVoice(squealSource, tireScrubVolume * slip * bite, .84f + .19f * slip + .10f * speedFraction, dt);
    }

    private float CombustionRpm(float demand, float speedFraction, float dt)
    {
        // At a road-speed cap the shaft can hold the same RPM indefinitely.
        // Model uneven firing under sustained demand, not an extra gearbox or
        // a periodic pitch sweep. Free revs use the drivetrain's actual cuts.
        bool free = car.IsEngineUnloaded || car.IsBurningOut;
        float ceiling = Mathf.Max(Mathf.InverseLerp(.945f, 1f, speedFraction),
            Mathf.InverseLerp(5650f, 6250f, audibleRpm));
        float target = free || car.IsShifting ? 0f : ceiling * Mathf.InverseLerp(.68f, .97f, demand);
        sustainedLoad = Follow(sustainedLoad, target, target > sustainedLoad ? 4f : 28f, dt);

        // Two irregular time scales measured in crank revolutions. Short
        // ignition gaps change the exhaust edge first, then the firing rate.
        firingClock += audibleRpm * dt / 60f;
        float pressure = Mathf.PerlinNoise(firingClock * .038f, 4.73f);
        float scatter = Mathf.PerlinNoise(firingClock * .137f, 8.17f);
        float gaps = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.45f, .7f, .7f * pressure + .3f * scatter));
        ignitionCut = Mathf.Clamp01(gaps * sustainedLoad * engineProfile.governorBite);
        float cut = car.IsRevLimiterActive ? 1f : ignitionCut;
        delayedCut = Follow(delayedCut, cut, 17f, dt);
        // A brief, brighter induction bark as normal firing resumes.
        refire = Mathf.Clamp01((delayedCut - cut) * 2.3f) * demand;
        if (free) return audibleRpm;
        float timing = sustainedLoad * (.006f + .012f * (scatter - .5f))
            - .028f * delayedCut * sustainedLoad;
        return Mathf.Min(ArcadeCarController.MaxEngineRpm, audibleRpm * (1f + timing));
    }

    private void UpdateProfileEffects(float demand, float load, float speed, float dt)
    {
        bool loaded = !car.IsEngineUnloaded && car.GroundedFraction > .5f && speed > 5f;
        popCooldown = Mathf.Max(0f, popCooldown - dt);
        bool hasPressure = engineProfile.turbocharged && Boost > .24f;
        if (loaded && demand > .65f && audioLoad > .4f && Rpm > 3300f)
            releaseArmed = true;
        bool lift = releaseArmed && demand < .12f;
        bool upshift = car.IsShifting && Gear > previousGear && previousGear > 0;
        if (loaded && (lift || upshift) && hasPressure && chatter != null && chatterCooldown <= 0f)
        {
            chatterSource.volume = masterVolume * chatterVolume;
            chatterSource.pitch = 1f;
            chatterSource.PlayOneShot(chatter, Boost * (upshift ? .55f : 1f));
            chatterCooldown = Mathf.Max(.35f, chatter.length * .65f);
        }
        if (loaded && lift && !car.IsShifting && speed > 12f && Rpm > 3800f && popCooldown <= 0f)
        {
            bool canPop = !engineProfile.antiLag || hasPressure;
            if (canPop)
            {
                pendingPops = engineProfile.antiLag ? Mathf.Clamp(engineProfile.liftPopCount, 1, 4) : 1;
                popDelay = .035f;
                popCooldown = engineProfile.antiLag ? .85f : 1.8f;
            }
        }
        // Hysteresis: a gradual trigger lift also releases, exactly once.
        if (demand < .12f || !loaded) releaseArmed = false;
        if (!loaded || demand > .3f || car.IsShifting)
            pendingPops = 0;
        popDelay -= dt;
        if (pendingPops > 0 && popDelay <= 0f)
        {
            AudioClip[] clips = engineProfile.exhaustPops;
            if (clips != null && clips.Length > 0)
            {
                AudioClip clip = clips[popSequence % clips.Length];
                if (clip != null)
                {
                    popSource.volume = masterVolume * engineProfile.popVolume;
                    popSource.pitch = 1f;
                    popSource.PlayOneShot(clip, engineProfile.antiLag ? .9f : .65f);
                }
            }
            popSequence++;
            pendingPops--;
            // Bounded, non-uniform ignition packets, never an idle timer.
            popDelay = popSequence % 2 == 0 ? .105f : .075f;
        }
        float boostDrive = Mathf.Max(load, demand * .88f * (car.IsShifting ? car.ShiftTorque : 1f));
        float target = engineProfile.turbocharged && loaded
            ? boostDrive * Mathf.InverseLerp(engineProfile.boostRpm.x, engineProfile.boostRpm.y, Rpm)
                * Mathf.InverseLerp(3f, 12f, speed) : 0f;
        float previousBoost = Boost;
        Boost = Follow(Boost, target, 1f / Mathf.Max(.05f,
            target > Boost ? engineProfile.spoolSeconds : engineProfile.bleedSeconds), dt);
        if (spoolSource != null)
        {
            // Pressure is not spool activity. A held boost value used to leave
            // the compressor recording looping over the entire run. Only a
            // pressure rise or accelerating engine excites this quiet layer.
            float pressureRise = Mathf.Max(0f, Boost - previousBoost) / Mathf.Max(.001f, dt);
            float rpmRise = Mathf.Max(0f, audibleRpm - previousSpoolRpm) / Mathf.Max(.001f, dt);
            float activity = loaded && !car.IsShifting && demand > .2f
                ? Mathf.Clamp01(pressureRise * 1.5f + rpmRise / 5000f) : 0f;
            spoolActivity = Follow(spoolActivity, activity, activity > spoolActivity ? 14f : 8f, dt);
            if (activity == 0f && spoolActivity < .001f) spoolActivity = 0f;
            SetVoice(spoolSource, engineProfile.spoolVolume * Boost * spoolActivity * demand,
                Mathf.Lerp(.74f, 1.4f, Boost), dt);
        }
        previousSpoolRpm = audibleRpm;
        previousGear = Gear;
    }

    private void UpdateHandbrakeDetonation()
    {
        if (handbrakeDetonationSource == null) return;
        // One-shots run in real time, but Track pauses their AudioSources.
        HandbrakeDetonationRemaining = Mathf.Max(0f, HandbrakeDetonationRemaining - Time.unscaledDeltaTime);
        if (!car.IsHandbraking)
        {
            handbrakeDetonationPlayed = false;
            return;
        }
        if (handbrakeDetonationPlayed || !car.IsArcadeDrifting || car.SpeedKmh < 5f || car.GroundedFraction < .5f)
            return;

        // Rearm on release without interrupting the clip. A new press can
        // play another one-shot without restarting the previous one.
        handbrakeDetonationPlayed = true;
        handbrakeDetonationSource.volume = masterVolume * handbrakeDetonationVolume;
        handbrakeDetonationSource.PlayOneShot(handbrakeDetonationSource.clip);
        HandbrakeDetonationRemaining = handbrakeDetonationSource.clip.length / handbrakeDetonationSource.pitch;
        HandbrakeDetonationSequence++;
    }

    private static float Follow(float current, float target, float rate, float dt)
        => Mathf.Lerp(current, target, 1f - Mathf.Exp(-rate * dt));

    private void SetVoice(AudioSource source, float volume, float pitch, float dt)
    {
        float targetVolume = Mathf.Clamp01(volume * masterVolume);
        // Symmetric response avoids a loudness bump when one layer fades in
        // faster than the other fades out.
        source.volume = Mathf.Lerp(source.volume, targetVolume, 1f - Mathf.Exp(-32f * dt));
        // Calibrate all loops against the same engine RPM; do not clamp each
        // recording to a different apparent idle speed.
        source.pitch = Mathf.Clamp(pitch, 0.15f, 3f);
    }

    private void StopEngine()
    {
        foreach (AudioSource source in sources)
            source.Stop();
        pendingPops = 0;
        releaseArmed = false;
        Boost = 0f;
        HandbrakeDetonationRemaining = 0f;
        started = paused = false;
    }

    private void OnDisable()
    {
        StopEngine();
    }

    private void OnDestroy()
    {
        foreach (AudioClip prepared in loopClips.Values)
            if (prepared != null)
                Release(prepared);
        foreach (AudioSource source in sources)
            if (source != null)
                Release(source.gameObject);
    }

    private void Release(Object ownedObject)
    {
        if (Application.isPlaying)
            Destroy(ownedObject);
        else
            DestroyImmediate(ownedObject);
    }
}
