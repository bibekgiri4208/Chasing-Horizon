using UnityEngine;

// Baked hatchback art and visual stance; no collision or handling overrides.
public sealed class PeugeotBodyKitDefinition : ScriptableObject
{
    public GameObject kitPrefab;
    public Mesh body, bodyInk;
    public Vector3[] wheelOffsets, wheelScaleMultipliers, exhaustOutlets;
    public Vector3[] exhaustDirections;
}
