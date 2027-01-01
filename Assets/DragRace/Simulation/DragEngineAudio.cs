using UnityEngine;
using RB26DETT;

namespace ChasingHorizon.Drag
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class DragEngineAudio : MonoBehaviour
    {
        [Range(0, 1)] public float master = .75f;
        [Range(0, 1)] public float exhaust = .90f, intake = .72f, turbo = .65f;
        public bool flutter = true;
        [System.NonSerialized] public bool freeRoam;
        [Header("Supercharged HEMI V8 mix")]
        [Range(0, 1)] public float hemiExhaust = .86f, hemiIntake = .52f, supercharger = .82f;
        [Header("Tyres and wind")]
        [Range(0, 1)] public float rolling = .35f, wheelspin = .55f, wind = .5f;
        [SerializeField] private AudioClip tyreScrub, tyreSqueal;
        private LiveEngine.Model model;
        public string SelectedModel => model.ToString();
        private volatile LiveEngine engine;
        public string ActiveProfile => engine?.ProfileName;
        public float RenderedRpm => engine?.CurrentRpm ?? 0;
        public float RenderedTurboRelease => engine?.CurrentTurboRelease ?? 0;
        private static bool SilentBatch => Application.isBatchMode &&
            System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-noaudio") >= 0;

        private void OnEnable()
        {
            // A silent batch run has no audio device to supply a sample rate.
            if (SilentBatch) return;
            Configure(false);
            AudioSettings.OnAudioConfigurationChanged += Configure;
        }

        private void Configure(bool changed)
        {
            int rate = AudioSettings.outputSampleRate;
            if (rate > 0) engine = CreateEngine(rate);
        }

        private LiveEngine CreateEngine(int rate)
        {
            var road = SilentBatch ? null : new RoadNoise(rate, ReadLoop(tyreScrub), ReadLoop(tyreSqueal));
            return new LiveEngine(rate, model, road, freeRoam);
        }

        // Both garage tyre loops are mono PCM. Copy them once on the main
        // thread before publishing the new renderer to the audio thread.
        private static (float[] samples, int rate) ReadLoop(AudioClip clip)
        {
            if (!clip || clip.channels != 1 || clip.samples < 2) return default;
            var samples = new float[clip.samples];
            return clip.GetData(samples, 0) ? (samples, clip.frequency) : default;
        }

        // Configure a runtime emitter before enabling it, so the audio thread
        // starts with the selected engine and the garage's tyre recordings.
        public void SelectEngine(DragDrive drive) => SelectEngine(drive, tyreScrub, tyreSqueal);

        public void SelectEngine(DragDrive drive, AudioClip scrub, AudioClip squeal)
        {
            if (model == drive.engine && scrub == tyreScrub && squeal == tyreSqueal) return;
            tyreScrub = scrub;
            tyreSqueal = squeal;
            model = drive.engine;
            if (engine != null) Configure(false);
        }

        public void Follow(DragDrive drive)
            => Follow(drive.Rpm, drive.Throttle, drive.Load, drive.Boost, drive.Shaft, drive.Shifting,
                drive.Limiting, drive.Speed, drive.TreadSpeed, drive.tyreRadius, drive.SpinSpeed);

        public void Follow(float rpm, float throttle, float load, float boost, float shaft,
            bool shifting, bool limiting, float speed, float treadSpeed, float radius, float slip,
            float? benchTwinTurboThrottle = null)
        {
            var live = engine;
            if (live == null) return;
            if (model == LiveEngine.Model.TwinTurboSix)
                live.Mix(master, exhaust, intake, turbo, flutter);
            else if (model == LiveEngine.Model.SuperchargedHemi)
                live.Mix(master, hemiExhaust, hemiIntake, supercharger, false);
            else
                live.Mix(master, flutter); // Keep each bench profile's own balance.
            live.Drive(rpm, throttle, load, boost, shaft, shifting, limiting, benchTwinTurboThrottle);
            live.Road?.Follow(speed, treadSpeed, radius, slip, rolling, wheelspin, wind);
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            var live = engine;
            if (live != null) live.Render(data, channels);
            else System.Array.Clear(data, 0, data.Length);
        }

        private void OnDisable()
        {
            AudioSettings.OnAudioConfigurationChanged -= Configure;
            engine = null;
        }
    }
}
