using UnityEngine;

public static class GarageLivery
{
    public const int Count = 7;
    public const int Factory = 0;
    public static readonly int Enabled = Shader.PropertyToID("_GaragePaintEnabled");
    public static readonly int PaintColor = Shader.PropertyToID("_GaragePaintColor");
    private static readonly int Region = Shader.PropertyToID("_GaragePaintRegion");
    private static readonly int LowerPanels = Shader.PropertyToID("_GaragePaintLowerPanels");
    private static readonly int Projection = Shader.PropertyToID("_GaragePaintProjection");
    // Legacy livery indices referred to removed graphics. Keep those saves
    // from silently becoming unrelated colors; default them to Factory.
    private const string Prefix = "Garage.Paint.";

    private static readonly string[] Names = { "FACTORY", "WHITE", "BLACK", "RED", "BLUE", "ORANGE", "PINK" };
    private static readonly Color32[] Colors =
    {
        default, new(245, 245, 241, 255), new(30, 32, 38, 255), new(224, 42, 50, 255),
        new(44, 104, 219, 255), new(251, 126, 29, 255), new(242, 107, 166, 255)
    };

    public static string Name(int option) => Names[Clamp(option)];
    public static int Clamp(int option) => Mathf.Clamp(option, Factory, Count - 1);

    public static Color ColorFor(GarageCar car, int option) => option != Factory ? Colors[Clamp(option)] : car switch
    {
        GarageCar.Tofu86 => new Color32(229, 224, 206, 255),
        GarageCar.BmwM3 => new Color32(68, 77, 82, 255),
        GarageCar.Roadster => new Color32(60, 100, 149, 255),
        GarageCar.LancerEvo => new Color32(44, 104, 219, 255),
        _ => new Color32(195, 52, 48, 255)
    };

    public static int Get(GarageCar car) => Clamp(PlayerPrefs.GetInt(Prefix + car, Factory));

    public static void Save(GarageCar car, int option)
    {
        PlayerPrefs.SetInt(Prefix + car, Clamp(option));
        PlayerPrefs.Save();
    }

    public static void Apply(Transform car, GarageCar type, int option)
    {
        var body = car ? car.Find("Car body") : null;
        if (!body) return;
        var renderer = (body.Find("Body") ?? body).GetComponent<MeshRenderer>();
        if (!renderer) return;
        var region = type switch
        {
            GarageCar.Tofu86 => new Vector4(.004f, .255f, .371f, .996f),
            GarageCar.BmwM3 => new Vector4(.004f, .132f, .996f, .996f),
            GarageCar.Roadster => new Vector4(.112f, .113f, .996f, .996f),
            GarageCar.LancerEvo => new Vector4(.004f, .132f, .996f, .996f),
            _ => new Vector4(.004f, .254f, .746f, .996f)
        };
        option = Clamp(option);
        var properties = new MaterialPropertyBlock();
        var projection = car.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
        int count = type == GarageCar.Tofu86 ? renderer.sharedMaterials.Length : 1;
        for (int i = 0; i < count; i++)
        {
            renderer.GetPropertyBlock(properties, i);
            properties.SetFloat(Enabled, option == Factory ? 0f : 1f);
            properties.SetVector(Region, region);
            properties.SetFloat(LowerPanels, type == GarageCar.Tofu86 ? 1f : 0f);
            properties.SetColor(PaintColor, ColorFor(type, option));
            properties.SetMatrix(Projection, projection);
            renderer.SetPropertyBlock(properties, i);
        }
    }
}
