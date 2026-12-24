using System;
using UnityEngine;

// Showroom-only mesh partitions, baked from each stock/body-kit combination.
// Never assigned to a driving prefab or a collider.
public sealed class EngineBayDefinition : ScriptableObject
{
    [Serializable]
    public sealed class Part
    {
        public Mesh source, openBody, hood, underside;
    }

    public GarageCar car;
    public int bodyKit;
    public Vector3 hinge;
    public float engineHeight;
    public Bounds opening;
    public float openAngle = -68;
    public Part[] parts;
    public GameObject defaultEngine, turboEngine;
    public Material hoodLiner;
    public Mesh compartment;
    public Material compartmentMaterial;
    public Vector3 cameraDirection = new Vector3(1.25f, 1.55f, 1.8f);
    public float cameraDistance = 2.1f;
    public float engineYaw;

    // Shared by the showroom mesh partitioner and the closed body ink mask.
    // Driving cars need only the car-local dimensions, not the engine assets.
    public static Bounds HoodBox(GarageCar car, int kit)
    {
        (float half, float rear, float front, float low, float high) p = car switch {
            GarageCar.Tofu86 => (.32f, .61f, 1.10f, .20f, .35f),
            GarageCar.BmwM3 => (.34f, .55f, 1.17f, .39f, .58f),
            GarageCar.Roadster => (.36f, .44f, 1.18f, .25f, .56f),
            GarageCar.LancerEvo when kit == GarageBodyKit.DragSpec => (.35f, .74f, 1.14f, .45f, .68f),
            GarageCar.LancerEvo => (.35f, .74f, 1.14f, .45f, .59f),
            GarageCar.Skyline => (.35f, .55f, 1.18f, .40f, .61f),
            GarageCar.Syclone => (.34f, .74f, 1.20f, .55f, .70f),
            GarageCar.Peugeot => (.36f, .67f, 1.10f, .42f, .62f),
            GarageCar.Wrangler => (.365f, .385f, .985f, .68f, .85f),
            // A 911's engine is under its rear deck, not its front luggage lid.
            GarageCar.Porsche911 => (.28f, -1.05f, -.64f, .34f, .64f),
            GarageCar.DodgeViper => (.355f, .37f, 1.065f, .39f, .60f),
            _ => (.40f, .568f, 1.098f, .16f, .55f)
        };
        var box = new Bounds();
        box.SetMinMax(new Vector3(-p.half, p.low, p.rear), new Vector3(p.half, p.high, p.front));
        return box;
    }
}
