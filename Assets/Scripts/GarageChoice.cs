using UnityEngine;

// Stable IDs rather than a scene object name or a hierarchy index.
public enum GarageCar { RedCoupe, Tofu86, BmwM3, Roadster, LancerEvo, Skyline, Syclone, Peugeot, Wrangler, Porsche911, DodgeViper }

public static class GarageChoice
{
    private const string Key = "Garage.SelectedCar";
    public static GarageCar Selected => PlayerPrefs.GetString(Key, "red-coupe") switch
    {
        "tofu86" => GarageCar.Tofu86,
        "bmw-m3" => GarageCar.BmwM3,
        "roadster" => GarageCar.Roadster,
        "lancer-evo" => GarageCar.LancerEvo,
        "skyline" => GarageCar.Skyline,
        "syclone" => GarageCar.Syclone,
        "peugeot" => GarageCar.Peugeot,
        "wrangler" => GarageCar.Wrangler,
        "porsche-911" => GarageCar.Porsche911,
        "dodge-viper" => GarageCar.DodgeViper,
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
            GarageCar.Skyline => "skyline",
            GarageCar.Syclone => "syclone",
            GarageCar.Peugeot => "peugeot",
            GarageCar.Wrangler => "wrangler",
            GarageCar.Porsche911 => "porsche-911",
            GarageCar.DodgeViper => "dodge-viper",
            _ => "red-coupe"
        });
        PlayerPrefs.Save();
    }
}
