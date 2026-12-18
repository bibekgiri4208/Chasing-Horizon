using UnityEngine;

// Baked vehicle-specific visual assets; no runtime geometry or handling changes.
public sealed class DodgeViperBodyKitDefinition : ScriptableObject
{
    public GameObject kitPrefab;
    public Mesh body, bodyInk;
    public Vector3[] wheelOffsets, wheelScaleMultipliers, exhaustOutlets;
}
