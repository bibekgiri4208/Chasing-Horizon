using UnityEngine;

// Low-sided modelled silhouettes, with ribs and bark strokes in the geometry.
// Each chunk batches these into one mesh, not hundreds of primitive objects.
public static class DesertDuneProps
{
    private static readonly Color Cactus = new Color(.43f, .59f, .42f);
    private static readonly Color Rib = new Color(.76f, .79f, .57f);
    private static readonly Color Bark = new Color(.43f, .28f, .19f);
    private static readonly Color Ink = new Color(.12f, .17f, .13f);

    public static void Saguaro(AlpineMesh mesh, Vector3 p, float height, float yaw, int variant)
    {
        Vector3 right = new Vector3(Mathf.Cos(yaw), 0, Mathf.Sin(yaw));
        Vector3 plane = Vector3.Cross(Vector3.up, right);
        float radius = height * .065f;
        float lean = ((variant % 7) - 3) * .008f;
        Vector3 Centre(float t) => p + Vector3.up * height * t + right * height * (lean * t * t + .008f * Mathf.Sin(t * Mathf.PI));
        Tube(mesh, new[] { Centre(0), Centre(.26f), Centre(.58f), Centre(.82f), Centre(.94f) },
            radius, radius * .81f, Cactus, plane);
        Cap(Centre(.94f), radius * .81f);
        for (int side = -1; side <= 1; side += 2)
        {
            if (variant % 5 == 1 && side > 0) continue;
            float joint = side < 0 ? .43f : .60f;
            float armHeight = side < 0 ? .74f + .035f * (variant % 4) : .90f - .025f * (variant % 3);
            Vector3 a = Centre(joint);
            Vector3 b = a + right * side * height * .14f;
            Vector3 c = a + right * side * height * .27f + Vector3.up * height * .08f;
            Vector3 d = a + right * side * height * .30f + Vector3.up * height * (armHeight - joint);
            var arm = new Vector3[7];
            for (int j = 0; j < arm.Length; j++)
            {
                float t = j / (float)(arm.Length - 1), u = 1 - t;
                arm[j] = u * u * u * a + 3 * u * u * t * b + 3 * u * t * t * c + t * t * t * d;
            }
            Tube(mesh, arm, radius * .66f, radius * .52f, Cactus, plane);
            Cap(d, radius * .52f);
        }
        // Thin pale ribs run up the trunk; darker facets supply the toon bands.
        for (int i = 0; i < 6; i++)
        {
            float angle = i * Mathf.PI / 3;
            Vector3 n = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            Tube(mesh, new[] { Centre(.07f) + n * radius * .99f, Centre(.40f) + n * radius * .92f,
                Centre(.72f) + n * radius * .85f, Centre(.92f) + n * radius * .81f },
                .012f, .007f, Rib, plane, 3);
        }
        void Cap(Vector3 foot, float r)
        {
            Vector3 middle = foot + Vector3.up * r * .62f;
            Stem(mesh, foot, middle, r, r * .76f, Cactus, 9);
            Stem(mesh, middle, foot + Vector3.up * r, r * .76f, .012f, Cactus, 9);
        }
    }

    // Connected rings and independent smooth normals give the plants curved,
    // drawn silhouettes instead of stacks of hard-edged primitive cylinders.
    private static void Tube(AlpineMesh mesh, Vector3[] path, float bottom, float top,
        Color color, Vector3 plane, int sides = 9)
    {
        for (int ring = 0; ring < path.Length - 1; ring++)
        {
            Vector3 axisA = (path[Mathf.Min(path.Length - 1, ring + 1)] - path[Mathf.Max(0, ring - 1)]).normalized;
            Vector3 axisB = (path[Mathf.Min(path.Length - 1, ring + 2)] - path[ring]).normalized;
            Vector3 ra = Vector3.Cross(axisA, plane).normalized, rb = Vector3.Cross(axisB, plane).normalized;
            Vector3 fa = Vector3.Cross(axisA, ra), fb = Vector3.Cross(axisB, rb);
            float radiusA = Mathf.Lerp(bottom, top, ring / (float)(path.Length - 1));
            float radiusB = Mathf.Lerp(bottom, top, (ring + 1f) / (path.Length - 1));
            for (int i = 0; i < sides; i++)
            {
                float u = i * Mathf.PI * 2 / sides, v = (i + 1) * Mathf.PI * 2 / sides;
                Vector3 na = ra * Mathf.Cos(u) + fa * Mathf.Sin(u), nd = ra * Mathf.Cos(v) + fa * Mathf.Sin(v);
                Vector3 nb = rb * Mathf.Cos(u) + fb * Mathf.Sin(u), nc = rb * Mathf.Cos(v) + fb * Mathf.Sin(v);
                Vector3 a = path[ring] + na * radiusA, d = path[ring] + nd * radiusA;
                Vector3 b = path[ring + 1] + nb * radiusB, c = path[ring + 1] + nc * radiusB;
                Color paint = color * Mathf.Lerp(.96f, 1.04f, .5f + .5f * Mathf.Cos(u + .8f));
                mesh.SmoothTriangle(a, d, c, na, nd, nc, paint);
                mesh.SmoothTriangle(a, c, b, na, nc, nb, paint);
            }
        }
    }

    public static void DeadTree(AlpineMesh mesh, Vector3 p, float height, float yaw)
    {
        Quaternion turn = Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0);
        Vector3 P(float x, float y, float z) => p + turn * new Vector3(x, y, z) * height;
        Vector3 a = P(.04f, .37f, .03f), b = P(-.04f, .69f, 0), c = P(.07f, 1, .02f);
        Stem(mesh, p, a, height * .075f, height * .046f, Bark);
        Stem(mesh, a, b, height * .046f, height * .027f, Bark);
        Stem(mesh, b, c, height * .027f, .015f, Bark);
        Branch(a, P(-.25f, .59f, .05f), P(-.39f, .87f, .08f));
        Branch(b, P(.23f, .78f, -.08f), P(.43f, .91f, -.09f));
        Branch(a, P(.06f, .58f, .24f), P(-.03f, .80f, .34f));
        Stem(mesh, P(-.25f, .59f, .05f), P(-.48f, .64f, -.03f), height * .015f, .008f, Bark);
        Stem(mesh, P(.23f, .78f, -.08f), P(.26f, 1.04f, -.13f), height * .014f, .008f, Bark);
        Stem(mesh, p + turn * new Vector3(.025f, .15f, -.072f) * height,
            a + turn * Vector3.back * height * .045f, .012f, .008f, Ink, 3);
        Stem(mesh, p + turn * new Vector3(-.035f, .10f, -.067f) * height,
            a + turn * new Vector3(-.023f, -.04f, -.043f) * height,
            height * .007f, height * .004f, new Color(.72f, .51f, .32f), 3);
        void Branch(Vector3 root, Vector3 elbow, Vector3 tip)
        {
            Stem(mesh, root, elbow, height * .033f, height * .018f, Bark);
            Stem(mesh, elbow, tip, height * .018f, .009f, Bark);
        }
    }

    public static void Yucca(AlpineMesh mesh, Vector3 p, float size, float yaw)
    {
        for (int i = 0; i < 9; i++)
        {
            float angle = yaw + i * Mathf.PI * 2 / 9;
            Vector3 r = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
            Vector3 side = Vector3.Cross(r, Vector3.up) * size * .09f;
            Vector3 tip = p + r * size * .7f + Vector3.up * size * (.4f + .07f * (i % 3));
            Vector3 knee = p + r * size * .32f + Vector3.up * size * .23f;
            Color color = new Color(.62f, .65f, .37f);
            mesh.Triangle(p - side, tip, knee, color);
            mesh.Triangle(p + side, knee, tip, color * .78f);
            mesh.Triangle(knee, tip, p - side, color);
            mesh.Triangle(tip, knee, p + side, color * .78f);
        }
    }

    public static void Stem(AlpineMesh mesh, Vector3 a, Vector3 b, float bottom, float top, Color color, int sides = 7)
    {
        Vector3 axis = (b - a).normalized;
        Vector3 r = Vector3.Cross(axis, Mathf.Abs(axis.y) > .9f ? Vector3.forward : Vector3.up).normalized;
        Vector3 f = Vector3.Cross(axis, r);
        for (int i = 0; i < sides; i++)
        {
            float u = i * Mathf.PI * 2 / sides, v = (i + 1) * Mathf.PI * 2 / sides;
            Vector3 n = r * Mathf.Cos(u) + f * Mathf.Sin(u), m = r * Mathf.Cos(v) + f * Mathf.Sin(v);
            Color shade = color * (i % 3 == 0 ? .88f : 1);
            mesh.Quad(a + n * bottom, a + m * bottom, b + m * top, b + n * top, shade);
            mesh.Triangle(b, b + n * top, b + m * top, color);
            mesh.Triangle(a, a + m * bottom, a + n * bottom, color);
        }
    }
}
