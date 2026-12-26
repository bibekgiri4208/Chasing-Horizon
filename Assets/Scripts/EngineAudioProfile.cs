using UnityEngine;

// Authored recordings and mix only. Never changes the drivetrain or its RPM.
[CreateAssetMenu(menuName = "Chasing Horizon/Engine Audio Profile")]
public sealed class EngineAudioProfile : ScriptableObject
{
    [Header("Identity")]
    public string character;
    [Header("Matched-RPM recordings: low / mid / high")]
    public AudioClip low;
    public AudioClip mid;
    public AudioClip high;
    public AudioClip coastLow;
    public AudioClip coastMid;
    public AudioClip coastHigh;
    public Vector3 recordingRpm = new Vector3(2400f, 4000f, 6000f);
    public Vector3 bandGain = new Vector3(.72f, .72f, .72f);
    public Vector2 lowToMid = new Vector2(2300f, 3900f);
    public Vector2 midToHigh = new Vector2(4200f, 6000f);
    public AudioClip idle;
    public float idleRpm = 1800f;
    [Range(0f, 2f)] public float idleGain = .75f;
    public Vector2 idleCrossover = new Vector2(1900f, 2800f);
    [Range(0f, 1f)] public float coastGain = .78f;
    [Range(.01f, .12f)] public float rpmSmoothingSeconds = .035f;
    public Vector2 closedThrottleCutoff = new Vector2(1800f, 4200f);
    public Vector2 openThrottleCutoff = new Vector2(5200f, 10000f);
    [Header("Intake and sustained high-load combustion")]
    public AudioClip intake;
    public Vector3 intakeOffset = new Vector3(0f, .45f, .8f);
    public float intakeRpm = 4800f;
    [Range(0f, .5f)] public float intakeGain = .23f;
    [Range(0f, 1.5f)] public float governorBite = 1f;
    [Header("Forced induction (audio pressure, not gameplay boost)")]
    public bool turbocharged;
    public AudioClip turboSpool;
    public AudioClip boostRelease;
    public Vector2 boostRpm = new Vector2(2500f, 5400f);
    [Min(.05f)] public float spoolSeconds = .42f;
    [Min(.05f)] public float bleedSeconds = .14f;
    [Tooltip("Compressor accent during pressure buildup/acceleration, silent at settled RPM.")]
    [Range(0f, .3f)] public float spoolVolume = .075f;
    [Range(0f, 1f)] public float releaseVolume = .3f;
    [Header("Short, recorded exhaust transients")]
    public AudioClip[] exhaustPops;
    [Range(0f, 1f)] public float popVolume = .28f;
    public bool antiLag;
    [Range(1, 4)] public int liftPopCount = 1;
}
