using UnityEngine;

// Visual-only surface identity. Never changes tire grip or collision behavior.
[DisallowMultipleComponent]
public sealed class TireEffectSurface : MonoBehaviour
{
    public enum Kind { None, Road, Grass, Gravel }

    public Kind surface;

    public static Kind Resolve(Collider collider)
    {
        if (!collider || collider.attachedRigidbody) return Kind.None;
        var marker = collider.GetComponentInParent<TireEffectSurface>();
        if (marker) return marker.surface;
        if (collider is TerrainCollider) return Kind.Grass;

        // Existing baked proving-ground surfaces predate surface markers.
        // Unknown meshes (ramps, props, bridges) must not produce road smoke.
        switch (collider.name)
        {
            case "Paved Test Ground":
            case "Drift Circuit Asphalt":
                return Kind.Road;
            default:
                return Kind.None;
        }
    }
}
