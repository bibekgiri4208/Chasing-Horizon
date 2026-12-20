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
}
