using UnityEngine;

// All joints are solved in seat space so a floating-origin shift, a banked
// corner and a pitched steering column all use exactly the same reach.
internal sealed class DriverArm
{
    private const float Upper = .213f, Forearm = .226f;
    private readonly Transform grip, hand, upper, forearm;
    private readonly DriverGlove glove;
    private readonly Quaternion gripRest;
    private readonly int side;

    // Swatches and the chest patch in the existing Racer matte palette.
    private static readonly Vector2 Jersey = new(.67f, .665f);
    private static readonly Vector2 Seam = new(.32f, .832f);
    private static readonly Color Fabric = new(1.36f, .84f, .89f, .25f);
    private static readonly Vector2 PatchMin = new(.615f, .752f), PatchMax = new(.699f, .818f);

    internal DriverArm(Transform seat, Transform wheel, int side, float radius, float rise, Material racer, Material cabin)
    {
        this.side = side;
        string name = side < 0 ? "Left " : "Right ";
        grip = new GameObject(name + "grip").transform;
        grip.SetParent(wheel, false);
        gripRest = Quaternion.Euler(0, 0, side * rise);
        grip.localPosition = gripRest * new Vector3(side * radius, 0, 0);

        var block = new MaterialPropertyBlock();
        block.SetTexture("_BaseMap", racer.GetTexture("_BaseMap"));
        // Mirror the painted fold and anchor its end to the cuff seam.
        block.SetVector("_Sleeve", new Vector4(side, Forearm-.055f, 0, 0));
        Transform Part(AlpineMesh mesh, string part)
        {
            var go = mesh.Bake(name + part, seat, cabin, shadows: false);
            go.GetComponent<MeshRenderer>().SetPropertyBlock(block);
            return go.transform;
        }
        upper = Part(Sleeve(Upper, false), "upper arm");
        forearm = Part(Sleeve(Forearm, true), "forearm");
        glove = new DriverGlove(seat, name, side, cabin);
        hand = glove.Hand;
    }

    internal Pose OnWheel(Transform wheel, float turn, float follow)
    {
        // Roll around the rim tangent, keeping the centre of the grip fixed.
        float flex = side * 6f + 10f * follow + 14f * (turn - follow);
        grip.localRotation = gripRest * Quaternion.AngleAxis(flex, Vector3.up);
        return new Pose(wheel.localPosition + wheel.localRotation * grip.localPosition,
            wheel.localRotation * grip.localRotation);
    }

    internal void Solve(Pose palm, float follow, Vector3 sway, DriverControls controls = null)
    {
        float reach = controls?.Reach ?? 0;
        float steering = follow * (1 - reach);
        float lift = -side * steering;
        Vector3 shoulder = new Vector3(side * (.121f + .026f * reach), -.112f + .014f * lift,
            -.049f + .034f * reach + .015f * lift) + sway;
        Vector3 pole = new(side * (.37f + .2f * lift - .24f * reach), -1, -.24f);
        hand.SetLocalPositionAndRotation(palm.position, palm.rotation);
        glove.Grip(controls?.Open ?? 0, controls?.Knob ?? 0, reach);
        Vector3 wrist = palm.position + palm.rotation * glove.Wrist;
        Vector3 toWrist = wrist - shoulder;
        float distance = Mathf.Max(.001f, toWrist.magnitude);
        Vector3 axis = toWrist / distance;
        // During a fast lock reversal the elbow may still trail the previous
        // turn. Let the shoulder follow rather than straightening to a hard
        // stop or separating the cuff from the glove on a deep column.
        distance = Mathf.Min(distance, Upper + Forearm - .018f);
        shoulder = wrist - axis * distance;
        Vector3 bend = Vector3.ProjectOnPlane(pole, axis).normalized;
        // Intersect the shoulder and wrist spheres in the elbow pole plane.
        float along = Mathf.Clamp((Upper * Upper - Forearm * Forearm + distance * distance)
            / (2 * distance), -Upper, Upper);
        Vector3 elbow = shoulder + axis * along + bend * Mathf.Sqrt(Mathf.Max(0, Upper * Upper - along * along));
        upper.SetLocalPositionAndRotation(shoulder, Quaternion.LookRotation(elbow - shoulder, -bend));
        Quaternion roll = Quaternion.AngleAxis(-steering * 27f + side * reach * 22f, Vector3.forward);
        forearm.SetLocalPositionAndRotation(elbow, Quaternion.LookRotation(wrist - elbow, Vector3.up) * roll);
    }

    private static AlpineMesh Sleeve(float length, bool cuff)
    {
        var mesh = new AlpineMesh();
        Vector3 At(float z) => Vector3.forward * z;
        Cap(mesh, At(-.015f), .038f, false);
        Band(mesh, At(-.015f), At(length*.54f), .038f, .037f, Jersey);
        Band(mesh, At(length*.54f), At(length-.055f), .037f, .033f, Jersey, folded:cuff);
        if (cuff)
        {
            Band(mesh, At(length-.055f), At(length-.049f), .033f, .029f, Jersey);
            Band(mesh, At(length-.049f), At(length-.046f), .029f, .031f, Seam);
            Band(mesh, At(length-.046f), At(length-.014f), .031f, .025f, Jersey, patch: true);
            Band(mesh, At(length-.014f), At(length-.012f), .025f, .024f, Seam);
            Band(mesh, At(length-.012f), At(length+.004f), .024f, .019f, Jersey);
            Cap(mesh, At(length+.004f), .019f, true);
        }
        else
        {
            Band(mesh, At(length-.055f), At(length+.02f), .033f, .04f, Jersey);
            Cap(mesh, At(length+.02f), .04f, true);
        }
        return mesh;
    }

    private static Vector3 Radial(int i) => new(Mathf.Sin(i*Mathf.PI/5), Mathf.Cos(i*Mathf.PI/5), 0);

    private static void Cap(AlpineMesh mesh, Vector3 centre, float radius, bool front)
    {
        Vector3 Point(int i) => centre + Radial(front ? -i : i) * radius;
        for (int i = -5; i < 5; i += 2)
        {
            mesh.Quad(centre, Point(i), Point(i+1), Point(i+2), Fabric);
            mesh.SetLastQuadUV(Jersey, Jersey);
        }
    }

    // Faceted, tapered cloth rings. Split the BG patch across the upper two
    // facets so the printed cuff follows the forearm through the entire turn.
    private static void Band(AlpineMesh mesh, Vector3 a, Vector3 b, float r0, float r1,
        Vector2 swatch, bool patch = false, bool folded = false)
    {
        for (int i = -5; i < 5; i++)
        {
            Vector3 p = Radial(i), q = Radial(i + 1);
            Vector3 start = a+p*r0, end = b+p*r1, next = b+q*r1, last = a+q*r0;
            if (folded && (i == -1 || i == 0))
            {
                // A painted fold tapering away from the cuff, on the same
                // flat facet as the surrounding sleeve.
                Color shadow = new(Fabric.r*.69f, Fabric.g*.65f, Fabric.b*.72f, Fabric.a);
                Vector3 crease = Vector3.Lerp(Vector3.Lerp(start,last,i < 0 ? .87f : .32f),
                    Vector3.Lerp(end,next,.5f),i < 0 ? .53f : .76f);
                mesh.Triangle(start,end,crease,Fabric);
                mesh.Triangle(end,next,crease,shadow);
                mesh.SetLastQuadUV(swatch,swatch);
                mesh.Triangle(next,last,crease,Fabric);
                mesh.Triangle(last,start,crease,Fabric);
            }
            else mesh.Quad(start,end,next,last,Fabric);
            if (patch && (i == -1 || i == 0))
            {
                float mid = (PatchMin.x + PatchMax.x) * .5f;
                mesh.SetLastQuadUV(new Vector2(i < 0 ? PatchMin.x : mid, PatchMin.y),
                    new Vector2(i < 0 ? mid : PatchMax.x, PatchMax.y));
            }
            else mesh.SetLastQuadUV(swatch, swatch);
        }
    }
}
