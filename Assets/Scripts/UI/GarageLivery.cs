using UnityEngine;

public static class GarageLivery
{
    private static readonly string[] RedOptions = { "FACTORY", "RALLY STRIPE", "RED SLASH" };
    private static readonly string[] TofuOptions = { "FACTORY", "SAKURA 07", "INK DRAGON" };
    private static readonly string[] BmwOptions = { "FACTORY", "GTR BLUE & SILVER" };
    private static readonly string[] RoadsterOptions = { "FACTORY", "FLAME 07" };
    private static readonly int Variant = Shader.PropertyToID("_GarageLivery");
    private static readonly int Region = Shader.PropertyToID("_GaragePaintRegion");
    private static readonly int Projection = Shader.PropertyToID("_GaragePaintProjection");
    private static readonly int WrapMap = Shader.PropertyToID("_GarageWrapMap");
    private static readonly int WrapBounds = Shader.PropertyToID("_GarageWrapBounds");
    private static readonly int WrapHeight = Shader.PropertyToID("_GarageWrapHeight");
    private const string Prefix = "Garage.Livery.";
    private static Texture2D atlas;

    public static Texture2D Atlas => atlas ? atlas : atlas = Resources.Load<Texture2D>("Liveries/ChasingHorizonWraps");

    public static string[] Options(GarageCar car) => car switch
    {
        GarageCar.Tofu86 => TofuOptions,
        GarageCar.BmwM3 => BmwOptions,
        GarageCar.Roadster => RoadsterOptions,
        _ => RedOptions
    };

    public static Color FactoryColor(GarageCar car) => car switch
    {
        GarageCar.Tofu86 => new Color32(229, 224, 206, 255),
        GarageCar.BmwM3 => new Color32(68, 77, 82, 255),
        GarageCar.Roadster => new Color32(60, 100, 149, 255),
        _ => new Color32(195, 52, 48, 255)
    };

    public static int Get(GarageCar car) =>
        Mathf.Clamp(PlayerPrefs.GetInt(Prefix + car, 0), 0, Options(car).Length - 1);

    public static void Save(GarageCar car, int style)
    {
        PlayerPrefs.SetInt(Prefix + car, Mathf.Clamp(style, 0, Options(car).Length - 1));
        PlayerPrefs.Save();
    }

    // Shader styles 1 and 2 are the existing Red Coupe graphics; 3–6 are atlas rows.
    public static int VisualStyle(GarageCar car, int option) => option <= 0 ? 0 : car switch
    {
        GarageCar.Tofu86 => option == 1 ? 3 : 4,
        GarageCar.BmwM3 => 5,
        GarageCar.Roadster => 6,
        _ => option
    };

    public static Rect SwatchRect(int style)
    {
        float y = (6 - style) * .25f;
        return style switch
        {
            3 => new Rect(.071f, y + .009f, .245f, .204f),
            4 => new Rect(.13f, y + .037f, .24f, .189f),
            5 => new Rect(.064f, y + .005f, .35f, .24f),
            _ => new Rect(.082f, y + .007f, .34f, .236f)
        };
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
        int visual = VisualStyle(type, Mathf.Clamp(style, 0, Options(type).Length - 1));
        // Half-width, side-art base height, rear and nose in car-local units.
        var bounds = type switch
        {
            GarageCar.Tofu86 => new Vector4(.56f, .045f, -1.327f, 1.349f),
            GarageCar.BmwM3 => new Vector4(.58f, .055f, -1.416f, 1.431f),
            GarageCar.Roadster => new Vector4(.677f, .068f, -1.294f, 1.408f),
            _ => Vector4.zero
        };
        int count = type == GarageCar.Tofu86 ? renderer.sharedMaterials.Length : 1;
        for (int i = 0; i < count; i++)
        {
            renderer.GetPropertyBlock(properties, i);
            properties.SetFloat(Variant, visual);
            properties.SetVector(Region, region);
            properties.SetVector(WrapBounds, bounds);
            // The Tofu door skin is much lower than the roof; fit the art to the skin.
            properties.SetFloat(WrapHeight, type == GarageCar.Tofu86 ? .335f : .65f);
            if (visual >= 3 && Atlas) properties.SetTexture(WrapMap, Atlas);
            properties.SetMatrix(Projection, car.worldToLocalMatrix * renderer.transform.localToWorldMatrix);
            renderer.SetPropertyBlock(properties, i);
        }
    }
}
