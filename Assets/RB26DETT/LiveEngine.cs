namespace RB26DETT
{
    // The mixer only reads scalar targets. Never touch the vehicle or any Unity
    // object on the audio thread, even if the scene unloads during a buffer.
    public sealed class LiveEngine
    {
        public enum Model { TwinTurboSix, SuperchargedHemi, TurboFour, CrossPlaneV8, CommonPinV10, Blacktop, FlatSix }

        private readonly Controls controls = new Controls { Running = true };
        private readonly EngineSynth synth;
        internal volatile float Rpm = 900, Boost, Shaft, TurboThrottle = -1;
        internal volatile bool Shifting, Cut;
        internal bool UseBenchTurbos => TurboThrottle >= 0;
        internal bool FreeRoam { get; }

        public string ProfileName => controls.Profile.Name;
        public float CurrentRpm => synth.CurrentRpm;
        public float CurrentTurboRelease => synth.TurboReleaseLevel;
        public RoadNoise Road { get; }

        public LiveEngine(int sampleRate, Model model = Model.TwinTurboSix, RoadNoise road = null, bool freeRoam = false)
        {
            Road = road;
            FreeRoam = freeRoam;
            controls.Profile = model switch
            {
                Model.TwinTurboSix => controls.Six,
                Model.SuperchargedHemi => controls.Hemi,
                Model.TurboFour => controls.Four,
                Model.CrossPlaneV8 => controls.Eight,
                Model.CommonPinV10 => controls.Ten,
                Model.Blacktop => controls.Blacktop,
                Model.FlatSix => controls.Gt3,
                _ => throw new System.ArgumentOutOfRangeException(nameof(model))
            };
            if (freeRoam)
            {
                // The chase position hears the outlet more directly than the
                // valve train. Reduce ringing and retain cylinder variation.
                var profile = controls.Profile;
                profile.Mechanical *= .64f;
                profile.Combustion *= .82f;
                profile.Reflection *= .72f;
                profile.Variation *= 1.32f;
                profile.Edge *= .87f;
            }
            Rpm = controls.Profile.Idle;
            synth = new EngineSynth(sampleRate, controls, this);
        }

        public void Drive(float rpm, float throttle, float load, float boostBar, float shaft,
            bool shifting, bool cut, float? benchTwinTurboThrottle = null)
        {
            Shifting = shifting;
            Cut = cut;
            Rpm = rpm;
            // The test bench holds roller load steady through a shift. The
            // valve closure alone unloads its two independent compressors.
            TurboThrottle = controls.Profile.TwinTurbo ? benchTwinTurboThrottle ?? -1 : -1;
            controls.Load = UseBenchTurbos ? Controls.DefaultLoad : load;
            controls.Throttle = throttle;
            Boost = boostBar;
            Shaft = shaft;
        }

        public void Mix(float volume, bool flutter)
        {
            controls.Master = volume;
            controls.Profile.ReleaseFx = controls.Profile.Turbocharged && flutter;
        }

        public void Mix(float volume, float exhaust, float intake, float turbo, bool flutter)
        {
            Mix(volume, flutter);
            var profile = controls.Profile;
            profile.Exhaust = exhaust;
            profile.Intake = intake;
            profile.Charger = turbo;
        }

        public void Render(float[] data, int channels) => synth.Render(data, channels);
    }
}
