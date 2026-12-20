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
}
