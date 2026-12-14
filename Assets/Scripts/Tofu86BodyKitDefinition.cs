using UnityEngine;

// Baked Tofu86 art; no runtime mesh generation or changes to wheel physics.
public sealed class Tofu86BodyKitDefinition : ScriptableObject
{
    public GameObject kitPrefab;
    public Mesh body, bodyInk;
    public Vector3[] wheelOffsets, wheelScaleMultipliers, exhaustOutlets;
}
