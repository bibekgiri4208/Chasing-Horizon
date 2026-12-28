using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using static RedCoupeWidebodyAuthoring;
using Object = UnityEngine.Object;

// Separate, editor-baked Red Coupe option. The Riveted Widebody is read-only.
public static class RedCoupeDriftKingAuthoring
{
    public const string Folder = "Assets/3D Models/Cars/Red Coupe Drift King/Reference Kit";
    public const string ResourcePath = "Assets/Resources/Garage/RedCoupeDriftKing.asset";
    private const string Inspection = Folder + "/Red Coupe Drift King - Inspection.prefab";
    private const string KitPath = Folder + "/Red Coupe Drift King Kit.prefab";
    private const string BumperName = "Drift King Front Bumper - Three Deep Intakes";
    public const int PartCount = 14;
    private const string VentName = "Recessed Side Louvers";
    private static readonly string[] WheelNames = { "FL", "FR", "RL", "RR" };

    private static Vector2[] Rect(float x0, float x1, float y0, float y1) =>
        SkylineAeroStyleRevision.Rect(x0, x1, y0, y1);

    private static Model Bumper(float width, float top, float bottom, float front)
    {
        var m = new Model();
        float low = bottom + .032f, high = top - .078f;
        // Rings follow the complete profile from the splitter to the headlamp
        // seam. Each aperture shares exact vertices with its painted surround.
        float[] lower = { 0, .505f, .631f, .872f, 1 };
        float[] upper = { 0, .422f, .510f, .798f, 1 };
        float[] height = { bottom, low, high, top - .029f, top };
        float[] depth = { .086f, .066f, .067f, .068f, .021f };
        foreach (int sign in new[] { -1, 1 })
        {
            Vector3 P(int col, int row)
            {
                float u = row < 2 ? lower[col] : upper[col];
                float sweep = Mathf.Max(0, u - .5f) * .11f;
                return new Vector3(sign * width * u, height[row], front + depth[row] - sweep);
            }
            for (int col = 0; col < 4; col++)
            {
                for (int row = 0; row < 4; row++)
                {
                    if (row == 1 && (col == 0 || col == 2)) continue;
                    m.Quad(P(col,row), P(col+1,row), P(col+1,row+1), P(col,row+1), Vector3.forward);
                }
                var a = P(col,4); var b = P(col+1,4);
                var c = new Vector3(b.x, top, front - .167f);
                var d = new Vector3(a.x, top, front - .167f);
                m.Quad(a,b,c,d,Vector3.up);
                a = P(col,0); b = P(col+1,0);
                m.Quad(a,b,new Vector3(b.x,bottom,front-.167f),
                    new Vector3(a.x,bottom,front-.167f),Vector3.down,1);
            }
            foreach (int col in new[] { 0, 2 })
            {
                var mouth = new[] { P(col,1), P(col+1,1), P(col+1,2), P(col,2) };
                var center = mouth.Aggregate(Vector3.zero, (sum,p) => sum+p) / 4;
                float recess = col == 0 ? .072f : .048f;
                var back = mouth.Select(p => new Vector3(
                    col == 0 && p.x == 0 ? 0 : Mathf.Lerp(p.x, center.x, col == 0 ? .06f : .22f),
                    Mathf.Lerp(p.y, center.y, .14f), p.z - recess)).ToArray();
                for (int i = 0; i < 4; i++)
                {
                    if (col == 0 && i == 3) continue; // open across the centerline
                    int j = (i+1)%4;
                    m.Quad(mouth[i], mouth[j], back[j], back[i], center - (mouth[i]+mouth[j])*.5f,
                        i == 2 ? 1 : 0);
                }
                m.Quad(back[0], back[1], back[2], back[3], Vector3.forward, 1);
                if (col == 0)
                {
                    var edge = Vector3.left * sign * .016f;
                    var lead = Vector3.forward * .023f;
                    m.Quad(back[1]+lead, back[2]+lead, back[2]+lead+edge, back[1]+lead+edge, Vector3.forward, 1);
                    m.Quad(back[1]+edge, back[2]+edge, back[2]+edge+lead, back[1]+edge+lead, Vector3.left * sign, 1);
                }
            }
            for (int row = 0; row < 4; row++)
            {
                var a = P(4,row); var b = P(4,row+1);
                var c = new Vector3(sign * width, b.y, front - .167f);
                var d = new Vector3(sign * width, a.y, front - .167f);
                m.Quad(a,b,c,d,Vector3.right * sign);
                var inset = new Vector3(-sign * .106f, 0, 0);
                m.Quad(c,d,d+inset,c+inset,Vector3.back);
            }
        }
        for (int i = 1; i <= 7; i++)
        {
            float y = Mathf.Lerp(low, high, i / 8f);
            float half = Mathf.Lerp(width * lower[1], width * upper[1], i / 8f) - .018f;
            m.Box(new Vector3(0, y, front + .008f), new Vector3(half * 2, .008f, .014f), 3);
        }
        return m;
    }

    private static Model RearApron(float width, float rear, float top, float bottom)
    {
        var m = new Model();
        // Wrap the rear quarters in the same chamfered profile as the nose.
        // The lower corners frame the two existing banks of exhaust tips.
        foreach (int sign in new[] { -1, 1 })
        {
            Vector2[] path = { new(0, rear - .029f), new(.29f, rear - .029f),
                new(.535f, rear - .021f), new(.620f, rear + .006f),
                new(width - .007f, rear + .076f), new(width + .012f, rear + .290f) };
            float[] y = { top, top - .028f, -.035f, -.059f, bottom + .016f, bottom };
            float[] inset = { .025f, 0, .009f, .013f, .002f, -.002f };
            Vector3 P(int col, int row)
            {
                float side = Mathf.InverseLerp(2, 4, col);
                return new Vector3(sign * (path[col].x - side * inset[row]), y[row],
                    path[col].y + (1 - side) * inset[row]);
            }
            for (int col = 0; col < path.Length - 1; col++)
            {
                var a = P(col,0); var b = P(col+1,0);
                Vector3 Inner(Vector3 p) => new Vector3(p.x * .78f, p.y, Mathf.Lerp(p.z, rear + .20f, .74f));
                m.Quad(a,b,Inner(b),Inner(a),Vector3.up);
                var normal = Vector3.Lerp(Vector3.back, Vector3.right * sign, Mathf.InverseLerp(2, 4, col));
                for (int row = 0; row < y.Length - 1; row++)
                {
                    if (col == 1 && row >= 3) continue;
                    m.Quad(P(col,row),P(col+1,row),P(col+1,row+1),P(col,row+1),normal,
                        row == 4 || (col == 0 && row >= 3) ? 1 : 0);
                }
            }
            var intoBay = Vector3.forward * .095f;
            m.Quad(P(1,3), P(2,3), P(2,3)+intoBay, P(1,3)+intoBay, Vector3.down, 1);
            foreach (int col in new[] { 1, 2 })
                m.Quad(P(col,3), P(col,5), P(col,5)+intoBay, P(col,3)+intoBay,
                    Vector3.right * sign * (col == 1 ? 1 : -1), 1);
            var returnEdge = Vector3.left * sign * .14f;
            for (int row = 0; row < y.Length - 1; row++)
                m.Quad(P(5,row),P(5,row+1),P(5,row+1)+returnEdge,P(5,row)+returnEdge,Vector3.forward,row == 4 ? 1 : 0);
        }
        return m;
    }

    private static Model Splitter(float width, float front, float bottom)
    {
        var m = new Model();
        var outline = new[] {
            new Vector2(-width + .025f, front - .19f), new Vector2(-width, front + .015f),
            new Vector2(-width + .018f, front + .086f), new Vector2(-width * .55f, front + .111f),
            new Vector2(0, front + .117f), new Vector2(width * .55f, front + .111f),
            new Vector2(width - .018f, front + .086f), new Vector2(width, front + .015f),
            new Vector2(width - .025f, front - .19f)
        };
        m.Prism(outline, Vector3.up * (bottom - .010f), Vector3.right, Vector3.forward, .016f, 1);
        foreach (int sign in new[] { -1, 1 })
        {
            // Broad swept triangular fences, as in the concept, with two fasteners.
            var fence = new[] { new Vector2(front - .17f, bottom + .087f),
                new Vector2(front + .065f, bottom + .016f), new Vector2(front + .084f, bottom - .004f),
                new Vector2(front - .16f, bottom - .004f) };
            m.Prism(fence, new Vector3(sign * (width - .018f), 0, 0),
                Vector3.forward, Vector3.up, .012f, 1);
            foreach (float t in new[] { .25f, .67f })
            {
                var p = new Vector3(sign * (width - .010f), bottom + Mathf.Lerp(.048f, .024f, t),
                    Mathf.Lerp(front - .15f, front + .04f, t));
                m.Tube(p, p + Vector3.right * sign * .003f, .004f, 0, 8, 2);
            }
        }
        return m;
    }

    private static Model Skirt(CoupeSurface body, int sign, float rear, float front, float bottom)
    {
        var m = new Model();
        float[] stations = { rear, rear + .07f, front - .09f, front };
        var sections = new Vector3[stations.Length][];
        for (int i = 0; i < stations.Length; i++)
        {
            float z = stations[i], stock = body.Side(sign, bottom + .10f, z, body.halfWidth - .03f);
            float end = i == 0 || i == stations.Length - 1 ? .014f : 0;
            sections[i] = new[] {
                new Vector3(sign * (stock - .014f), bottom + .105f, z),
                new Vector3(sign * (body.halfWidth + .043f + end), bottom + .070f, z),
                new Vector3(sign * (body.halfWidth + .070f + end), bottom + .013f, z),
                new Vector3(sign * (body.halfWidth + .082f + end), bottom - .004f, z),
                new Vector3(sign * (body.halfWidth + .084f + end), bottom - .018f, z),
                new Vector3(sign * (stock - .014f), bottom - .018f, z)
            };
        }
        for (int i = 0; i < stations.Length - 1; i++)
            for (int j = 0; j < sections[i].Length; j++)
            {
                int k = (j + 1) % sections[i].Length;
                var center = new Vector3(sign * (body.halfWidth + .025f), bottom + .04f, stations[i]);
                m.Quad(sections[i][j], sections[i + 1][j], sections[i + 1][k], sections[i][k],
                    (sections[i][j] + sections[i][k]) * .5f - center, j >= 2 ? 1 : 0);
            }
        foreach (int i in new[] { 0, stations.Length - 1 })
            for (int j = 1; j < sections[i].Length - 1; j++)
                m.Triangle(sections[i][0], sections[i][j], sections[i][j + 1], Vector3.forward * (i == 0 ? -1 : 1), 1);
        // Raised graphite insert with angled ends, distinct from the red rocker.
        var insert = new[] { new Vector2(rear + .05f, bottom - .007f),
            new Vector2(front - .045f, bottom - .007f), new Vector2(front - .14f, bottom + .035f),
            new Vector2(rear + .14f, bottom + .035f) };
        m.Prism(insert, new Vector3(sign * (body.halfWidth + .073f), 0, 0),
            Vector3.forward, Vector3.up, .022f, 1);
        return m;
    }

    private static Model Wing(CoupeSurface body, float width, float deckZ, float deckY)
    {
        var m = new Model();
        float height = body.bounds.max.y - .110f;
        Vector2[] foil = { new Vector2(-.12f, -.006f), new Vector2(-.08f, .016f),
            new Vector2(.05f, .022f), new Vector2(.12f, .008f), new Vector2(.09f, -.008f) };
        Vector3 P(float x, int i) => new Vector3(x, height + foil[i].y, deckZ + foil[i].x);
        for (int j = 0; j < foil.Length; j++)
        {
            int k = (j + 1) % foil.Length;
            m.Quad(P(-width, j), P(width, j), P(width, k), P(-width, k),
                new Vector3(0, (foil[j].y + foil[k].y) * .5f - .003f, (foil[j].x + foil[k].x) * .5f),
                j < 3 ? 0 : 1);
        }
        foreach (int sign in new[] { -1, 1 })
        {
            var center = Enumerable.Range(0, foil.Length).Select(i => P(sign * width, i))
                .Aggregate(Vector3.zero, (a, b) => a + b) / foil.Length;
            for (int j = 0; j < foil.Length; j++)
                m.Triangle(center, P(sign * width, j), P(sign * width, (j + 1) % foil.Length), Vector3.right * sign);
            m.Prism(new[] { new Vector2(-.15f, -.055f), new Vector2(.13f, -.070f),
                new Vector2(.14f, .042f), new Vector2(-.14f, .060f) },
                new Vector3(sign * width, height, deckZ), Vector3.forward, Vector3.up, .015f);
            float x = sign * width * .55f;
            float baseY = body.TopBelow(x, deckZ + .06f, deckY + .016f);
            m.Prism(new[] { new Vector2(.09f, baseY), new Vector2(.018f, height - .010f),
                new Vector2(-.042f, height - .010f), new Vector2(.026f, baseY) },
                new Vector3(x, 0, deckZ), Vector3.forward, Vector3.up, .026f, 1);
            m.Box(new Vector3(x, baseY + .007f, deckZ + .06f), new Vector3(.087f, .017f, .14f), 1);
            foreach (float z in new[] { deckZ + .015f, deckZ + .11f })
                m.Tube(new Vector3(x, baseY + .016f, z), new Vector3(x, baseY + .020f, z), .005f, 0, 8, 2);
        }
        return m;
    }

    private static List<Bounds> VentCuts() => new[] { -1, 1 }.Select(sign =>
        Limits(new Vector3(sign < 0 ? -1 : .47f, .047f, .443f),
            new Vector3(sign < 0 ? -.47f : 1, .182f, .558f))).ToList();

    private static Model Flare(CoupeSurface body, Vector3 axle, float radius, int sign, bool rear)
    {
        // A broad, flat-topped painted shoulder sweeps into a narrower wheel lip.
        // The rear edge of the front flare stops before the separate gill recess.
        var m = new Model();
        const int segments = 24, rows = 5;
        var skin = new Vector3[segments + 1, rows];
        var inside = new Vector3[segments + 1, rows];
        float lip = body.halfWidth + (rear ? .112f : .096f);
        for (int i = 0; i <= segments; i++)
        {
            float angle = Mathf.Lerp(-24, 204, i / (float)segments) * Mathf.Deg2Rad;
            float sy = Mathf.Sin(angle), sz = Mathf.Cos(angle);
            float r = radius + .012f;
            float mountZ = axle.z + sz * (r + .105f);
            if (!rear) mountZ = Mathf.Max(.563f, mountZ);
            float mountY = axle.y + sy * (r + .088f);
            if (sy > .1f && body.Ray(new Vector3(sign * .50f, 3, mountZ), Vector3.down, out var top))
                mountY = Mathf.Min(mountY, top.y - .010f);
            float stock = body.Side(sign, mountY, mountZ, body.halfWidth - .02f);
            var mount = new Vector3(sign * (stock + .002f), mountY, mountZ);
            var rim = new Vector3(sign * lip, axle.y + sy * r, axle.z + sz * r);
            for (int j = 0; j < rows; j++)
            {
                float t = j == 0 ? 0 : j == 1 ? .19f : j == 2 ? .64f : j == 3 ? .90f : 1;
                var p = Vector3.Lerp(mount, rim, t);
                p.x = sign * Mathf.Lerp(stock + .002f, lip,
                    j == 0 ? 0 : j == 1 ? .28f : j == 2 ? .93f : j == 3 ? 1 : .94f);
                skin[i, j] = p;
                inside[i, j] = BodyKitFenderLinerAuthoring.InsidePoint(p, axle, radius, sign, j / (float)(rows - 1));
            }
        }
        for (int i = 0; i < segments; i++)
        {
            for (int j = 0; j < rows - 1; j++)
            {
                m.Quad(skin[i,j], skin[i+1,j], skin[i+1,j+1], skin[i,j+1], Vector3.right * sign);
                m.Quad(inside[i,j], inside[i,j+1], inside[i+1,j+1], inside[i+1,j], Vector3.left * sign, 1);
            }
            foreach (int j in new[] { 0, rows - 1 })
            {
                var radial = (skin[i,j] + skin[i+1,j]) * .5f - axle;
                radial.x = 0;
                m.Quad(skin[i,j], inside[i,j], inside[i+1,j], skin[i+1,j],
                    radial * (j == 0 ? 1 : -1), j == 0 ? 0 : 1);
            }
        }
        foreach (int i in new[] { 0, segments })
            for (int j = 0; j < rows - 1; j++)
                m.Quad(skin[i,j], skin[i,j+1], inside[i,j+1], inside[i,j],
                    BodyKitFenderLinerAuthoring.EndNormal(i == 0 ? -24 : 204, i == 0));
        // The concept has a sparse line of small dark fasteners above the arch,
        // rather than a gasket and studs all the way around the tyre.
        foreach (int i in new[] { 6, 10, 14, 18 })
        {
            var p = Vector3.Lerp(skin[i,0], skin[i,1], .36f);
            m.Tube(p - Vector3.right * sign * .001f, p + Vector3.right * sign * .004f, .006f, 0, 8, 1);
            m.Tube(p + Vector3.right * sign * .004f, p + Vector3.right * sign * .005f, .003f, 0, 6, 2);
        }
        return m;
    }

    private static Model FenderVents(CoupeSurface body)
    {
        var m = new Model();
        foreach (int sign in new[] { -1, 1 })
        {
            Vector3 Face(Vector2 p)
            {
                float stock = body.Side(sign, p.y, p.x, body.halfWidth - .03f);
                float shoulder = Mathf.InverseLerp(.433f, .449f, p.x) *
                    Mathf.InverseLerp(.030f, .066f, p.y) * Mathf.InverseLerp(.226f, .183f, p.y);
                return new Vector3(sign * Mathf.Lerp(stock + .003f, .618f, shoulder), p.y, p.x);
            }
            var hole = new[] { new Vector2(.451f, .085f), new Vector2(.518f, .085f),
                new Vector2(.551f, .181f), new Vector2(.458f, .181f) };
            SkylineAeroStyleRevision.Skin(m, Rect(.433f, .568f, .030f, .226f),
                new[] { hole }, Face, Vector3.right * sign, .029f);
            // Close the forward shoulder into the arch, including the visible
            // return behind the gills when looking back from the front bumper.
            for (int i = 0; i < 24; i++)
            {
                var a = Face(new Vector2(.568f, Mathf.Lerp(.030f,.226f,i/24f)));
                var b = Face(new Vector2(.568f, Mathf.Lerp(.030f,.226f,(i+1)/24f)));
                var inward = Vector3.left * sign;
                m.Quad(a+inward*.010f,b+inward*.010f,b+inward*.092f,a+inward*.092f,Vector3.forward);
            }
            for (int i = 1; i <= 3; i++)
            {
                float y = Mathf.Lerp(.085f, .181f, i / 4f);
                float z0 = Mathf.Lerp(.451f, .458f, i / 4f), z1 = Mathf.Lerp(.518f, .551f, i / 4f);
                var a = Face(new Vector2(z0 + .003f, y)) - Vector3.right * sign * .009f;
                var b = Face(new Vector2(z1 - .003f, y)) - Vector3.right * sign * .009f;
                var drop = Vector3.down * .011f - Vector3.right * sign * .012f;
                m.Quad(a,b,b+drop,a+drop,Vector3.right * sign,3);
                m.Quad(a,b,b+Vector3.up*.004f,a+Vector3.up*.004f,Vector3.right * sign,3);
            }
        }
        return m;
    }

    private static Mesh Store(Mesh mesh, string name, StringBuilder report)
    {
        mesh.name = name;
        try
        {
            SkylineAeroStyleRevision.CleanClippedShell(mesh);
            // Sample paint coherently instead of repeating palette gradients on every triangle.
            var uv = mesh.uv;
            var points = mesh.vertices;
            foreach (int i in mesh.GetTriangles(0).Distinct())
                if (uv[i].x > .28f && uv[i].x < .37f && uv[i].y > .62f && uv[i].y < .74f)
                    uv[i] = new Vector2(.316f + points[i].z * .006f, .685f + points[i].y * .012f);
            mesh.uv = uv;
            mesh.RecalculateTangents();
            ValidateMesh(mesh, report);
            string path = Folder + "/Meshes/" + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing)
            {
                EditorUtility.CopySerialized(mesh, existing);
                // A previous bake may have had a different topology. Refresh
                // the native buffers before rendering the saved inspection car.
                existing.vertices = points;
                existing.normals = mesh.normals;
                for (int slot = 0; slot < mesh.subMeshCount; slot++)
                    existing.SetTriangles(mesh.GetTriangles(slot), slot, false);
                existing.RecalculateBounds();
                EditorUtility.SetDirty(existing);
            }
            else
            {
                existing = Object.Instantiate(mesh);
                existing.name = name;
                AssetDatabase.CreateAsset(existing, path);
            }
            return existing;
        }
        finally { Object.DestroyImmediate(mesh); }
    }

    [MenuItem("Tools/Chasing Horizon/Red Coupe Drift King/Generate and Connect Kit")]
    public static void Rebuild()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode before baking.");
        foreach (string folder in new[] { "Meshes", "Parts", "Previews" }) Directory.CreateDirectory(Folder + "/" + folder);
        AssetDatabase.Refresh();
        var report = new StringBuilder("# Red Coupe — Drift King reference\n\n");
        report.AppendLine("Reference: Low Red Drift King Widebody Concept.png. Stock wheel design retained. The unseen rear uses a matching chamfered apron around the coupe's existing diffuser and quad exhaust.\n");
        var car = PrefabUtility.LoadPrefabContents(Source);
        Mesh fit = null;
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var original = car.transform.Find("Car body").GetComponent<MeshFilter>().sharedMesh;
            fit = StripStockParts(original, out string removed);
            report.AppendLine(removed);
            var surface = new CoupeSurface(fit);
            var fw = car.transform.Find("FR");
            float radius = fw.GetComponent<Renderer>().bounds.extents.y;
            float width = surface.halfWidth + .088f;
            float top = fw.localPosition.y + radius * .55f, bottom = fw.localPosition.y - radius * .79f;
            if (!surface.Ray(new Vector3(0, top + .045f, 3), Vector3.back, out var front) ||
                !surface.Ray(new Vector3(0, top, -3), Vector3.forward, out var rear))
                throw new InvalidOperationException("Cannot locate the Red Coupe bumper seams.");
            float hoodHalf = surface.halfWidth * .78f;
            float hoodRear = fw.localPosition.z - .23f, hoodFront = Mathf.Min(front.z - .115f, fw.localPosition.z + .30f);
            float deckZ = rear.z + .19f;
            float deckY = surface.TopBelow(0, deckZ + .06f, surface.bounds.min.y + surface.bounds.size.y * .65f);
            var cuts = new List<Bounds> {
                Limits(new Vector3(-3, -3, front.z - .135f), new Vector3(3, top, 3)),
                Limits(new Vector3(-3, -3, -3), new Vector3(3, top, rear.z + .19f)),
                Limits(new Vector3(-hoodHalf, .16f, hoodRear), new Vector3(hoodHalf, .55f, hoodFront)),
                Limits(new Vector3(-3, deckY + .026f, -3), new Vector3(3, 3, rear.z + .30f))
            };
            cuts.AddRange(VentCuts());
            var pivot = car.transform.Find("Car body");
            var first = AssetDatabase.LoadAssetAtPath<RedCoupeBodyKitDefinition>(RedCoupeBodyKitSetup.ResourcePath);
            var shell = Store(CutShell(fit, cuts), "Drift King Fitted Body", report);
            pivot.GetComponent<MeshFilter>().sharedMesh = shell;
            pivot.Find("Inset rally lenses").GetComponent<MeshFilter>().sharedMesh = first.headlights;
            var kit = new GameObject("Drift King Widebody Kit");
            kit.transform.SetParent(pivot, false);
            var materials = first.kitPrefab.transform.Find("Twin Vent Racing Hood").GetComponent<MeshRenderer>().sharedMaterials;
            const string graphitePath = Folder + "/Intercooler Graphite.mat";
            var graphite = AssetDatabase.LoadAssetAtPath<Material>(graphitePath);
            if (!graphite)
            {
                graphite = GarageAuthoring.PartMaterial(materials[1], "Intercooler Graphite", CarFinish.Graphite);
                graphite.SetColor("_BaseColor", new Color32(74, 81, 86, 255));
                AssetDatabase.CreateAsset(graphite, graphitePath);
            }
            void Part(Model model, string name)
            {
                var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                try
                {
                    part.GetComponent<MeshFilter>().sharedMesh = Store(model.Mesh(name), name, report);
                    var slots = materials.ToArray();
                    if (name == BumperName || name == VentName) slots[3] = graphite;
                    part.GetComponent<MeshRenderer>().sharedMaterials = slots;
                    var prefab = PrefabUtility.SaveAsPrefabAsset(part, Folder + "/Parts/" + name + ".prefab");
                    PrefabUtility.InstantiatePrefab(prefab, kit.transform);
                }
                finally { Object.DestroyImmediate(part); }
            }
            Part(Bumper(width, top, bottom, front.z), BumperName);
            Part(Splitter(width + .032f, front.z, bottom), "Graphite Splitter and Swept Fences");
            Part(VentedHood(surface, original, hoodHalf, hoodRear, hoodFront, ventStart: .20f, ventEnd: .42f),
                "Drift King Twin Vent Hood");
            Part(Wing(surface, width + .018f, deckZ, deckY), "Painted GT Wing and Black Stays");
            foreach (int sign in new[] { -1, 1 })
            {
                string side = sign < 0 ? "Left" : "Right";
                Part(Flare(surface, fw.localPosition, radius, sign, false), "Front " + side + " Drift King Fender");
                Part(Flare(surface, car.transform.Find("RR").localPosition, radius, sign, true), "Rear " + side + " Drift King Fender");
                Part(Skirt(surface, sign, car.transform.Find("RR").localPosition.z + radius * 1.02f,
                    fw.localPosition.z - radius * 1.02f, bottom), side + " Stepped Side Skirt");
            }
            Part(FenderVents(surface), VentName);
            Part(RearApron(width, rear.z, top, bottom), "Drift King Rear Apron");
            foreach (string name in new[] { "Rear Five Fin Diffuser", "Quad Hollow Exhaust" })
                PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(
                    RedCoupeBodyKitSetup.KitFolder + "/Parts/" + name + ".prefab"), kit.transform);
            // Restore original ink first; remove only replaced panels and the new vent apertures.
            cuts.Add(Limits(new Vector3(-.50f, .325f, -1.35f), new Vector3(.50f, .56f, -1.05f)));
            Mesh bodyInk = null, brakeInk = null;
            foreach (var f in car.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name == "Toon Panel Lines"))
            {
                var ink = Object.Instantiate(f.sharedMesh);
                var p = ink.vertices; var t = ink.triangles; var kept = new List<int>();
                var matrix = car.transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                for (int i = 0; i < t.Length; i += 6)
                {
                    var a = matrix.MultiplyPoint3x4(p[t[i]]); var b = matrix.MultiplyPoint3x4(p[t[i + 2]]);
                    if (cuts.Any(c => c.Contains(a) || c.Contains(b) || c.Contains((a + b) * .5f))) continue;
                    for (int k = 0; k < 6; k++) kept.Add(t[i + k]);
                }
                ink.SetTriangles(kept, 0);
                bool isBody = f.transform.parent == pivot;
                ink.name = isBody ? "Drift King Body Ink" : "Drift King Brake Ink";
                string path = Folder + "/Meshes/" + ink.name + ".asset";
                var target = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (target)
                {
                    EditorUtility.CopySerialized(ink, target); EditorUtility.SetDirty(target);
                    Object.DestroyImmediate(ink);
                }
                else { AssetDatabase.CreateAsset(ink, path); target = ink; }
                f.sharedMesh = target;
                if (isBody) bodyInk = target; else brakeInk = target;
            }
            PeugeotWidebodyAuthoring.VisualOnly(car);
            car.name = "Red Coupe Drift King - Inspection";
            var definition = AssetDatabase.LoadAssetAtPath<RedCoupeBodyKitDefinition>(ResourcePath);
            if (!definition)
            {
                definition = ScriptableObject.CreateInstance<RedCoupeBodyKitDefinition>();
                AssetDatabase.CreateAsset(definition, ResourcePath);
            }
            definition.body = shell; definition.headlights = first.headlights;
            definition.bodyInk = bodyInk; definition.brakeInk = brakeInk;
            definition.exhaustOutlets = first.exhaustOutlets.ToArray();
            definition.wheelOffsets = new Vector3[4];
            definition.wheelScaleMultipliers = Enumerable.Repeat(Vector3.one, 4).ToArray();
            for (int i = 0; i < 4; i++)
            {
                var wheel = car.transform.Find(WheelNames[i]);
                var bounds = wheel.GetComponent<Renderer>().bounds;
                float sign = Mathf.Sign(wheel.localPosition.x);
                float target = surface.halfWidth + (i < 2 ? .096f : .112f) - .012f;
                definition.wheelOffsets[i] = Vector3.right * sign * (target - (sign > 0 ? bounds.max.x : -bounds.min.x));
                wheel.localPosition += definition.wheelOffsets[i];
            }
            definition.kitPrefab = PrefabUtility.SaveAsPrefabAsset(kit, KitPath);
            EditorUtility.SetDirty(definition);
            PrefabUtility.SaveAsPrefabAsset(car, Inspection);
            AssetDatabase.SaveAssets();
            RenderViews(car, Folder + "/Previews/Red Coupe Drift King");
            RenderReference(car);
            ValidateSavedKit();
            EngineUpgradeAuthoring.BakeDriftKing(report);
            File.WriteAllText(Folder + "/README.md", report + "\n14 reusable baked parts. Default wheels retain their original meshes, scale and materials. Factory and Riveted Widebody remain separate choices.\n\nGarage > Red Coupe > Customize > Body Kit > DRIFT KING.\n");
            AssetDatabase.Refresh();
            Debug.Log("RED COUPE DRIFT KING REFERENCE BAKE PASSED");
        }
        finally { if (fit) Object.DestroyImmediate(fit); PrefabUtility.UnloadPrefabContents(car); }
    }

    private static void RenderReference(GameObject source)
    {
        var preview = new PreviewRenderUtility();
        try
        {
            var car = Object.Instantiate(source);
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            preview.AddSingleGO(car);
            preview.cameraFieldOfView = 19;
            preview.camera.nearClipPlane = .05f;
            preview.camera.farClipPlane = 30;
            preview.camera.clearFlags = CameraClearFlags.SolidColor;
            preview.camera.backgroundColor = new Color(.22f, .26f, .32f);
            preview.ambientColor = new Color(.52f, .54f, .58f);
            preview.lights[0].intensity = 1.45f;
            preview.lights[0].transform.rotation = Quaternion.Euler(40, -35, 0);
            preview.lights[1].intensity = .65f;
            preview.lights[1].transform.rotation = Quaternion.Euler(25, 140, 0);
            preview.camera.transform.position = new Vector3(4.55f, .90f, 4.70f);
            preview.camera.transform.LookAt(new Vector3(0, .225f, 0));
            preview.BeginStaticPreview(new Rect(0, 0, 1540, 1020));
            preview.Render(true);
            var texture = preview.EndStaticPreview();
            File.WriteAllBytes(Folder + "/Previews/Red Coupe Drift King-Reference.png", texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
        }
        finally { preview.Cleanup(); }
    }

    [MenuItem("Tools/Chasing Horizon/Red Coupe Drift King/Validate Saved Kit")]
    public static void ValidateSavedKit()
    {
        var report = new StringBuilder();
        var car = PrefabUtility.LoadPrefabContents(Inspection);
        try
        {
            var kit = car.transform.Find("Car body/Drift King Widebody Kit");
            foreach (var f in kit.GetComponentsInChildren<MeshFilter>())
            {
                if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(f.sharedMesh))) throw new InvalidOperationException("Transient part: " + f.name);
                ValidateMesh(f.sharedMesh, report);
            }
            ValidateFit(car, kit, report, PartCount);
            var stock = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
            foreach (string name in WheelNames)
            {
                var a = stock.transform.Find(name); var b = car.transform.Find(name);
                if (a.localScale != b.localScale || a.GetComponent<MeshFilter>().sharedMesh != b.GetComponent<MeshFilter>().sharedMesh ||
                    !a.GetComponent<Renderer>().sharedMaterials.SequenceEqual(b.GetComponent<Renderer>().sharedMaterials))
                    throw new InvalidOperationException("Default wheel art changed: " + name);
            }
            if (GarageBodyKit.Name(GarageCar.RedCoupe, 2) != "DRIFT KING" ||
                GarageBodyKit.Name(GarageCar.RedCoupe, 1) != "RIVETED WIDEBODY" || GarageBodyKit.CountFor(GarageCar.RedCoupe) != 3)
                throw new InvalidOperationException("Missing garage card name.");
            var shell = new CoupeSurface(car.transform.Find("Car body").GetComponent<MeshFilter>().sharedMesh);
            foreach (int sign in new[] { -1, 1 })
                if (shell.Ray(new Vector3(sign * 2, .110f, .500f), Vector3.left * sign, out var hit) &&
                    sign * hit.x > .4701f)
                    throw new InvalidOperationException("Original body still blocks a fender duct.");
            var bumper = kit.Find(BumperName).GetComponent<MeshFilter>().sharedMesh;
            if (bumper.GetTriangles(2).Length != 0 || bumper.GetTriangles(1).Length == 0)
                throw new InvalidOperationException("Reference front bumper must have dark angular ducts, not round alloy fog lamps.");
            report.AppendLine("\nPASS: 14 saved parts; default wheel meshes/materials; finite mesh data, normals, UV0/UV1, triangle winding, tyre/road clearance; named garage option.");
            File.WriteAllText("Library/RedCoupeDriftKingArtValidation.result", report.ToString());
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }
}
