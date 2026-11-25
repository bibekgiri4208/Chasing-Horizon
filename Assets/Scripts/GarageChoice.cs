using UnityEngine;

// Stable IDs rather than a scene object name or a hierarchy index.
public enum GarageCar { RedCoupe, Tofu86 }

public static class GarageChoice
{
    private const string Key = "Garage.SelectedCar";
    public static GarageCar Selected => PlayerPrefs.GetString(Key, "red-coupe") == "tofu86"
        ? GarageCar.Tofu86 : GarageCar.RedCoupe;

    public static void Equip(GarageCar car)
    {
        PlayerPrefs.SetString(Key, car == GarageCar.Tofu86 ? "tofu86" : "red-coupe");
        PlayerPrefs.Save();
    }
}
