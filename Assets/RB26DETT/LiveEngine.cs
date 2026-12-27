namespace RB26DETT
{
    // The mixer only reads scalar targets. Never touch the vehicle or any Unity
    // object on the audio thread, even if the scene unloads during a buffer.
    public sealed class LiveEngine
    {
        private readonly Controls controls = new Controls { Running = true };
        private readonly EngineSynth synth;
        internal volatile float Rpm = 900, Boost, Shaft;
        internal volatile bool Shifting, Cut;

        public LiveEngine(int sampleRate) => synth = new EngineSynth(sampleRate, controls, this);

        public void Drive(float rpm, float throttle, float load, float boostBar, float shaft,
            bool shifting, bool cut)
        {
            Shifting = shifting;
            Cut = cut;
            Rpm = rpm;
            controls.Load = load;
            controls.Throttle = throttle;
            Boost = boostBar;
            Shaft = shaft;
        }

        public void Mix(float volume, float exhaust, float intake, float turbo, bool flutter)
        {
            controls.Master = volume;
            controls.Six.Exhaust = exhaust;
            controls.Six.Intake = intake;
            controls.Six.Charger = turbo;
            controls.Six.ReleaseFx = flutter;
        }

        public void Render(float[] data, int channels) => synth.Render(data, channels);
    }
}
