using UnityEngine;

// Baked BMW-specific art; the stock prefab and physical wheel setup stay intact.
public sealed class BmwM3BodyKitDefinition : ScriptableObject
{
    public GameObject kitPrefab;
    public Mesh body, bodyInk;
    public Vector3[] wheelOffsets, wheelScaleMultipliers, exhaustOutlets;
}
