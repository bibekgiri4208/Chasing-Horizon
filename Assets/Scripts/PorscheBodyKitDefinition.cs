using UnityEngine;

// Baked reference art. Physics and the original Porsche prefab stay unchanged.
public sealed class PorscheBodyKitDefinition : ScriptableObject
{
    public GameObject kitPrefab;
    public Mesh body, bodyInk;
    public Material coachwork;
    public Vector3[] wheelOffsets, wheelScaleMultipliers;
    public Vector3[] exhaustOutlets;
}
