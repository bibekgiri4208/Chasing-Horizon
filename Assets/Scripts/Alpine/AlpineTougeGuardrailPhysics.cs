using System.Collections;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    private PhysicsMaterial tougeRailPhysics;
    private PhysicsMaterial TougeRailPhysics
    {
        get
        {
            if (!tougeRailPhysics)
                tougeRailPhysics = new PhysicsMaterial("Touge low-friction rail contact") {
                    hideFlags = HideFlags.HideAndDontSave,
                    dynamicFriction = 0, staticFriction = 0, bounciness = 0,
                    frictionCombine = PhysicsMaterialCombine.Minimum,
                    bounceCombine = PhysicsMaterialCombine.Minimum
                };
            return tougeRailPhysics;
        }
    }

    private bool TougeHasRail(double distance, float side)
    {
        if (sakuraPass)
        {
            if (distance < 55 || distance >= FinishDistance - 38) return false;
            var s = SampleAtDistance(distance + 1.25);
            bool cliff = distance > 555 && distance < 1360 && s.Right.z * side > .13f;
            return cliff || s.crossfall * side > .017f;
        }
        if (distance < 0 || distance >= FinishDistance - 14) return false;
        var a = SampleAtDistance(distance);
        var b = SampleAtDistance(System.Math.Min(distance + 2.5, CourseLength));
        float bend = Vector3.SignedAngle(a.forward, b.forward, Vector3.up);
        float downhillEdge = a.Right.z >= 0 ? 1 : -1;
        return Mathf.Abs(a.forward.z) > .65f ? side == -Mathf.Sign(bend) : side == downhillEdge;
    }

    private void TougeRailContact(AlpineMesh wall, AlpineMesh apron, double distance, float side)
    {
        // A smooth, wheel-height curtain. Decorative W-beams, posts and their
        // many transverse end faces must never be the car's collision shape.
        for (int sub = 0; sub < 4; sub++)
        {
            var a = SampleAtDistance(distance + sub * .625);
            var b = SampleAtDistance(System.Math.Min(distance + (sub + 1) * .625, CourseLength));
            Vector3 p = a.position + a.Right * (side * (roadHalfWidth + .85f));
            Vector3 q = b.position + b.Right * (side * (roadHalfWidth + .85f));
            wall.RibbonBox(p, q, a.Right, b.Right, .11f, -.45f, 1.0f, Color.white,
                sub == 0 && !TougeHasRail(distance - 2.5, side),
                sub == 3 && !TougeHasRail(distance + 2.5, side));

            // Close the narrow wheel-support gap between the existing shoulder
            // and the rail. Render and collision use exactly this same surface.
            float inner = side * (roadHalfWidth + ShoulderWidth - .035f);
            float outer = side * (roadHalfWidth + 1.02f);
            Vector3 ai = a.position + a.Right * inner + Vector3.up * .085f;
            Vector3 bi = b.position + b.Right * inner + Vector3.up * .085f;
            Vector3 ao = a.position + a.Right * outer + Vector3.up * .085f;
            Vector3 bo = b.position + b.Right * outer + Vector3.up * .085f;
            Color gravel = new Color(.69f, .67f, .56f, 0);
            if (side > 0) apron.RoadQuad(ai, bi, bo, ao, a.Normal, b.Normal, gravel, default, default, false);
            else apron.RoadQuad(ao, bo, bi, ai, a.Normal, b.Normal, gravel, default, default, false);
        }
    }

    private IEnumerator BakeTougeRailContactSteps(AlpineMesh wall, AlpineMesh apron,
        Transform parent, string suffix, bool background)
    {
        // One finite collision mesh avoids false transverse edge normals where
        // separate colliders meet. Rendering/verge batches can remain small.
        if (wall != null)
        {
            string name = "Touge Sliding Rail " + suffix;
            foreach (var step in Steps(wall.BakeSteps(name, parent, PropMaterial, true, false,
                background, visible: false))) yield return step;
            var contact = parent.Find(name);
            if (contact && contact.TryGetComponent<MeshCollider>(out var collider))
            {
                collider.sharedMaterial = TougeRailPhysics;
                collider.contactOffset = .015f;
            }
        }
        foreach (var step in Steps(apron.BakeSteps("Touge Rail Verge " + suffix,
            parent, MeadowMaterial, true, false, background, tireSurface: TireEffectSurface.Kind.Gravel)))
            yield return step;
    }

    private void ClearTougeRailPhysics()
    {
        if (!tougeRailPhysics) return;
        if (Application.isPlaying) Destroy(tougeRailPhysics);
        else DestroyImmediate(tougeRailPhysics);
        tougeRailPhysics = null;
    }
}
