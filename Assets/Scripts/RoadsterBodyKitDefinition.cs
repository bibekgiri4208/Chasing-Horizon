using UnityEngine;

// Persistent, vehicle-specific art; physics and the stock prefab remain untouched.
public sealed class RoadsterBodyKitDefinition : ScriptableObject
{
    public GameObject kitPrefab;
    public Mesh body, bodyInk;
    public Vector3[] wheelOffsets, wheelScaleMultipliers, exhaustOutlets;
}
