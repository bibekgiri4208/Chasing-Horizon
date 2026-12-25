using UnityEngine;

// All joints are solved in seat space so a floating-origin shift, a banked
// corner and a pitched steering column all use exactly the same reach.
internal sealed class DriverArm
{
    private const float Upper = .213f, Forearm = .226f;
    private readonly Transform grip, hand, upper, forearm, fingers, thumb;
    private readonly Vector3 wristOffset;
    private readonly Quaternion gripRest;
    private readonly int side;

    // Swatches and the chest patch in the existing Racer matte palette.
    private static readonly Vector2 Jersey = new(.67f, .665f);
    private static readonly Vector2 Seam = new(.32f, .832f);
    private static readonly Vector2 White = new(.635f, .797f);
    private static readonly Vector2 PatchMin = new(.615f, .760f), PatchMax = new(.699f, .811f);

    internal DriverArm(Transform seat, Transform wheel, int side, float radius, float rise, Material racer, bool operatesConsole)
    {
        this.side = side;
        string name = side < 0 ? "Left " : "Right ";
        grip = new GameObject(name + "grip").transform;
        grip.SetParent(wheel, false);
        gripRest = Quaternion.Euler(0, 0, side * rise);
        grip.localPosition = gripRest * new Vector3(side * radius, 0, 0);
        wristOffset = new Vector3(side * .014f, -.008f, -.044f);

        Transform Part(AlpineMesh mesh, string part)
        {
            var go = mesh.Bake(name + part, seat, racer, shadows: false);
            // The full-size character's ink would obscure the curled fingers.
            var block = new MaterialPropertyBlock();
            block.SetFloat("_OutlineWidth", .00045f);
            go.GetComponent<MeshRenderer>().SetPropertyBlock(block);
            return go.transform;
        }
        upper = Part(Sleeve(Upper, false), "upper arm");
        forearm = Part(Sleeve(Forearm, true), "forearm");
        var palm = Glove(side, wristOffset);
        Vector3 knuckles = new(side * .023f, 0, -.01f);
        Vector3 baseThumb = new(side * .004f, 0, -.029f);
        // Only the hand that lets go needs separate articulated pieces.
        var digits = operatesConsole ? new AlpineMesh() : palm;
        var thumbMesh = operatesConsole ? new AlpineMesh() : palm;
        Vector3 p = operatesConsole ? Vector3.zero : knuckles;
        for (int i = 0; i < 4; i++)
        {
            Vector3 root = p + Vector3.up * ((i - 1.5f) * .012f);
            Finger(digits, root, root + new Vector3(-side*.007f, 0, .028f),
                root + new Vector3(-side*.032f, 0, .027f), .007f);
        }
        p = operatesConsole ? Vector3.zero : baseThumb;
        Finger(thumbMesh, p, p + new Vector3(-side*.022f, .017f, .013f),
            p + new Vector3(-side*.02f, .03f, .033f), .012f);
        hand = Part(palm, "glove");
        if (operatesConsole)
        {
            fingers = Part(digits, "fingers");
            fingers.SetParent(hand, false);
            fingers.localPosition = knuckles;
            thumb = Part(thumbMesh, "thumb");
            thumb.SetParent(hand, false);
            thumb.localPosition = baseThumb;
        }
    }

    internal Pose OnWheel(Transform wheel, float turn, float follow)
    {
        // Roll around the rim tangent, keeping the centre of the grip fixed.
        float flex = 10f * follow + 16f * (turn - follow);
        grip.localRotation = gripRest * Quaternion.AngleAxis(flex, Vector3.up);
        return new Pose(wheel.localPosition + wheel.localRotation * grip.localPosition,
            wheel.localRotation * grip.localRotation);
    }

    internal void Solve(Pose palm, float follow, Vector3 sway, float reach = 0, float open = 0)
    {
        float steering = follow * (1 - reach);
        float lift = -side * steering;
        Vector3 shoulder = new Vector3(side * (.121f + .026f * reach), -.112f + .014f * lift,
            -.049f + .034f * reach + .015f * lift) + sway;
        Vector3 pole = new(side * (.37f + .2f * lift - .24f * reach), -1, -.24f);
        Vector3 wrist = palm.position + palm.rotation * wristOffset;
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
        hand.SetLocalPositionAndRotation(palm.position, palm.rotation);
        if (fingers)
        {
            fingers.localRotation = Quaternion.AngleAxis(side * open * 66f, Vector3.up);
            thumb.localRotation = Quaternion.Euler(24 * reach * (1 - open), -side * open * 28, 0);
        }
    }

    private static AlpineMesh Sleeve(float length, bool cuff)
    {
        var mesh = new AlpineMesh();
        Vector3 At(float z) => Vector3.forward * z;
        Cap(mesh, At(-.015f), .038f, Quaternion.identity, false);
        Band(mesh, At(-.015f), At(length*.54f), .038f, .037f, Jersey);
        Band(mesh, At(length*.54f), At(length-.055f), .037f, .033f, Jersey);
        if (cuff)
        {
            Band(mesh, At(length-.055f), At(length-.043f), .033f, .03f, Jersey);
            Band(mesh, At(length - .043f), At(length - .040f), .03f, .032f, Seam);
            Band(mesh, At(length - .04f), At(length - .008f), .032f, .026f, Jersey, patch: true);
            Band(mesh, At(length - .008f), At(length - .006f), .026f, .025f, Seam);
            Band(mesh, At(length - .006f), At(length + .008f), .025f, .021f, Jersey);
            Cap(mesh, At(length+.008f), .021f, Quaternion.identity, true);
        }
        else
        {
            Band(mesh, At(length-.055f), At(length+.02f), .033f, .04f, Jersey);
            Cap(mesh, At(length+.02f), .04f, Quaternion.identity, true);
        }
        return mesh;
    }

    private static AlpineMesh Glove(int side, Vector3 wrist)
    {
        var mesh = new AlpineMesh();
        Vector3 At(float x, float y, float z) => new(side * x, y, z);
        // Keep a continuous silhouette from cuff to knuckle, with a white
        // reinforcement on the back facet of each glove.
        Vector3 back = At(.014f, -.004f, -.037f);
        Vector3 knuckles = At(.013f, .004f, -.014f);
        Vector3 heel = wrist - Vector3.forward*.014f;
        Cap(mesh, heel, .016f, Quaternion.identity, false);
        Band(mesh, heel, wrist, .016f, .023f, Jersey);
        Band(mesh, wrist, back, .023f, .024f, Jersey);
        Band(mesh, back, knuckles, .024f, .03f, Jersey, padSide: side);
        Vector3 palm = At(.014f, .002f, .011f);
        Band(mesh, knuckles, palm, .03f, .017f, Jersey);
        Cap(mesh, palm, .017f, Quaternion.identity, true);
        return mesh;
    }

    private static void Finger(AlpineMesh mesh, Vector3 a, Vector3 joint, Vector3 b, float radius)
    {
        // Both sections share the knuckle ring, including at right-angle bends.
        Quaternion start = Quaternion.LookRotation(joint-a);
        Quaternion end = Quaternion.LookRotation(b-joint);
        Quaternion mid = Quaternion.Slerp(start, end, .5f);
        Band(mesh, a, joint, radius*1.2f, radius, Jersey, start: start, end: mid);
        Band(mesh, joint, b, radius, radius*.7f, Jersey, start: mid, end: end);
        Cap(mesh, a, radius*1.2f, start, false);
        Cap(mesh, b, radius*.7f, end, true);
    }

    private static Vector3 Radial(int i) => new(Mathf.Sin(i*Mathf.PI/5), Mathf.Cos(i*Mathf.PI/5), 0);

    private static void Cap(AlpineMesh mesh, Vector3 centre, float radius, Quaternion frame, bool front)
    {
        Vector3 Point(int i) => centre + frame * Radial(front ? -i : i) * radius;
        for (int i = -5; i < 5; i += 2)
        {
            mesh.Quad(centre, Point(i), Point(i+1), Point(i+2), Color.white);
            mesh.SetLastQuadUV(Jersey, Jersey);
        }
    }

    // Faceted, tapered cloth rings. Split the BG patch across the upper two
    // facets so the printed cuff follows the forearm through the entire turn.
    private static void Band(AlpineMesh mesh, Vector3 a, Vector3 b, float r0, float r1,
        Vector2 swatch, bool patch = false, int padSide = 0, Quaternion? start = null, Quaternion? end = null)
    {
        Quaternion first = start ?? Quaternion.identity, last = end ?? Quaternion.identity;
        for (int i = -5; i < 5; i++)
        {
            Vector3 p = Radial(i), q = Radial(i + 1);
            mesh.Quad(a + first*p*r0, b + last*p*r1, b + last*q*r1, a + first*q*r0, Color.white);
            if (patch && (i == -1 || i == 0))
            {
                float mid = (PatchMin.x + PatchMax.x) * .5f;
                mesh.SetLastQuadUV(new Vector2(i < 0 ? PatchMin.x : mid, PatchMin.y),
                    new Vector2(i < 0 ? mid : PatchMax.x, PatchMax.y));
            }
            else if (padSide != 0 && i == (padSide > 0 ? -1 : 0)) mesh.SetLastQuadUV(White, White);
            else mesh.SetLastQuadUV(swatch, swatch);
        }
    }
}
