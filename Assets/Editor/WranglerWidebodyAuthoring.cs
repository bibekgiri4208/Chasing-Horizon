using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using static RedCoupeWidebodyAuthoring;
using Object = UnityEngine.Object;

// Explicit vehicle-specific art bake. Source prefab, scenes and physics stay untouched.
public static class WranglerWidebodyAuthoring
{
    public const string Source = "Assets/Prefab/Cars/Wrangler.prefab";
    public const string Output = "Assets/3D Models/Cars/Wrangler Widebody";
    public const string KitFolder = Output + "/Reference Kit";
    public const string ResourcePath = "Assets/Resources/Garage/WranglerWidebody.asset";
    private static readonly string[] Wheels = { "FL", "FR", "RL", "RR" };
    public const int PartCount = 15;
    private const float Lip = .775f, Bottom = .075f;
    private const float HoodHalf = .365f, HoodRear = .385f, HoodFront = .985f;

    private static List<Bounds> PanelCuts(GameObject car)
    {
        var cuts = new List<Bounds> {
            Limits(new Vector3(-HoodHalf, .68f, HoodRear), new Vector3(HoodHalf, .83f, HoodFront))
        };
        foreach (string name in new[] { "FR", "RR" })
        {
            var wheel = car.transform.Find(name);
            float z = wheel.localPosition.z, radius = wheel.GetComponent<Renderer>().bounds.extents.y;
            foreach (int sign in new[] { -1, 1 })
                cuts.Add(Limits(new Vector3(sign < 0 ? -1 : .504f, -.1f, z-radius-.16f),
                    new Vector3(sign < 0 ? -.504f : 1, .67f, z+radius+.16f)));
        }
        return cuts;
    }

    private static Mesh StripStockAero(Mesh source, StringBuilder report)
    {
        var islands = Islands(source);
        var removed = new HashSet<int>(islands.bounds.Where(p =>
            (p.Value.max.y < .48f && p.Value.min.z > .95f) ||
            (p.Value.max.y < .45f && p.Value.max.z < -.92f && p.Value.size.x > 1) ||
            (p.Value.min.z > .37f && p.Value.max.y < .67f && Mathf.Abs(p.Value.center.x) > .50f && p.Value.size.x < .05f) ||
            (p.Value.max.y < .35f && p.Value.size.z > .8f && p.Value.size.x < .1f)).Select(p => p.Key));
        if (removed.Count != 8) throw new InvalidOperationException("Expected eight Wrangler factory bumper/step/marker islands, found "+removed.Count);
        var mesh = Object.Instantiate(source);
        for (int s = 0; s < source.subMeshCount; s++)
        {
            var input = source.GetTriangles(s); var kept = new List<int>();
            for (int i = 0; i < input.Length; i += 3)
                if (!removed.Contains(islands.roots[input[i]]))
                    kept.AddRange(new[] { input[i], input[i+1], input[i+2] });
            mesh.SetTriangles(kept, s);
        }
        report.AppendLine("- Removed eight disconnected factory bumper, step and marker islands. Front fenders are clipped at their mounting aprons so the new flares join the hood without gaps.");
        return mesh;
    }

    private static Model Fender(CoupeSurface body, Vector3 wheel, float radius, int sign, bool front)
    {
        var model = new Model();
        // A flat-topped, bevel-cornered Wrangler opening, not a coupe's circular flare.
        var profile = new[] {
            new Vector2(radius+.045f, -.080f), new Vector2(radius+.015f, radius*.72f),
            new Vector2(radius*.58f, radius+.025f), new Vector2(-radius*.58f, radius+.025f),
            new Vector2(-radius-.015f, radius*.72f), new Vector2(-radius-.045f, -.080f)
        };
        const int subdivisions = 8, rows = 5;
        int segments = (profile.Length-1)*subdivisions;
        var skin = new Vector3[segments+1, rows]; var inside = new Vector3[segments+1, rows];
        for (int i = 0; i <= segments; i++)
        {
            int edge = Mathf.Min(i/subdivisions, profile.Length-2);
            var opening = Vector2.Lerp(profile[edge], profile[edge+1], (i-edge*subdivisions)/(float)subdivisions);
            var outer = opening+opening.normalized*.095f;
            float mountY = wheel.y+outer.y, mountZ = wheel.z+outer.x;
            float root = front ? .500f : Mathf.Min(.63f, body.Side(sign, mountY, mountZ, .51f));
            for (int j = 0; j < rows; j++)
            {
                float t = j/(float)(rows-1);
                var p = Vector2.Lerp(outer, opening, t);
                skin[i,j] = new Vector3(sign*Mathf.Lerp(root+.004f, Lip, Mathf.Sin(t*Mathf.PI*.5f)), wheel.y+p.y, wheel.z+p.x);
                inside[i,j] = BodyKitFenderLinerAuthoring.InsidePoint(skin[i,j], wheel, radius, sign, t);
            }
        }
        for (int i = 0; i < segments; i++)
        {
            for (int j = 0; j < rows-1; j++)
            {
                model.Quad(skin[i,j], skin[i+1,j], skin[i+1,j+1], skin[i,j+1], Vector3.right*sign, 1);
                model.Quad(inside[i,j], inside[i,j+1], inside[i+1,j+1], inside[i+1,j], Vector3.left*sign, 1);
            }
            foreach (int j in new[] { 0, rows-1 })
            {
                var radial = new Vector3(0, skin[i,j].y-wheel.y, skin[i,j].z-wheel.z);
                model.Quad(skin[i,j], inside[i,j], inside[i+1,j], skin[i+1,j], radial*(j == 0 ? 1 : -1), 1);
            }
            if (front && Mathf.Min(skin[i,0].z, skin[i+1,0].z) > .42f && Mathf.Max(skin[i,0].z, skin[i+1,0].z) < 1.04f &&
                skin[i,0].y > .39f && skin[i+1,0].y > .39f)
            {
                Vector3 Anchor(int k) => new Vector3(sign*.405f, body.Top(sign*.40f, skin[k,0].z)-.004f, skin[k,0].z);
                var a = skin[i,0]; var b = skin[i+1,0]; var c = Anchor(i+1); var d = Anchor(i);
                model.Triangle(a, b, c, Vector3.up, 1);
                model.Triangle(a, c, d, Vector3.up, 1);
            }
        }
        foreach (int i in new[] { 0, segments })
            for (int j = 0; j < rows-1; j++)
                model.Quad(skin[i,j], skin[i,j+1], inside[i,j+1], inside[i,j],
                    new Vector3(0, -.2f, i == 0 ? 1 : -1), 1);
        for (int i = 2; i < segments; i += 4)
        {
            var p = Vector3.Lerp(skin[i,0], skin[i,1], .65f)+Vector3.right*sign*.002f;
            model.Tube(p, p+Vector3.right*sign*.004f, .006f, 0, 8, 2);
        }
        if (front)
        {
            // Amber marker in its own fixed-color material is added at bake time.
            var p = new Vector3(sign*(Lip+.002f), wheel.y+.245f, wheel.z+.215f);
            model.Tube(p, p+Vector3.right*sign*.006f, .018f, 0, 12, 3);
        }
        return model;
    }

    [MenuItem("Tools/Chasing Horizon/Wrangler Widebody/Refresh Inspection Views")]
    public static void RefreshInspectionViews()
    {
        var car = PrefabUtility.LoadPrefabContents(KitFolder+"/Wrangler Widebody - Inspection.prefab");
        try { Views(car, KitFolder+"/Previews/Wrangler Widebody"); AssetDatabase.Refresh(); }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }

    private static Model FrontBumper()
    {
        var model = new Model();
        var outline = new[] { new Vector2(-.755f, 1.09f), new Vector2(-.79f, 1.16f),
            new Vector2(-.735f, 1.29f), new Vector2(.735f, 1.29f), new Vector2(.79f, 1.16f), new Vector2(.755f, 1.09f) };
        model.Prism(outline, new Vector3(0, .402f, 0), Vector3.right, Vector3.forward, .145f, 1);
        foreach (int sign in new[] { -1, 1 })
        {
            var p = new Vector3(sign*.24f, .406f, 1.294f);
            model.Tube(p-Vector3.forward*.009f, p+Vector3.forward*.012f, .052f, 0, 24, 1);
            model.Tube(p+Vector3.forward*.011f, p+Vector3.forward*.014f, .041f, 0, 24, 4);
            model.Tube(p+Vector3.forward*.013f, p+Vector3.forward*.017f, .044f, .041f, 24, 2);
            model.Prism(new[] { new Vector2(1.07f, Bottom+.02f), new Vector2(1.30f, Bottom+.02f),
                new Vector2(1.23f, .334f), new Vector2(1.16f, .334f) },
                new Vector3(sign*.30f, 0, 0), Vector3.forward, Vector3.up, .032f, 1);
            model.Prism(new[] { new Vector2(1.075f, Bottom+.008f), new Vector2(1.34f, Bottom+.008f),
                new Vector2(1.28f, .18f), new Vector2(1.11f, .20f) },
                new Vector3(sign*.745f, 0, 0), Vector3.forward, Vector3.up, .07f, 1);
        }
        model.Prism(new[] { new Vector2(-.79f, 1.055f), new Vector2(-.80f, 1.29f),
            new Vector2(-.745f, 1.355f), new Vector2(.745f, 1.355f), new Vector2(.80f, 1.29f), new Vector2(.79f, 1.055f) },
            new Vector3(0, Bottom+.015f, 0), Vector3.right, Vector3.forward, .03f, 1);
        model.Box(new Vector3(0, .22f, 1.105f), new Vector3(.65f, .22f, .016f), 1);
        return model;
    }

    private static Model TowShackle()
    {
        var model = new Model();
        var path = new[] { new Vector3(-.032f, .307f, 1.295f), new Vector3(-.032f, .253f, 1.32f),
            new Vector3(-.021f, .238f, 1.325f), new Vector3(.021f, .238f, 1.325f),
            new Vector3(.032f, .253f, 1.32f), new Vector3(.032f, .307f, 1.295f) };
        for (int i = 0; i < path.Length-1; i++) model.Tube(path[i], path[i+1], .009f, 0, 10, 3);
        model.Box(new Vector3(0, .317f, 1.286f), new Vector3(.105f, .027f, .035f), 1);
        model.Tube(new Vector3(-.045f, .304f, 1.296f), new Vector3(.045f, .304f, 1.296f), .007f, 0, 10, 2);
        return model;
    }

    private static Model SideStep(int sign, float front, float rear)
    {
        var model = new Model();
        model.Prism(new[] { new Vector2(sign*.50f, .34f), new Vector2(sign*.565f, .34f),
            new Vector2(sign*.565f, .225f), new Vector2(sign*.765f, .18f),
            new Vector2(sign*.765f, .12f), new Vector2(sign*.50f, .12f) },
            new Vector3(0, 0, (front+rear)*.5f), Vector3.right, Vector3.up, front-rear, 1);
        model.Tube(new Vector3(sign*.60f, .30f, rear), new Vector3(sign*.60f, .30f, front), .014f, 0, 10, 1);
        for (int i = 0; i < 9; i++)
        {
            float z = Mathf.Lerp(rear+.025f, front-.025f, i/8f);
            model.Box(new Vector3(sign*.665f, .204f, z), new Vector3(.12f, .006f, .012f), 1);
        }
        return model;
    }

    private static Model Hood(Mesh source, CoupeSurface surface)
    {
        const float x0 = -.16f, x1 = .16f, z0 = .555f, z1 = .825f;
        var cuts = new List<Bounds> {
            Limits(new Vector3(-3, -3, -3), new Vector3(-HoodHalf, 3, 3)),
            Limits(new Vector3(HoodHalf, -3, -3), new Vector3(3, 3, 3)),
            Limits(new Vector3(-3, -3, -3), new Vector3(3, .68f, 3)),
            Limits(new Vector3(-3, .83f, -3), new Vector3(3, 3, 3)),
            Limits(new Vector3(-3, -3, -3), new Vector3(3, 3, HoodRear)),
            Limits(new Vector3(-3, -3, HoodFront), new Vector3(3, 3, 3)),
            Limits(new Vector3(x0, .67f, z0), new Vector3(x1, .84f, z1))
        };
        var skin = CutShell(source, cuts);
        var model = new Model(); model.AppendThinSkin(skin, .008f); Object.DestroyImmediate(skin);
        Vector3 P(float x, float z, float lift) => new Vector3(x, surface.Top(x, z)+lift, z);
        var corners = new[] { new Vector2(x0, z0), new Vector2(x1, z0), new Vector2(x1, z1), new Vector2(x0, z1) };
        for (int edge = 0; edge < 4; edge++)
            for (int i = 0; i < 12; i++)
            {
                var a = Vector2.Lerp(corners[edge], corners[(edge+1)%4], i/12f);
                var b = Vector2.Lerp(corners[edge], corners[(edge+1)%4], (i+1)/12f);
                var inward = new Vector2(0, (z0+z1)*.5f)-(a+b)*.5f; inward.Normalize();
                var c = b+inward*.015f; var d = a+inward*.015f;
                model.Quad(P(a.x, a.y, .002f), P(b.x, b.y, .002f), P(c.x, c.y, .028f), P(d.x, d.y, .028f), Vector3.up, 1);
                model.Quad(P(d.x, d.y, .028f), P(c.x, c.y, .028f), P(c.x, c.y, -.045f), P(d.x, d.y, -.045f),
                    new Vector3(inward.x, 0, inward.y), 1);
            }
        model.Box(new Vector3(0, .704f, (z0+z1)*.5f), new Vector3(x1-x0, .01f, z1-z0), 1);
        return model;
    }

    private static Model RearBumper()
    {
        var model = new Model();
        model.Prism(new[] { new Vector2(-.75f, -1.05f), new Vector2(-.78f, -1.16f),
            new Vector2(-.70f, -1.25f), new Vector2(.70f, -1.25f), new Vector2(.78f, -1.16f), new Vector2(.75f, -1.05f) },
            new Vector3(0, .33f, 0), Vector3.right, Vector3.forward, .11f, 1);
        model.Box(new Vector3(0, .26f, -1.155f), new Vector3(1.18f, .16f, .02f), 1);
        model.Box(new Vector3(0, .2715f, -1.25f), new Vector3(.315f, .085f, .035f), 1);
        // A red trapezoid, not a new light component or a change to the brake lamps.
        model.Prism(new[] { new Vector2(-.14f, .296f), new Vector2(.14f, .296f),
            new Vector2(.10f, .247f), new Vector2(-.10f, .247f) },
            new Vector3(0, 0, -1.27f), Vector3.right, Vector3.up, .015f, 3);
        return model;
    }

    private static Model RearDiffuser()
    {
        var model = new Model();
        model.Prism(new[] { new Vector2(-.99f, .10f), new Vector2(-1.30f, .19f),
            new Vector2(-1.33f, .16f), new Vector2(-1.02f, .075f) },
            Vector3.zero, Vector3.forward, Vector3.up, 1.40f, 1);
        foreach (float x in new[] { -.56f, -.18f, .18f, .56f })
            model.Prism(new[] { new Vector2(-1.025f, .10f), new Vector2(-1.29f, .20f),
                new Vector2(-1.33f, Bottom), new Vector2(-1.06f, Bottom) },
                new Vector3(x, 0, 0), Vector3.forward, Vector3.up, .018f, 1);
        foreach (int sign in new[] { -1, 1 })
            model.Prism(new[] { new Vector2(-1.02f, .12f), new Vector2(-1.30f, .12f),
                new Vector2(-1.26f, .25f), new Vector2(-1.10f, .28f) },
                new Vector3(sign*.72f, 0, 0), Vector3.forward, Vector3.up, .11f, 1);
        return model;
    }

    private static Model Exhausts()
    {
        var model = new Model();
        foreach (float x in new[] { -.435f, -.33f })
        {
            var end = new Vector3(x, .232f, -1.34f);
            model.Tube(end+Vector3.forward*.13f, end, .045f, .035f, 24, 2);
            model.Tube(end+Vector3.forward*.006f, end-Vector3.forward*.002f, .047f, .035f, 24, 2);
            model.Tube(end+Vector3.forward*.025f, end+Vector3.forward*.023f, .034f, 0, 24, 1);
        }
        return model;
    }

    private static Model Wing()
    {
        var model = new Model();
        model.Prism(new[] { new Vector2(-1.34f, 1.257f), new Vector2(-1.31f, 1.285f),
            new Vector2(-1.12f, 1.292f), new Vector2(-1.06f, 1.27f), new Vector2(-1.13f, 1.25f), new Vector2(-1.29f, 1.245f) },
            Vector3.zero, Vector3.forward, Vector3.up, 1.55f, 1);
        foreach (int sign in new[] { -1, 1 })
        {
            model.Prism(new[] { new Vector2(-1.38f, 1.18f), new Vector2(-1.39f, 1.33f),
                new Vector2(-1.08f, 1.355f), new Vector2(-1.025f, 1.31f), new Vector2(-1.07f, 1.205f) },
                new Vector3(sign*.775f, 0, 0), Vector3.forward, Vector3.up, .026f, 1);
            model.Prism(new[] { new Vector2(-1.065f, .77f), new Vector2(-1.30f, 1.254f),
                new Vector2(-1.235f, 1.254f), new Vector2(-1.025f, .82f) },
                new Vector3(sign*.495f, 0, 0), Vector3.forward, Vector3.up, .035f, 1);
            model.Box(new Vector3(sign*.495f, .797f, -1.046f), new Vector3(.075f, .09f, .04f), 1);
        }
        return model;
    }

    private static Model RoofRack(CoupeSurface surface)
    {
        var model = new Model();
        const float x = .435f, rear = -.935f, front = .13f, floor = 1.17f, top = 1.245f;
        foreach (float y in new[] { floor, top })
        {
            model.Tube(new Vector3(-x, y, rear), new Vector3(-x, y, front), .012f, 0, 12, 1);
            model.Tube(new Vector3(x, y, rear), new Vector3(x, y, front), .012f, 0, 12, 1);
            model.Tube(new Vector3(-x, y, rear), new Vector3(x, y, rear), .012f, 0, 12, 1);
            model.Tube(new Vector3(-x, y, front), new Vector3(x, y, front), .012f, 0, 12, 1);
        }
        for (int i = 0; i < 6; i++)
        {
            float z = Mathf.Lerp(rear+.025f, front-.025f, i/5f);
            model.Tube(new Vector3(-x, floor, z), new Vector3(x, floor, z), .009f, 0, 10, 1);
            foreach (int sign in new[] { -1, 1 })
            {
                model.Tube(new Vector3(sign*x, floor, z), new Vector3(sign*x, top, z), .008f, 0, 10, 1);
                if (i == 0 || i == 5)
                {
                    float roof = surface.Top(sign*.39f, z);
                    model.Tube(new Vector3(sign*.39f, roof+.008f, z), new Vector3(sign*.39f, floor, z), .015f, 0, 10, 1);
                    model.Box(new Vector3(sign*.39f, roof+.007f, z), new Vector3(.07f, .014f, .07f), 1);
                }
            }
        }
        return model;
    }

    private static Model DoorStripes(CoupeSurface surface)
    {
        var model = new Model();
        foreach (int sign in new[] { -1, 1 })
            foreach (int material in new[] { 3, 4 })
            {
                float offset = material == 4 ? .055f : 0, thickness = material == 4 ? .018f : .045f;
                Vector3 P(float z, float height) => new Vector3(sign*(surface.Side(sign, height, z, .503f)+.004f), height, z);
                for (int i = 0; i < 20; i++)
                {
                    float a = Mathf.Lerp(-.26f, .25f, i/20f), b = Mathf.Lerp(-.26f, .25f, (i+1)/20f);
                    float ya = Mathf.Lerp(.445f, .355f, i/20f)+offset, yb = Mathf.Lerp(.445f, .355f, (i+1)/20f)+offset;
                    model.Quad(P(a, ya), P(b, yb), P(b, yb+thickness), P(a, ya+thickness), Vector3.right*sign, material);
                }
            }
        return model;
    }

    private static Material Solid(Material template, string name, Color color)
    {
        var material = new Material(template) { name = name };
        material.SetColor("_BaseColor", color); material.SetFloat("_OutlineWidth", .002f);
        AssetDatabase.CreateAsset(material, KitFolder+"/Materials/"+name+".mat");
        return material;
    }

    [MenuItem("Tools/Chasing Horizon/Wrangler Widebody/Generate and Connect Complete Kit")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Bake outside Play Mode.");
        if (AssetDatabase.IsValidFolder(Output) || File.Exists(ResourcePath))
            throw new InvalidOperationException("Preserve the existing Wrangler bake before generating a replacement.");
        foreach (string name in new[] { "Meshes", "Parts", "Previews", "Materials" }) Directory.CreateDirectory(KitFolder+"/"+name);
        Directory.CreateDirectory(Path.GetDirectoryName(ResourcePath)); AssetDatabase.Refresh();
        var car = PrefabUtility.LoadPrefabContents(Source);
        Mesh original = null, fit = null;
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            car.name = "Wrangler Widebody - Inspection";
            var body = car.transform.Find("Car body/Body").GetComponent<MeshFilter>();
            original = PeugeotWidebodyAuthoring.VehicleMesh(car);
            var report = new StringBuilder("# Wrangler — reference widebody\n\n");
            report.AppendLine("Reference: Blue Wrangler Widebody Kit Sheet.png. Angular graphite riveted flares, deep aero bumper with fog lamps and red tow shackle, single recessed hood scoop, stepped side skirts, four-fin rear diffuser, twin left exhausts, high GT wing, tubular roof rack and red/white door stripes.\n");
            fit = StripStockAero(original, report);
            var surface = new CoupeSurface(fit, .51f);
            var cuts = PanelCuts(car);
            var shell = CutShell(fit, cuts); shell.name = "Wrangler - fitted widebody base shell";
            SaveMesh(shell, KitFolder, report); body.sharedMesh = shell;
            cuts.Add(Limits(new Vector3(-1, -.1f, 1.08f), new Vector3(1, .48f, 1.4f)));
            cuts.Add(Limits(new Vector3(-1, -.1f, -1.3f), new Vector3(1, .45f, -.925f)));
            cuts.Add(Limits(new Vector3(-1, .28f, -.39f), new Vector3(1, .35f, .48f)));
            RetainOriginalInk(car, cuts, KitFolder, report);
            PeugeotWidebodyAuthoring.VisualOnly(car);
            const string art = "Assets/UI/MainMenu/Countryside/Faceted/";
            var trim = AssetDatabase.LoadAssetAtPath<Material>(art+"Charcoal rubber.mat");
            var graphite = Solid(trim, "Wrangler Graphite Aero", new Color32(68, 60, 78, 255));
            var red = Solid(trim, "Wrangler Signal Red", new Color32(218, 40, 53, 255));
            var ivory = Solid(trim, "Wrangler Fog Lamp Ivory", new Color32(223, 226, 221, 255));
            var amber = Solid(trim, "Wrangler Amber Marker", new Color32(245, 148, 28, 255));
            var materials = new[] { body.GetComponent<Renderer>().sharedMaterials[0], graphite,
                AssetDatabase.LoadAssetAtPath<Material>(art+"Cast alloy.mat"), red, ivory };
            var kit = new GameObject("Wrangler Reference Widebody Kit");
            kit.transform.SetParent(car.transform.Find("Car body"), false);
            float front = car.transform.Find("FR").localPosition.z, rear = car.transform.Find("RR").localPosition.z;
            float radius = car.transform.Find("FR").GetComponent<Renderer>().bounds.extents.y;
            foreach (int sign in new[] { -1, 1 })
            {
                string side = sign < 0 ? "Left" : "Right";
                var markerMaterials = (Material[])materials.Clone(); markerMaterials[3] = amber;
                SavePart(Fender(surface, new Vector3(0, car.transform.Find("FR").localPosition.y, front), radius, sign, true),
                    side+" Wrangler Front Riveted Fender", KitFolder, kit.transform, markerMaterials, report);
                SavePart(Fender(surface, new Vector3(0, car.transform.Find("RR").localPosition.y, rear), radius, sign, false),
                    side+" Wrangler Rear Riveted Fender", KitFolder, kit.transform, materials, report);
                SavePart(SideStep(sign, front-radius-.045f, rear+radius+.045f),
                    side+" Wrangler Stepped Aero Skirt", KitFolder, kit.transform, materials, report);
            }
            SavePart(FrontBumper(), "Wrangler Aero Bumper and Twin Fog Lamps", KitFolder, kit.transform, materials, report);
            SavePart(TowShackle(), "Wrangler Red Front Tow Shackle", KitFolder, kit.transform, materials, report);
            SavePart(Hood(fit, surface), "Wrangler Single Scoop Vented Hood", KitFolder, kit.transform, materials, report);
            SavePart(RearBumper(), "Wrangler Rear Bumper and Red Reflector", KitFolder, kit.transform, materials, report);
            SavePart(RearDiffuser(), "Wrangler Four Fin Rear Diffuser V2", KitFolder, kit.transform, materials, report);
            SavePart(Exhausts(), "Wrangler Twin Left Hollow Exhausts", KitFolder, kit.transform, materials, report);
            SavePart(Wing(), "Wrangler High GT Wing V2", KitFolder, kit.transform, materials, report);
            SavePart(RoofRack(surface), "Wrangler Tubular Roof Rack", KitFolder, kit.transform, materials, report);
            SavePart(DoorStripes(surface), "Wrangler Red White Door Stripes", KitFolder, kit.transform, materials, report);
            foreach (string name in Wheels)
            {
                var wheel = car.transform.Find(name);
                wheel.localScale = Vector3.Scale(wheel.localScale, new Vector3(1.13f, 1, 1));
                var bounds = wheel.GetComponent<Renderer>().bounds;
                float sign = Mathf.Sign(wheel.localPosition.x), outer = sign > 0 ? bounds.max.x : -bounds.min.x;
                wheel.localPosition += Vector3.right*sign*(Lip-.018f-outer);
            }
            Views(car, KitFolder+"/Previews/Wrangler Widebody");
            ValidateFit(car, kit.transform, report, PartCount);
            PrefabUtility.SaveAsPrefabAsset(kit, KitFolder+"/Wrangler Widebody Kit.prefab");
            PrefabUtility.SaveAsPrefabAsset(car, KitFolder+"/Wrangler Widebody - Inspection.prefab");
            Connect(car, shell);
            report.AppendLine("\n15 persistent reusable parts. Original grille, lamps, cabin, glass, spare and wheel meshes retained. Eight paints affect the body/hood only; graphite, lamp lenses, tow shackle, stripes and hardware stay fixed. Visual stance only, unchanged source prefab/scenes/collision/handling. Factory restores exact stock meshes, ink, stance and exhausts. No runtime mesh generation.\n\nGarage > Wrangler > Customize > Body Kit > Riveted Widebody.");
            File.WriteAllText(KitFolder+"/README.md", report.ToString());
            AssetDatabase.Refresh(); AssetDatabase.SaveAssets(); ValidateSavedKit();
        }
        finally
        {
            if (original) Object.DestroyImmediate(original);
            if (fit) Object.DestroyImmediate(fit);
            PrefabUtility.UnloadPrefabContents(car);
        }
    }

    private static void Connect(GameObject fitted, Mesh shell)
    {
        var stock = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        var definition = ScriptableObject.CreateInstance<WranglerBodyKitDefinition>();
        definition.body = shell;
        definition.bodyInk = fitted.transform.Find("Car body/Body/Toon Panel Lines").GetComponent<MeshFilter>().sharedMesh;
        definition.kitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder+"/Wrangler Widebody Kit.prefab");
        definition.wheelOffsets = new Vector3[4]; definition.wheelScaleMultipliers = new Vector3[4];
        for (int i = 0; i < Wheels.Length; i++)
        {
            var a = stock.transform.Find(Wheels[i]); var b = fitted.transform.Find(Wheels[i]);
            definition.wheelOffsets[i] = b.localPosition-a.localPosition;
            definition.wheelScaleMultipliers[i] = new Vector3(b.localScale.x/a.localScale.x, b.localScale.y/a.localScale.y, b.localScale.z/a.localScale.z);
        }
        definition.exhaustOutlets = new[] { new Vector3(-.435f, .232f, -1.342f), new Vector3(-.33f, .232f, -1.342f) };
        AssetDatabase.CreateAsset(definition, ResourcePath); AssetDatabase.SaveAssets();
    }

    [MenuItem("Tools/Chasing Horizon/Wrangler Widebody/Refresh Reference Fit")]
    public static void RefreshReferenceFit()
    {
        var car = PrefabUtility.LoadPrefabContents(Source);
        Mesh original = null, fit = null;
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            original = PeugeotWidebodyAuthoring.VehicleMesh(car);
            fit = StripStockAero(original, new StringBuilder());
            var surface = new CoupeSurface(fit, .51f);
            void Replace(Mesh mesh)
            {
                ValidateMesh(mesh, new StringBuilder());
                var saved = AssetDatabase.LoadAssetAtPath<Mesh>(KitFolder+"/Meshes/"+mesh.name+".asset");
                if (!saved) throw new InvalidOperationException("Bake the complete kit first.");
                EditorUtility.CopySerialized(mesh, saved); saved.UploadMeshData(false); EditorUtility.SetDirty(saved);
                Object.DestroyImmediate(mesh);
            }
            var shell = CutShell(fit, PanelCuts(car)); shell.name = "Wrangler - fitted widebody base shell"; Replace(shell);
            Replace(RearBumper().Mesh("Wrangler Rear Bumper and Red Reflector"));
            foreach (string name in Wheels)
            {
                var wheel = car.transform.Find(name);
                int sign = name[1] == 'L' ? -1 : 1;
                string part = (sign < 0 ? "Left" : "Right")+" Wrangler "+(name[0] == 'F' ? "Front" : "Rear")+" Riveted Fender";
                Replace(Fender(surface, wheel.localPosition, wheel.GetComponent<Renderer>().bounds.extents.y, sign, name[0] == 'F').Mesh(part));
            }
            AssetDatabase.SaveAssets();
            var assembled = PrefabUtility.LoadPrefabContents(KitFolder+"/Wrangler Widebody - Inspection.prefab");
            try { Views(assembled, KitFolder+"/Previews/Wrangler Widebody"); }
            finally { PrefabUtility.UnloadPrefabContents(assembled); }
            AssetDatabase.Refresh(); ValidateSavedKit();
        }
        finally
        {
            if (original) Object.DestroyImmediate(original);
            if (fit) Object.DestroyImmediate(fit);
            PrefabUtility.UnloadPrefabContents(car);
        }
    }

    [MenuItem("Tools/Chasing Horizon/Wrangler Widebody/Validate Saved Kit")]
    public static void ValidateSavedKit()
    {
        var car = PrefabUtility.LoadPrefabContents(KitFolder+"/Wrangler Widebody - Inspection.prefab");
        try
        {
            var kit = car.transform.Find("Car body/Wrangler Reference Widebody Kit");
            if (!kit || car.GetComponentsInChildren<MonoBehaviour>(true).Length != 0 ||
                car.GetComponentsInChildren<Collider>(true).Length != 0 || car.GetComponentsInChildren<Rigidbody>(true).Length != 0)
                throw new InvalidOperationException("Inspection assembly must be visual only.");
            var report = new StringBuilder();
            foreach (var f in kit.GetComponentsInChildren<MeshFilter>(true))
            {
                ValidateMesh(f.sharedMesh, report);
                if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(f.sharedMesh)) ||
                    !AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder+"/Parts/"+f.name+".prefab") ||
                    f.GetComponent<Renderer>().sharedMaterials.Any(m => !m || !m.shader || m.shader.name.Contains("Error")))
                    throw new InvalidOperationException("Invalid persistent part: "+f.name);
                if (f.name.Contains("Fender"))
                {
                    if (f.sharedMesh.GetTriangles(0).Length != 0) throw new InvalidOperationException("Wrangler fenders must remain graphite.");
                    var wheel = car.transform.Find((f.name.Contains("Front") ? "F" : "R")+(f.name.StartsWith("Left") ? "L" : "R"));
                    var bounds = wheel.GetComponent<Renderer>().bounds;
                    BodyKitFenderLinerAuthoring.ValidateCoverage(f.sharedMesh, f.transform.InverseTransformPoint(bounds.center),
                        bounds.extents.y, f.name.StartsWith("Left") ? -1 : 1);
                }
            }
            var spare = car.GetComponentsInChildren<MeshFilter>().Single(f => f.name == "Spare wheel").GetComponent<Renderer>().bounds;
            spare.Expand(.004f);
            foreach (var f in kit.GetComponentsInChildren<MeshFilter>(true))
            {
                var points = f.sharedMesh.vertices; var triangles = f.sharedMesh.triangles;
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    var triangle = new Bounds(f.transform.TransformPoint(points[triangles[i]]), Vector3.zero);
                    triangle.Encapsulate(f.transform.TransformPoint(points[triangles[i+1]]));
                    triangle.Encapsulate(f.transform.TransformPoint(points[triangles[i+2]]));
                    if (triangle.Intersects(spare)) throw new InvalidOperationException(f.name+": spare-wheel clearance.");
                }
            }
            ValidateFit(car, kit, report, PartCount);
            var definition = AssetDatabase.LoadAssetAtPath<WranglerBodyKitDefinition>(ResourcePath);
            if (!definition || !definition.body || !definition.bodyInk || !definition.kitPrefab || definition.exhaustOutlets.Length != 2)
                throw new InvalidOperationException("Missing Wrangler garage definition.");
            foreach (string view in new[] { "FrontQuarter", "RearQuarter", "Side", "Front", "Rear", "Top" })
                if (!File.Exists(KitFolder+"/Previews/Wrangler Widebody-"+view+".png"))
                    throw new InvalidOperationException("Missing inspection view: "+view);
            File.WriteAllText("Library/WranglerWidebodyValidation.result",
                "PASS: 15 persistent parts; mesh channels/normals/winding; deep angular wheel-well returns; fixed graphite fenders; materials; four tyre cylinders; spare-wheel clearance; ground clearance; garage definition; six previews.\n"+report);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }

    private static (int[] roots, Dictionary<int, Bounds> bounds) Islands(Mesh mesh)
    {
        var points = mesh.vertices;
        var weld = new Dictionary<Vector3Int, int>();
        var ids = new int[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            var key = Vector3Int.RoundToInt(points[i]*100000);
            if (!weld.TryGetValue(key, out int id)) weld[key] = id = weld.Count;
            ids[i] = id;
        }
        var parents = Enumerable.Range(0, weld.Count).ToArray();
        int Root(int i) { while (parents[i] != i) { parents[i] = parents[parents[i]]; i = parents[i]; } return i; }
        var triangles = mesh.triangles;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            parents[Root(ids[triangles[i+1]])] = Root(ids[triangles[i]]);
            parents[Root(ids[triangles[i+2]])] = Root(ids[triangles[i]]);
        }
        var roots = ids.Select(Root).ToArray();
        var bounds = new Dictionary<int, Bounds>();
        foreach (int i in triangles)
        {
            int id = roots[i];
            if (!bounds.TryGetValue(id, out var b)) b = new Bounds(points[i], Vector3.zero);
            b.Encapsulate(points[i]); bounds[id] = b;
        }
        return (roots, bounds);
    }

    internal static void Views(GameObject source, string prefix)
    {
        var preview = new PreviewRenderUtility();
        try
        {
            var car = Object.Instantiate(source);
            PeugeotWidebodyAuthoring.VisualOnly(car);
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            preview.AddSingleGO(car);
            var bounds = car.GetComponentsInChildren<Renderer>().First().bounds;
            foreach (var renderer in car.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(renderer.bounds);
            preview.camera.nearClipPlane = .05f; preview.camera.farClipPlane = 30;
            preview.camera.orthographic = true;
            preview.camera.clearFlags = CameraClearFlags.SolidColor;
            preview.camera.backgroundColor = new Color(.12f, .15f, .19f);
            preview.ambientColor = new Color(.46f, .48f, .53f);
            preview.lights[0].intensity = 1.4f;
            preview.lights[0].transform.rotation = Quaternion.Euler(40, -35, 0);
            preview.lights[1].intensity = .65f;
            preview.lights[1].transform.rotation = Quaternion.Euler(25, 140, 0);
            var directions = new[] { new Vector3(3, 1.65f, 4), new Vector3(-3, 1.4f, -4),
                Vector3.right, Vector3.forward, Vector3.back, new Vector3(0, 6, .001f) };
            string[] names = { "FrontQuarter", "RearQuarter", "Side", "Front", "Rear", "Top" };
            for (int i = 0; i < names.Length; i++)
            {
                preview.camera.transform.position = bounds.center+directions[i].normalized*7;
                preview.camera.transform.LookAt(bounds.center);
                float size = 0;
                for (int corner = 0; corner < 8; corner++)
                {
                    var p = bounds.center+Vector3.Scale(bounds.extents, new Vector3((corner&1) == 0 ? -1 : 1,
                        (corner&2) == 0 ? -1 : 1, (corner&4) == 0 ? -1 : 1));
                    var v = preview.camera.transform.InverseTransformPoint(p);
                    size = Mathf.Max(size, Mathf.Abs(v.y), Mathf.Abs(v.x)*.75f);
                }
                preview.camera.orthographicSize = size*1.12f;
                preview.BeginStaticPreview(new Rect(0, 0, 1280, 960));
                preview.Render(true);
                var texture = preview.EndStaticPreview();
                File.WriteAllBytes(prefix+"-"+names[i]+".png", texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
            }
        }
        finally { preview.Cleanup(); }
    }

    [MenuItem("Tools/Chasing Horizon/Wrangler Widebody/Inspect Source")]
    public static void Inspect()
    {
        var car = PrefabUtility.LoadPrefabContents(Source);
        Mesh mesh = null;
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            mesh = PeugeotWidebodyAuthoring.VehicleMesh(car);
            var report = new StringBuilder();
            foreach (var f in car.GetComponentsInChildren<MeshFilter>(true))
                report.AppendLine(f.name+": "+f.GetComponent<Renderer>().bounds);
            foreach (string name in Wheels)
                report.AppendLine(name+": "+car.transform.Find(name).localPosition.ToString("F5"));
            foreach (var pair in Islands(mesh).bounds)
                report.AppendLine(pair.Key+": "+pair.Value.min.ToString("F5")+" / "+pair.Value.max.ToString("F5"));
            var surface = new CoupeSurface(mesh, .6f);
            foreach (float z in new[] { -1.3f, -1.1f, -.9f, -.6f, -.3f, 0, .3f, .5f, .7f, .9f, 1.1f, 1.25f })
            {
                report.Append("Top "+z+": ");
                foreach (float x in new[] { 0, .2f, .4f, .5f })
                    report.Append(surface.Ray(new Vector3(x, 3, z), Vector3.down, out var p) ? p.y.ToString("F5")+" " : "none ");
                report.AppendLine();
            }
            File.WriteAllText("Library/WranglerSource.txt", report.ToString());
            Views(car, "Library/WranglerSource");
        }
        finally
        {
            if (mesh) Object.DestroyImmediate(mesh);
            PrefabUtility.UnloadPrefabContents(car);
        }
    }
}
