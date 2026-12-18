using UnityEngine;

// Persistent, Wrangler-specific visual art. No runtime geometry or handling changes.
public sealed class WranglerBodyKitDefinition : ScriptableObject
{
    public GameObject kitPrefab;
    public Mesh body, bodyInk;
    public Vector3[] wheelOffsets, wheelScaleMultipliers, exhaustOutlets;
}
