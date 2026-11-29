using UnityEngine;

// Stable IDs rather than a scene object name or a hierarchy index.
public enum GarageCar { RedCoupe, Tofu86, BmwM3, Roadster, LancerEvo }

public static class GarageChoice
{
    private const string Key = "Garage.SelectedCar";
    public static GarageCar Selected => PlayerPrefs.GetString(Key, "red-coupe") switch
    {
        "tofu86" => GarageCar.Tofu86,
        "bmw-m3" => GarageCar.BmwM3,
        "roadster" => GarageCar.Roadster,
        "lancer-evo" => GarageCar.LancerEvo,
        _ => GarageCar.RedCoupe
    };

    public static void Equip(GarageCar car)
    {
        PlayerPrefs.SetString(Key, car switch
        {
            GarageCar.Tofu86 => "tofu86",
            GarageCar.BmwM3 => "bmw-m3",
            GarageCar.Roadster => "roadster",
            GarageCar.LancerEvo => "lancer-evo",
            _ => "red-coupe"
        });
        PlayerPrefs.Save();
    }
}
