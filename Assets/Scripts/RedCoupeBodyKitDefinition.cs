using UnityEngine;

// References existing baked assets; no mesh generation or material cloning at runtime.
public sealed class RedCoupeBodyKitDefinition : ScriptableObject
{
    public GameObject kitPrefab;
    public Mesh body, headlights, bodyInk, brakeInk;
    public Vector3[] wheelOffsets, wheelScaleMultipliers, exhaustOutlets;
}
