using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using static RedCoupeWidebodyAuthoring;
using Object = UnityEngine.Object;

// Persistent Evo-specific art; the original prefab and driving physics are never edited.
public static class LancerEvoWidebodyAuthoring
{
    public const string Source = "Assets/Prefab/Cars/Lancer_Evo.prefab";
    public const string Output = "Assets/3D Models/Cars/Lancer Evo Widebody";
    public const string KitFolder = Output + "/Reference Kit";
    public const string ResourcePath = "Assets/Resources/Garage/LancerEvoWidebody.asset";

    internal static Mesh VehicleMesh(GameObject car)
    {
        var filter = car.transform.Find("Car body/Body").GetComponent<MeshFilter>();
        var mesh = Object.Instantiate(filter.sharedMesh);
        var matrix = car.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
        mesh.vertices = mesh.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
        mesh.normals = mesh.normals.Select(n => matrix.inverse.transpose.MultiplyVector(n).normalized).ToArray();
        mesh.RecalculateBounds();
        return mesh;
    }

    internal static void MakeVisualOnly(GameObject car)
    {
        foreach (var c in car.GetComponentsInChildren<MonoBehaviour>(true).Where(c => !(c is ArcadeCarController))) Object.DestroyImmediate(c);
        foreach (var c in car.GetComponentsInChildren<ArcadeCarController>(true)) Object.DestroyImmediate(c);
        foreach (var c in car.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (var c in car.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(c);
    }

    internal static Mesh StripStockAero(Mesh source, StringBuilder report)
    {
        var points = source.vertices;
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
        var triangles = source.triangles;
        for (int i = 0; i < triangles.Length; i += 3)
        {
            parents[Root(ids[triangles[i+1]])] = Root(ids[triangles[i]]);
            parents[Root(ids[triangles[i+2]])] = Root(ids[triangles[i]]);
        }
        var groups = new Dictionary<int, Bounds>();
        foreach (int i in triangles)
        {
            int id = Root(ids[i]);
            if (!groups.TryGetValue(id, out var b)) b = new Bounds(points[i], Vector3.zero);
            b.Encapsulate(points[i]); groups[id] = b;
        }
        File.WriteAllText("Library/LancerEvoIslands.txt", string.Join("\n", groups.Select(p =>
            p.Key+" | "+p.Value.min.ToString("F5")+" / "+p.Value.max.ToString("F5"))));
        var removed = new HashSet<int>(groups.Where(p =>
            (p.Value.min.y > .57f && p.Value.max.z < -.95f) ||
            (p.Value.min.y > .45f && p.Value.max.y < .54f && p.Value.min.z > .80f && p.Value.max.z < 1.10f) ||
            (p.Value.max.y < .28f && p.Value.max.z < -1.0f) ||
            (p.Value.min.z > .97f && p.Value.max.y < .13f) ||
            (p.Value.min.z > .94f && p.Value.max.y < .30f && p.Value.size.x < .20f) ||
            (p.Value.max.y < .05f && p.Value.size.z > 1 && p.Value.min.z > -.7f)).Select(p => p.Key));
        if (removed.Count != 27)
            throw new InvalidOperationException("Expected 27 separate Evo stock aero, hood and exhaust islands.");
        var mesh = Object.Instantiate(source);
        for (int s = 0; s < source.subMeshCount; s++)
        {
            var input = source.GetTriangles(s); var kept = new List<int>();
            for (int i = 0; i < input.Length; i += 3)
                if (!removed.Contains(Root(ids[input[i]]))) kept.AddRange(new[] { input[i], input[i+1], input[i+2] });
            mesh.SetTriangles(kept, s);
        }
        var uv = mesh.uv;
        for (int i = 0; i < uv.Length; i++)
            if (points[i].z < -1 && points[i].y < .4f && uv[i].x >= .625f && uv[i].x < .75f && uv[i].y < .125f)
                uv[i] = new Vector2(.31f, .67f);
        mesh.uv = uv;
        report.AppendLine($"- Replaced {removed.Count} disconnected stock aero/hood/exhaust islands on the derived body only.");
        return mesh;
    }

    internal static void RetainBodyInk(GameObject car, List<Bounds> cuts, StringBuilder report, string folder = KitFolder)
    {
        var ink = car.transform.Find("Car body/Body/Toon Panel Lines") ?? car.transform.Find("Car body/Toon Panel Lines");
        var lines = ink.GetComponent<MeshFilter>();
        var source = lines.sharedMesh; var points = source.vertices; var triangles = source.triangles;
        var matrix = car.transform.worldToLocalMatrix*ink.localToWorldMatrix;
        var kept = new List<int>();
        for (int i = 0; i < triangles.Length; i += 6)
        {
            var a = matrix.MultiplyPoint3x4(points[triangles[i]]);
            var b = matrix.MultiplyPoint3x4(points[triangles[i+2]]);
            if (cuts.Any(box => box.Contains(a) || box.Contains(b) || box.Contains((a+b)*.5f))) continue;
            for (int j = 0; j < 6; j++) kept.Add(triangles[i+j]);
        }
        var mesh = Object.Instantiate(source);
        mesh.name = "Lancer Evo - retained original panel ink";
        mesh.SetTriangles(kept, 0);
        AssetDatabase.CreateAsset(mesh, folder+"/Meshes/"+mesh.name+".asset");
        lines.sharedMesh = mesh;
        report.AppendLine("- Original cabin, doors and lamp ink retained outside replaced panels.");
    }

    private static void Connect(GameObject fitted, Mesh shell, float width, float bottom, float rearZ)
    {
        var stock = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        var stockBody = stock.transform.Find("Car body/Body");
        var mesh = Object.Instantiate(shell);
        mesh.name = "Lancer Evo - garage fitted body";
        var matrix = stockBody.worldToLocalMatrix*stock.transform.localToWorldMatrix;
        mesh.vertices = mesh.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
        mesh.normals = mesh.normals.Select(n => matrix.inverse.transpose.MultiplyVector(n).normalized).ToArray();
        mesh.RecalculateBounds(); mesh.RecalculateTangents();
        AssetDatabase.CreateAsset(mesh, Output+"/Lancer Evo - garage fitted body.asset");
        var definition = ScriptableObject.CreateInstance<LancerEvoBodyKitDefinition>();
        definition.body = mesh;
        definition.bodyInk = fitted.transform.Find("Car body/Toon Panel Lines").GetComponent<MeshFilter>().sharedMesh;
        definition.kitPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder+"/Lancer Evo Widebody Kit.prefab");
        string[] names = { "FL", "FR", "RL", "RR" };
        definition.wheelOffsets = new Vector3[4]; definition.wheelScaleMultipliers = new Vector3[4];
        for (int i = 0; i < names.Length; i++)
        {
            var a = stock.transform.Find(names[i]); var b = fitted.transform.Find(names[i]);
            definition.wheelOffsets[i] = b.localPosition-a.localPosition;
            definition.wheelScaleMultipliers[i] = new Vector3(b.localScale.x/a.localScale.x,
                b.localScale.y/a.localScale.y, b.localScale.z/a.localScale.z);
        }
        definition.exhaustOutlets = new[] { -width*.67f, -width*.54f, width*.54f, width*.67f }
            .Select(x => new Vector3(x, bottom+.045f, rearZ-.062f)).ToArray();
        AssetDatabase.CreateAsset(definition, ResourcePath);
        AssetDatabase.SaveAssets();
    }

    private static void RenderKitViews(GameObject source)
    {
        var preview = new PreviewRenderUtility();
        try
        {
            var visual = Object.Instantiate(source);
            MakeVisualOnly(visual);
            foreach (var light in visual.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(light);
            visual.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            preview.AddSingleGO(visual);
            preview.cameraFieldOfView = 27;
            preview.camera.nearClipPlane = .05f; preview.camera.farClipPlane = 30;
            preview.camera.clearFlags = CameraClearFlags.SolidColor;
            preview.camera.backgroundColor = new Color(.12f, .15f, .19f);
            preview.ambientColor = new Color(.46f, .48f, .53f);
            preview.lights[0].intensity = 1.4f;
            preview.lights[0].transform.rotation = Quaternion.Euler(40, -35, 0);
            preview.lights[1].intensity = .65f;
            preview.lights[1].transform.rotation = Quaternion.Euler(25, 140, 0);
            var positions = new[] { new Vector3(3.45f, 1.45f, 4.485f), new Vector3(-3.45f, 1.40f, -4.485f),
                new Vector3(5, .40f, 0), new Vector3(0, .40f, 5), new Vector3(0, .40f, -5), new Vector3(0, 6, .001f) };
            string[] names = { "FrontQuarter", "RearQuarter", "Side", "Front", "Rear", "Top" };
            for (int i = 0; i < positions.Length; i++)
            {
                preview.camera.transform.position = positions[i];
                preview.camera.transform.LookAt(new Vector3(0, .40f, 0));
                preview.camera.orthographic = i >= 2;
                preview.camera.orthographicSize = i == 2 ? 1.22f : i == 5 ? 1.63f : .70f;
                preview.BeginStaticPreview(new Rect(0, 0, 1280, 960));
                preview.Render(true);
                var texture = preview.EndStaticPreview();
                File.WriteAllBytes(KitFolder+"/Previews/Lancer Evo Widebody-"+names[i]+".png", texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
            }
        }
        finally { preview.Cleanup(); }
    }

    private static Model Bumper(Mesh source, bool rear, float bottom, float width)
    {
        float top = rear ? .31f : .30f, cutZ = rear ? -1.06f : 1.04f;
        float endZ = rear ? -1.35f : 1.36f;
        var skin = CutShell(source, new List<Bounds> {
            Limits(new Vector3(-3, top, -3), new Vector3(3, 3, 3)),
            rear ? Limits(new Vector3(-3, -3, cutZ), new Vector3(3, 3, 3)) :
                Limits(new Vector3(-3, -3, -3), new Vector3(3, 3, cutZ))
        });
        float originalBottom = skin.bounds.min.y;
        var points = skin.vertices;
        for (int i = 0; i < points.Length; i++)
        {
            var p = points[i];
            float seam = Mathf.InverseLerp(cutZ, endZ, p.z);
            float low = Mathf.InverseLerp(top, originalBottom, p.y)*seam;
            p.x += Mathf.Sign(p.x)*.085f*low*Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.25f, .49f, Mathf.Abs(p.x)));
            p.y += (bottom+.014f-originalBottom)*Mathf.InverseLerp(top-.06f, originalBottom, p.y)*seam;
            p.z += (rear ? -.018f : .018f)*low;
            points[i] = p;
        }
        skin.vertices = points; skin.RecalculateNormals(); skin.RecalculateBounds();
        var model = new Model();
        var holes = new List<Bounds>();
        if (rear)
        {
            // Raised black diffuser surround, with genuinely open twin exhaust banks.
            holes.Add(Limits(new Vector3(-width*.83f, -2, -3), new Vector3(width*.83f, bottom+.145f, cutZ)));
            // The fitted valance owns the center skin: retaining the source
            // faces behind it causes coplanar triangular paint flicker.
            holes.Add(Limits(new Vector3(-.54f, -2, -3), new Vector3(.54f, top+.001f, cutZ)));
            model.Box(new Vector3(0, bottom+.153f, endZ-.024f), new Vector3(width*1.70f, .035f, .04f), 1);
            model.Box(new Vector3(0, bottom+.073f, endZ-.028f), new Vector3(width*.80f, .13f, .04f), 1);
            float[] stations = { -1, -.78f, 0, .78f, 1 };
            var fascia = new CoupeSurface(skin, width-.112f);
            Vector3 Valance(float s, float t)
            {
                float x = .54f*s, z = endZ+.012f+.19f*Mathf.Pow(Mathf.Abs(s), 4);
                if (fascia.Ray(new Vector3(x, top-.001f, -3), Vector3.forward, out var p)) z = p.z;
                return new Vector3(Mathf.Lerp(.54f, width*.90f, t)*s,
                    Mathf.Lerp(top, bottom+.17f, t),
                    Mathf.Lerp(z, endZ-.025f+.14f*Mathf.Pow(Mathf.Abs(s), 4), t));
            }
            for (int i = 0; i < stations.Length-1; i++)
            {
                var a = Valance(stations[i], 0); var b = Valance(stations[i+1], 0);
                var c = Valance(stations[i+1], 1); var d = Valance(stations[i], 1);
                var inset = Vector3.forward*.02f;
                model.Quad(a, b, c, d, Vector3.back);
                model.Quad(a+inset, d+inset, c+inset, b+inset, Vector3.forward, 1);
                model.Quad(a, a+inset, b+inset, b, Vector3.up);
                model.Quad(d, c, c+inset, d+inset, Vector3.down, 1);
            }
            foreach (float sign in new[] { -1f, 1f })
            {
                var a = Valance(sign, 0); var b = Valance(sign, 1);
                model.Quad(a, b, b+Vector3.forward*.02f, a+Vector3.forward*.02f, Vector3.right*sign);
            }
            foreach (int sign in new[] { -1, 1 })
            {
                model.Box(new Vector3(sign*width*.82f, bottom+.068f, endZ-.024f), new Vector3(.024f, .16f, .04f), 1);
                model.Box(new Vector3(sign*width*.61f, bottom-.006f, endZ-.024f), new Vector3(width*.42f, .018f, .04f), 1);
                model.Prism(new[] { new Vector2(cutZ, bottom+.12f), new Vector2(endZ+.025f, bottom+.14f),
                    new Vector2(endZ-.04f, bottom+.07f), new Vector2(endZ+.01f, bottom),
                    new Vector2(cutZ, bottom+.025f) },
                    new Vector3(sign*(width-.06f), 0, 0), Vector3.forward, Vector3.up, .065f, 1);
            }
        }
        else
        {
            var fascia = new CoupeSurface(skin, width-.112f);
            foreach (var hole in new[] { new Vector4(-.30f, .30f, bottom+.043f, .255f),
                new Vector4(-.535f, -.395f, bottom+.048f, .223f),
                new Vector4(.395f, .535f, bottom+.048f, .223f) })
            {
                holes.Add(Limits(new Vector3(hole.x, hole.z, cutZ), new Vector3(hole.y, hole.w, 3)));
                Vector3 Face(float x, float y)
                {
                    if (fascia.Ray(new Vector3(x, y, 3), Vector3.back, out var p)) return p;
                    return new Vector3(x, y, endZ-.14f*x*x);
                }
                var rim = new[] { Face(hole.x, hole.z), Face(hole.y, hole.z), Face(hole.y, hole.w), Face(hole.x, hole.w) };
                var center = rim.Aggregate(Vector3.zero, (a, b) => a+b)*.25f;
                var back = rim.Select(p => p-Vector3.forward*.075f).ToArray();
                for (int i = 0; i < 4; i++)
                {
                    int j = (i+1)%4;
                    model.Quad(rim[i], rim[j], back[j], back[i], center-(rim[i]+rim[j])*.5f, 1);
                }
                model.Quad(back[0], back[1], back[2], back[3], Vector3.forward, 1);
                if (hole.x < 0 && hole.y > 0)
                {
                    // A dark Evo mouth with a recessed alloy intercooler.
                    model.Box(new Vector3(0, bottom+.125f, endZ-.063f), new Vector3(.48f, .095f, .012f), 2);
                    for (int bar = 0; bar < 6; bar++)
                        model.Box(new Vector3(0, bottom+.085f+bar*.015f, endZ-.054f),
                            new Vector3(.49f, .003f, .007f), 1);
                }
            }
            // Stacked swept canards at the bumper corners, not on the tyre openings.
            foreach (int sign in new[] { -1, 1 })
            {
                // Continuous tapered outer cheek joins the upper stock fascia
                // to the widened lower bumper rather than leaving floating fins.
                var cheek = new[] { new Vector2(sign*.54f, bottom+.016f), new Vector2(sign*(width-.012f), bottom+.016f),
                    new Vector2(sign*.59f, top), new Vector2(sign*.54f, top) };
                Vector3 Face(Vector2 p) => new Vector3(p.x, p.y,
                    1.36f-Mathf.Lerp(.32f, .22f, Mathf.InverseLerp(top, bottom, p.y))*Mathf.Pow(Mathf.Abs(p.x)/width, 2));
                var a = cheek.Select(Face).ToArray();
                var b = a.Select(p => p-Vector3.forward*.075f).ToArray();
                model.Quad(a[0], a[1], a[2], a[3], Vector3.forward);
                model.Quad(b[0], b[3], b[2], b[1], Vector3.back);
                for (int i = 0; i < 4; i++)
                {
                    int j = (i+1)%4;
                    model.Quad(a[i], b[i], b[j], a[j], (a[i]+a[j])*.5f-(a[0]+a[2])*.5f);
                }
                for (int level = 0; level < 2; level++)
                {
                    float y = bottom+.105f+level*.10f;
                    model.Prism(new[] { new Vector2(sign*.55f, 1.25f), new Vector2(sign*(width+.005f), 1.22f),
                        new Vector2(sign*(width+.015f), 1.10f), new Vector2(sign*.57f, 1.03f) },
                        new Vector3(0, y, 0), Vector3.right, Vector3.forward, .009f, 1);
                }
            }
        }
        var open = CutShell(skin, holes);
        var pOpen = open.vertices;
        for (int s = 0; s < open.subMeshCount; s++)
        {
            var input = open.GetTriangles(s); var kept = new List<int>();
            for (int i = 0; i < input.Length; i += 3)
                if (Vector3.Cross(pOpen[input[i+1]]-pOpen[input[i]], pOpen[input[i+2]]-pOpen[input[i]]).sqrMagnitude > 1e-12f)
                    kept.AddRange(new[] { input[i], input[i+1], input[i+2] });
            open.SetTriangles(kept, s);
        }
        model.AppendMesh(open);
        Object.DestroyImmediate(open); Object.DestroyImmediate(skin);
        return model;
    }

    private static Model EvoSplitter(float width, float bottom)
    {
        var model = new Model();
        var outline = new[] { new Vector2(-width+.04f, 1.03f), new Vector2(-width, 1.10f),
            new Vector2(-width, 1.21f), new Vector2(-.60f, 1.31f), new Vector2(-.34f, 1.41f),
            new Vector2(0, 1.45f), new Vector2(.34f, 1.41f), new Vector2(.60f, 1.31f),
            new Vector2(width, 1.21f), new Vector2(width, 1.10f), new Vector2(width-.04f, 1.03f) };
        model.Prism(outline, new Vector3(0, bottom-.006f, 0), Vector3.right, Vector3.forward, .016f, 1);
        // Thin yellow pinstripe follows the stepped Evo lower mouth.
        var edge = new[] { new Vector3(-.65f, bottom+.013f, 1.265f),
            new Vector3(-.36f, bottom+.013f, 1.404f), new Vector3(-.29f, bottom+.034f, 1.418f),
            new Vector3(0, bottom+.034f, 1.451f), new Vector3(.29f, bottom+.034f, 1.418f),
            new Vector3(.36f, bottom+.013f, 1.404f), new Vector3(.65f, bottom+.013f, 1.265f) };
        for (int i = 0; i < edge.Length-1; i++)
        {
            var a = edge[i]; var b = edge[i+1];
            model.Quad(new Vector3(a.x, bottom, a.z-.002f), new Vector3(b.x, bottom, b.z-.002f),
                b+Vector3.up*.010f-Vector3.forward*.002f, a+Vector3.up*.010f-Vector3.forward*.002f, Vector3.forward, 1);
            model.Quad(edge[i], edge[i+1], edge[i+1]+Vector3.up*.009f, edge[i]+Vector3.up*.009f, Vector3.forward, 3);
        }
        return model;
    }

    private static Model EvoDiffuser(float rearZ, float bottom, float width)
    {
        var model = new Model();
        model.Prism(new[] { new Vector2(rearZ+.28f, bottom+.005f), new Vector2(rearZ-.015f, bottom+.072f),
            new Vector2(rearZ-.035f, bottom+.05f), new Vector2(rearZ+.28f, bottom-.016f) },
            Vector3.zero, Vector3.forward, Vector3.up, width*1.80f, 1);
        for (int i = -2; i <= 2; i++)
            model.Prism(new[] { new Vector2(rearZ+.26f, bottom+.001f), new Vector2(rearZ-.02f, bottom+.067f),
                new Vector2(rearZ-.047f, bottom-.032f), new Vector2(rearZ+.18f, bottom-.032f) },
                new Vector3(i*width*.24f, 0, 0), Vector3.forward, Vector3.up, .012f, 1);
        foreach (int sign in new[] { -1, 1 })
            model.Prism(new[] { new Vector2(rearZ+.25f, bottom+.035f), new Vector2(rearZ-.01f, bottom+.055f),
                new Vector2(rearZ-.055f, bottom+.015f), new Vector2(rearZ+.20f, bottom-.01f) },
                new Vector3(sign*width*.89f, 0, 0), Vector3.forward, Vector3.up, width*.20f, 1);
        return model;
    }

    internal static Model EvoFender(CoupeSurface surface, Vector3 wheel, float radius, int sign, bool rear, bool smooth = false)
    {
        const int segments = 32, rows = 6;
        float opening = radius+.019f, lip = surface.halfWidth+(rear ? .112f : .096f);
        float shoulderWidth = smooth ? .064f : .086f;
        var grid = new Vector3[segments+1, rows];
        var inside = new Vector3[segments+1, rows];
        var model = new Model();
        for (int i = 0; i <= segments; i++)
        {
            float angle = Mathf.Lerp(-24, 204, i/(float)segments)*Mathf.Deg2Rad;
            float sy = Mathf.Sin(angle), sz = Mathf.Cos(angle);
            float mountY = wheel.y+sy*(opening+shoulderWidth), mountZ = wheel.z+sz*(opening+shoulderWidth), drop = 0;
            if (sy > .15f && surface.Ray(new Vector3(sign*surface.halfWidth*.82f, 3, mountZ), Vector3.down, out var shoulder))
            {
                float fitted = Mathf.Max(wheel.y+sy*(opening+.025f), Mathf.Min(mountY, shoulder.y-.005f));
                drop = mountY-fitted; mountY = fitted;
            }
            float stock = surface.Side(sign, mountY, mountZ, surface.halfWidth*.97f);
            for (int j = 0; j < rows; j++)
            {
                float t = j/(float)(rows-1), r = Mathf.Lerp(opening+shoulderWidth, opening, t);
                float y = wheel.y+sy*r-drop*(1-t), z = wheel.z+sz*r;
                float x = Mathf.Lerp(stock+.008f, lip, Mathf.Sin(t*Mathf.PI*.5f));
                if (smooth) x = Mathf.Lerp(stock+.003f, lip, 1-Mathf.Pow(1-t,3));
                if (surface.Ray(new Vector3(sign*3, y, z), Vector3.left*sign, out var skin) && Mathf.Abs(skin.x) > .46f)
                    x = Mathf.Max(x, Mathf.Abs(skin.x)+.008f);
                grid[i,j] = new Vector3(sign*x, y, z);
                inside[i,j] = BodyKitFenderLinerAuthoring.InsidePoint(grid[i,j], wheel, radius, sign, t);
            }
        }
        for (int i = 0; i < segments; i++)
        {
            for (int j = 0; j < rows-1; j++)
            {
                model.Quad(grid[i,j], grid[i+1,j], grid[i+1,j+1], grid[i,j+1], Vector3.right*sign, j == rows-2 ? 1 : 0);
                model.Quad(inside[i,j], inside[i,j+1], inside[i+1,j+1], inside[i+1,j], Vector3.left*sign, 1);
            }
            foreach (int j in new[] { 0, rows-1 })
            {
                var radial = new Vector3(0, (grid[i,j].y+grid[i+1,j].y)*.5f-wheel.y,
                    (grid[i,j].z+grid[i+1,j].z)*.5f-wheel.z);
                model.Quad(grid[i,j], inside[i,j], inside[i+1,j], grid[i+1,j], radial*(j == 0 ? 1 : -1), j == 0 ? 0 : 1);
            }
            var a = grid[i,0]+Vector3.right*sign*.002f;
            var b = grid[i+1,0]+Vector3.right*sign*.002f;
            model.Quad(a, b, b+new Vector3(0, b.y-wheel.y, b.z-wheel.z).normalized*.0025f,
                a+new Vector3(0, a.y-wheel.y, a.z-wheel.z).normalized*.0025f, Vector3.right*sign, 1);
            if (smooth)
            {
                // Shadow the exposed painted edge of the stock wheel tub,
                // behind the rolled lip and clear of the moving tire.
                Vector3 Liner(int index, float r)
                {
                    var radial = grid[index,rows-1]-wheel;
                    radial.x = 0;
                    return new Vector3(sign*(lip-.034f),wheel.y,wheel.z)+radial.normalized*r;
                }
                var start = Liner(i,radius+.0006f);
                var end = Liner(i+1,radius+.0006f);
                model.Quad(start,end,Liner(i+1,opening+.004f),Liner(i,opening+.004f),Vector3.right*sign,1);
                var depth = Vector3.left*sign*.16f;
                model.Quad(start,start+depth,end+depth,end,wheel-(start+end)*.5f,1);
            }
        }
        foreach (int i in new[] { 0, segments })
            for (int j = 0; j < rows-1; j++)
                model.Quad(grid[i,j], grid[i,j+1], inside[i,j+1], inside[i,j],
                    BodyKitFenderLinerAuthoring.EndNormal(i == 0 ? -24 : 204, i == 0));
        if (smooth) return model;
        for (int bolt = 0; bolt <= 10; bolt++)
        {
            int i = Mathf.RoundToInt(segments*bolt/10f);
            var p = Vector3.Lerp(grid[i,0], grid[i,1], .6f)+Vector3.right*sign*.002f;
            model.Tube(p, p+Vector3.right*sign*.0025f, .0063f, 0, 8, 1);
            model.Tube(p+Vector3.right*sign*.002f, p+Vector3.right*sign*.005f, .0038f, 0, 6, 2);
        }
        return model;
    }

    private static void SaveBlackWing(Model model, Transform parent, Material[] materials, StringBuilder report)
    {
        const string name = "Lancer Evo Black GT Wing";
        var mesh = model.Mesh(name);
        mesh.SetTriangles(mesh.GetTriangles(0).Concat(mesh.GetTriangles(1)).ToArray(), 1);
        mesh.SetTriangles(Array.Empty<int>(), 0);
        SaveMesh(mesh, KitFolder, report);
        var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        part.transform.SetParent(parent, false);
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        part.GetComponent<MeshRenderer>().sharedMaterials = materials;
        var prefab = PrefabUtility.SaveAsPrefabAsset(part, KitFolder+"/Parts/"+name+".prefab");
        Object.DestroyImmediate(part);
        PrefabUtility.InstantiatePrefab(prefab, parent);
    }

    private static void SaveEvoFender(CoupeSurface surface, Vector3 wheel, float radius, int sign, bool rear,
        Transform parent, Material[] materials, StringBuilder report)
    {
        string name = (rear ? "Rear " : "Front ")+(sign < 0 ? "Left" : "Right")+" Lancer Evo Riveted Fender";
        var mesh = EvoFender(surface, wheel, radius, sign, rear).Mesh(name);
        var points = mesh.vertices; var uv = mesh.uv; var normals = mesh.normals;
        var sums = new Dictionary<Vector3Int, Vector3>(); var coat = new HashSet<int>();
        Vector3Int Key(int i) => Vector3Int.RoundToInt(points[i]*1000000);
        var triangles = mesh.GetTriangles(0);
        for (int i = 0; i < triangles.Length; i += 3)
        {
            int a = triangles[i], b = triangles[i+1], c = triangles[i+2];
            var face = Vector3.Cross(points[b]-points[a], points[c]-points[a]);
            if (face.normalized.x*sign < .15f) continue;
            foreach (int v in new[] { a, b, c })
            {
                sums.TryGetValue(Key(v), out var sum);
                sums[Key(v)] = sum+face; coat.Add(v);
            }
        }
        foreach (int v in triangles.Distinct())
            uv[v] = new Vector2(.315f+(points[v].z-wheel.z)*.025f, .685f+(points[v].y-wheel.y)*.025f);
        foreach (int v in coat) normals[v] = sums[Key(v)].normalized;
        mesh.uv = uv; mesh.normals = normals; mesh.RecalculateTangents();
        SaveMesh(mesh, KitFolder, report);
        var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        part.transform.SetParent(parent, false);
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        part.GetComponent<MeshRenderer>().sharedMaterials = materials;
        var prefab = PrefabUtility.SaveAsPrefabAsset(part, KitFolder+"/Parts/"+name+".prefab");
        Object.DestroyImmediate(part);
        PrefabUtility.InstantiatePrefab(prefab, parent);
    }

    [MenuItem("Tools/Chasing Horizon/Lancer Evo Widebody/Generate and Connect Complete Kit")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Bake outside Play Mode.");
        if (AssetDatabase.IsValidFolder(Output) || File.Exists(ResourcePath))
            throw new InvalidOperationException("Preserve or move the existing Evo kit before generating a replacement.");
        foreach (string name in new[] { "Meshes", "Parts", "Previews" }) Directory.CreateDirectory(KitFolder+"/"+name);
        AssetDatabase.Refresh();
        var car = PrefabUtility.LoadPrefabContents(Source);
        Mesh original = null, fit = null;
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            car.name = "Lancer Evo Widebody - Inspection";
            var pivot = car.transform.Find("Car body");
            var body = pivot.Find("Body").GetComponent<MeshFilter>();
            original = VehicleMesh(car);
            var report = new StringBuilder("# Lancer Evo — reference widebody\n\n");
            report.AppendLine("Reference: Lancer Evo Widebody Reference Sheet.png. Evo-specific riveted flares, stacked canards, yellow-edged splitter, twin hood louvers, extended sills, quad exhaust/diffuser and tall black GT wing. Stock art and physics unchanged.\n");
            fit = StripStockAero(original, report);
            var surface = new CoupeSurface(fit, .58f);
            var front = car.transform.Find("FR").localPosition;
            var rear = car.transform.Find("RR").localPosition;
            float radius = car.transform.Find("FR").GetComponent<Renderer>().bounds.extents.y;
            const float bottom = .005f, width = .692f, rearZ = -1.35f;
            const float hoodHalf = .35f, hoodRear = .74f, hoodFront = 1.14f, hoodLow = .45f, hoodHigh = .56f;
            var removals = new List<Bounds> {
                Limits(new Vector3(-3, -3, 1.04f), new Vector3(3, .30f, 3)),
                Limits(new Vector3(-3, -3, -3), new Vector3(3, .31f, -1.06f)),
                Limits(new Vector3(-hoodHalf, hoodLow, hoodRear), new Vector3(hoodHalf, hoodHigh, hoodFront))
            };
            foreach (Transform child in body.transform.Cast<Transform>().ToArray()) child.SetParent(pivot, true);
            body.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            body.transform.localScale = Vector3.one;
            var shell = CutShell(fit, removals);
            shell.name = "Lancer Evo - fitted widebody base shell";
            SaveMesh(shell, KitFolder, report);
            body.sharedMesh = shell;
            var inkCuts = new List<Bounds>(removals) {
                Limits(new Vector3(-1, .57f, -1.6f), new Vector3(1, 1, -.95f)),
                Limits(new Vector3(-1, -1, -.61f), new Vector3(1, .05f, .56f)),
                Limits(new Vector3(-1, -1, .94f), new Vector3(-.40f, .30f, 1.40f)),
                Limits(new Vector3(.40f, -1, .94f), new Vector3(1, .30f, 1.40f))
            };
            foreach (var wheel in new[] { front, rear })
                foreach (int sign in new[] { -1, 1 })
                    inkCuts.Add(Limits(new Vector3(sign < 0 ? -1 : .46f, -.05f, wheel.z-radius-.13f),
                        new Vector3(sign < 0 ? -.46f : 1, .49f, wheel.z+radius+.13f)));
            RetainBodyInk(car, inkCuts, report);
            MakeVisualOnly(car);
            const string art = "Assets/UI/MainMenu/Countryside/Faceted/";
            var trim = AssetDatabase.LoadAssetAtPath<Material>(art+"Charcoal rubber.mat");
            var yellow = GarageAuthoring.PartMaterial(trim, "Evo splitter yellow accent");
            yellow.SetColor("_BaseColor", new Color(1, .78f, .015f, 1));
            yellow.SetFloat("_OutlineWidth", .001f);
            AssetDatabase.CreateAsset(yellow, Output+"/Evo splitter yellow accent.mat");
            var materials = new[] { body.GetComponent<Renderer>().sharedMaterials[0], trim,
                AssetDatabase.LoadAssetAtPath<Material>(art+"Cast alloy.mat"), trim, trim };
            var splitterMaterials = (Material[])materials.Clone();
            splitterMaterials[3] = yellow;
            var kit = new GameObject("Lancer Evo Reference Widebody Kit");
            kit.transform.SetParent(pivot, false);
            foreach (int sign in new[] { -1, 1 })
            {
                string side = sign < 0 ? "Left" : "Right";
                SaveEvoFender(surface, front, radius, sign, false, kit.transform, materials, report);
                SaveEvoFender(surface, rear, radius, sign, true, kit.transform, materials, report);
                SavePart(SideSkirt(surface, sign, front.z-radius-.025f, rear.z+radius+.025f, bottom),
                    side+" Lancer Evo Extended Side Skirt", KitFolder, kit.transform, materials, report);
            }
            SavePart(Bumper(fit, false, bottom, width), "Lancer Evo Front Bumper and Twin Canards", KitFolder, kit.transform, materials, report);
            SavePart(EvoSplitter(width+.012f, bottom), "Lancer Evo Yellow Edge Front Splitter", KitFolder, kit.transform, splitterMaterials, report);
            SavePart(VentedHood(surface, fit, hoodHalf, hoodRear, hoodFront, hoodLow, hoodHigh),
                "Lancer Evo Twin Louver Vented Hood", KitFolder, kit.transform, materials, report);
            SavePart(Bumper(fit, true, bottom, width), "Lancer Evo Rear Bumper and Quad Surround", KitFolder, kit.transform, materials, report);
            SavePart(EvoDiffuser(rearZ, bottom, width), "Lancer Evo Five Fin Rear Diffuser", KitFolder, kit.transform, materials, report);
            SaveBlackWing(RacingWing(width+.025f, -1.20f, x => surface.TopBelow(x, -1.14f, .65f), .91f),
                kit.transform, materials, report);
            SavePart(QuadExhaust(width, bottom+.045f, rearZ), "Lancer Evo Quad Hollow Exhaust", KitFolder, kit.transform, materials, report);
            foreach (string name in new[] { "FL", "FR", "RL", "RR" })
            {
                var wheel = car.transform.Find(name);
                wheel.localScale = Vector3.Scale(wheel.localScale, new Vector3(1.08f, 1, 1));
                var b = wheel.GetComponent<Renderer>().bounds;
                float sign = Mathf.Sign(wheel.localPosition.x), outer = sign > 0 ? b.max.x : -b.min.x;
                wheel.localPosition += Vector3.right*sign*(surface.halfWidth+(name[0] == 'F' ? .096f : .112f)-.014f-outer);
            }
            try { ValidateFit(car, kit.transform, report); }
            catch { RenderKitViews(car); throw; }
            PrefabUtility.SaveAsPrefabAsset(kit, KitFolder+"/Lancer Evo Widebody Kit.prefab");
            PrefabUtility.SaveAsPrefabAsset(car, KitFolder+"/Lancer Evo Widebody - Inspection.prefab");
            Connect(car, shell, width, bottom, rearZ);
            RenderKitViews(car);
            report.AppendLine("\n13 separately reusable native part prefabs and six inspection views. Original Evo lamps, grille, cabin, glass and doors retained. GT wing, ducts, metal and yellow splitter accent stay fixed under all eight paints.");
            report.AppendLine("\nGarage > Lancer Evo > Customize > Body Kit > Riveted Widebody. Factory restores the original body, panel ink, stance and exhaust outlets exactly. No runtime mesh generation; no source, scene, collision or handling edits.");
            File.WriteAllText(KitFolder+"/README.md", report.ToString());
            AssetDatabase.Refresh(); AssetDatabase.SaveAssets();
            File.WriteAllText("Library/LancerEvoWidebodyValidation.result", "PASS: 13 native parts; finite mesh data; normals/winding; UV0/UV1; tyre and road clearances; six previews.\n"+report);
            Debug.Log("LANCER EVO WIDEBODY BAKE PASSED");
        }
        finally
        {
            if (original) Object.DestroyImmediate(original);
            if (fit) Object.DestroyImmediate(fit);
            PrefabUtility.UnloadPrefabContents(car);
        }
    }

    [MenuItem("Tools/Chasing Horizon/Lancer Evo Widebody/Inspect Source")]
    public static void Inspect()
    {
        var car = PrefabUtility.LoadPrefabContents(Source);
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var report = new StringBuilder();
            foreach (var f in car.GetComponentsInChildren<MeshFilter>(true))
            {
                var matrix = car.transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                var points = f.sharedMesh.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
                var bounds = new Bounds(points[0], Vector3.zero);
                foreach (var p in points) bounds.Encapsulate(p);
                report.AppendLine(f.name + " | " + bounds.min.ToString("F5") + " / " + bounds.max.ToString("F5"));
            }
            var mesh = VehicleMesh(car);
            var obj = new StringBuilder();
            foreach (var p in mesh.vertices) obj.AppendLine(FormattableString.Invariant($"v {p.x:R} {p.y:R} {p.z:R}"));
            foreach (var uv in mesh.uv) obj.AppendLine(FormattableString.Invariant($"vt {uv.x:R} {uv.y:R}"));
            var triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
                obj.AppendLine($"f {triangles[i]+1} {triangles[i+1]+1} {triangles[i+2]+1}");
            File.WriteAllText("Library/LancerEvoSource.obj", obj.ToString());
            File.WriteAllText("Library/LancerEvoSource.txt", report.ToString());
            Object.DestroyImmediate(mesh);
            MakeVisualOnly(car);
            RenderViews(car, "Library/LancerEvoSource", .40f);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }

    [MenuItem("Tools/Chasing Horizon/Lancer Evo Widebody/Validate Saved Kit")]
    public static void ValidateSavedKit()
    {
        var car = PrefabUtility.LoadPrefabContents(KitFolder+"/Lancer Evo Widebody - Inspection.prefab");
        try
        {
            var kit = car.transform.Find("Car body/Lancer Evo Reference Widebody Kit");
            if (!kit || car.GetComponentsInChildren<MonoBehaviour>(true).Length != 0 ||
                car.GetComponentsInChildren<Collider>(true).Length != 0 || car.GetComponentsInChildren<Rigidbody>(true).Length != 0)
                throw new InvalidOperationException("Inspection assembly must be visual-only.");
            var report = new StringBuilder();
            foreach (var f in kit.GetComponentsInChildren<MeshFilter>(true))
            {
                ValidateMesh(f.sharedMesh, report);
                if (string.IsNullOrEmpty(AssetDatabase.GetAssetPath(f.sharedMesh)) ||
                    !AssetDatabase.LoadAssetAtPath<GameObject>(KitFolder+"/Parts/"+f.name+".prefab") ||
                    f.GetComponent<Renderer>().sharedMaterials.Any(m => !m || !m.shader || m.shader.name.Contains("Error")))
                    throw new InvalidOperationException("Invalid persistent part: "+f.name);
            }
            ValidateFit(car, kit, report);
            var definition = AssetDatabase.LoadAssetAtPath<LancerEvoBodyKitDefinition>(ResourcePath);
            if (!definition || !definition.body || !definition.bodyInk || !definition.kitPrefab)
                throw new InvalidOperationException("Missing garage definition.");
            foreach (string view in new[] { "FrontQuarter", "RearQuarter", "Side", "Front", "Rear", "Top" })
                if (!File.Exists(KitFolder+"/Previews/Lancer Evo Widebody-"+view+".png"))
                    throw new InvalidOperationException("Missing view: "+view);
            File.WriteAllText("Library/LancerEvoWidebodyValidation.result",
                "PASS: 13 persistent parts; finite data; normals/winding; UV0/UV1; tyre/road clearance; garage definition; six previews.\n"+report);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }
}
