using UnityEngine;

public sealed class DriftWheelDefinition : ScriptableObject
{
    // Radius R = 1, outward lip at Z = .5. UV2.x marks face geometry:
    // its recess is measured in R, not as a fraction of barrel width.
    public Mesh[] designs;
    public Mesh mirroredTurbine;
    public Material[] materials;
}
