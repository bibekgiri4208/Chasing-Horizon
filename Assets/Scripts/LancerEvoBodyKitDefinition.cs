using UnityEngine;

// Baked Evo art only; no source-prefab or physics changes.
public sealed class LancerEvoBodyKitDefinition : ScriptableObject
{
    public GameObject kitPrefab;
    public Mesh body, bodyInk;
    public Vector3[] wheelOffsets, wheelScaleMultipliers, exhaustOutlets;
    public Mesh rearSlick;
    public Material[] rearSlickMaterials;
}
