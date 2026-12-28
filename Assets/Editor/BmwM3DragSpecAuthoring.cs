using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using static RedCoupeWidebodyAuthoring;
using Object = UnityEngine.Object;

// Explicit editor bake. All art is persistent; stock/widebody art and physics are never edited.
public static class BmwM3DragSpecAuthoring
{
    public const string Output = "Assets/3D Models/Cars/BMW M3 Drag Spec";
    public const string KitFolder = Output + "/Reference Kit";
    public const string ResourcePath = "Assets/Resources/Garage/BmwM3DragSpec.asset";
    public const int PartCount = 14;
    private const float Bottom = .055f, Lip = .682f;
    private static readonly string[] Wheels = { "FL", "FR", "RL", "RR" };

    private static List<Bounds> Cuts() => new List<Bounds> {
        Limits(new Vector3(-3, -3, 1.15f), new Vector3(3, .270f, 3)),
        Limits(new Vector3(-3, -3, -3), new Vector3(3, .315f, -1.12f)),
        Limits(new Vector3(-.40f, .39f, .620f), new Vector3(.40f, .56f, 1.20f))
    };

    internal static Mesh FittedShell(Mesh source)
    {
        var cut = CutShell(source,Cuts());
        // Hood replacement affects coachwork only. Keep the complete original
        // glazing submesh, including the windshield's curved lower edge.
        var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        var parts = Enumerable.Range(0,source.subMeshCount).Select(s=>new CombineInstance {
            mesh = s==0 ? cut : source, subMeshIndex = s, transform = Matrix4x4.identity
        }).ToArray();
        mesh.CombineMeshes(parts,false,false);
        Object.DestroyImmediate(cut);
        mesh.name = "BMW M3 Drag Spec Fitted Shell";
        mesh.RecalculateBounds(); mesh.RecalculateTangents();
        Unwrapping.GenerateSecondaryUVSet(mesh);
        return mesh;
    }

    private static Model Fender(CoupeSurface surface, Vector3 wheel, float radius, int sign)
    {
        // Broad sculpted shoulder, crisp outer bevel, rolled lip and substantial closed inner return.
        const int segments = 32, rows = 5;
        float[] offsets = { .114f, .091f, .052f, .004f, 0 };
        var p = new Vector3[segments + 1, rows];
        var inner = new Vector3[segments + 1, rows];
        var m = new Model();
        for (int i = 0; i <= segments; i++)
        {
            float a = Mathf.Lerp(-24, 204, i / (float)segments) * Mathf.Deg2Rad;
            float sy = Mathf.Sin(a), sz = Mathf.Cos(a), opening = radius + .021f;
            float y = wheel.y + sy * (opening + offsets[0]), z = wheel.z + sz * (opening + offsets[0]);
            float drop = 0;
            if (sy > .15f && surface.Ray(new Vector3(sign * .47f, 3, z), Vector3.down, out var shoulder))
                drop = Mathf.Max(0, y - Mathf.Max(wheel.y + sy * (opening + .027f), shoulder.y - .005f));
            float stock = surface.Side(sign, y - drop, z, .56f);
            float[] widths = { stock + .004f, Lip - .046f, Lip, Lip, Lip - .009f };
            for (int j = 0; j < rows; j++)
            {
                float py = Mathf.Max(Bottom+.010f,
                    wheel.y + sy * (opening + offsets[j]) - drop * (j < 2 ? 1 : j == 2 ? .4f : 0));
                float pz = wheel.z + sz * (opening + offsets[j]);
                float width = widths[j];
                if (surface.Ray(new Vector3(sign * 3, py, pz), Vector3.left * sign, out var skin) &&
                    Mathf.Abs(skin.x) > .45f)
                    width = Mathf.Max(width, Mathf.Abs(skin.x) + .006f);
                p[i, j] = new Vector3(sign * width, py, pz);
                inner[i, j] = BodyKitFenderLinerAuthoring.InsidePoint(p[i, j], wheel, radius, sign, j / 4f);
            }
        }
        for (int i = 0; i < segments; i++)
        {
            for (int j = 0; j < rows - 1; j++)
            {
                var outward = j == rows - 2 ?
                    new Vector3(0, wheel.y - p[i, j].y, wheel.z - p[i, j].z) : Vector3.right * sign;
                m.Quad(p[i, j], p[i + 1, j], p[i + 1, j + 1], p[i, j + 1], outward);
                m.Quad(inner[i, j], inner[i, j + 1], inner[i + 1, j + 1], inner[i + 1, j], -outward, 1);
            }
            foreach (int j in new[] { 0, rows - 1 })
            {
                var radial = new Vector3(0, p[i, j].y - wheel.y, p[i, j].z - wheel.z);
                m.Quad(p[i, j], inner[i, j], inner[i + 1, j], p[i + 1, j], radial * (j == 0 ? 1 : -1), j == 0 ? 0 : 1);
            }
        }
        foreach (int i in new[] { 0, segments })
            for (int j = 0; j < rows - 1; j++)
                m.Quad(p[i, j], p[i, j + 1], inner[i, j + 1], inner[i, j],
                    BodyKitFenderLinerAuthoring.EndNormal(i == 0 ? -24 : 204, i == 0), 1);
        if (wheel.z>0)
        {
            // Short horizontal gill bank immediately behind each front flare.
            m.Prism(new[] { new Vector2(.555f,.295f),new Vector2(.661f,.310f),
                new Vector2(.661f,.425f),new Vector2(.555f,.442f) },
                new Vector3(sign*.586f,0,0),Vector3.forward,Vector3.up,.018f);
            for (int i=0;i<4;i++)
                m.Box(new Vector3(sign*.600f,.318f+i*.029f,.607f),new Vector3(.009f,.009f,.080f),1);
        }
        return m;
    }

    // Solid polygonal ribbon on a curved fascia, with an actual recessed duct behind its opening.
    private static void Duct(Model m, Vector2[] opening, Func<Vector2, Vector3> face, float bevel, float depth)
    {
        var center = opening.Aggregate(Vector2.zero, (a, b) => a + b) / opening.Length;
        var rim = opening.Select(face).ToArray();
        var back = opening.Select(p => face(center + (p - center) * .92f) - Vector3.forward * depth).ToArray();
        for (int i = 0; i < opening.Length; i++)
        {
            int j = (i + 1) % opening.Length;
            var a = face(opening[i] + (opening[i] - center).normalized * bevel);
            var b = face(opening[j] + (opening[j] - center).normalized * bevel);
            m.Quad(a, b, rim[j], rim[i], Vector3.forward);
            var n = new Vector3(center.x - (opening[i].x + opening[j].x) * .5f,
                center.y - (opening[i].y + opening[j].y) * .5f, 0);
            m.Quad(rim[i], rim[j], back[j], back[i], n, 1);
        }
        for (int i = 1; i < back.Length - 1; i++)
            m.Triangle(back[0], back[i], back[i + 1], Vector3.forward, 1);
    }

    internal static float NoseZ(float x) => 1.423f - .20f * x * x;

    private static Model FrontBumper(Mesh source)
    {
        var m = new Model();
        var surface = new CoupeSurface(source, .5754f);
        var collar = CutShell(source, new List<Bounds> {
            Limits(new Vector3(-3, .270f, -3), new Vector3(3, 3, 3)),
            Limits(new Vector3(-3, -3, -3), new Vector3(3, 3, 1.15f)),
            Limits(new Vector3(-3, -3, -3), new Vector3(3, .247f, 3))
        });
        m.AppendMesh(collar); Object.DestroyImmediate(collar);
        Vector3 Face(Vector2 p) => new Vector3(p.x, p.y, NoseZ(p.x));
        void Panel(Vector2[] polygon, int material = 0, float inset = 0)
        {
            var center = polygon.Aggregate(Vector2.zero,(a,b)=>a+b)/polygon.Length;
            Vector3 P(Vector2 p) => Face(p)+Vector3.forward*inset;
            for (int i = 0; i < polygon.Length; i++)
            {
                var a = P(polygon[i]); var b = P(polygon[(i+1)%polygon.Length]); var c = P(center);
                m.Triangle(c,a,b,Vector3.forward,material);
                m.Triangle(c-Vector3.forward*.022f,b-Vector3.forward*.022f,a-Vector3.forward*.022f,Vector3.back,material);
                m.Quad(a,a-Vector3.forward*.022f,b-Vector3.forward*.022f,b,(a+b)*.5f-c,material);
            }
        }
        // Connect the original nose seam to the widened, swept bumper shoulder.
        for (int i = 0; i < 32; i++)
        {
            float a = Mathf.Lerp(-.561f, .561f, i / 32f), b = Mathf.Lerp(-.561f, .561f, (i + 1) / 32f);
            Vector3 Upper(float x) => surface.Ray(new Vector3(x, .247f, 3), Vector3.back, out var p) && p.z>1.25f ?
                p : new Vector3(x, .247f, NoseZ(x) - .018f);
            var ca = Upper(a); var cb = Upper(b);
            var da = Face(new Vector2(a*1.17f,.227f)); var db = Face(new Vector2(b*1.17f,.227f));
            m.Triangle(ca,cb,db,new Vector3(0,.3f,1));
            m.Triangle(ca,db,da,new Vector3(0,.3f,1));
        }
        Duct(m, new[] { new Vector2(-.375f, .084f), new Vector2(.375f, .084f),
            new Vector2(.290f, .222f), new Vector2(-.290f, .222f) }, Face, .018f, .088f);
        foreach (int sign in new[] { -1, 1 })
        {
            Duct(m, new[] { new Vector2(sign * .438f, .090f), new Vector2(sign * .635f, .090f),
                new Vector2(sign * .647f, .221f), new Vector2(sign * .384f, .221f) }, Face, .014f, .070f);
            // Splayed painted buttresses define the three large intake shapes.
            Panel(new[] { new Vector2(sign * .289f, .232f), new Vector2(sign * .386f, .232f),
                new Vector2(sign * .444f, .073f), new Vector2(sign * .370f, .073f) });
            Panel(new[] { new Vector2(sign * .635f, .232f), new Vector2(sign * .668f, .223f),
                new Vector2(sign * .681f, .079f), new Vector2(sign * .634f, .073f) });
            float z = NoseZ(sign * .501f);
            m.Box(new Vector3(sign * .501f, .238f, z + .004f), new Vector3(.192f, .024f, .015f), 1);
            m.Box(new Vector3(sign * .501f, .239f, z + .013f), new Vector3(.166f, .009f, .006f), 4);
            // Close the bumper back to the factory wheel-arch seam.
            m.Quad(new Vector3(sign * .565f, .247f, 1.15f), new Vector3(sign * .665f, .227f, NoseZ(.665f)),
                new Vector3(sign * .679f, .078f, NoseZ(.665f)), new Vector3(sign * .605f, .078f, 1.15f),
                Vector3.right * sign);
            // Two thin swept canards, not the widebody's splitter support rods.
            foreach (float h in new[] { .112f, .166f })
                m.Prism(new[] { new Vector2(1.17f, h + .045f), new Vector2(1.365f, h),
                    new Vector2(1.39f, h - .012f), new Vector2(1.22f, h + .006f) },
                    new Vector3(sign * .675f, 0, 0), Vector3.forward, Vector3.up, .025f, 0);
        }
        foreach (float x in new[] { -.19f, 0, .19f })
            m.Prism(new[] { new Vector2(1.333f, .087f), new Vector2(1.410f, .087f),
                new Vector2(1.410f, .218f), new Vector2(1.333f, .218f) },
                new Vector3(x, 0, 0), Vector3.forward, Vector3.up, .010f, 1);
        return m;
    }

    private static Model Splitter()
    {
        var m = new Model();
        var polygon = new List<Vector2> { new Vector2(-.685f, 1.12f), new Vector2(.685f, 1.12f) };
        for (int i = 0; i <= 24; i++)
        {
            float x = Mathf.Lerp(.713f, -.713f, i / 24f);
            polygon.Add(new Vector2(x, NoseZ(x) + .055f));
        }
        m.Prism(polygon.ToArray(), new Vector3(0, Bottom, 0), Vector3.right, Vector3.forward, .014f, 1);
        // Painted raised lip follows the splitter perimeter, not a flat rectangular shelf.
        for (int i = 2; i < polygon.Count - 1; i++)
        {
            var a = polygon[i]; var b = polygon[i + 1];
            var n = ((a + b) * .5f - new Vector2(0, 1.25f)).normalized;
            var aa = a - n * .018f; var bb = b - n * .018f;
            m.Prism(new[] { a, b, bb, aa }, new Vector3(0, Bottom + .014f, 0),
                Vector3.right, Vector3.forward, .014f);
        }
        return m;
    }

    private static Model Skirt(int sign, float front, float rear)
    {
        var m = new Model();
        float x = sign * .637f;
        // Recessed slot, lower projecting rail and two angled bridges.
        m.Prism(new[] { new Vector2(rear, .066f), new Vector2(front, .066f),
            new Vector2(front, .161f), new Vector2(rear, .161f) },
            new Vector3(sign * .586f, 0, 0), Vector3.forward, Vector3.up, .034f, 1);
        m.Prism(new[] { new Vector2(rear - .015f, .060f), new Vector2(front + .015f, .060f),
            new Vector2(front, .082f), new Vector2(rear, .082f) },
            new Vector3(x, 0, 0), Vector3.forward, Vector3.up, .100f);
        m.Prism(new[] { new Vector2(rear, .143f), new Vector2(front, .143f),
            new Vector2(front, .171f), new Vector2(rear, .171f) },
            new Vector3(sign * .614f, 0, 0), Vector3.forward, Vector3.up, .072f);
        foreach (float z in new[] { rear + .07f, front - .15f })
            m.Prism(new[] { new Vector2(z, .080f), new Vector2(z + .065f, .080f),
                new Vector2(z + .120f, .145f), new Vector2(z + .055f, .145f) },
                new Vector3(x, 0, 0), Vector3.forward, Vector3.up, .076f);
        return m;
    }

    internal static Model Hood(CoupeSurface surface, Mesh source)
    {
        var m = new Model();
        var cuts = new List<Bounds> {
            Limits(new Vector3(-3, -3, -3), new Vector3(3, .39f, 3)),
            Limits(new Vector3(-3, .56f, -3), new Vector3(3, 3, 3)),
            Limits(new Vector3(-3, -3, -3), new Vector3(-.40f, 3, 3)),
            Limits(new Vector3(.40f, -3, -3), new Vector3(3, 3, 3)),
            Limits(new Vector3(-3, -3, -3), new Vector3(3, 3, .620f)),
            Limits(new Vector3(-3, -3, 1.20f), new Vector3(3, 3, 3)),
            Limits(new Vector3(-.153f, .39f, .675f), new Vector3(.153f, .56f, 1.055f))
        };
        foreach (int sign in new[] { -1, 1 })
            for (int i = 0; i < 4; i++)
            {
                float x = sign * .280f, z = .713f + i * .076f;
                cuts.Add(Limits(new Vector3(x - .055f, .39f, z), new Vector3(x + .055f, .56f, z + .043f)));
                Vector3 P(float px, float pz, float offset = 0) => new Vector3(px, surface.Top(px, pz) + offset, pz);
                var a = P(x - .055f, z); var b = P(x + .055f, z);
                var c = P(x + .055f, z + .043f); var d = P(x - .055f, z + .043f);
                const float liningTop = .011f, depth = .040f;
                // AppendThinSkin already provides the first 8 mm of the cut
                // edge. The black liner starts below it, never on the same plane.
                m.Quad(a - Vector3.up * depth, b - Vector3.up * depth,
                    c - Vector3.up * depth, d - Vector3.up * depth, Vector3.up, 1);
                m.Quad(a-Vector3.up*liningTop, b-Vector3.up*liningTop,
                    b-Vector3.up*depth, a-Vector3.up*depth, Vector3.forward, 1);
                m.Quad(d-Vector3.up*liningTop, c-Vector3.up*liningTop,
                    c-Vector3.up*depth, d-Vector3.up*depth, Vector3.back, 1);
                m.Quad(a-Vector3.up*liningTop, d-Vector3.up*liningTop,
                    d-Vector3.up*depth, a-Vector3.up*depth, Vector3.right, 1);
                m.Quad(b-Vector3.up*liningTop, c-Vector3.up*liningTop,
                    c-Vector3.up*depth, b-Vector3.up*depth, Vector3.left, 1);
                // Solid, inset blade: clear of both the lining and hood underside.
                var blade = new[] { P(x-.051f,z+.014f,-.023f), P(x+.051f,z+.014f,-.023f),
                    P(x+.051f,z+.038f,-.012f), P(x-.051f,z+.038f,-.012f) };
                var under = blade.Select(p=>p-Vector3.up*.004f).ToArray();
                m.Quad(blade[0],blade[1],blade[2],blade[3],Vector3.up);
                m.Quad(under[0],under[3],under[2],under[1],Vector3.down,1);
                for (int edge=0;edge<4;edge++)
                {
                    int next = (edge+1)%4;
                    m.Quad(blade[edge],under[edge],under[next],blade[next],
                        new Vector3((blade[edge].x+blade[next].x)*.5f-x,0,
                            (blade[edge].z+blade[next].z)*.5f-(z+.026f)));
                }
            }
        var opaque = Object.Instantiate(source);
        for (int s=1;s<opaque.subMeshCount;s++) opaque.SetTriangles(Array.Empty<int>(),s);
        var skin = CutShell(opaque, cuts);
        Object.DestroyImmediate(opaque);
        m.AppendThinSkin(skin, .008f); Object.DestroyImmediate(skin);
        // Low, broad central hood scoop, with a genuinely hollow forward mouth and closed inner chamber.
        float[] stations = { .675f, .72f, .86f, 1.055f };
        float[] heights = { .010f, .048f, .067f, .055f };
        float[] widths = { .153f, .157f, .160f, .151f };
        Vector2[] section = { new Vector2(-1, 0), new Vector2(1, 0),
            new Vector2(.83f, 1), new Vector2(-.83f, 1) };
        Vector3 Point(int i, int j, bool inside)
        {
            float x = section[j].x * (widths[i] - (inside ? .009f : 0));
            float z = stations[i] + (inside && i == 0 ? .009f : 0);
            return new Vector3(x, surface.Top(x, z) + .002f +
                (inside ? .003f : 0) + section[j].y * (heights[i] - (inside ? .006f : 0)), z);
        }
        for (int i = 0; i < stations.Length - 1; i++)
            for (int j = 0; j < section.Length; j++)
            {
                int k = (j + 1) % section.Length;
                var n = new Vector3((section[j].x + section[k].x) * .5f,
                    (section[j].y + section[k].y) * .5f - .3f, 0);
                m.Quad(Point(i, j, false), Point(i + 1, j, false), Point(i + 1, k, false), Point(i, k, false), n);
                m.Quad(Point(i, j, true), Point(i, k, true), Point(i + 1, k, true), Point(i + 1, j, true), -n, 1);
            }
        for (int j = 0; j < section.Length; j++)
        {
            int k = (j + 1) % section.Length;
            m.Quad(Point(3, j, false), Point(3, k, false), Point(3, k, true), Point(3, j, true), Vector3.forward);
        }
        foreach (bool inside in new[] { false, true })
            m.Quad(Point(0, 0, inside), Point(0, 1, inside), Point(0, 2, inside), Point(0, 3, inside),
                inside ? Vector3.forward : Vector3.back, inside ? 1 : 0);
        return m;
    }

    private static Model RearBumper(Mesh source)
    {
        var m = new Model();
        var surface = new CoupeSurface(source,.5754f);
        var collar = CutShell(source, new List<Bounds> {
            Limits(new Vector3(-3, .315f, -3), new Vector3(3, 3, 3)),
            Limits(new Vector3(-3, -3, -1.12f), new Vector3(3, 3, 3)),
            Limits(new Vector3(-3, -3, -3), new Vector3(3, .242f, 3))
        });
        m.AppendMesh(collar); Object.DestroyImmediate(collar);
        // Continuous stepped valance with the reference's central raised exhaust arch.
        Vector2[] rim = { new Vector2(-.672f,.253f),new Vector2(.672f,.253f),
            new Vector2(.690f,.182f),new Vector2(.663f,.136f),new Vector2(.694f,.065f),
            new Vector2(.557f,.065f),new Vector2(.513f,.142f),new Vector2(.216f,.142f),
            new Vector2(.165f,.184f),new Vector2(-.165f,.184f),new Vector2(-.216f,.142f),
            new Vector2(-.513f,.142f),new Vector2(-.557f,.065f),new Vector2(-.694f,.065f),
            new Vector2(-.663f,.136f),new Vector2(-.690f,.182f) };
        m.Prism(rim, new Vector3(0,0,-1.413f), Vector3.right, Vector3.up, .070f);
        foreach (int sign in new[] { -1, 1 })
        {
            for (int i=0;i<12;i++)
            {
                float a = Mathf.Lerp(-1.12f,-1.39f,i/12f), b = Mathf.Lerp(-1.12f,-1.39f,(i+1)/12f);
                var ua = new Vector3(sign*surface.Side(sign,.280f,a,.56f),.280f,a);
                var ub = new Vector3(sign*surface.Side(sign,.280f,b,.56f),.280f,b);
                var da = new Vector3(sign*.657f,.244f,a); var db = new Vector3(sign*.657f,.244f,b);
                m.Triangle(ua,ub,db,Vector3.right*sign);
                m.Triangle(ua,db,da,Vector3.right*sign);
            }
            m.Prism(new[] { new Vector2(-1.12f,.244f),new Vector2(-1.45f,.244f),
                new Vector2(-1.46f,.065f),new Vector2(-1.22f,.077f) },
                new Vector3(sign*.625f,0,0), Vector3.forward,Vector3.up,.064f);
            m.Prism(new[] { new Vector2(sign*.25f,.217f),new Vector2(sign*.53f,.217f),
                new Vector2(sign*.571f,.183f),new Vector2(sign*.285f,.183f) },
                new Vector3(0,0,-1.452f),Vector3.right,Vector3.up,.009f,1);
        }
        m.Prism(new[] { new Vector2(-.044f,.174f),new Vector2(.044f,.174f),
            new Vector2(.032f,.155f),new Vector2(-.032f,.155f) },
            new Vector3(0,0,-1.455f),Vector3.right,Vector3.up,.010f,3);
        return m;
    }

    private static Model Diffuser()
    {
        var m = new Model();
        m.Box(new Vector3(0,.150f,-1.383f), new Vector3(1.15f,.014f,.155f),1);
        foreach (float x in new[] { -.51f, -.32f, -.19f, .19f, .32f, .51f })
            m.Prism(new[] { new Vector2(-1.25f,.141f),new Vector2(-1.474f,.141f),
                new Vector2(-1.474f,.055f),new Vector2(-1.31f,.071f) },
                new Vector3(x,0,0),Vector3.forward,Vector3.up,.012f);
        return m;
    }

    private static Model Exhaust()
    {
        var m = new Model();
        foreach (float x in new[] { -.066f, .066f })
        {
            m.Tube(new Vector3(x,.110f,-1.26f),new Vector3(x,.110f,-1.486f),.048f,.037f,32,2);
            m.Tube(new Vector3(x,.110f,-1.478f),new Vector3(x,.110f,-1.489f),.050f,.037f,32,2);
            m.Tube(new Vector3(x,.110f,-1.265f),new Vector3(x,.110f,-1.268f),.036f,0,32,1);
        }
        return m;
    }

    private static Model Louvers(CoupeSurface surface)
    {
        var m = new Model();
        // Six separate blades sit above the E36's sloped rear glass, with air gaps between them.
        const float upper = -.735f, lower = -1.075f;
        float Width(float z) => Mathf.Lerp(.300f,.385f,Mathf.InverseLerp(upper,lower,z));
        Vector3 P(float x,float z,float lift) => new Vector3(x,
            surface.Top(0,z)-.025f*Mathf.Pow(x/Width(z),2)+lift,z);
        foreach (int sign in new[] { -1,1 })
        {
            var rail = new List<Vector3>();
            for (int i = 0; i <= 6; i++)
            {
                float z = Mathf.Lerp(upper,lower,i/6f);
                rail.Add(P(sign*Width(z),z,.013f));
            }
            for (int i = 0; i < rail.Count-1; i++)
                m.Tube(rail[i],rail[i+1],.010f,0,6,0);
        }
        for (int i = 0; i < 6; i++)
        {
            float z = Mathf.Lerp(upper,lower,i/6f), end = z-.041f;
            float w = Width(z), ew = Width(end);
            var a = P(-w,z,.020f); var b = P(w,z,.020f);
            var c = P(ew,end,.027f); var d = P(-ew,end,.027f);
            m.Quad(a,b,c,d,Vector3.up);
            m.Quad(a-Vector3.up*.008f,d-Vector3.up*.008f,c-Vector3.up*.008f,b-Vector3.up*.008f,Vector3.down,1);
            m.Quad(d,c,c-Vector3.up*.008f,d-Vector3.up*.008f,Vector3.back);
            m.Quad(a,b,b-Vector3.up*.008f,a-Vector3.up*.008f,Vector3.forward);
            m.Quad(a,d,d-Vector3.up*.008f,a-Vector3.up*.008f,Vector3.left);
            m.Quad(b,c,c-Vector3.up*.008f,b-Vector3.up*.008f,Vector3.right);
        }
        return m;
    }

    private static Model Ducktail(CoupeSurface surface)
    {
        var m = new Model();
        // Low, wide raised ducktail with downturned ends. No GT struts or tall endplates.
        float deckY = surface.TopBelow(.40f,-1.24f,.70f);
        float crown = deckY+.090f;
        m.Prism(new[] { new Vector2(-1.205f,crown-.023f),new Vector2(-1.403f,crown-.005f),
            new Vector2(-1.417f,crown+.031f),new Vector2(-1.252f,crown+.032f) },
            Vector3.zero,Vector3.forward,Vector3.up,1.150f);
        foreach (int sign in new[] { -1,1 })
        {
            float footA = surface.TopBelow(sign*.440f,-1.13f,.65f)-.004f;
            float footB = surface.TopBelow(sign*.440f,-1.184f,.65f)-.004f;
            m.Prism(new[] { new Vector2(-1.13f,footA),new Vector2(-1.22f,crown+.030f),
                new Vector2(-1.280f,crown+.020f),new Vector2(-1.184f,footB) },
                new Vector3(sign*.440f,0,0),Vector3.forward,Vector3.up,.035f);
            m.Prism(new[] { new Vector2(-1.372f,crown+.031f),new Vector2(-1.417f,crown+.031f),
                new Vector2(-1.419f,crown-.037f),new Vector2(-1.383f,crown-.027f) },
                new Vector3(sign*.560f,0,0),Vector3.forward,Vector3.up,.028f);
        }
        return m;
    }

    [MenuItem("Tools/Chasing Horizon/BMW M3 Drag Spec/Generate and Connect Complete Kit")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Bake outside Play Mode.");
        if (AssetDatabase.IsValidFolder(Output) || File.Exists(ResourcePath))
            throw new InvalidOperationException("Preserve the existing BMW Drag Spec before generating a replacement.");
        foreach (string name in new[] { "Meshes","Parts","Previews" }) Directory.CreateDirectory(KitFolder+"/"+name);
        AssetDatabase.Refresh();
        var car = PrefabUtility.LoadPrefabContents(BmwM3WidebodyAuthoring.Source);
        Mesh original = null, fit = null;
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            car.name = "BMW M3 Drag Spec - Inspection";
            var report = new StringBuilder("# BMW M3 — Drag Spec\n\nReference: BMW M3 Drag Spec Kit.png.\n");
            original = BmwM3WidebodyAuthoring.VehicleMesh(car);
            fit = BmwM3WidebodyAuthoring.StripStockAero(original,report);
            var surface = new CoupeSurface(fit,.5754f);
            var pivot = car.transform.Find("Car body");
            var body = pivot.Find("Body").GetComponent<MeshFilter>();
            var front = car.transform.Find("FR").localPosition;
            var rear = car.transform.Find("RR").localPosition;
            float radius = car.transform.Find("FR").GetComponent<Renderer>().bounds.extents.y;
            var shell = FittedShell(fit);
            SaveMesh(shell,KitFolder,report);
            var inkCuts = Cuts();
            inkCuts.Add(Limits(new Vector3(-.44f,.55f,-1.42f),new Vector3(.44f,.66f,-1.29f)));
            foreach (var axle in new[] { front,rear })
                foreach (int sign in new[] { -1,1 })
                    inkCuts.Add(Limits(new Vector3(sign<0?-1:.46f,-.05f,axle.z-radius-.13f),
                        new Vector3(sign<0?-.46f:1,.57f,axle.z+radius+.13f)));
            RetainOriginalInk(car,inkCuts,KitFolder,report);
            var ink = body.transform.Find("Toon Panel Lines").GetComponent<MeshFilter>().sharedMesh;
            foreach (Transform child in body.transform.Cast<Transform>().ToArray()) child.SetParent(pivot,true);
            body.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            body.transform.localScale = Vector3.one; body.sharedMesh = shell;
            BmwM3WidebodyAuthoring.MakeVisualOnly(car);
            const string art = "Assets/UI/MainMenu/Countryside/Faceted/";
            var rubber = AssetDatabase.LoadAssetAtPath<Material>(art+"Charcoal rubber.mat");
            Material Solid(string name,Color color)
            {
                var mat = GarageAuthoring.PartMaterial(rubber, name);
                mat.SetColor("_BaseColor",color);
                AssetDatabase.CreateAsset(mat,Output+"/"+name+".mat");
                return mat;
            }
            var materials = new[] { body.GetComponent<Renderer>().sharedMaterials[0],rubber,
                AssetDatabase.LoadAssetAtPath<Material>(art+"Cast alloy.mat"),
                Solid("BMW Drag Rear Reflector",new Color(.88f,.015f,.025f)),
                Solid("BMW Drag LED Lenses",new Color(.90f,.94f,1)) };
            var kit = new GameObject("BMW M3 Reference Drag Spec Kit"); kit.transform.SetParent(pivot,false);
            foreach (int sign in new[] { -1,1 })
            {
                string side = sign<0?"Left":"Right";
                SavePart(Fender(surface,front,radius,sign),side+" Smooth Front Drag Fender",KitFolder,kit.transform,materials,report);
                SavePart(Fender(surface,rear,radius,sign),side+" Smooth Rear Drag Fender",KitFolder,kit.transform,materials,report);
                SavePart(Skirt(sign,front.z-radius-.045f,rear.z+radius+.045f),
                    side+" Recessed Drag Side Skirt",KitFolder,kit.transform,materials,report);
            }
            SavePart(FrontBumper(fit),"Angular Drag Front Bumper and LED Ducts",KitFolder,kit.transform,materials,report);
            SavePart(Splitter(),"Stepped Drag Front Splitter",KitFolder,kit.transform,materials,report);
            SavePart(Hood(surface,fit),"Central Scoop and Eight Louver Hood",KitFolder,kit.transform,materials,report);
            SavePart(RearBumper(fit),"Stepped Drag Rear Bumper",KitFolder,kit.transform,materials,report);
            SavePart(Diffuser(),"Six Fin Center Exit Diffuser",KitFolder,kit.transform,materials,report);
            SavePart(Exhaust(),"Centered Twin Hollow Exhaust",KitFolder,kit.transform,materials,report);
            SavePart(Louvers(surface),"Six Blade Rear Window Louvers",KitFolder,kit.transform,materials,report);
            SavePart(Ducktail(surface),"Raised Ducktail Spoiler",KitFolder,kit.transform,materials,report);
            // Six bilateral parts plus eight front/rear/hood/window assemblies.
            FitWheels(car);
            ValidateFit(car,kit.transform,report,PartCount);
            PrefabUtility.SaveAsPrefabAsset(kit,KitFolder+"/BMW M3 Drag Spec Kit.prefab");
            PrefabUtility.SaveAsPrefabAsset(car,KitFolder+"/BMW M3 Drag Spec - Inspection.prefab");
            Connect(car,shell,ink);
            Views(car);
            report.AppendLine("\nSmooth paintable sculpted fenders (18 mm mounts, 180 mm closed inboard returns), three recessed front ducts, slim white LED lamps, swept double lip and canards, central hollow scoop with eight hood louvers, slotted skirts, stepped rear valance with red reflector, six-fin diffuser, two centered hollow alloy tips, six rear-glass louver blades and a low raised ducktail. Original E36 grille, lights, cabin, wheel meshes and rim materials retained. Eight Garage paints supported; fixed dark ducts and alloy. No runtime geometry, factory-prefab, widebody, scene or handling edits.");
            File.WriteAllText(KitFolder+"/README.md",report.ToString());
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Debug.Log("BMW M3 DRAG SPEC BAKE PASSED");
        }
        finally
        {
            if (original) Object.DestroyImmediate(original);
            if (fit) Object.DestroyImmediate(fit);
            PrefabUtility.UnloadPrefabContents(car);
        }
    }

    private static void FitWheels(GameObject car)
    {
        foreach (string name in Wheels)
        {
            var wheel = car.transform.Find(name);
            // Keep original multispoke wheel/rim art and diameter; fit the reference's wider track.
            var bounds = wheel.GetComponent<Renderer>().bounds;
            float sign = Mathf.Sign(wheel.localPosition.x), outer = sign>0?bounds.max.x:-bounds.min.x;
            wheel.localPosition += Vector3.right*sign*(Lip-.016f-outer);
        }
    }

    [MenuItem("Tools/Chasing Horizon/BMW M3 Drag Spec/Refine Saved Surfaces and Refresh Views")]
    public static void RefineSavedArt()
    {
        var car = PrefabUtility.LoadPrefabContents(KitFolder+"/BMW M3 Drag Spec - Inspection.prefab");
        Mesh original = null,fit = null;
        try
        {
            var report = new StringBuilder();
            var stock = AssetDatabase.LoadAssetAtPath<GameObject>(BmwM3WidebodyAuthoring.Source);
            original = BmwM3WidebodyAuthoring.VehicleMesh(stock);
            fit = BmwM3WidebodyAuthoring.StripStockAero(original,report);
            var surface = new CoupeSurface(fit,.5754f);
            var front = stock.transform.Find("FR").localPosition;
            var rear = stock.transform.Find("RR").localPosition;
            float radius = stock.transform.Find("FR").GetComponent<Renderer>().bounds.extents.y;
            var kit = car.transform.Find("Car body/BMW M3 Reference Drag Spec Kit");
            void Replace(Model model,string name)
            {
                var saved = AssetDatabase.LoadAssetAtPath<Mesh>(KitFolder+"/Meshes/"+name+".asset");
                if (!saved) throw new InvalidOperationException("Missing saved mesh: "+name);
                var replacement = model.Mesh(name);
                ValidateMesh(replacement,report);
                EditorUtility.CopySerialized(replacement,saved); EditorUtility.SetDirty(saved);
                saved.UploadMeshData(false);
                Object.DestroyImmediate(replacement);
                kit.Find(name).GetComponent<MeshFilter>().sharedMesh = saved;
            }
            foreach (int sign in new[] { -1,1 })
            {
                string side = sign<0?"Left":"Right";
                Replace(Fender(surface,front,radius,sign),side+" Smooth Front Drag Fender");
                Replace(Fender(surface,rear,radius,sign),side+" Smooth Rear Drag Fender");
                Replace(Skirt(sign,front.z-radius-.045f,rear.z+radius+.045f),side+" Recessed Drag Side Skirt");
            }
            Replace(FrontBumper(fit),"Angular Drag Front Bumper and LED Ducts");
            Replace(Splitter(),"Stepped Drag Front Splitter");
            Replace(Hood(surface,fit),"Central Scoop and Eight Louver Hood");
            Replace(RearBumper(fit),"Stepped Drag Rear Bumper");
            Replace(Diffuser(),"Six Fin Center Exit Diffuser");
            Replace(Exhaust(),"Centered Twin Hollow Exhaust");
            Replace(Louvers(surface),"Six Blade Rear Window Louvers");
            Replace(Ducktail(surface),"Raised Ducktail Spoiler");
            ValidateFit(car,kit,report,PartCount);
            AssetDatabase.SaveAssets();
            File.AppendAllText(KitFolder+"/README.md","\nSaved-surface refinement (asset GUIDs preserved):\n"+report);
        }
        finally
        {
            if (original) Object.DestroyImmediate(original);
            if (fit) Object.DestroyImmediate(fit);
            PrefabUtility.UnloadPrefabContents(car);
        }
        RefreshViews();
    }

    public static void RefineAndValidate()
    {
        RefineSavedArt();
        BmwM3DragSpecValidation.ValidateSavedKit();
    }

    [MenuItem("Tools/Chasing Horizon/BMW M3 Drag Spec/Refresh Inspection Views")]
    public static void RefreshViews()
    {
        var car = PrefabUtility.LoadPrefabContents(KitFolder+"/BMW M3 Drag Spec - Inspection.prefab");
        try
        {
            foreach (var filter in car.GetComponentsInChildren<MeshFilter>())
                filter.sharedMesh.UploadMeshData(false);
            Views(car);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
        AssetDatabase.Refresh();
    }

    private static void Connect(GameObject car,Mesh shell,Mesh ink)
    {
        var stock = AssetDatabase.LoadAssetAtPath<GameObject>(BmwM3WidebodyAuthoring.Source);
        var matrix = stock.transform.Find("Car body/Body").worldToLocalMatrix*stock.transform.localToWorldMatrix;
        var runtime = Object.Instantiate(shell); runtime.name = "BMW M3 Drag Spec Garage Body";
        runtime.vertices = runtime.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
        runtime.normals = runtime.normals.Select(n=>matrix.inverse.transpose.MultiplyVector(n).normalized).ToArray();
        runtime.RecalculateBounds(); runtime.RecalculateTangents();
        AssetDatabase.CreateAsset(runtime,Output+"/"+runtime.name+".asset");
        var definition = ScriptableObject.CreateInstance<BmwM3BodyKitDefinition>();
        definition.body = runtime; definition.bodyInk = ink;
        definition.kitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder+"/BMW M3 Drag Spec Kit.prefab");
        definition.wheelOffsets = Wheels.Select(n=>car.transform.Find(n).localPosition-stock.transform.Find(n).localPosition).ToArray();
        definition.wheelScaleMultipliers = Enumerable.Repeat(Vector3.one,4).ToArray();
        definition.exhaustOutlets = new[] { new Vector3(-.066f,.110f,-1.489f),new Vector3(.066f,.110f,-1.489f) };
        AssetDatabase.CreateAsset(definition,ResourcePath);
        AssetDatabase.SaveAssets();
    }

    private static void Views(GameObject car)
    {
        // Reference-purple inspection renders; Garage retains the user's saved paint.
        var originals = new List<(MeshRenderer renderer,Material[] materials)>();
        var temporary = new List<Material>();
        foreach (var r in car.GetComponentsInChildren<MeshRenderer>())
        {
            if (r.transform.parent != car.transform.Find("Car body/BMW M3 Reference Drag Spec Kit") && r.name != "Body") continue;
            var materials = r.sharedMaterials;
            originals.Add((r,materials));
            var copy = (Material[])materials.Clone();
            var purple = new Material(copy[0]);
            purple.SetFloat(GarageLivery.Enabled,1);
            purple.SetColor(GarageLivery.PaintColor,new Color32(102,65,119,255));
            purple.SetVector("_GaragePaintRegion",new Vector4(.004f,.132f,.996f,.996f));
            purple.SetMatrix("_GaragePaintProjection",car.transform.worldToLocalMatrix*r.transform.localToWorldMatrix);
            temporary.Add(purple); copy[0]=purple; r.sharedMaterials=copy;
        }
        try { SycloneWidebodyAuthoring.Views(car,KitFolder+"/Previews/BMW M3 Drag Spec",true); }
        finally
        {
            foreach (var original in originals) original.renderer.sharedMaterials=original.materials;
            foreach (var material in temporary) Object.DestroyImmediate(material);
        }
    }
}
