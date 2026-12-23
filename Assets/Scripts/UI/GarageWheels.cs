using UnityEngine;

// Append-only IDs: each car keeps its own equipped design.
public static class GarageWheels
{
    public const int Factory = 0;
    public const int Count = 17;
    private const string Prefix = "Garage.Wheels.";
    private static readonly string[] Names = {
        "FACTORY", "6-SPOKE", "5-SPOKE DEEP", "MESH", "TE37 STYLE",
        "Y-SPOKE", "8-SPOKE", "DISH", "TURBINE",
        "3-SPOKE RETRO", "4-SPOKE CROSS", "4-PETAL", "3-PIECE 4-SPOKE",
        "TRIANGLE 5-SPOKE", "STAR 5-SPOKE", "SLOTTED 12", "DOUBLE 3-SPOKE"
    };
    // Compact UI labels do not rename model assets or change saved option IDs.
    private static readonly string[] Labels = {
        "STOCK", "6-SPOKE", "DEEP 5", "MESH", "TE37",
        "SPLIT Y", "8-SPOKE", "DISH", "TURBINE",
        "RETRO 3", "CROSS 4", "4-PETAL", "3-PIECE",
        "TRI 5", "STAR 5", "SLOT 12", "TWIN 3"
    };
    private static DriftWheelDefinition definition;
    private static readonly float[] Recesses = {
        0, .14f, .28f, .12f, .08f, .13f, .10f, .18f, .12f,
        .14f, .12f, .16f, .12f, .14f, .13f, .16f, .12f
    };

    public static int Clamp(int option) => Mathf.Clamp(option, 0, Count - 1);
    public static string Name(int option) => Names[Clamp(option)];
    public static string Label(int option) => Labels[Clamp(option)];
    public static float HubRecess(int option) => Recesses[Clamp(option)];
    public static int Get(GarageCar car) => Clamp(PlayerPrefs.GetInt(Prefix + car, Factory));

    public static void Save(GarageCar car, int option)
    {
        PlayerPrefs.SetInt(Prefix + car, Clamp(option));
        PlayerPrefs.Save();
    }

    public static bool Apply(Transform car, int option)
    {
        if (!car) return false;
        option = Clamp(option);
        var visual = car.GetComponent<DriftWheelVisual>();
        if (!visual && option == Factory) return true;
        if (!visual)
        {
            if (!definition) definition = Resources.Load<DriftWheelDefinition>("Garage/DriftWheels");
            if (!definition)
            {
                Debug.LogError("Missing Resources/Garage/DriftWheels wheel pack.", car);
                return false;
            }
            visual = car.gameObject.AddComponent<DriftWheelVisual>();
            if (!visual.Initialize(definition))
            {
                if (Application.isPlaying) Object.Destroy(visual);
                else Object.DestroyImmediate(visual);
                return false;
            }
        }
        return visual.SetOption(option);
    }
}
