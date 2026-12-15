using UnityEngine;

// Persistent Syclone art and visual stance; no collision or handling overrides.
public sealed class SycloneBodyKitDefinition : ScriptableObject
{
    public GameObject kitPrefab;
    public Mesh body, bodyInk;
    public Vector3[] wheelOffsets, wheelScaleMultipliers, exhaustOutlets;
    public Vector3[] exhaustDirections;
    public Mesh[] wheelMeshes;
    public Material[] wheelMaterials;
}
