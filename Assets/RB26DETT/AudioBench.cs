using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RB26DETT
{
    [RequireComponent(typeof(AudioSource))]
    public sealed class AudioBench : MonoBehaviour
    {
        private readonly Controls controls = new Controls();
        private volatile EngineSynth synth;
        private BenchPanel panel;

        private void OnEnable()
        {
            Configure(false);
            AudioSettings.OnAudioConfigurationChanged += Configure;
        }

        private void Configure(bool deviceChanged)
        {
            int rate = AudioSettings.outputSampleRate;
            if (rate > 0) synth = new EngineSynth(rate, controls);
        }

        private void OnDisable()
        {
            AudioSettings.OnAudioConfigurationChanged -= Configure;
            synth = null;
        }

        private void Start()
        {
            panel = new BenchPanel(transform, controls);
        }

        private void Update()
        {
            Keyboard keys = Keyboard.current;
            if (keys != null)
            {
                if (keys.digit1Key.wasPressedThisFrame) panel.SelectProfile(controls.Six);
                if (keys.digit2Key.wasPressedThisFrame) panel.SelectProfile(controls.Eight);
                if (keys.digit3Key.wasPressedThisFrame) panel.SelectProfile(controls.Hemi);
                if (keys.digit4Key.wasPressedThisFrame) panel.SelectProfile(controls.Ten);
                if (keys.digit5Key.wasPressedThisFrame) panel.SelectProfile(controls.Four);
                if (keys.digit6Key.wasPressedThisFrame) panel.SelectProfile(controls.Blacktop);
                if (keys.digit7Key.wasPressedThisFrame) panel.SelectProfile(controls.Gt3);
                if (keys.wKey.wasPressedThisFrame) panel.ToggleWhineTest();
                if (keys.aKey.wasPressedThisFrame) controls.Mode = BenchMode.Auto;
                if (keys.mKey.wasPressedThisFrame) controls.Mode = BenchMode.Manual;
                if (keys.nKey.wasPressedThisFrame) controls.Mode = BenchMode.Neutral;
                EngineSynth renderer = synth;
                if (renderer != null && !renderer.Shifting)
                {
                    if (keys.qKey.wasPressedThisFrame && renderer.Gear > 1) controls.RequestShift(-1);
                    if (keys.eKey.wasPressedThisFrame && renderer.Gear < 6) controls.RequestShift(1);
                }
            }
            panel.Update(synth, keys != null && keys.spaceKey.isPressed, keys != null && keys.sKey.isPressed);
        }

        // A clipless source with a first filter is a Unity audio generator.
        private void OnAudioFilterRead(float[] data, int channels)
        {
            EngineSynth renderer = synth;
            if (renderer != null) renderer.Render(data, channels);
            else Array.Clear(data, 0, data.Length);
        }
    }
}
