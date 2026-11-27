using UnityEngine;

public static class GarageLivery
{
    public static readonly string[] Names = { "FACTORY", "RALLY STRIPE", "RED SLASH" };
    private static readonly int Variant = Shader.PropertyToID("_GarageLivery");
    private static readonly int Region = Shader.PropertyToID("_GaragePaintRegion");
    private static readonly int Projection = Shader.PropertyToID("_GaragePaintProjection");
    private const string Prefix = "Garage.Livery.";

    public static int Get(GarageCar car) => Mathf.Clamp(PlayerPrefs.GetInt(Prefix + car, 0), 0, Names.Length - 1);

    public static void Save(GarageCar car, int style)
    {
        PlayerPrefs.SetInt(Prefix + car, Mathf.Clamp(style, 0, Names.Length - 1));
        PlayerPrefs.Save();
    }

    public static void Apply(Transform car, GarageCar type, int style)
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
            _ => new Vector4(.004f, .254f, .746f, .996f)
        };
        var properties = new MaterialPropertyBlock();
        int count = type == GarageCar.Tofu86 ? renderer.sharedMaterials.Length : 1;
        for (int i = 0; i < count; i++)
        {
            renderer.GetPropertyBlock(properties, i);
            properties.SetFloat(Variant, style);
            properties.SetVector(Region, region);
            properties.SetMatrix(Projection, car.worldToLocalMatrix * renderer.transform.localToWorldMatrix);
            renderer.SetPropertyBlock(properties, i);
        }
    }
}
