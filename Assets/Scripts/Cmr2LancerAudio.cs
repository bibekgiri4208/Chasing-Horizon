using System.Collections.Generic;
using UnityEngine;

// Reads the controller's engine state; never runs a second drivetrain or changes physics.
[DisallowMultipleComponent]
[DefaultExecutionOrder(50)]
[RequireComponent(typeof(ArcadeCarController))]
public sealed class Cmr2LancerAudio : MonoBehaviour
{
    [Header("Continuous engine loops")]
    [SerializeField] private AudioClip frontLow;
    [SerializeField] private AudioClip frontMid;
    [SerializeField] private AudioClip frontHigh;
    [SerializeField] private AudioClip rearLow;
    [SerializeField] private AudioClip rearMid;
    [SerializeField] private AudioClip rearHigh;
    [Tooltip("Choose one recording bank. Do not mix two independently recorded engines.")]
    [SerializeField] private bool useRearBank;

    [Header("Effects (never used as engine/idle loops)")]
    [SerializeField] private AudioClip chatter;
    [SerializeField] private AudioClip whine;

    [Header("Mix")]
    [SerializeField, Range(0f, 1f)] private float masterVolume = 0.85f;
    [SerializeField, Range(0f, 1f)] private float chatterVolume = 0.22f;
    [SerializeField, Range(0f, 1f)] private float whineVolume = 0.035f;
    [SerializeField, Range(0f, 1f)] private float spatialBlend = 1f;
    [Tooltip("Loop-boundary overlap in milliseconds. Original WAVs are unchanged.")]
    [SerializeField, Range(0f, 10f)] private float loopCrossfadeMs = 3f;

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
    private readonly float[] bandWeights = new float[3];
    private ArcadeCarController car;
    private AudioSource whineSource;
    private AudioSource chatterSource;
    private float lastLoad;
    private float chatterCooldown;
    private int resetRevision;
    private bool started;
    private bool paused;

    public float Rpm => car == null ? ArcadeCarController.IdleEngineRpm : car.EngineRpm;
    public int Gear => car == null ? 1 : car.Gear;
    public float Boost { get; private set; }

    private void Awake()
    {
        car = GetComponent<ArcadeCarController>();
        AudioClip[] clips = useRearBank
            ? new[] { rearLow, rearMid, rearHigh }
            : new[] { frontLow, frontMid, frontHigh };
        for (int i = 0; i < engine.Length; i++)
            engine[i] = CreateSource("Engine " + i, clips[i], true);
        whineSource = CreateSource("Transmission", whine, true);
        chatterSource = CreateSource("Throttle-release chatter", null, false);
    }

    private AudioSource CreateSource(string label, AudioClip clip, bool loop)
    {
        GameObject emitter = new GameObject("Lancer Audio - " + label);
        emitter.transform.SetParent(transform, false);
        AudioSource source = emitter.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = loop;
        source.clip = loop ? PrepareLoop(clip) : clip;
        source.volume = 0f;
        source.spatialBlend = spatialBlend;
        source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.minDistance = 5f;
        source.maxDistance = 80f;
        source.priority = loop ? 64 : 80;
        source.reverbZoneMix = 0f;
        sources.Add(source);
        return source;
    }

    private AudioClip PrepareLoop(AudioClip original)
    {
        if (original == null || loopCrossfadeMs <= 0f)
            return original;
        if (loopClips.TryGetValue(original, out AudioClip prepared))
            return prepared;
        if (original.loadState != AudioDataLoadState.Loaded)
            original.LoadAudioData();
        int overlap = Mathf.Clamp(Mathf.RoundToInt(original.frequency * loopCrossfadeMs * 0.001f), 1, original.samples / 4);
        float[] input = new float[original.samples * original.channels];
        if (!original.GetData(input, 0))
        {
            Debug.LogWarning("Cannot prepare Lancer loop: " + original.name + ". Use Decompress On Load.", this);
            return original;
        }
        int frames = original.samples - overlap;
        float[] output = new float[frames * original.channels];
        System.Array.Copy(input, overlap * original.channels, output, 0, output.Length);
        for (int frame = 0; frame < overlap; frame++)
        {
            float blend = frame / (float)Mathf.Max(1, overlap - 1);
            for (int channel = 0; channel < original.channels; channel++)
            {
                int target = (frames - overlap + frame) * original.channels + channel;
                output[target] = Mathf.Lerp(output[target], input[frame * original.channels + channel], blend);
            }
        }
        prepared = AudioClip.Create(original.name + " (seamless)", frames, original.channels, original.frequency, false);
        prepared.SetData(output, 0);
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
        ResetSoundState();
        double startTime = AudioSettings.dspTime + 0.05;
        foreach (AudioSource source in sources)
            if (source.loop && source.clip != null)
                source.PlayScheduled(startTime);
        started = true;
    }

    private void ResetSoundState()
    {
        Boost = lastLoad = chatterCooldown = 0f;
        resetRevision = car.ResetRevision;
        foreach (AudioSource source in sources)
            source.volume = 0f;
        chatterSource.Stop();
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
        float load = car.EngineLoad;
        float speed = Mathf.Abs(car.ForwardSpeedKmh);
        bool reverse = car.ForwardSpeedKmh < -0.5f;
        float limit = reverse ? car.ReverseSpeedKmh : car.TopSpeedKmh;
        float speedFraction = Mathf.Clamp01(speed / Mathf.Max(1f, limit));

        // Release once, and only after the moving car has built boost. No random,
        // periodic, idle, or fictitious gear-shift flutter.
        chatterCooldown = Mathf.Max(0f, chatterCooldown - dt);
        if (lastLoad > 0.4f && load < 0.1f && Boost > 0.2f && speed > 5f && chatterCooldown <= 0f && chatter != null)
        {
            chatterSource.volume = masterVolume * chatterVolume;
            chatterSource.PlayOneShot(chatter, Boost);
            chatterCooldown = Mathf.Max(0.7f, chatter.length * 0.5f);
        }
        float targetBoost = load * Mathf.InverseLerp(2600f, 5500f, Rpm)
            * Mathf.InverseLerp(3f, 12f, speed) * car.GroundedFraction;
        Boost = Mathf.MoveTowards(Boost, targetBoost, dt * (targetBoost > Boost ? 2.5f : 5f));
        lastLoad = load;
        if (speed < 1f && load < 0.1f)
            chatterSource.Stop();

        // Timbre selection is independent from pitch calibration. Adjacent clips
        // must represent the SAME RPM during a crossfade, not an octave apart.
        float lowToMid = Mathf.InverseLerp(lowToMidRpm.x, lowToMidRpm.y, Rpm);
        float midToHigh = Mathf.InverseLerp(midToHighRpm.x, midToHighRpm.y, Rpm);
        bandWeights[0] = Mathf.Sqrt(1f - lowToMid);
        bandWeights[1] = Mathf.Sqrt(lowToMid * (1f - midToHigh));
        bandWeights[2] = Mathf.Sqrt(midToHigh);
        Vector3 sampleRpm = useRearBank ? rearSampleRpm : frontSampleRpm;
        float[] gain = useRearBank ? RearGain : FrontGain;
        float amplitude = Mathf.Lerp(0.30f, 0.95f, load);
        for (int i = 0; i < engine.Length; i++)
            SetVoice(engine[i], amplitude * bandWeights[i] * gain[i], Rpm / Mathf.Max(500f, sampleRpm[i]), dt);

        float transmission = speedFraction * (reverse ? 1.5f : 1f) * Mathf.Lerp(0.6f, 1f, load);
        SetVoice(whineSource, transmission * whineVolume, Mathf.Lerp(0.5f, 1.5f, speedFraction), dt);
    }

    private void SetVoice(AudioSource source, float volume, float pitch, float dt)
    {
        source.volume = Mathf.Lerp(source.volume, Mathf.Clamp01(volume * masterVolume), 1f - Mathf.Exp(-25f * dt));
        // The low engine recording is ~4200 RPM, so 1000 RPM idle needs ~0.24x,
        // not the old 0.5x minimum which forced it to sound like ~2100 RPM.
        source.pitch = Mathf.Clamp(pitch, 0.15f, 3f);
    }

    private void StopEngine()
    {
        foreach (AudioSource source in sources)
            source.Stop();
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
