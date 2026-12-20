using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static partial class EngineUpgradeAuthoring
{
    // Normalized engine art: +Z is the intercooler/intake face. The arrangement,
    // six raised alloy runners, red side cover, large circular turbo, black
    // curved ducts and yellow cap follow the supplied Turbocharged Engine image.
    private static GameObject BuildReferenceTurbo()
    {
        var alloy = TurboMaterial("Turbo lavender alloy", new Color32(152, 142, 167, 255));
        var bright = TurboMaterial("Turbo machined edges", new Color32(192, 183, 203, 255));
        var iron = TurboMaterial("Turbo cast iron", new Color32(61, 52, 68, 255));
        var hose = TurboMaterial("Turbo charcoal hose", new Color32(59, 45, 67, 255));
        var shadow = TurboMaterial("Turbo intake shadow", new Color32(17, 14, 23, 255));
        var cover = TurboMaterial("Turbo red side cover", new Color32(198, 56, 61, 255));
        var yellow = TurboMaterial("Turbo yellow fluid cap", new Color32(247, 181, 28, 255));
        var core = TurboMaterial("Turbo intercooler recess", new Color32(86, 72, 99, 255));
        var root = new GameObject("Turbo Engine");
        var bevel = SaveEngineMesh("Engine bevelled casting", BevelledCasting());
        void Cast(string name, Vector3 p, Vector3 size, Material mat) =>
            EnginePart(root.transform, name, bevel, p, size, Quaternion.identity, mat);
        void Cylinder(string name, Vector3 p, float radius, float length, Vector3 axis, Material mat) =>
            Primitive(root.transform, name, PrimitiveType.Cylinder, p, new Vector3(radius*2, length*.5f, radius*2),
                Quaternion.FromToRotation(Vector3.up, axis), mat);

        Cast("Inline six cylinder block", new Vector3(.07f, -.22f, -.065f), new Vector3(.49f, .28f, .71f), iron);
        Cast("Dark cylinder head", new Vector3(.06f, -.055f, -.065f), new Vector3(.43f, .105f, .69f), iron);
        Cast("Runner shadow plinth", new Vector3(.02f, -.003f, -.065f), new Vector3(.35f, .045f, .66f), shadow);
        for (int i = 0; i < 6; i++)
        {
            float z = -.33f + i*.106f;
            Cast("Alloy intake runner " + (i+1), new Vector3(.015f, .026f, z),
                new Vector3(.31f, .055f, .073f), alloy);
        }
        Cast("Long red side cam cover", new Vector3(.267f, -.012f, -.064f),
            new Vector3(.125f, .095f, .70f), cover);
        for (int i = 0; i < 4; i++)
            Cylinder("Cam cover black bolt", new Vector3(.274f, .037f, -.33f+i*.18f),
                .008f, .008f, Vector3.up, shadow);
        Cast("Intake side manifold", new Vector3(-.185f, -.10f, -.08f),
            new Vector3(.13f, .14f, .59f), iron);

        // Large stepped volute with a genuinely recessed, dark intake. The
        // opening isn't a painted disc; the lip, bore, hub and impeller have depth.
        Vector3 turbo = new Vector3(-.292f, .005f, .205f);
        var scroll = SaveEngineMesh("Turbo compressor scroll", Revolved(new[] {
            new Vector2(.060f,-.074f), new Vector2(.094f,-.059f),
            new Vector2(.124f,-.027f), new Vector2(.132f,.010f),
            new Vector2(.125f,.040f), new Vector2(.106f,.061f),
            new Vector2(.106f,.080f), new Vector2(.094f,.088f),
            new Vector2(.079f,.080f), new Vector2(.067f,.024f),
            new Vector2(.058f,-.014f), new Vector2(.060f,-.074f)
        }, 40));
        EnginePart(root.transform, "Large silver turbo compressor", scroll, turbo,
            Vector3.one, Quaternion.identity, alloy);
        var lip = SaveEngineMesh("Turbo rolled intake lip", Ring(.092f, .007f));
        EnginePart(root.transform, "Machined intake rim", lip, turbo + Vector3.forward*.082f,
            Vector3.one, Quaternion.identity, bright);
        var bore = SaveEngineMesh("Turbo recessed intake bore", Revolved(new[] {
            new Vector2(.077f,.078f), new Vector2(.064f,.021f),
            new Vector2(.059f,-.010f), new Vector2(0,-.010f)
        }, 40));
        EnginePart(root.transform, "Deep black compressor intake", bore, turbo,
            Vector3.one, Quaternion.identity, shadow);
        Cylinder("Recessed impeller hub", turbo + Vector3.forward*.009f,
            .014f, .027f, Vector3.forward, alloy);
        for (int i = 0; i < 9; i++)
        {
            float a = i*2*Mathf.PI/9;
            EnginePart(root.transform, "Recessed impeller blade " + (i+1), bevel,
                turbo + new Vector3(Mathf.Cos(a)*.032f, Mathf.Sin(a)*.032f, .006f),
                new Vector3(.045f, .008f, .018f), Quaternion.Euler(0, 0, i*40+24), core);
        }
        var turbine = SaveEngineMesh("Turbo hot side casting", Revolved(new[] {
            new Vector2(0,-.06f), new Vector2(.07f,-.06f), new Vector2(.091f,-.025f),
            new Vector2(.091f,.02f), new Vector2(.065f,.052f), new Vector2(0,.052f)
        }, 28));
        EnginePart(root.transform, "Dark turbine housing", turbine, turbo - Vector3.forward*.12f,
            Vector3.one, Quaternion.identity, iron);

        var intake = SaveEngineMesh("Turbo curved rear intake duct", CurvedTube(new[] {
            new Vector3(-.15f,.025f,-.39f), new Vector3(-.23f,.025f,-.37f),
            new Vector3(-.33f,.025f,-.29f), new Vector3(-.337f,.025f,-.18f),
            new Vector3(-.312f,.015f,-.015f), new Vector3(-.292f,.005f,.083f)
        }, .053f));
        EnginePart(root.transform, "Large curved charcoal intake duct", intake,
            Vector3.zero, Vector3.one, Quaternion.identity, hose);
        var clamp = SaveEngineMesh("Turbo silver hose clamp", Ring(.056f, .006f));
        foreach (float z in new[] { .025f, .068f })
            EnginePart(root.transform, "Intake stainless clamp", clamp,
                new Vector3(-.297f, Mathf.Lerp(.012f,.007f,(z-.025f)/.043f), z),
                Vector3.one, Quaternion.FromToRotation(Vector3.forward, new Vector3(0,-.1f,1)), bright);
        Cylinder("Intake coupler", new Vector3(-.297f, .010f, .046f),
            .056f, .05f, new Vector3(0,-.1f,1), alloy);
        var charge = SaveEngineMesh("Turbo curved front charge pipe", CurvedTube(new[] {
            new Vector3(-.20f,-.035f,.225f), new Vector3(-.105f,-.035f,.271f),
            new Vector3(.055f,-.038f,.286f), new Vector3(.115f,-.045f,.345f),
            new Vector3(.115f,-.065f,.427f)
        }, .045f));
        EnginePart(root.transform, "Sweeping front charcoal charge pipe", charge,
            Vector3.zero, Vector3.one, Quaternion.identity, hose);
        EnginePart(root.transform, "Charge pipe stainless clamp", clamp,
            new Vector3(-.146f, -.035f, .255f), Vector3.one*.9f,
            Quaternion.FromToRotation(Vector3.forward, new Vector3(1, 0, .25f)), bright);

        Cast("Intercooler alloy frame", new Vector3(0, -.055f, .435f), new Vector3(.77f, .18f, .095f), alloy);
        Cast("Intercooler recessed core", new Vector3(0, -.055f, .485f), new Vector3(.60f, .123f, .012f), core);
        for (int i = 0; i < 6; i++)
            Cast("Horizontal intercooler fin " + (i+1), new Vector3(0, -.106f+i*.0205f, .496f),
                new Vector3(.60f, .010f, .014f), alloy);
        foreach (int sign in new[] { -1, 1 })
            Cast("Intercooler end tank", new Vector3(sign*.34f, -.055f, .442f),
                new Vector3(.085f, .184f, .105f), bright);
        Cast("Front fluid reservoir", new Vector3(.315f, -.077f, .292f), new Vector3(.14f, .13f, .14f), iron);
        Cylinder("Yellow fluid filler cap", new Vector3(.315f, .006f, .292f),
            .043f, .037f, Vector3.up, yellow);
        Cylinder("Yellow cap lower gasket", new Vector3(.315f, -.013f, .292f),
            .047f, .012f, Vector3.up, shadow);

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, Folder + "/Turbo Engine.prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static Material TurboMaterial(string name, Color color)
    {
        var mat = Material(name, color);
        mat.shader = Shader.Find("Chasing Horizon/Matte Facets Ink");
        mat.SetFloat("_Cull", 2);
        mat.SetFloat("_CarToon", 0);
        mat.SetFloat("_CarSilhouetteMask", 0);
        mat.SetFloat("_OutlineWidth", .0013f);
        mat.SetColor("_OutlineColor", new Color32(25, 17, 30, 255));
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void EnginePart(Transform parent, string name, Mesh mesh, Vector3 position,
        Vector3 scale, Quaternion rotation, Material material)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.SetLocalPositionAndRotation(position, rotation);
        go.transform.localScale = scale;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
    }

    private static Mesh SaveEngineMesh(string name, Mesh mesh)
    {
        mesh.name = name;
        string path = Folder + "/" + name + ".asset";
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!saved) { AssetDatabase.CreateAsset(mesh, path); return mesh; }
        EditorUtility.CopySerialized(mesh, saved);
        Object.DestroyImmediate(mesh);
        EditorUtility.SetDirty(saved);
        return saved;
    }

    private static Mesh BevelledCasting()
    {
        var geometry = new Geometry(1);
        void Face(Vector3[] points)
        {
            var normal = Vector3.Cross(points[1]-points[0], points[2]-points[0]).normalized;
            var center = Vector3.zero;
            foreach (var p in points) center += p;
            if (Vector3.Dot(center, normal) < 0) { System.Array.Reverse(points); normal = -normal; }
            var polygon = new List<Vertex>();
            foreach (var p in points) polygon.Add(new Vertex { p = p, n = normal, color = Color.white });
            geometry.Add(polygon, 0);
        }
        const float a = .5f, b = .40f;
        for (int axis = 0; axis < 3; axis++)
            foreach (int sign in new[] { -1, 1 })
            {
                var points = new List<Vector3>();
                foreach (var pair in new[] { new Vector2(-b,-b), new Vector2(b,-b), new Vector2(b,b), new Vector2(-b,b) })
                {
                    var p = Vector3.zero; p[axis] = sign*a;
                    p[(axis+1)%3] = pair.x; p[(axis+2)%3] = pair.y; points.Add(p);
                }
                Face(points.ToArray());
            }
        for (int edge = 0; edge < 3; edge++)
            foreach (int sa in new[] { -1, 1 })
                foreach (int sb in new[] { -1, 1 })
                {
                    int u = (edge+1)%3, v = (edge+2)%3;
                    Vector3 P(float along, float x, float y) {
                        var p = Vector3.zero; p[edge] = along; p[u] = sa*x; p[v] = sb*y; return p;
                    }
                    Face(new[] { P(-b,a,b), P(b,a,b), P(b,b,a), P(-b,b,a) });
                }
        foreach (int x in new[] { -1, 1 })
            foreach (int y in new[] { -1, 1 })
                foreach (int z in new[] { -1, 1 })
                    Face(new[] { new Vector3(x*a,y*b,z*b), new Vector3(x*b,y*a,z*b), new Vector3(x*b,y*b,z*a) });
        return geometry.Mesh();
    }

    // profile = (radius, axial position), revolved around +Z.
    private static Mesh Revolved(Vector2[] profile, int sides)
    {
        var p = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        for (int ring = 0; ring < profile.Length; ring++)
            for (int i = 0; i <= sides; i++)
            {
                float angle = 2*Mathf.PI*i/sides;
                p.Add(new Vector3(Mathf.Cos(angle)*profile[ring].x, Mathf.Sin(angle)*profile[ring].x, profile[ring].y));
                uv.Add(new Vector2(i/(float)sides, ring/(float)(profile.Length-1)));
                if (ring == profile.Length-1 || i == sides) continue;
                int k = ring*(sides+1)+i;
                t.AddRange(new[] { k, k+1, k+sides+1, k+1, k+sides+2, k+sides+1 });
            }
        return EngineMesh(p, t, uv);
    }

    private static Mesh Ring(float radius, float tube)
    {
        var profile = new Vector2[13];
        for (int i = 0; i < profile.Length; i++)
        {
            float a = 2*Mathf.PI*i/(profile.Length-1);
            profile[i] = new Vector2(radius+Mathf.Cos(a)*tube, Mathf.Sin(a)*tube);
        }
        return Revolved(profile, 40);
    }

    private static Mesh CurvedTube(Vector3[] controls, float radius)
    {
        var centers = new List<Vector3>();
        for (int segment = 0; segment < controls.Length-1; segment++)
            for (int step = 0; step < 8; step++)
            {
                float t = step/8f, t2 = t*t, t3 = t2*t;
                var a = controls[Mathf.Max(0,segment-1)]; var b = controls[segment];
                var c = controls[segment+1]; var d = controls[Mathf.Min(controls.Length-1,segment+2)];
                centers.Add(.5f*((2*b)+(-a+c)*t+(2*a-5*b+4*c-d)*t2+(-a+3*b-3*c+d)*t3));
            }
        centers.Add(controls[controls.Length-1]);
        var p = new List<Vector3>(); var uv = new List<Vector2>(); var indices = new List<int>();
        const int sides = 14;
        for (int i = 0; i < centers.Count; i++)
        {
            Vector3 tangent = (centers[Mathf.Min(i+1,centers.Count-1)]-centers[Mathf.Max(0,i-1)]).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, tangent).normalized;
            Vector3 up = Vector3.Cross(tangent, right).normalized;
            for (int j = 0; j <= sides; j++)
            {
                float angle = j*2*Mathf.PI/sides;
                p.Add(centers[i]+radius*(right*Mathf.Cos(angle)+up*Mathf.Sin(angle)));
                uv.Add(new Vector2(j/(float)sides, i/(float)(centers.Count-1)));
                if (i == centers.Count-1 || j == sides) continue;
                int k = i*(sides+1)+j;
                indices.AddRange(new[] { k, k+1, k+sides+1, k+1, k+sides+2, k+sides+1 });
            }
        }
        // Close both ends; a disconnected hose must not expose background.
        for (int end = 0; end < 2; end++)
        {
            int first = end == 0 ? 0 : (centers.Count-1)*(sides+1);
            int center = p.Count;
            p.Add(centers[end == 0 ? 0 : centers.Count-1]); uv.Add(Vector2.zero);
            for (int i = 0; i < sides; i++)
                indices.AddRange(end == 0 ? new[] { center, first+i+1, first+i } : new[] { center, first+i, first+i+1 });
        }
        return EngineMesh(p, indices, uv);
    }

    private static Mesh EngineMesh(List<Vector3> p, List<int> indices, List<Vector2> uv)
    {
        var mesh = new Mesh();
        mesh.SetVertices(p); mesh.SetTriangles(indices, 0); mesh.SetUVs(0, uv);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        return mesh;
    }
}
