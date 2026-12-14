using UnityEngine;

// Native baked meshes; the body mesh is already in the imported Body's local space.
public sealed class SkylineBodyKitDefinition : ScriptableObject
{
    public GameObject kitPrefab;
    public Mesh body, brakeLenses, bodyInk, brakeInk;
    public Vector3[] wheelOffsets, wheelScaleMultipliers, exhaustOutlets;
}
