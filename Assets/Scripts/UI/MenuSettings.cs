using UnityEngine;

internal static partial class MenuSettings
{
    private const string VolumeKey = "Menu.MasterVolume";
    private const string FullscreenKey = "Menu.Fullscreen";
    private const string FirstPersonKey = "Driving.FirstPerson";

    public static float Volume => Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, .8f));
    public static bool Fullscreen => Screen.fullScreen;
    public static bool FirstPerson => PlayerPrefs.GetInt(FirstPersonKey, 0) != 0;

    public static void Apply()
    {
        AudioListener.volume = Volume;
    }

    public static void SetVolume(float value)
    {
        value = Mathf.Clamp01(value);
        AudioListener.volume = value;
        PlayerPrefs.SetFloat(VolumeKey, value);
    }

    public static void SetFullscreen(bool value)
    {
        var display = DisplayMode.Current;
        display.mode = value ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
        display.Apply();
        display.Save();
    }

    public static void SetFirstPerson(bool value)
    {
        PlayerPrefs.SetInt(FirstPersonKey, value ? 1 : 0);
        if (Camera.main && Camera.main.TryGetComponent(out RacingChaseCamera chase))
            chase.SetFirstPerson(value);
    }

    public static string Percent(float value) => Mathf.RoundToInt(value * 100f) + "%";

    internal struct DisplayMode
    {
        private const string Key = "Display.v1";
        public FullScreenMode mode;
        public Vector2Int size;
        public static DisplayMode Current => new()
        {
            mode = Screen.fullScreenMode, size = new Vector2Int(Screen.width, Screen.height)
        };

        public static readonly FullScreenMode[] Modes = Application.platform == RuntimePlatform.WindowsPlayer ||
            Application.platform == RuntimePlatform.WindowsEditor
            ? new[] { FullScreenMode.Windowed, FullScreenMode.FullScreenWindow, FullScreenMode.ExclusiveFullScreen }
            : new[] { FullScreenMode.FullScreenWindow, FullScreenMode.Windowed };

        public static string ModeName(FullScreenMode mode) => mode switch
        {
            FullScreenMode.ExclusiveFullScreen => "Exclusive Fullscreen",
            FullScreenMode.Windowed => "Windowed",
            _ => "Borderless"
        };

        public static System.Collections.Generic.List<Vector2Int> Resolutions()
        {
            var result = new System.Collections.Generic.List<Vector2Int>();
            foreach (var res in Screen.resolutions)
            {
                var size = new Vector2Int(res.width, res.height);
                if (size.x > 0 && size.y > 0 && !result.Contains(size)) result.Add(size);
            }
            result.Sort((a, b) => a.x == b.x ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            return result;
        }

        public static string Label(Vector2Int size)
        {
            int a = size.x, b = size.y;
            while (b > 0) (a, b) = (b, a % b);
            string ratio = a > 0 ? $"{size.x / a}:{size.y / a}" : "";
            if (ratio == "8:5") ratio = "16:10";
            return $"{size.x} × {size.y} ({ratio})";
        }

        public void Apply() => Screen.SetResolution(size.x, size.y, mode);

        public void Save()
        {
            PlayerPrefs.SetInt(FullscreenKey, mode == FullScreenMode.Windowed ? 0 : 1);
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }

        public static void Restore()
        {
            if (Application.isEditor) return; // The Game view owns its window.
            if (!PlayerPrefs.HasKey(Key))
            {
                if (PlayerPrefs.HasKey(FullscreenKey)) SetFullscreen(PlayerPrefs.GetInt(FullscreenKey) != 0);
                return;
            }
            DisplayMode saved;
            try { saved = JsonUtility.FromJson<DisplayMode>(PlayerPrefs.GetString(Key)); }
            catch (System.ArgumentException) { return; }
            bool validWindow = saved.mode == FullScreenMode.Windowed && saved.size.x > 0 && saved.size.y > 0 &&
                saved.size.x <= Screen.currentResolution.width && saved.size.y <= Screen.currentResolution.height;
            if (System.Array.IndexOf(Modes, saved.mode) < 0 || (!validWindow && !Resolutions().Contains(saved.size)))
            {
                var desktop = Screen.currentResolution;
                saved = new DisplayMode { mode = FullScreenMode.FullScreenWindow,
                    size = new Vector2Int(desktop.width, desktop.height) };
            }
            if (saved.size != Current.size || saved.mode != Current.mode) saved.Apply();
        }
    }
}
