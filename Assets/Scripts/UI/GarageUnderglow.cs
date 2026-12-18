using UnityEngine;

// Append-only option IDs, saved independently of paint, wheels and body kits.
public static class GarageUnderglow
{
    public const int Off = 0;
    public const int Count = 10;
    private const string Prefix = "Garage.Underglow.";
    private static readonly string[] Names = {
        "OFF", "ICE WHITE", "CYAN", "ELECTRIC BLUE", "ULTRAVIOLET",
        "HOT PINK", "RED", "ORANGE", "GOLD", "NEON GREEN"
    };
    private static readonly Color32[] Colors = {
        new(39, 45, 53, 255), new(212, 237, 255, 255), new(0, 225, 255, 255),
        new(32, 86, 255, 255), new(132, 44, 255, 255), new(255, 24, 160, 255),
        new(255, 28, 38, 255), new(255, 104, 12, 255), new(255, 210, 30, 255),
        new(52, 255, 76, 255)
    };

    public static int Clamp(int option) => Mathf.Clamp(option, Off, Count - 1);
    public static string Name(int option) => Names[Clamp(option)];
    public static Color ColorFor(int option) => Colors[Clamp(option)];
    public static int Get(GarageCar car) => Clamp(PlayerPrefs.GetInt(Prefix + car, Off));

    public static void Save(GarageCar car, int option)
    {
        PlayerPrefs.SetInt(Prefix + car, Clamp(option));
        PlayerPrefs.Save();
    }

    public static bool Apply(Transform car, int option)
    {
        if (!car) return false;
        option = Clamp(option);
        var visual = car.GetComponent<CarUnderglow>();
        if (!visual && option == Off) return true;
        if (!visual) visual = car.gameObject.AddComponent<CarUnderglow>();
        return visual.SetOption(option);
    }
}
