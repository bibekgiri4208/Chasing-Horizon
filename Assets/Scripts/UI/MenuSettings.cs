using UnityEngine;

internal static class MenuSettings
{
    private const string VolumeKey = "Menu.MasterVolume";
    private const string FullscreenKey = "Menu.Fullscreen";

    public static float Volume => Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, .8f));
    public static bool Fullscreen => PlayerPrefs.GetInt(FullscreenKey, Screen.fullScreen ? 1 : 0) != 0;

    public static void Apply()
    {
        AudioListener.volume = Volume;
        if (Screen.fullScreen != Fullscreen) Screen.fullScreen = Fullscreen;
    }

    public static void SetVolume(float value)
    {
        value = Mathf.Clamp01(value);
        AudioListener.volume = value;
        PlayerPrefs.SetFloat(VolumeKey, value);
    }

    public static void SetFullscreen(bool value)
    {
        Screen.fullScreen = value;
        PlayerPrefs.SetInt(FullscreenKey, value ? 1 : 0);
    }

    public static string Percent(float value) => Mathf.RoundToInt(value * 100f) + "%";
}
