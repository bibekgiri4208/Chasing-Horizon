using UnityEngine;

namespace ChasingHorizon.Drag
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class DragEngineAudio : MonoBehaviour
    {
        [Range(0, 1)] public float master = .75f;
        [Range(0, 1)] public float exhaust = .90f, intake = .72f, turbo = .65f;
        public bool flutter = true;
        [Header("Supercharged HEMI V8 mix")]
        [Range(0, 1)] public float hemiExhaust = .86f, hemiIntake = .52f, supercharger = .82f;
        public bool IsSuperchargedHemi { get; private set; }
        private volatile RB26DETT.LiveEngine engine;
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
            if (rate > 0) engine = new RB26DETT.LiveEngine(rate, IsSuperchargedHemi);
        }

        public void SelectHemi(bool selected)
        {
            if (IsSuperchargedHemi == selected) return;
            IsSuperchargedHemi = selected;
            if (engine != null) Configure(false);
        }

        public void Follow(DragDrive drive)
        {
            var live = engine;
            if (live == null) return;
            live.Mix(master, IsSuperchargedHemi ? hemiExhaust : exhaust,
                IsSuperchargedHemi ? hemiIntake : intake, IsSuperchargedHemi ? supercharger : turbo,
                !IsSuperchargedHemi && flutter);
            live.Drive(drive.Rpm, drive.Throttle, drive.Load, drive.Boost, drive.Shaft, drive.Shifting, drive.Limiting);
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
