using UnityEngine;

// Append-only IDs. Performance upgrades are independent of cosmetic Tunes.
public static class GarageEngines
{
    public const int Default = 0, Turbo = 1, Count = 2;
    public const float TurboPower = 1.12f;
    private const string Prefix = "Garage.Engine.";

    public static int Clamp(int option) => Mathf.Clamp(option, Default, Count - 1);
    public static string Name(int option) => Clamp(option) == Turbo ? "TURBO" : "DEFAULT";
    public static float Power(int option) => Clamp(option) == Turbo ? TurboPower : 1f;
    public static int Get(GarageCar car) => Clamp(PlayerPrefs.GetInt(Prefix + car, Default));

    public static void Save(GarageCar car, int option)
    {
        PlayerPrefs.SetInt(Prefix + car, Clamp(option));
        PlayerPrefs.Save();
    }

    public static void Apply(Transform car, int option)
    {
        if (car && car.TryGetComponent<ArcadeCarController>(out var controller))
            controller.EngineUpgrade = Clamp(option);
    }
}
