using UnityEngine;

public static class GarageLivery
{
    public const int Count = 8;
    public const int Factory = 0;
    public static readonly int Enabled = Shader.PropertyToID("_GaragePaintEnabled");
    public static readonly int PaintColor = Shader.PropertyToID("_GaragePaintColor");
    private static readonly int Region = Shader.PropertyToID("_GaragePaintRegion");
    private static readonly int LowerPanels = Shader.PropertyToID("_GaragePaintLowerPanels");
    private static readonly int Projection = Shader.PropertyToID("_GaragePaintProjection");
    private static readonly int FittedPanel = Shader.PropertyToID("_FittedPanel");
    private static readonly int HoodCenter = Shader.PropertyToID("_HoodCenter");
    private static readonly int HoodExtents = Shader.PropertyToID("_HoodExtents");
    private static readonly int BodyDetailMask = Shader.PropertyToID("_BodyDetailMask");
    // Legacy livery indices referred to removed graphics. Keep those saves
    // from silently becoming unrelated colors; default them to Factory.
    private const string Prefix = "Garage.Paint.";

    private static readonly string[] Names = { "FACTORY", "WHITE", "BLACK", "RED", "BLUE", "ORANGE", "PINK", "GREEN" };
    // The ink shader multiplies these colours by faceted daylight. Keep every
    // solid inside that range so whites and brights do not clip to flat paper,
    // blacks keep their panel shading, and the saturated paints stay car-like.
    private static readonly Color32[] Colors =
    {
        default, new(214, 213, 204, 255), new(58, 64, 70, 255), new(196, 54, 58, 255),
        new(56, 96, 176, 255), new(206, 110, 46, 255), new(206, 98, 146, 255), new(62, 126, 88, 255)
    };

    public static string Name(int option) => Names[Clamp(option)];
    public static int Clamp(int option) => Mathf.Clamp(option, Factory, Count - 1);

    public static Color ColorFor(GarageCar car, int option) => option != Factory ? Colors[Clamp(option)] : car switch
    {
        GarageCar.Tofu86 => new Color32(229, 224, 206, 255),
        GarageCar.BmwM3 => new Color32(68, 77, 82, 255),
        GarageCar.Roadster => new Color32(60, 100, 149, 255),
        GarageCar.LancerEvo => new Color32(44, 104, 219, 255),
        GarageCar.Skyline => new Color32(44, 104, 219, 255),
        GarageCar.Syclone => new Color32(62, 126, 68, 255),
        GarageCar.Peugeot => new Color32(44, 126, 161, 255),
        GarageCar.Wrangler => new Color32(60, 100, 149, 255),
        GarageCar.Porsche911 => new Color32(68, 77, 82, 255),
        GarageCar.DodgeViper => new Color32(195, 52, 48, 255),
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
            GarageCar.Skyline => new Vector4(.004f, .132f, .996f, .996f),
            GarageCar.Syclone => new Vector4(.004f, .132f, .996f, .996f),
            GarageCar.Peugeot => new Vector4(.004f, .132f, .996f, .996f),
            GarageCar.Wrangler => new Vector4(.112f, .113f, .996f, .996f),
            GarageCar.Porsche911 => new Vector4(.004f, .132f, .996f, .996f),
            GarageCar.DodgeViper => new Vector4(.004f, .132f, .996f, .996f),
            _ => new Vector4(.004f, .254f, .746f, .996f)
        };
        option = Clamp(option);
        var properties = new MaterialPropertyBlock();
        var projection = car.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
        var hood = HoodInkBounds(type);
        int count = type == GarageCar.Tofu86 ? renderer.sharedMaterials.Length : 1;
        for (int i = 0; i < count; i++)
        {
            renderer.GetPropertyBlock(properties, i);
            properties.SetFloat(Enabled, option == Factory ? 0f : 1f);
            properties.SetVector(Region, region);
            properties.SetFloat(LowerPanels, type == GarageCar.Tofu86 ? 1f : 0f);
            properties.SetColor(PaintColor, ColorFor(type, option));
            properties.SetMatrix(Projection, projection);
            properties.SetFloat(FittedPanel, 0f);
            properties.SetVector(HoodCenter, hood.center);
            properties.SetVector(HoodExtents, hood.extents);
            renderer.SetPropertyBlock(properties, i);
        }
        var paintRenderers = GarageBodyKit.PaintRenderers(car, type);
        if (paintRenderers == null) return;
        foreach (var part in paintRenderers)
        {
            if (!part) continue;
            // Only slot zero is coachwork. Leave rubber, metal and the black
            // intake/exhaust swatch alone, even where they share the paint material.
            part.GetPropertyBlock(properties, 0);
            properties.SetFloat(Enabled, option == Factory ? 0f : 1f);
            properties.SetVector(Region, region);
            properties.SetFloat(LowerPanels, 0f);
            properties.SetColor(PaintColor, ColorFor(type, option));
            properties.SetMatrix(Projection, car.worldToLocalMatrix * part.transform.localToWorldMatrix);
            ApplyKitProperties(part, properties);
        }
    }

    private static Bounds HoodInkBounds(GarageCar type)
    {
        // Some stamped ribs run past the hinged cut, down to the nose.
        // Follow the painted surface without extending into the grille.
        var hood = EngineBayDefinition.HoodBox(type, GarageBodyKit.Factory);
        switch (type)
        {
            case GarageCar.RedCoupe:
                hood.SetMinMax(new Vector3(-.40f,.24f,.568f), new Vector3(.40f,.55f,1.23f));
                break;
            case GarageCar.Syclone:
                hood.max = new Vector3(.34f,.70f,1.305f);
                break;
            case GarageCar.DodgeViper:
                hood.SetMinMax(new Vector3(-.42f,.375f,.37f), new Vector3(.42f,.60f,1.18f));
                break;
            case GarageCar.Porsche911:
                // Cover both the rear engine lid and the front luggage lid.
                hood.SetMinMax(new Vector3(-.315f,.33f,-1.08f), new Vector3(.315f,.64f,-.55f));
                break;
        }
        return hood;
    }

    internal static void ApplyKitProperties(MeshRenderer part, MaterialPropertyBlock block)
    {
        // Dedicated hood meshes include louvers, scoops and pins that can
        // extend beyond the factory opening or occupy other material slots.
        string meshName = part.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh
            ? filter.sharedMesh.name : string.Empty;
        bool hood = meshName.Contains("Hood");
        block.SetFloat(FittedPanel, meshName.Contains("Riveted Fender") ? 2f : 1f);
        int count = hood ? part.sharedMaterials.Length : 1;
        for (int i = 0; i < count; i++)
        {
            if (i > 0) part.GetPropertyBlock(block, i);
            if (hood) block.SetFloat(BodyDetailMask, 0f);
            part.SetPropertyBlock(block, i);
        }
    }
}
