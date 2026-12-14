using UnityEngine;

public static class GarageBodyKit
{
    public const int Factory = 0;
    public const int Widebody = 1;
    public const int Count = 2;
    private const string Prefix = "Garage.BodyKit.";
    private const string Resource = "Garage/RedCoupeWidebody";
    private static RedCoupeBodyKitDefinition definition;

    public static bool Supports(GarageCar car) => car == GarageCar.RedCoupe;
    public static int Clamp(int option) => Mathf.Clamp(option, Factory, Widebody);
    public static string Name(int option) => Clamp(option) == Widebody ? "RIVETED WIDEBODY" : "FACTORY";
    public static int Get(GarageCar car) => Supports(car) ? Clamp(PlayerPrefs.GetInt(Prefix + car, Factory)) : Factory;

    public static void Save(GarageCar car, int option)
    {
        if (!Supports(car)) return;
        PlayerPrefs.SetInt(Prefix + car, Clamp(option));
        PlayerPrefs.Save();
    }

    public static bool Apply(Transform car, GarageCar type, int option)
    {
        if (!car || !Supports(type)) return false;
        option = Clamp(option);
        var visual = car.GetComponent<RedCoupeBodyKitVisual>();
        if (!visual && option == Factory) return true;
        if (!visual)
        {
            if (!definition) definition = Resources.Load<RedCoupeBodyKitDefinition>(Resource);
            if (!definition)
            {
                Debug.LogError("Red Coupe body kit definition is missing: Resources/" + Resource, car);
                return false;
            }
            visual = car.gameObject.AddComponent<RedCoupeBodyKitVisual>();
            if (!visual.Initialize(definition))
            {
                Object.Destroy(visual);
                return false;
            }
        }
        if (!visual.IsInitialized) return false;
        visual.SetWidebody(option == Widebody);
        return true;
    }
}
