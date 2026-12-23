using System.Collections.Generic;
using UnityEngine;

public static class GarageBodyKit
{
    public const int Factory = 0;
    public const int Widebody = 1;
    public const int DragSpec = 2;
    public const int AeroStyle = 2; // Skyline's car-specific third slot.
    public const int DriftKing = 2; // Red Coupe's car-specific third slot.
    public const int Count = 3;
    private const string Prefix = "Garage.BodyKit.";
    private const string Resource = "Garage/RedCoupeWidebody";
    private static RedCoupeBodyKitDefinition definition;
    private static RedCoupeBodyKitDefinition driftKingDefinition;
    private static SkylineBodyKitDefinition skylineDefinition;
    private static SkylineBodyKitDefinition skylineAeroDefinition;
    private static RoadsterBodyKitDefinition roadsterDefinition;
    private static BmwM3BodyKitDefinition bmwM3Definition;
    private static BmwM3BodyKitDefinition bmwM3DragDefinition;
    private static Tofu86BodyKitDefinition tofu86Definition;
    private static LancerEvoBodyKitDefinition lancerEvoDefinition;
    private static SycloneBodyKitDefinition sycloneDefinition;
    private static SycloneBodyKitDefinition sycloneDragDefinition;
    private static PeugeotBodyKitDefinition peugeotDefinition;
    private static PeugeotBodyKitDefinition peugeotDragDefinition;
    private static DodgeViperBodyKitDefinition dodgeViperDefinition;
    private static WranglerBodyKitDefinition wranglerDefinition;
    private static PorscheBodyKitDefinition porscheDefinition;

    public static bool Supports(GarageCar car) =>
        car == GarageCar.RedCoupe || car == GarageCar.Skyline || car == GarageCar.Roadster ||
        car == GarageCar.BmwM3 || car == GarageCar.Tofu86 || car == GarageCar.LancerEvo ||
        car == GarageCar.Syclone || car == GarageCar.Peugeot || car == GarageCar.DodgeViper || car == GarageCar.Wrangler ||
        car == GarageCar.Porsche911;
    public static int CountFor(GarageCar car) =>
        car == GarageCar.RedCoupe || car == GarageCar.Skyline || car == GarageCar.Syclone ||
        car == GarageCar.Peugeot || car == GarageCar.BmwM3 ? Count : Supports(car) ? 2 : 1;
    public static int Clamp(int option) => Mathf.Clamp(option, Factory, DragSpec);
    public static int Clamp(GarageCar car, int option) => Mathf.Clamp(option, Factory, CountFor(car) - 1);
    public static string Name(int option) => Clamp(option) == DragSpec ? "DRAG SPEC" :
        Clamp(option) == Widebody ? "RIVETED WIDEBODY" : "FACTORY";
    public static string Name(GarageCar car, int option) =>
        car == GarageCar.RedCoupe && Clamp(car, option) == DriftKing ? "DRIFT KING" :
        car == GarageCar.Porsche911 && Clamp(car, option) == Widebody ? "GT WIDEBODY" :
        car == GarageCar.Skyline && Clamp(car, option) == AeroStyle ? "AERO STYLE" : Name(Clamp(car, option));
    public static int Get(GarageCar car) => Supports(car) ? Clamp(car, PlayerPrefs.GetInt(Prefix + car, Factory)) : Factory;

    public static void Save(GarageCar car, int option)
    {
        if (!Supports(car)) return;
        PlayerPrefs.SetInt(Prefix + car, Clamp(car, option));
        PlayerPrefs.Save();
    }

    public static bool Apply(Transform car, GarageCar type, int option)
    {
        if (!car) return false;
        var tune = car.GetComponent<CarTuneVisual>();
        if (tune) tune.RestorePose();
        try { return ApplyKit(car, type, option); }
        finally { if (tune) tune.RefreshPose(); }
    }

    private static bool ApplyKit(Transform car, GarageCar type, int option)
    {
        if (!car || !Supports(type)) return false;
        option = Clamp(type, option);
        if (type == GarageCar.Skyline) return ApplySkyline(car, option);
        if (type == GarageCar.Roadster) return ApplyRoadster(car, option);
        if (type == GarageCar.BmwM3) return ApplyBmwM3(car, option);
        if (type == GarageCar.Tofu86) return ApplyTofu86(car, option);
        if (type == GarageCar.LancerEvo) return ApplyLancerEvo(car, option);
        if (type == GarageCar.Syclone) return ApplySyclone(car, option);
        if (type == GarageCar.Peugeot) return ApplyPeugeot(car, option);
        if (type == GarageCar.DodgeViper) return ApplyDodgeViper(car, option);
        if (type == GarageCar.Wrangler) return ApplyWrangler(car, option);
        if (type == GarageCar.Porsche911) return ApplyPorsche(car, option);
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
        if (option == DriftKing)
        {
            if (!driftKingDefinition)
                driftKingDefinition = Resources.Load<RedCoupeBodyKitDefinition>("Garage/RedCoupeDriftKing");
            if (!visual.InitializeDriftKing(driftKingDefinition)) return false;
        }
        visual.SetOption(option);
        return true;
    }

    private static bool ApplySkyline(Transform car, int option)
    {
        var visual = car.GetComponent<SkylineBodyKitVisual>();
        if (!visual && option == Factory) return true;
        if (!visual)
        {
            const string resource = "Garage/SkylineWidebody";
            if (!skylineDefinition) skylineDefinition = Resources.Load<SkylineBodyKitDefinition>(resource);
            if (!skylineDefinition)
            {
                Debug.LogError("Skyline body kit definition is missing: Resources/" + resource, car);
                return false;
            }
            visual = car.gameObject.AddComponent<SkylineBodyKitVisual>();
            if (!visual.Initialize(skylineDefinition))
            {
                Object.Destroy(visual);
                return false;
            }
        }
        if (!visual.IsInitialized) return false;
        if (option == AeroStyle)
        {
            if (!skylineAeroDefinition)
                skylineAeroDefinition = Resources.Load<SkylineBodyKitDefinition>("Garage/SkylineAeroStyle");
            if (!visual.InitializeAeroStyle(skylineAeroDefinition)) return false;
        }
        visual.SetOption(option);
        return true;
    }

    private static bool ApplyRoadster(Transform car, int option)
    {
        var visual = car.GetComponent<RoadsterBodyKitVisual>();
        if (!visual && option == Factory) return true;
        if (!visual)
        {
            const string resource = "Garage/RoadsterWidebody";
            if (!roadsterDefinition) roadsterDefinition = Resources.Load<RoadsterBodyKitDefinition>(resource);
            if (!roadsterDefinition)
            {
                Debug.LogError("Roadster body kit definition is missing: Resources/" + resource, car);
                return false;
            }
            visual = car.gameObject.AddComponent<RoadsterBodyKitVisual>();
            if (!visual.Initialize(roadsterDefinition))
            {
                Object.Destroy(visual);
                return false;
            }
        }
        if (!visual.IsInitialized) return false;
        visual.SetWidebody(option == Widebody);
        return true;
    }

    private static bool ApplyBmwM3(Transform car, int option)
    {
        var visual = car.GetComponent<BmwM3BodyKitVisual>();
        if (!visual && option == Factory) return true;
        if (!visual)
        {
            const string resource = "Garage/BmwM3Widebody";
            if (!bmwM3Definition) bmwM3Definition = Resources.Load<BmwM3BodyKitDefinition>(resource);
            if (!bmwM3Definition)
            {
                Debug.LogError("BMW M3 body kit definition is missing: Resources/" + resource, car);
                return false;
            }
            visual = car.gameObject.AddComponent<BmwM3BodyKitVisual>();
            if (!visual.Initialize(bmwM3Definition))
            {
                Object.Destroy(visual);
                return false;
            }
        }
        if (!visual.IsInitialized) return false;
        if (option == DragSpec)
        {
            if (!bmwM3DragDefinition)
                bmwM3DragDefinition = Resources.Load<BmwM3BodyKitDefinition>("Garage/BmwM3DragSpec");
            if (!visual.InitializeDragSpec(bmwM3DragDefinition)) return false;
        }
        visual.SetOption(option);
        return true;
    }

    private static bool ApplyTofu86(Transform car, int option)
    {
        var visual = car.GetComponent<Tofu86BodyKitVisual>();
        if (!visual && option == Factory) return true;
        if (!visual)
        {
            const string resource = "Garage/Tofu86Widebody";
            if (!tofu86Definition) tofu86Definition = Resources.Load<Tofu86BodyKitDefinition>(resource);
            if (!tofu86Definition)
            {
                Debug.LogError("Tofu86 body kit definition is missing: Resources/" + resource, car);
                return false;
            }
            visual = car.gameObject.AddComponent<Tofu86BodyKitVisual>();
            if (!visual.Initialize(tofu86Definition))
            {
                Object.Destroy(visual);
                return false;
            }
        }
        if (!visual.IsInitialized) return false;
        visual.SetWidebody(option == Widebody);
        return true;
    }

    private static bool ApplyLancerEvo(Transform car, int option)
    {
        var visual = car.GetComponent<LancerEvoBodyKitVisual>();
        if (!visual && option == Factory) return true;
        if (!visual)
        {
            const string resource = "Garage/LancerEvoWidebody";
            if (!lancerEvoDefinition) lancerEvoDefinition = Resources.Load<LancerEvoBodyKitDefinition>(resource);
            if (!lancerEvoDefinition)
            {
                Debug.LogError("Lancer Evo body kit definition is missing: Resources/" + resource, car);
                return false;
            }
            visual = car.gameObject.AddComponent<LancerEvoBodyKitVisual>();
            if (!visual.Initialize(lancerEvoDefinition))
            {
                Object.Destroy(visual);
                return false;
            }
        }
        if (!visual.IsInitialized) return false;
        visual.SetWidebody(option == Widebody);
        return true;
    }

    private static bool ApplySyclone(Transform car, int option)
    {
        var visual = car.GetComponent<SycloneBodyKitVisual>();
        if (!visual && option == Factory) return true;
        if (!visual)
        {
            const string resource = "Garage/SycloneWidebody";
            if (!sycloneDefinition) sycloneDefinition = Resources.Load<SycloneBodyKitDefinition>(resource);
            if (!sycloneDefinition)
            {
                Debug.LogError("Syclone body kit definition is missing: Resources/" + resource, car);
                return false;
            }
            visual = car.gameObject.AddComponent<SycloneBodyKitVisual>();
            if (!visual.Initialize(sycloneDefinition))
            {
                Object.Destroy(visual);
                return false;
            }
        }
        if (!visual.IsInitialized) return false;
        if (option == DragSpec)
        {
            if (!sycloneDragDefinition)
                sycloneDragDefinition = Resources.Load<SycloneBodyKitDefinition>("Garage/SycloneDragSpec");
            if (!visual.InitializeDragSpec(sycloneDragDefinition)) return false;
        }
        visual.SetOption(option);
        return true;
    }

    private static bool ApplyPeugeot(Transform car, int option)
    {
        var visual = car.GetComponent<PeugeotBodyKitVisual>();
        if (!visual && option == Factory) return true;
        if (!visual)
        {
            const string resource = "Garage/PeugeotWidebody";
            if (!peugeotDefinition) peugeotDefinition = Resources.Load<PeugeotBodyKitDefinition>(resource);
            if (!peugeotDefinition)
            {
                Debug.LogError("Peugeot body kit definition is missing: Resources/" + resource, car);
                return false;
            }
            visual = car.gameObject.AddComponent<PeugeotBodyKitVisual>();
            if (!visual.Initialize(peugeotDefinition))
            {
                Object.Destroy(visual);
                return false;
            }
        }
        if (!visual.IsInitialized) return false;
        if (option == DragSpec)
        {
            if (!peugeotDragDefinition)
                peugeotDragDefinition = Resources.Load<PeugeotBodyKitDefinition>("Garage/PeugeotDragSpec");
            if (!visual.InitializeDragSpec(peugeotDragDefinition)) return false;
        }
        visual.SetOption(option);
        return true;
    }

    private static bool ApplyDodgeViper(Transform car, int option)
    {
        var visual = car.GetComponent<DodgeViperBodyKitVisual>();
        if (!visual && option == Factory) return true;
        if (!visual)
        {
            const string resource = "Garage/DodgeViperWidebody";
            if (!dodgeViperDefinition) dodgeViperDefinition = Resources.Load<DodgeViperBodyKitDefinition>(resource);
            if (!dodgeViperDefinition)
            {
                Debug.LogError("Dodge Viper body kit definition is missing: Resources/" + resource, car);
                return false;
            }
            visual = car.gameObject.AddComponent<DodgeViperBodyKitVisual>();
            if (!visual.Initialize(dodgeViperDefinition))
            {
                Object.Destroy(visual);
                return false;
            }
        }
        if (!visual.IsInitialized) return false;
        visual.SetWidebody(option == Widebody);
        return true;
    }

    private static bool ApplyWrangler(Transform car, int option)
    {
        var visual = car.GetComponent<WranglerBodyKitVisual>();
        if (!visual && option == Factory) return true;
        if (!visual)
        {
            const string resource = "Garage/WranglerWidebody";
            if (!wranglerDefinition) wranglerDefinition = Resources.Load<WranglerBodyKitDefinition>(resource);
            if (!wranglerDefinition)
            {
                Debug.LogError("Wrangler body kit definition is missing: Resources/" + resource, car);
                return false;
            }
            visual = car.gameObject.AddComponent<WranglerBodyKitVisual>();
            if (!visual.Initialize(wranglerDefinition))
            {
                Object.Destroy(visual);
                return false;
            }
        }
        if (!visual.IsInitialized) return false;
        visual.SetWidebody(option == Widebody);
        return true;
    }

    private static bool ApplyPorsche(Transform car, int option)
    {
        var visual = car.GetComponent<PorscheBodyKitVisual>();
        if (!visual && option == Factory) return true;
        if (!visual)
        {
            const string resource = "Garage/PorscheWidebody";
            if (!porscheDefinition) porscheDefinition = Resources.Load<PorscheBodyKitDefinition>(resource);
            if (!porscheDefinition)
            {
                Debug.LogError("Porsche body kit definition is missing: Resources/" + resource, car);
                return false;
            }
            visual = car.gameObject.AddComponent<PorscheBodyKitVisual>();
            if (!visual.Initialize(porscheDefinition))
            {
                Object.Destroy(visual);
                return false;
            }
        }
        if (!visual.IsInitialized) return false;
        visual.SetWidebody(option == Widebody);
        return true;
    }

    public static IReadOnlyList<MeshRenderer> PaintRenderers(Transform car, GarageCar type)
    {
        if (!car) return null;
        if (type == GarageCar.Porsche911)
        {
            var visual = car.GetComponent<PorscheBodyKitVisual>();
            return visual && visual.IsWidebody ? visual.PaintRenderers : null;
        }
        if (type == GarageCar.Wrangler)
        {
            var visual = car.GetComponent<WranglerBodyKitVisual>();
            return visual && visual.IsWidebody ? visual.PaintRenderers : null;
        }
        if (type == GarageCar.DodgeViper)
        {
            var visual = car.GetComponent<DodgeViperBodyKitVisual>();
            return visual && visual.IsWidebody ? visual.PaintRenderers : null;
        }
        if (type == GarageCar.Peugeot)
        {
            var visual = car.GetComponent<PeugeotBodyKitVisual>();
            return visual && visual.Option != Factory ? visual.PaintRenderers : null;
        }
        if (type == GarageCar.Syclone)
        {
            var visual = car.GetComponent<SycloneBodyKitVisual>();
            return visual && visual.Option != Factory ? visual.PaintRenderers : null;
        }
        if (type == GarageCar.LancerEvo)
        {
            var visual = car.GetComponent<LancerEvoBodyKitVisual>();
            return visual && visual.IsWidebody ? visual.PaintRenderers : null;
        }
        if (type == GarageCar.Tofu86)
        {
            var visual = car.GetComponent<Tofu86BodyKitVisual>();
            return visual && visual.IsWidebody ? visual.PaintRenderers : null;
        }
        if (type == GarageCar.BmwM3)
        {
            var visual = car.GetComponent<BmwM3BodyKitVisual>();
            return visual && visual.Option != Factory ? visual.PaintRenderers : null;
        }
        if (type == GarageCar.Roadster)
        {
            var visual = car.GetComponent<RoadsterBodyKitVisual>();
            return visual && visual.IsWidebody ? visual.PaintRenderers : null;
        }
        if (type == GarageCar.Skyline)
        {
            var visual = car.GetComponent<SkylineBodyKitVisual>();
            return visual && visual.Option != Factory ? visual.PaintRenderers : null;
        }
        if (type == GarageCar.RedCoupe)
        {
            var visual = car.GetComponent<RedCoupeBodyKitVisual>();
            return visual && visual.Option != Factory ? visual.PaintRenderers : null;
        }
        return null;
    }
}
