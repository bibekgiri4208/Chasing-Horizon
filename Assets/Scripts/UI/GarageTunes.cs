using UnityEngine;

// Append-only IDs; tuning is cosmetic and saved independently for each car.
public static class GarageTunes
{
    public const int Default = 0;
    public const int Drift = 1;
    public const int Count = 2;
    private const string Prefix = "Garage.Tunes.";

    public static int Clamp(int option) => Mathf.Clamp(option, Default, Drift);
    public static string Name(int option) => Clamp(option) == Drift ? "DRIFT TUNE" : "DEFAULT";
    public static int Get(GarageCar car) => Clamp(PlayerPrefs.GetInt(Prefix + car, Default));

    public static void Save(GarageCar car, int option)
    {
        PlayerPrefs.SetInt(Prefix + car, Clamp(option));
        PlayerPrefs.Save();
    }

    public static Quaternion WheelRotation(int option, int wheel)
    {
        if (Clamp(option) == Default) return Quaternion.identity;
        // Pronounced inward stance, with stronger negative camber up front.
        float degrees = wheel < 2 ? 10f : 8f;
        return Quaternion.AngleAxis(degrees * (wheel % 2 == 0 ? -1f : 1f), Vector3.forward);
    }

    public static bool Apply(Transform car, int option)
    {
        if (!car) return false;
        option = Clamp(option);
        var controller = car.GetComponent<ArcadeCarController>();
        if (controller)
        {
            // Leave the authored mounts and suspension measurements untouched.
            controller.VisualTune = option;
            return true;
        }
        var visual = car.GetComponent<CarTuneVisual>();
        if (!visual && option == Default) return true;
        if (!visual) visual = car.gameObject.AddComponent<CarTuneVisual>();
        return visual.SetOption(option);
    }
}
