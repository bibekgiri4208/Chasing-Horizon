using UnityEngine;

// Only copied into the disposable test project, never the real game.
internal static class DesertValidationAudioMute
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Mute()
    {
        AudioListener.pause = true;
        AudioListener.volume = 0;
    }
}
