using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// A model-specific, editor-only bake. No runtime generator or customization hooks.
public static class RedCoupeWidebodyAuthoring
{
    public const string Source = "Assets/Prefab/Cars/Red Coupe.prefab";
    public const string Output = "Assets/3D Models/Cars/Red Coupe Widebody";

    [MenuItem("Tools/Chasing Horizon/Red Coupe Widebody/Inspect Source")]
    public static void Inspect()
    {
        var car = PrefabUtility.LoadPrefabContents(Source);
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var report = new StringBuilder();
            foreach (var f in car.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = f.sharedMesh;
                var matrix = car.transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
                var pts = m.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
                var b = new Bounds(pts[0], Vector3.zero);
                foreach (var p in pts) b.Encapsulate(p);
                report.AppendLine(f.name + " | " + m.name + " | " + m.vertexCount + " vertices | " +
                    (m.triangles.Length / 3) + " triangles | min " + b.min.ToString("F5") + " max " + b.max.ToString("F5"));
                foreach (var mat in f.GetComponent<Renderer>().sharedMaterials)
                    report.AppendLine("  " + AssetDatabase.GetAssetPath(mat) + " | " + mat.shader.name);
                if (f.name == "Car body")
                {
                    // Unity JsonUtility does not serialize jagged arrays; OBJ includes the submesh groups.
                    var obj = new StringBuilder();
                    foreach (var p in pts) obj.AppendLine(FormattableString.Invariant($"v {p.x:R} {p.y:R} {p.z:R}"));
                    foreach (var uv in m.uv) obj.AppendLine(FormattableString.Invariant($"vt {uv.x:R} {uv.y:R}"));
                    foreach (var n in m.normals) obj.AppendLine(FormattableString.Invariant($"vn {n.x:R} {n.y:R} {n.z:R}"));
                    for (int s = 0; s < m.subMeshCount; s++)
                    {
                        obj.AppendLine("g submesh_" + s);
                        var t = m.GetTriangles(s);
                        for (int i = 0; i < t.Length; i += 3)
                            obj.AppendLine($"f {t[i]+1}/{t[i]+1}/{t[i]+1} {t[i+1]+1}/{t[i+1]+1}/{t[i+1]+1} {t[i+2]+1}/{t[i+2]+1}/{t[i+2]+1}");
                    }
                    File.WriteAllText("Library/RedCoupeSource.obj", obj.ToString());
                }
            }
            File.WriteAllText("Library/RedCoupeSource.txt", report.ToString());
            RenderViews(car, "Library/RedCoupeSource");
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }

    internal static void RenderViews(GameObject source, string prefix, float centerY = .27f)
    {
        var preview = new PreviewRenderUtility();
        try
        {
            var visual = Object.Instantiate(source);
            foreach (var behaviour in visual.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(behaviour);
            foreach (var light in visual.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(light);
            foreach (var rb in visual.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
            visual.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            preview.AddSingleGO(visual);
            preview.cameraFieldOfView = 27;
            preview.camera.nearClipPlane = .05f;
            preview.camera.farClipPlane = 30;
            preview.camera.clearFlags = CameraClearFlags.SolidColor;
            preview.camera.backgroundColor = new Color(.12f, .15f, .19f);
            preview.ambientColor = new Color(.46f, .48f, .53f);
            preview.lights[0].intensity = 1.4f;
            preview.lights[0].transform.rotation = Quaternion.Euler(40, -35, 0);
            preview.lights[1].intensity = .65f;
            preview.lights[1].transform.rotation = Quaternion.Euler(25, 140, 0);
            var positions = new[] { new Vector3(3, 1.15f, 3.9f), new Vector3(-3, 1.10f, -3.9f),
                new Vector3(5, .27f, 0), new Vector3(0, .27f, 5), new Vector3(0, .27f, -5), new Vector3(0, 6, .001f) };
            string[] names = { "FrontQuarter", "RearQuarter", "Side", "Front", "Rear", "Top" };
            for (int i = 0; i < positions.Length; i++)
            {
                preview.camera.transform.position = positions[i] + Vector3.up * (centerY - .27f);
                preview.camera.transform.LookAt(new Vector3(0, centerY, 0));
                preview.camera.orthographic=i>=2;
                preview.camera.orthographicSize=i==2?1.14f:i==5?1.5f:.64f;
                preview.BeginStaticPreview(new Rect(0, 0, 1280, 960));
                preview.Render(true);
                var texture = preview.EndStaticPreview();
                File.WriteAllBytes(prefix + "-" + names[i] + ".png", texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
            }
        }
        finally { preview.Cleanup(); }
    }

    private struct SurfaceVertex
    {
        public Vector3 p, n;
        public Vector2 uv;
        public Color color;
        public static SurfaceVertex Lerp(SurfaceVertex a, SurfaceVertex b, float t) =>
            new SurfaceVertex { p = Vector3.LerpUnclamped(a.p, b.p, t),
                n = Vector3.LerpUnclamped(a.n, b.n, t).normalized, uv = Vector2.LerpUnclamped(a.uv, b.uv, t),
                color=Color.LerpUnclamped(a.color,b.color,t) };
    }

    // Exact triangle/volume clipping is used only on the NEW shell. It preserves
    // source normals/UVs on the cabin, lamps, glazing, doors and quarter panels.
    internal static Mesh CutShell(Mesh original, List<Bounds> removals)
    {
        var p = original.vertices; var n = original.normals; var uv = original.uv;
        var colors=original.colors;
        var resultP = new List<Vector3>(); var resultN = new List<Vector3>(); var resultUV = new List<Vector2>();
        var resultColors=new List<Color>();
        var submeshes = new List<int>[original.subMeshCount];
        for (int s = 0; s < submeshes.Length; s++)
        {
            submeshes[s] = new List<int>();
            var triangles = original.GetTriangles(s);
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var sourceNormal=Vector3.Cross(p[triangles[i+1]]-p[triangles[i]],p[triangles[i+2]]-p[triangles[i]]);
                if (sourceNormal.sqrMagnitude<1e-16f) continue;
                sourceNormal/=sourceNormal.magnitude;
                var fragments = new List<List<SurfaceVertex>> { new List<SurfaceVertex>() };
                for (int k = 0; k < 3; k++)
                {
                    int index = triangles[i + k];
                    fragments[0].Add(new SurfaceVertex { p = p[index], n = n.Length==p.Length?n[index]:sourceNormal,
                        uv = uv.Length==p.Length?uv[index]:new Vector2(p[index].x*.5f+.5f,p[index].y+.5f),
                        color=colors.Length==p.Length?colors[index]:Color.white });
                }
                foreach (var box in removals)
                {
                    var next = new List<List<SurfaceVertex>>();
                    foreach (var fragment in fragments) SubtractBox(fragment, box, next);
                    fragments = next;
                }
                foreach (var polygon in fragments)
                    for (int k = 1; k < polygon.Count - 1; k++)
                    {
                        var a = polygon[0]; var b = polygon[k]; var c = polygon[k + 1];
                        var face=Vector3.Cross(b.p-a.p,c.p-a.p);
                        if (face.sqrMagnitude < 1e-16f) continue;
                        // Two tiny underside faces in the imported source have
                        // inverted shading normals. Repair only the derived copy.
                        if (Vector3.Dot(face,a.n+b.n+c.n)<=0)
                            a.n=b.n=c.n=face/face.magnitude;
                        foreach (var v in new[] { a, b, c })
                        {
                            submeshes[s].Add(resultP.Count);
                            resultP.Add(v.p); resultN.Add(v.n); resultUV.Add(v.uv);
                            resultColors.Add(v.color);
                        }
                    }
            }
        }
        var mesh = new Mesh { name = "Red Coupe - fitted widebody base shell",
            indexFormat = resultP.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.SetVertices(resultP); mesh.SetNormals(resultN); mesh.SetUVs(0, resultUV);
        mesh.SetColors(resultColors);
        mesh.subMeshCount = submeshes.Length;
        for (int s = 0; s < submeshes.Length; s++) mesh.SetTriangles(submeshes[s], s, false);
        mesh.RecalculateBounds(); mesh.RecalculateTangents();
        Unwrapping.GenerateSecondaryUVSet(mesh);
        return mesh;
    }

    internal static Mesh StripStockParts(Mesh source,out string summary)
    {
        var p=source.vertices;var all=source.triangles;
        var weld=new Dictionary<Vector3Int,int>();var ids=new int[p.Length];
        for (int i=0;i<p.Length;i++)
        {
            var key=Vector3Int.RoundToInt(p[i]*100000);
            if (!weld.TryGetValue(key,out int id)) weld[key]=id=weld.Count;
            ids[i]=id;
        }
        var parent=Enumerable.Range(0,weld.Count).ToArray();
        int Root(int i) { while (parent[i]!=i) {parent[i]=parent[parent[i]];i=parent[i];}return i; }
        for (int i=0;i<all.Length;i+=3)
        {
            parent[Root(ids[all[i+1]])]=Root(ids[all[i]]);
            parent[Root(ids[all[i+2]])]=Root(ids[all[i]]);
        }
        var groups=new Dictionary<int,(Bounds bounds,int faces)>();
        for (int i=0;i<all.Length;i+=3)
        {
            int id=Root(ids[all[i]]);
            if (!groups.TryGetValue(id,out var group)) group=(new Bounds(p[all[i]],Vector3.zero),0);
            for (int k=0;k<3;k++) group.bounds.Encapsulate(p[all[i+k]]);
            group.faces++;groups[id]=group;
        }
        var remove=new HashSet<int>();
        foreach (var pair in groups)
        {
            var b=pair.Value.bounds;
            bool spoiler=b.min.y>.30f && b.max.y>.48f && b.max.z< -1.02f && b.min.z< -1.25f && b.size.x>.8f;
            bool splitter=b.max.y< -.12f && b.min.z>1.0f && b.max.z>1.25f;
            bool rearHardware=b.max.y<.025f && b.min.z< -1.25f && b.max.z< -.70f;
            bool oldFogHousing=b.max.y<.025f && b.min.z>1.10f && b.max.z>1.18f;
            bool oldRivet=pair.Value.faces==16 && b.size.x<.05f && b.size.y<.05f && b.size.z<.05f &&
                Mathf.Abs(b.center.x)>.48f && b.max.y<.31f && Mathf.Abs(b.center.z)>.20f;
            if (spoiler || splitter || rearHardware || oldFogHousing || oldRivet) remove.Add(pair.Key);
        }
        var mesh=Object.Instantiate(source);
        int removedFaces=0;
        for (int s=0;s<source.subMeshCount;s++)
        {
            var input=source.GetTriangles(s);var kept=new List<int>();
            for (int i=0;i<input.Length;i+=3)
            {
                if (remove.Contains(Root(ids[input[i]]))) {removedFaces++;continue;}
                kept.Add(input[i]);kept.Add(input[i+1]);kept.Add(input[i+2]);
            }
            mesh.SetTriangles(kept,s);
        }
        summary=$"- Removed {remove.Count} separate stock spoiler/old-aero/rivet islands ({removedFaces} faces) from the derived shell by mesh connectivity, avoiding spoiler stumps or cut-out trunk holes.";
        return mesh;
    }

    internal static void RetainOriginalInk(GameObject car, List<Bounds> removals, string folder, StringBuilder report)
    {
        int index=0;
        foreach (var f in car.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name == "Toon Panel Lines"))
        {
            var source=f.sharedMesh;
            var p=source.vertices; var sourceIndices=source.triangles;
            var kept=new List<int>();
            var matrix=car.transform.worldToLocalMatrix*f.transform.localToWorldMatrix;
            for (int i=0;i<sourceIndices.Length;i+=6)
            {
                var a=matrix.MultiplyPoint3x4(p[sourceIndices[i]]);
                var b=matrix.MultiplyPoint3x4(p[sourceIndices[i+2]]);
                if (removals.Any(box => box.Contains(a) || box.Contains(b) || box.Contains((a+b)*.5f))) continue;
                for (int k=0;k<6;k++) kept.Add(sourceIndices[i+k]);
            }
            var mesh=Object.Instantiate(source);
            mesh.name="Retained original panel ink "+index++;
            mesh.SetTriangles(kept,0);
            AssetDatabase.CreateAsset(mesh,folder+"/Meshes/"+mesh.name+".asset");
            f.sharedMesh=mesh;
            report.AppendLine("- "+mesh.name+": preserved shader-expanded line streams; removed stock outlines in replaced panels.");
        }
    }

    private static void SubtractBox(List<SurfaceVertex> polygon, Bounds box, List<List<SurfaceVertex>> outside)
    {
        var remainder = polygon;
        for (int axis = 0; axis < 3 && remainder.Count >= 3; axis++)
            for (int side = 0; side < 2 && remainder.Count >= 3; side++)
            {
                float sign = side == 0 ? 1 : -1;
                float plane = side == 0 ? box.min[axis] : box.max[axis];
                var inside = new List<SurfaceVertex>(); var discarded = new List<SurfaceVertex>();
                for (int i = 0; i < remainder.Count; i++)
                {
                    var a = remainder[i]; var b = remainder[(i + 1) % remainder.Count];
                    float da = (a.p[axis] - plane) * sign, db = (b.p[axis] - plane) * sign;
                    if (da >= 0) inside.Add(a); else discarded.Add(a);
                    if ((da >= 0) != (db >= 0))
                    {
                        var cut = SurfaceVertex.Lerp(a, b, da / (da - db));
                        inside.Add(cut); discarded.Add(cut);
                    }
                }
                if (discarded.Count >= 3) outside.Add(discarded);
                remainder = inside;
            }
    }

    private static T Load<T>(string path) where T : Object =>
        AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing widebody dependency: " + path);

    internal static Bounds Limits(Vector3 min, Vector3 max)
    {
        var b = new Bounds(); b.SetMinMax(min, max); return b;
    }

    internal static void ValidateMesh(Mesh mesh, StringBuilder report)
    {
        var p = mesh.vertices; var n = mesh.normals; var uv = mesh.uv; var t = mesh.triangles;
        if (n.Length != p.Length || uv.Length != p.Length || mesh.uv2.Length != p.Length)
            throw new InvalidOperationException(mesh.name + ": missing normals or UV channels.");
        float minArea = float.MaxValue;
        for (int i = 0; i < p.Length; i++)
        {
            if (!float.IsFinite(p[i].x + p[i].y + p[i].z + uv[i].x + uv[i].y) ||
                n[i].sqrMagnitude < .95f || n[i].sqrMagnitude > 1.05f)
                throw new InvalidOperationException(mesh.name + ": nonfinite data or invalid normals.");
        }
        for (int i = 0; i < t.Length; i += 3)
        {
            var cross = Vector3.Cross(p[t[i + 1]] - p[t[i]], p[t[i + 2]] - p[t[i]]);
            minArea = Mathf.Min(minArea, cross.magnitude * .5f);
            if (cross.sqrMagnitude < 1e-17f || Vector3.Dot(cross/cross.magnitude, n[t[i]] + n[t[i+1]] + n[t[i+2]]) <= 0)
                throw new InvalidOperationException(mesh.name + ": degenerate face or reversed shading normal at triangle "+i/3+
                    ", cross magnitude "+cross.magnitude.ToString("R")+".");
        }
        report.AppendLine($"- {mesh.name}: {p.Length:N0} vertices, {t.Length / 3:N0} triangles; normals, winding, UV0/UV1 and finite-data checks passed.");
    }

    internal static void SaveMesh(Mesh mesh, string folder, StringBuilder report)
    {
        ValidateMesh(mesh, report);
        if (mesh.name == "Front Bumper - Recessed Grille and Fog Lamps") ValidateFrontGrilleMesh(mesh);
        AssetDatabase.CreateAsset(mesh, folder + "/Meshes/" + mesh.name + ".asset");
    }

    internal static GameObject SavePart(Model model, string name, string folder, Transform parent,
        Material[] materials, StringBuilder report)
    {
        var mesh = model.Mesh(name);
        SaveMesh(mesh, folder, report);
        var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        part.GetComponent<MeshRenderer>().sharedMaterials = materials;
        part.transform.SetParent(parent, false);
        // Native prefab assets, not scene-only or transient meshes.
        var prefab = PrefabUtility.SaveAsPrefabAsset(part, folder + "/Parts/" + name + ".prefab");
        Object.DestroyImmediate(part);
        return (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
    }

    internal static void ValidateFit(GameObject car,Transform kit,StringBuilder report,int expectedParts = 13)
    {
        if (kit.childCount!=expectedParts) throw new InvalidOperationException("Unexpected kit part count: "+kit.childCount);
        float lowestTyre=float.MaxValue,lowestPart=float.MaxValue,minClearance=float.MaxValue;
        foreach (string wheelName in new[] {"FL","FR","RL","RR"})
        {
            var bounds=car.transform.Find(wheelName).GetComponent<Renderer>().bounds;
            lowestTyre=Mathf.Min(lowestTyre,bounds.min.y);
            float radius=bounds.extents.y;
            foreach (var f in kit.GetComponentsInChildren<MeshFilter>())
            {
                var p=f.sharedMesh.vertices;var t=f.sharedMesh.triangles;
                var matrix=f.transform.localToWorldMatrix;
                for (int i=0;i<t.Length;i+=3)
                {
                    var polygon=new List<Vector3> {matrix.MultiplyPoint3x4(p[t[i]]),
                        matrix.MultiplyPoint3x4(p[t[i+1]]),matrix.MultiplyPoint3x4(p[t[i+2]])};
                    foreach (var v in polygon) lowestPart=Mathf.Min(lowestPart,v.y);
                    for (int side=0;side<2 && polygon.Count>=3;side++)
                    {
                        float plane=side==0?bounds.min.x+.001f:bounds.max.x-.001f;
                        float sign=side==0?1:-1;
                        var clipped=new List<Vector3>();
                        for (int k=0;k<polygon.Count;k++)
                        {
                            var a=polygon[k];var b=polygon[(k+1)%polygon.Count];
                            float da=(a.x-plane)*sign,db=(b.x-plane)*sign;
                            if (da>=0) clipped.Add(a);
                            if ((da>=0)!=(db>=0)) clipped.Add(Vector3.LerpUnclamped(a,b,da/(da-db)));
                        }
                        polygon=clipped;
                    }
                    if (polygon.Count<3) continue;
                    var q=polygon.Select(v=>new Vector2(v.z-bounds.center.z,v.y-bounds.center.y)).ToArray();
                    float nearest=float.MaxValue;bool positive=false,negative=false;
                    double area=0;
                    for (int k=0;k<q.Length;k++)
                    {
                        var a=q[k];var b=q[(k+1)%q.Length];var edge=b-a;
                        // Double precision avoids treating nearly edge-on flare
                        // faces as polygons enclosing the axle (notably on Evo).
                        double cross=(double)a.x*b.y-(double)a.y*b.x;
                        area+=cross;
                        positive|=cross>1e-12;negative|=cross< -1e-12;
                        float u=edge.sqrMagnitude>1e-15f?Mathf.Clamp01(-Vector2.Dot(a,edge)/edge.sqrMagnitude):0;
                        nearest=Mathf.Min(nearest,(a+edge*u).magnitude);
                    }
                    // Convex clipped triangles: consistent edge signs mean the
                    // tyre axis lies within the projected polygon.
                    if (positive!=negative && Math.Abs(area)>1e-12) nearest=0;
                    minClearance=Mathf.Min(minClearance,nearest-radius);
                    if (nearest<radius-.002f)
                        throw new InvalidOperationException(f.name+" intrudes into "+wheelName+" tyre clearance cylinder by "+
                            (radius-nearest).ToString("F5")+" units.");
                }
            }
        }
        float roadClearance=lowestPart-lowestTyre;
        if (roadClearance<.012f) throw new InvalidOperationException("Body kit has insufficient ground clearance.");
        report.AppendLine($"\n- Fit checks: {expectedParts} parts; all part triangles clear four conservative tyre cylinders (2 mm tolerance); minimum measured radial margin {minClearance:F5}.");
        report.AppendLine($"- Minimum kit-to-road clearance: {roadClearance:F5} units; tyre contact patches remain the lowest geometry.");
    }

    internal static Model RacingWing(float halfSpan, float deckZ, Func<float, float> deckHeight, float wingY)
    {
        var m = new Model();
        // Six-sided, cambered airfoil rather than a rectangular slab.
        Vector2[] foil = { new Vector2(-.125f, -.005f), new Vector2(-.09f, .018f),
            new Vector2(.015f, .031f), new Vector2(.125f, .020f),
            new Vector2(.102f, -.006f), new Vector2(-.06f, -.016f) };
        float[] spans = { -halfSpan, -halfSpan * .7f, 0, halfSpan * .7f, halfSpan };
        Vector3 Point(int i, int j)
        {
            float sweep = Mathf.Abs(spans[i] / halfSpan);
            return new Vector3(spans[i], wingY + foil[j].y + .012f * sweep,
                deckZ + foil[j].x - .022f * sweep);
        }
        for (int i = 0; i < spans.Length - 1; i++)
            for (int j = 0; j < foil.Length; j++)
            {
                int k = (j + 1) % foil.Length;
                var outward = new Vector3(0, (foil[j].y + foil[k].y) * .5f - .004f,
                    (foil[j].x + foil[k].x) * .5f);
                m.Quad(Point(i,j), Point(i+1,j), Point(i+1,k), Point(i,k), outward, j == 0 ? 0 : 1);
            }
        foreach (int i in new[] { 0, spans.Length-1 })
        {
            var center = Enumerable.Range(0,foil.Length).Select(j => Point(i,j)).Aggregate(Vector3.zero,(sum,p) => sum+p)/foil.Length;
            for (int j = 0; j < foil.Length; j++)
                m.Triangle(center,Point(i,j),Point(i,(j+1)%foil.Length),Vector3.right*(i == 0 ? -1 : 1),1);
        }
        for (int side = -1; side <= 1; side += 2)
        {
            var endplate = new[] { new Vector2(-.17f, -.09f), new Vector2(.12f, -.065f),
                new Vector2(.16f, .105f), new Vector2(.10f, .135f), new Vector2(-.12f, .065f) };
            // +Z is the car's front. Mirror only the fins, not the foil or stays.
            endplate=endplate.Select(p=>new Vector2(-p.x,p.y*.75f)).ToArray();
            m.Prism(endplate, new Vector3(side * halfSpan, wingY, deckZ),
                Vector3.forward, Vector3.up, .016f);
            float x = side * halfSpan * .55f, y = deckHeight(x);
            var upright = new[] { new Vector2(.10f, y), new Vector2(-.015f, wingY-.018f),
                new Vector2(-.065f, wingY-.018f), new Vector2(.025f, y) };
            m.Prism(upright, new Vector3(x, 0, deckZ), Vector3.forward, Vector3.up, .022f, 1);
            m.Box(new Vector3(x, y+.006f, deckZ+.06f), new Vector3(.083f,.018f,.15f), 1);
            foreach (float z in new[] { deckZ+.01f, deckZ+.11f })
                m.Tube(new Vector3(x,y+.016f,z),new Vector3(x,y+.022f,z),.006f,0,6,2);
        }
        return m;
    }

    internal static Model Diffuser(float rearZ, float sillY, float halfWidth)
    {
        var m = new Model();
        var section = new[] { new Vector2(rearZ+.40f,sillY+.005f), new Vector2(rearZ-.015f,sillY+.072f),
            new Vector2(rearZ-.035f,sillY+.050f), new Vector2(rearZ+.40f,sillY-.016f) };
        m.Prism(section, Vector3.zero, Vector3.forward, Vector3.up, halfWidth*1.85f, 1);
        for (int i = -2; i <= 2; i++)
        {
            var fin = new[] { new Vector2(rearZ+.31f,sillY+.001f), new Vector2(rearZ-.02f,sillY+.067f),
                new Vector2(rearZ-.047f,sillY-.032f), new Vector2(rearZ+.19f,sillY-.032f) };
            m.Prism(fin, new Vector3(i*halfWidth*.24f,0,0),Vector3.forward,Vector3.up,.012f,1);
        }
        foreach (int side in new[] { -1, 1 })
        {
            var spats = new[] { new Vector2(rearZ+.28f,sillY+.035f), new Vector2(rearZ-.01f,sillY+.055f),
                new Vector2(rearZ-.055f,sillY+.015f), new Vector2(rearZ+.22f,sillY-.01f) };
            m.Prism(spats,new Vector3(side*halfWidth*.89f,0,0),Vector3.forward,Vector3.up,halfWidth*.20f,1);
        }
        return m;
    }

    internal sealed class CoupeSurface
    {
        public readonly Vector3[] points;
        public readonly int[] triangles;
        public readonly Bounds bounds;
        public readonly float halfWidth;
        public CoupeSurface(Mesh mesh, float measuredHalfWidth = 0)
        {
            points = mesh.vertices; triangles = mesh.triangles;
            bounds = new Bounds(points[0], Vector3.zero);
            foreach (var p in points) bounds.Encapsulate(p);
            // The mirrors define the overall mesh AABB; low door panels taper
            // inward. Measure actual fender sheet metal, excluding both.
            halfWidth=measuredHalfWidth > 0 ? measuredHalfWidth :
                points.Where(p=>p.y>-.11f && p.y<.29f && Mathf.Abs(p.z)<1.2f).Max(p=>Mathf.Abs(p.x));
        }

        public bool Ray(Vector3 origin, Vector3 direction, out Vector3 point)
        {
            float nearest = float.MaxValue;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = points[triangles[i]], ab = points[triangles[i+1]]-a, ac = points[triangles[i+2]]-a;
                Vector3 h = Vector3.Cross(direction,ac);
                float det = Vector3.Dot(ab,h);
                if (Mathf.Abs(det) < 1e-10f) continue;
                float inv = 1/det;
                Vector3 s = origin-a;
                float u = inv*Vector3.Dot(s,h);
                if (u < -.00001f || u > 1.00001f) continue;
                Vector3 q = Vector3.Cross(s,ab);
                float v = inv*Vector3.Dot(direction,q);
                if (v < -.00001f || u+v > 1.00001f) continue;
                float distance = inv*Vector3.Dot(ac,q);
                if (distance >= 0 && distance < nearest) nearest = distance;
            }
            point = origin + direction * nearest;
            return nearest < float.MaxValue;
        }

        public float Top(float x, float z)
        {
            if (!Ray(new Vector3(x,3,z),Vector3.down,out var p))
                throw new InvalidOperationException($"No coupe surface under ({x:F4}, {z:F4}).");
            return p.y;
        }

        public float TopBelow(float x,float z,float ceiling)
        {
            if (!Ray(new Vector3(x,ceiling,z),Vector3.down,out var p))
                throw new InvalidOperationException("No trunk skin below stock spoiler.");
            return p.y;
        }

        public float Side(int sign, float y, float z, float fallback)
        {
            return Ray(new Vector3(sign*3,y,z),Vector3.left*sign,out var p) && Mathf.Abs(p.x) > fallback*.8f
                ? Mathf.Abs(p.x) : fallback;
        }
    }

    internal static Model Fender(CoupeSurface body, Vector3 wheel, float tyreRadius, int sign, bool rear)
    {
        var model = new Model();
        const int segments = 20;
        const int rows = 5;
        var grid = new Vector3[segments+1,rows];
        var underside = new Vector3[segments+1,rows];
        float extension = rear ? .112f : .096f;
        float baseline = body.halfWidth;
        float[] radiusOffset = { .092f, .078f, .047f, .006f, -.003f };
        for (int i = 0; i <= segments; i++)
        {
            float angle = Mathf.Lerp(-24,204,i/(float)segments)*Mathf.Deg2Rad;
            float sy = Mathf.Sin(angle), sz = Mathf.Cos(angle);
            // Measure the original arch opening, not just a guessed tyre circle.
            float opening = tyreRadius + .014f;
            for (float r = tyreRadius*.97f; r <= tyreRadius+.10f; r += .002f)
            {
                float y = wheel.y+sy*r, z = wheel.z+sz*r;
                if (body.Ray(new Vector3(sign*3,y,z),Vector3.left*sign,out var p) && Mathf.Abs(p.x)>baseline*.86f)
                { opening = Mathf.Max(tyreRadius+.008f,r); break; }
            }
            opening = Mathf.Clamp(opening,tyreRadius+.008f,tyreRadius+.055f);
            float mountY = wheel.y+sy*(opening+radiusOffset[0]), mountZ = wheel.z+sz*(opening+radiusOffset[0]);
            float drop=0;
            if (sy > .15f && body.Ray(new Vector3(sign*baseline*.82f,3,mountZ),Vector3.down,out var shoulder))
            {
                float fittedY=Mathf.Max(wheel.y+sy*(opening+.020f),Mathf.Min(mountY,shoulder.y-.005f));
                drop=mountY-fittedY;
                mountY=fittedY;
            }
            float stockX = body.Side(sign,mountY,mountZ,baseline*.97f);
            for (int j = 0; j < rows; j++)
            {
                float r = opening+radiusOffset[j];
                float blend=j == 0 ? 1 : j == 1 ? .95f : j == 2 ? .60f : 0;
                float lip=baseline+extension;
                float x=j == 0 ? stockX+.003f : j == 1 ? stockX+.008f : j == 2 ? Mathf.Lerp(stockX,lip,.78f) : j == 3 ? lip : lip-.012f;
                grid[i,j] = new Vector3(sign*x,wheel.y+sy*r-drop*blend,wheel.z+sz*r);
                underside[i,j] = BodyKitFenderLinerAuthoring.InsidePoint(grid[i,j], wheel, tyreRadius, sign, j/(float)(rows-1));
            }
        }
        for (int i = 0; i < segments; i++)
        {
            for (int j = 0; j < rows-1; j++)
            {
                model.Quad(grid[i,j],grid[i+1,j],grid[i+1,j+1],grid[i,j+1],Vector3.right*sign,j==3?1:0);
                model.Quad(underside[i,j],underside[i,j+1],underside[i+1,j+1],underside[i+1,j],Vector3.left*sign,1);
            }
            foreach (int j in new[] { 0,rows-1 })
            {
                var radial = new Vector3(0,(grid[i,j].y+grid[i+1,j].y)*.5f-wheel.y,
                    (grid[i,j].z+grid[i+1,j].z)*.5f-wheel.z);
                model.Quad(grid[i,j],underside[i,j],underside[i+1,j],grid[i+1,j],
                    radial*(j == 0 ? 1 : -1), j == 0 ? 0 : 1);
            }
            // A continuous narrow gasket, not a chain of capped cylinders.
            var a=grid[i,0]+Vector3.right*sign*.002f;
            var b=grid[i+1,0]+Vector3.right*sign*.002f;
            var ra=new Vector3(0,a.y-wheel.y,a.z-wheel.z).normalized*.0025f;
            var rb=new Vector3(0,b.y-wheel.y,b.z-wheel.z).normalized*.0025f;
            model.Quad(a,b,b+rb,a+ra,Vector3.right*sign,1);
        }
        foreach (int i in new[] { 0,segments })
            for (int j = 0; j < rows-1; j++)
                model.Quad(grid[i,j],grid[i,j+1],underside[i,j+1],underside[i,j],
                    BodyKitFenderLinerAuthoring.EndNormal(i == 0 ? -24 : 204, i == 0));
        for (int i = 0; i <= segments; i += 2)
        {
            var p = Vector3.Lerp(grid[i,0],grid[i,1],.55f)+Vector3.right*sign*.002f;
            model.Tube(p,p+Vector3.right*sign*.0025f,.0063f,0,8,1);
            model.Tube(p+Vector3.right*sign*.002f,p+Vector3.right*sign*.005f,.0038f,0,6,2);
        }
        return model;
    }

    private static void FasciaPanel(Model m, Vector2[] polygon, Func<Vector2,Vector3> surface, float thickness,
        int material = 0, int omitReturns = 0)
    {
        // These authored fascia patches are convex and share their exact edges.
        var a = polygon.Select(surface).ToArray();
        var b = a.Select(p => p-Vector3.forward*thickness).ToArray();
        for (int i = 1; i < a.Length-1; i++)
        {
            m.Triangle(a[0],a[i],a[i+1],Vector3.forward,material);
            m.Triangle(b[0],b[i],b[i+1],Vector3.back,material);
        }
        Vector2 center = polygon.Aggregate(Vector2.zero,(sum,p) => sum+p)/polygon.Length;
        for (int i = 0; i < a.Length; i++)
        {
            if ((omitReturns & (1 << i)) != 0) continue;
            int j = (i+1)%a.Length;
            Vector2 n = (polygon[i]+polygon[j])*.5f-center;
            m.Quad(a[i],b[i],b[j],a[j],new Vector3(n.x,n.y,0),material);
        }
    }

    private static Model FrontBumper(float width, float top, float bottom, float frontZ)
    {
        var m = new Model();
        Vector3 Face(Vector2 p) => new Vector3(p.x,p.y,frontZ+.025f-.065f*Mathf.Pow(Mathf.Abs(p.x)/width,4)
            +.018f*Mathf.InverseLerp(top,bottom,p.y));
        void Rect(float x0,float x1,float y0,float y1,int omitReturns = 0) =>
            FasciaPanel(m,new[] {new Vector2(x0,y0),new Vector2(x1,y0),new Vector2(x1,y1),new Vector2(x0,y1)},
                Face,.045f,0,omitReturns);
        float low = bottom+.042f, high = top-.047f;
        float ventHalf = width*.49f;
        // The black intake liner owns these inward-facing surfaces. Keeping
        // painted returns here as well creates coplanar faces and z-fighting.
        Rect(-width,width,high,top,1 << 0);
        Rect(-width,width,bottom,low,1 << 2);
        foreach (int sign in new[] {-1,1})
        {
            float socketMin = ventHalf+.045f, socketMax = width-.075f;
            float cx = (socketMin+socketMax)*.5f, cy = (low+high)*.5f;
            float hx = (socketMax-socketMin)*.5f, hy = (high-low)*.5f;
            float radius = Mathf.Min(hx,hy)*.64f;
            Rect(sign*ventHalf,sign*socketMin,low,high,1 << 3);
            Rect(sign*socketMax,sign*width,low,high);
            float corner = Mathf.Atan2(hy,hx);
            var angles = Enumerable.Range(0,16).Select(k => k*Mathf.PI*2/16)
                .Concat(new[] {corner,Mathf.PI-corner,Mathf.PI+corner,Mathf.PI*2-corner}).OrderBy(a => a).ToArray();
            for (int i = 0; i < angles.Length; i++)
            {
                Vector2 Direction(float a) => new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                Vector2 d0 = Direction(angles[i]), d1 = Direction(angles[(i+1)%angles.Length]);
                Vector2 Outer(Vector2 d)
                {
                    float scale = Mathf.Min(Mathf.Abs(d.x)>.00001f ? hx/Mathf.Abs(d.x):100,
                        Mathf.Abs(d.y)>.00001f ? hy/Mathf.Abs(d.y):100);
                    return new Vector2(sign*(cx+d.x*scale),cy+d.y*scale);
                }
                Vector2 Inner(Vector2 d) => new Vector2(sign*(cx+d.x*radius),cy+d.y*radius);
                FasciaPanel(m,new[] {Outer(d0),Outer(d1),Inner(d1),Inner(d0)},Face,.045f);
            }
            Vector3 center = Face(new Vector2(sign*cx,cy));
            m.Tube(center-Vector3.forward*.042f,center+Vector3.forward*.003f,radius*1.025f,radius*.83f,16,1);
            m.Tube(center-Vector3.forward*.042f,center-Vector3.forward*.018f,radius*.80f,0,16,2);
            // Wraparound cheeks join the flare ends behind the front face.
            var contour = new[] { new Vector2(frontZ-.040f,top+.002f),new Vector2(frontZ-.18f,top+.002f),
                new Vector2(frontZ-.20f,bottom+.015f),new Vector2(frontZ-.022f,bottom) };
            m.Prism(contour,new Vector3(sign*(width-.090f),0,0),Vector3.forward,Vector3.up,.18f);
        }
        // Real recessed intake, with a continuous reveal and two grille blades.
        var intake = new[] { new Vector2(-ventHalf,low),new Vector2(ventHalf,low),
            new Vector2(ventHalf,high),new Vector2(-ventHalf,high) };
        const float intakeDepth = .095f;
        FasciaPanel(m,intake,p => Face(p)-Vector3.forward*intakeDepth,.008f,4);
        for (int i = 0; i < intake.Length; i++)
        {
            int j = (i+1)%intake.Length;
            var p = Face(intake[i]); var q = Face(intake[j]);
            Vector2 inward = new Vector2(0,(low+high)*.5f)-(intake[i]+intake[j])*.5f;
            m.Quad(p,q,q-Vector3.forward*intakeDepth,p-Vector3.forward*intakeDepth,new Vector3(inward.x,inward.y,0),1);
        }
        foreach (float y in new[] { Mathf.Lerp(low,high,.33f),Mathf.Lerp(low,high,.68f) })
            // Mount the ends inside the jambs, not coplanar with the liner.
            m.Box(new Vector3(0,y,frontZ-.018f),new Vector3((ventHalf+.008f)*2,.012f,.022f),1);
        return m;
    }

    [MenuItem("Tools/Chasing Horizon/Red Coupe Widebody/Repair Front Grille")]
    public static void RepairFrontGrille()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Repair the grille outside Play Mode.");
        const string folder = Output + "/Reference Kit";
        const string name = "Front Bumper - Recessed Grille and Fog Lamps";
        var existing = Load<Mesh>(folder + "/Meshes/" + name + ".asset");
        var p = existing.vertices;
        var n = existing.normals;
        var intake = existing.GetTriangles(4).Distinct().Select(i => p[i]).ToArray();
        float low = intake.Min(v => v.y), high = intake.Max(v => v.y);
        float half = intake.Max(v => Mathf.Abs(v.x));
        var bars = existing.GetTriangles(1).Distinct().Where(i =>
            Mathf.Abs(p[i].x) < half + .011f && p[i].y > low + .015f && p[i].y < high - .015f &&
            n[i].z > .999f).Select(i => p[i].z).ToArray();
        if (bars.Length == 0) throw new InvalidOperationException("Cannot identify the authored grille bars.");
        // Recover the existing authored frame rather than re-measure/re-size the
        // vehicle. This also makes repeated repairs idempotent.
        float front = bars.Average() + .007f;
        var corrected = FrontBumper(half / .49f, high + .047f, low - .042f, front).Mesh(name);
        try
        {
            ValidateMesh(corrected, new StringBuilder());
            ValidateFrontGrilleMesh(corrected);
            if ((corrected.bounds.center-existing.bounds.center).sqrMagnitude > 1e-8f ||
                (corrected.bounds.size-existing.bounds.size).sqrMagnitude > 1e-8f)
                throw new InvalidOperationException("Grille repair must not change bumper dimensions.");
            // Preserve the mesh GUID/file ID: the equipped kit, part prefab and
            // inspection prefab all pick up the same corrected mesh.
            EditorUtility.CopySerialized(corrected, existing);
            EditorUtility.SetDirty(existing);
            AssetDatabase.SaveAssets();
        }
        finally { Object.DestroyImmediate(corrected); }
        Debug.Log("Widebody grille repaired: single intake liner, embedded slat mounts and recessed backing; existing asset references preserved.");
    }

    public static void ValidateFrontGrilleAsset()
    {
        var mesh = Load<Mesh>(Output + "/Reference Kit/Meshes/Front Bumper - Recessed Grille and Fog Lamps.asset");
        ValidateMesh(mesh, new StringBuilder());
        ValidateFrontGrilleMesh(mesh);
        Debug.Log("Grille checks passed: no painted/liner coplanar faces, no slat end caps on liner planes, backing clearance exceeds 20 mm.");
    }

    private static void ValidateFrontGrilleMesh(Mesh mesh)
    {
        var p = mesh.vertices;
        var n = mesh.normals;
        var back = mesh.GetTriangles(4).Distinct().Select(i => p[i]).ToArray();
        float half = back.Max(v => Mathf.Abs(v.x)), low = back.Min(v => v.y), high = back.Max(v => v.y);
        const float tolerance = .00001f;
        var painted = mesh.GetTriangles(0);
        for (int i = 0; i < painted.Length; i += 3)
        {
            var a = p[painted[i]]; var b = p[painted[i+1]]; var c = p[painted[i+2]];
            float minX = Mathf.Min(a.x, b.x, c.x), maxX = Mathf.Max(a.x, b.x, c.x);
            float minY = Mathf.Min(a.y, b.y, c.y), maxY = Mathf.Max(a.y, b.y, c.y);
            bool jamb = maxX-minX < tolerance && Mathf.Abs(Mathf.Abs(a.x)-half) < tolerance &&
                Mathf.Min(maxY,high)-Mathf.Max(minY,low) > tolerance;
            bool sill = maxY-minY < tolerance && (Mathf.Abs(a.y-low) < tolerance || Mathf.Abs(a.y-high) < tolerance) &&
                Mathf.Min(maxX,half)-Mathf.Max(minX,-half) > tolerance;
            if (jamb || sill) throw new InvalidOperationException("A painted return still occupies an intake liner plane.");
        }
        var trim = mesh.GetTriangles(1);
        for (int i = 0; i < trim.Length; i += 3)
        {
            var a = p[trim[i]]; var b = p[trim[i+1]]; var c = p[trim[i+2]];
            if (Mathf.Abs(a.x-b.x) < tolerance && Mathf.Abs(a.x-c.x) < tolerance &&
                Mathf.Abs(Mathf.Abs(a.x)-half) < tolerance &&
                Mathf.Max(a.y,b.y,c.y)-Mathf.Min(a.y,b.y,c.y) < .02f &&
                Mathf.Max(a.z,b.z,c.z)-Mathf.Min(a.z,b.z,c.z) < .03f)
                throw new InvalidOperationException("A grille slat cap is coplanar with the liner.");
        }
        var bars = trim.Distinct().Where(i => Mathf.Abs(p[i].x) < half+.011f &&
            p[i].y > low+.015f && p[i].y < high-.015f && Mathf.Abs(n[i].z) > .999f).ToArray();
        if (bars.Length == 0 || bars.Min(i => p[i].z)-back.Max(v => v.z) < .02f)
            throw new InvalidOperationException("Grille backing is too close to the slats.");
    }

    public static void RenderGrilleInspection()
    {
        ValidateFrontGrilleAsset();
        var car = PrefabUtility.LoadPrefabContents(Output + "/Reference Kit/Red Coupe Widebody - Inspection.prefab");
        try { RenderViews(car, "Library/RedCoupeGrilleFixed"); }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }

    internal static Model SideSkirt(CoupeSurface body, int sign, float frontEnd, float rearEnd, float sillY)
    {
        var m = new Model();
        float[] stations = { rearEnd,Mathf.Lerp(rearEnd,frontEnd,.08f),Mathf.Lerp(rearEnd,frontEnd,.88f),frontEnd };
        var sections = new Vector3[stations.Length][];
        for (int i = 0; i < stations.Length; i++)
        {
            float z = stations[i], stockX = body.Side(sign,sillY+.055f,z,body.halfWidth);
            float flareBlend = i == 0 || i == stations.Length-1 ? .020f : 0;
            sections[i] = new[] {
                new Vector3(sign*(stockX-.012f),sillY+.073f,z),
                new Vector3(sign*(body.halfWidth+.043f+flareBlend),sillY+.049f,z),
                new Vector3(sign*(body.halfWidth+.072f+flareBlend),sillY+.012f,z),
                new Vector3(sign*(body.halfWidth+.080f+flareBlend),sillY-.006f,z),
                new Vector3(sign*(stockX-.018f),sillY-.006f,z) };
        }
        for (int i = 0; i < stations.Length-1; i++)
            for (int j = 0; j < sections[i].Length; j++)
            {
                int k = (j+1)%sections[i].Length;
                var midpoint = (sections[i][j]+sections[i][k])*.5f;
                var center = new Vector3(sign*(Mathf.Abs(sections[i][0].x)+.025f),sillY+.03f,stations[i]);
                m.Quad(sections[i][j],sections[i+1][j],sections[i+1][k],sections[i][k],midpoint-center,j >= 2 ? 1 : 0);
            }
        foreach (int i in new[] {0,stations.Length-1})
            for (int j = 1; j < sections[i].Length-1; j++)
                m.Triangle(sections[i][0],sections[i][j],sections[i][j+1],Vector3.forward*(i == 0 ? -1 : 1));
        return m;
    }

    internal static Model VentedHood(CoupeSurface body, Mesh source, float halfWidth, float rearZ, float frontZ,
        float skinMinY = .16f, float skinMaxY = .55f, float ventStart = .42f, float ventEnd = .72f)
    {
        var m = new Model();
        float ventA = Mathf.Lerp(rearZ,frontZ,ventStart), ventB = Mathf.Lerp(rearZ,frontZ,ventEnd);
        Vector3 P(float x,float z) => new Vector3(x,body.Top(x,z),z);
        // Exact source skin keeps all original hood creases and seam intersections.
        var cuts=new List<Bounds> {
            Limits(new Vector3(-10,-10,-10),new Vector3(-halfWidth,10,10)),
            Limits(new Vector3(halfWidth,-10,-10),new Vector3(10,10,10)),
            Limits(new Vector3(-10,-10,-10),new Vector3(10,skinMinY,10)),
            Limits(new Vector3(-10,skinMaxY,-10),new Vector3(10,10,10)),
            Limits(new Vector3(-10,-10,-10),new Vector3(10,10,rearZ)),
            Limits(new Vector3(-10,-10,frontZ),new Vector3(10,10,10))
        };
        foreach (int sign in new[] {-1,1})
        {
            float x0=sign*halfWidth*.34f,x1=sign*halfWidth*.73f;
            cuts.Add(Limits(new Vector3(Mathf.Min(x0,x1),skinMinY-.01f,ventA),
                new Vector3(Mathf.Max(x0,x1),skinMaxY+.01f,ventB)));
        }
        var skin=CutShell(source,cuts);
        var borders=m.AppendThinSkin(skin,.008f);
        Object.DestroyImmediate(skin);
        foreach (int sign in new[] {-1,1})
        {
            float x0=sign*halfWidth*.34f,x1=sign*halfWidth*.73f;
            var rim = new[] {P(x0,ventA),P(x1,ventA),P(x1,ventB),P(x0,ventB)};
            var center=(rim[0]+rim[1]+rim[2]+rim[3])*.25f;
            float floorY=rim.Min(p=>p.y)-.053f;
            foreach (var edge in borders)
            {
                var mid=(edge.a+edge.b)*.5f;
                if (mid.x<Mathf.Min(x0,x1)-.00002f || mid.x>Mathf.Max(x0,x1)+.00002f ||
                    mid.z<ventA-.00002f || mid.z>ventB+.00002f) continue;
                var inward=center-mid;inward.y=0;
                var a=edge.a-Vector3.up*.008f;var b=edge.b-Vector3.up*.008f;
                var c=new Vector3(b.x,floorY,b.z);var d=new Vector3(a.x,floorY,a.z);
                m.Quad(a,b,c,d,inward,1);
                if ((edge.b-edge.a).sqrMagnitude>.00000001f)
                    m.Tube(edge.a+Vector3.up*.0015f,edge.b+Vector3.up*.0015f,.0017f,0,6,1);
            }
            m.Box(new Vector3((x0+x1)*.5f,floorY-.003f,(ventA+ventB)*.5f),
                new Vector3(Mathf.Abs(x1-x0),.006f,ventB-ventA),3);
            for (int i = 0; i < 4; i++)
            {
                float z=Mathf.Lerp(ventA,ventB,(i+.55f)/4f), dz=(ventB-ventA)*.11f;
                var a=P(x0,z)-Vector3.up*.014f;var b=P(x1,z)-Vector3.up*.014f;
                var c=P(x1,z+dz)-Vector3.up*.030f;var d=P(x0,z+dz)-Vector3.up*.030f;
                m.Quad(a,b,c,d,Vector3.up,1);
                m.Quad(a-Vector3.up*.004f,d-Vector3.up*.004f,c-Vector3.up*.004f,b-Vector3.up*.004f,Vector3.down,1);
                var blade = new[] {a,b,c,d};
                var bladeCenter=(a+b+c+d)*.25f;
                for (int k = 0; k < 4; k++)
                {
                    int j=(k+1)%4;
                    m.Quad(blade[k],blade[j],blade[j]-Vector3.up*.004f,blade[k]-Vector3.up*.004f,
                        (blade[k]+blade[j])*.5f-bladeCenter,1);
                }
            }
        }
        return m;
    }

    internal static Model FrontSplitter(float width,float frontZ,float bottom)
    {
        var m = new Model();
        var outline = new[] {new Vector2(-width+.055f,frontZ-.26f),new Vector2(-width,frontZ-.075f),
            new Vector2(-width,frontZ+.020f),new Vector2(-width*.86f,frontZ+.075f),
            new Vector2(-width*.48f,frontZ+.086f),new Vector2(0,frontZ+.090f),
            new Vector2(width*.48f,frontZ+.086f),new Vector2(width*.86f,frontZ+.075f),
            new Vector2(width,frontZ+.020f),new Vector2(width,frontZ-.075f),
            new Vector2(width-.055f,frontZ-.26f)};
        m.Prism(outline,new Vector3(0,bottom-.006f,0),Vector3.right,Vector3.forward,.016f,1);
        // Small upswept corner fences, integrated into the low-poly silhouette.
        foreach (int sign in new[] {-1,1})
            m.Prism(new[] {new Vector2(frontZ-.11f,bottom),new Vector2(frontZ+.03f,bottom),
                new Vector2(frontZ-.025f,bottom+.04f),new Vector2(frontZ-.12f,bottom+.025f)},
                new Vector3(sign*(width-.025f),0,0),Vector3.forward,Vector3.up,.009f,1);
        return m;
    }

    private static Model RearBumper(float width,float top,float bottom,float rearZ)
    {
        var m = new Model();
        float railBottom=bottom+.14f;
        // Rear-facing mapped panels use a mirrored Z coordinate.
        Vector3 Face(Vector2 p) => new Vector3(p.x,p.y,rearZ-.025f+.055f*Mathf.Pow(Mathf.Abs(p.x)/width,4));
        void Panel(float x0,float x1,float y0,float y1,int material = 0)
        {
            // Map the front-facing patch to the rear without introducing negative
            // object scale (which would invert winding/normals in the prefab).
            var temp = new Model();
            FasciaPanel(temp,new[] {new Vector2(x0,y0),new Vector2(x1,y0),new Vector2(x1,y1),new Vector2(x0,y1)},
                p => new Vector3(p.x,p.y,-Face(p).z),.045f,material);
            m.AppendMirroredZ(temp);
        }
        Panel(-width,width,railBottom,top);
        foreach (int sign in new[] {-1,1})
        {
            Panel(sign*width*.84f,sign*width,bottom+.01f,railBottom);
            Panel(sign*width*.40f,sign*width*.84f,bottom+.105f,railBottom);
            var side = new[] {new Vector2(rearZ+.03f,top+.002f),new Vector2(rearZ+.28f,top+.002f),
                new Vector2(rearZ+.28f,bottom+.035f),new Vector2(rearZ+.03f,bottom+.012f)};
            m.Prism(side,new Vector3(sign*(width-.090f),0,0),Vector3.forward,Vector3.up,.18f);
        }
        // Raised central diffuser surround; keep two honest exhaust-bank cutouts.
        Panel(-width*.40f,width*.40f,bottom+.045f,railBottom,1);
        foreach (int sign in new[] {-1,1})
        {
            float a=sign*width*.42f,b=sign*width*.81f;
            Panel(a,b,bottom+.095f,bottom+.111f,1);
            Panel(a,b,bottom-.025f,bottom-.010f,1);
            foreach (float x in new[] {a,b})
                Panel(x-.009f,x+.009f,bottom-.010f,bottom+.095f,1);
        }
        return m;
    }

    internal static Model QuadExhaust(float width,float y,float rearZ)
    {
        var m = new Model();
        foreach (int sign in new[] {-1,1})
        {
            foreach (float x in new[] {width*.54f,width*.67f})
            {
                var end=new Vector3(sign*x,y,rearZ-.060f);
                var start=end+Vector3.forward*.14f;
                m.Tube(start,end,.035f,.0285f,12,2);
                m.Tube(end+Vector3.forward*.006f,end-Vector3.forward*.002f,.0365f,.0285f,12,2);
                m.Tube(start-Vector3.forward*.012f,start-Vector3.forward*.014f,.028f,0,12,4);
            }
            m.Box(new Vector3(sign*width*.61f,y-.032f,rearZ+.06f),new Vector3(width*.23f,.018f,.032f),1);
        }
        return m;
    }

    [MenuItem("Tools/Chasing Horizon/Red Coupe Widebody/Generate Complete Kit")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Bake the kit outside Play Mode.");
        Directory.CreateDirectory(Output);
        AssetDatabase.Refresh();
        string folder=AssetDatabase.GenerateUniqueAssetPath(Output+"/Reference Kit");
        Directory.CreateDirectory(folder+"/Meshes");
        Directory.CreateDirectory(folder+"/Parts");
        Directory.CreateDirectory(folder+"/Previews");
        AssetDatabase.Refresh();
        var car=PrefabUtility.LoadPrefabContents(Source);
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            car.name="Red Coupe Widebody - Inspection";
            var bodyTransform=car.transform.Find("Car body");
            var bodyFilter=bodyTransform.GetComponent<MeshFilter>();
            var original=bodyFilter.sharedMesh;
            var fitSource=StripStockParts(original,out string removalSummary);
            var surface=new CoupeSurface(fitSource);
            var wheel=car.transform.Find("FR");
            var tyreBounds=wheel.GetComponent<Renderer>().bounds;
            float radius=tyreBounds.size.y*.5f;
            Vector3 frontWheel=wheel.localPosition;
            Vector3 rearWheel=car.transform.Find("RR").localPosition;
            float stockWidth=surface.halfWidth;
            float width=stockWidth+.088f;
            float bottom=frontWheel.y-radius*.72f;
            float top=frontWheel.y+radius*.55f;
            if (!surface.Ray(new Vector3(0,top+.045f,3),Vector3.back,out var front) ||
                !surface.Ray(new Vector3(0,top,-3),Vector3.forward,out var rear))
                throw new InvalidOperationException("Could not measure coupe bumper faces.");
            float frontZ=front.z, rearZ=rear.z;
            float hoodHalf=stockWidth*.78f;
            float hoodRear=frontWheel.z-.23f, hoodFront=Mathf.Min(frontZ-.115f,frontWheel.z+.30f);
            float deckZ=rearZ+.19f;
            float deckY=surface.TopBelow(0,deckZ+.06f,surface.bounds.min.y+surface.bounds.size.y*.65f);
            var removals=new List<Bounds> {
                Limits(new Vector3(-3,-3,frontZ-.135f),new Vector3(3,top,3)),
                Limits(new Vector3(-3,-3,-3),new Vector3(3,top,rearZ+.19f)),
                Limits(new Vector3(-hoodHalf,.16f,hoodRear),new Vector3(hoodHalf,.55f,hoodFront)),
                Limits(new Vector3(-3,deckY+.026f,-3),new Vector3(3,3,rearZ+.30f))
            };
            var report=new StringBuilder("# Red Coupe — reference widebody bake\n\n");
            report.AppendLine("Source: `"+Source+"`. Original assets and gameplay/customization/UI systems are unchanged.");
            report.AppendLine("Visual-only inspection assembly; no runtime generator, vehicle scripts, colliders or physics.");
            report.AppendLine("\n## Source measurements (vehicle-local Unity units)\n");
            report.AppendLine($"- Body bounds: {surface.bounds.min:F5} to {surface.bounds.max:F5}");
            report.AppendLine($"- Front axle: {frontWheel:F5}; rear axle: {rearWheel:F5}; tyre radius: {radius:F5}");
            report.AppendLine($"- Measured fender half-width: {stockWidth:F5}; bumper half-width: {width:F5}");
            report.AppendLine($"- Measured front/rear faces: {frontZ:F5} / {rearZ:F5}");
            report.AppendLine($"- Hood: x ±{hoodHalf:F5}, z {hoodRear:F5}…{hoodFront:F5}; sampled directly from the source surface.");
            report.AppendLine("\n## Mesh checks\n");
            report.AppendLine(removalSummary);
            var shell=CutShell(fitSource,removals);
            Object.DestroyImmediate(fitSource);
            SaveMesh(shell,folder,report);
            bodyFilter.sharedMesh=shell;
            var inkRemovals=new List<Bounds>(removals) {
                Limits(new Vector3(-.50f,.325f,-1.35f),new Vector3(.50f,.56f,-1.05f)) };
            RetainOriginalInk(car,inkRemovals,folder,report);
            var lenses=bodyTransform.Find("Inset rally lenses");
            if (lenses)
            {
                var f=lenses.GetComponent<MeshFilter>();
                var mesh=CutShell(f.sharedMesh,new List<Bounds> {removals[0]});
                mesh.name="Retained original headlight lenses";
                SaveMesh(mesh,folder,report);
                f.sharedMesh=mesh;
            }
            // Visual-only: do not copy driving or customization behavior into a
            // modeling deliverable, and never change those original components.
            foreach (var c in car.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(c);
            foreach (var c in car.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var c in car.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(c);
            const string art="Assets/UI/MainMenu/Countryside/Faceted/";
            var paint=bodyTransform.GetComponent<Renderer>().sharedMaterials[0];
            var trim=Load<Material>(art+"Charcoal rubber.mat");
            var materials=new[] {paint,trim,Load<Material>(art+"Cast alloy.mat"),trim,paint};
            var kit=new GameObject("Reference Widebody Kit");
            kit.transform.SetParent(bodyTransform,false);
            foreach (int sign in new[] {-1,1})
            {
                string side=sign < 0 ? "Left" : "Right";
                SavePart(Fender(surface,frontWheel,radius,sign,false),"Front "+side+" Riveted Fender",folder,kit.transform,materials,report);
                SavePart(Fender(surface,rearWheel,radius,sign,true),"Rear "+side+" Riveted Fender",folder,kit.transform,materials,report);
                SavePart(SideSkirt(surface,sign,frontWheel.z-radius*.99f,rearWheel.z+radius*.99f,bottom),
                    side+" Extended Side Skirt",folder,kit.transform,materials,report);
            }
            SavePart(FrontBumper(width,top,bottom,frontZ),"Front Bumper - Recessed Grille and Fog Lamps",folder,kit.transform,materials,report);
            SavePart(FrontSplitter(width+.032f,frontZ,bottom),"Front Splitter",folder,kit.transform,materials,report);
            SavePart(VentedHood(surface,original,hoodHalf,hoodRear,hoodFront),"Twin Vent Racing Hood",folder,kit.transform,materials,report);
            SavePart(RearBumper(width+.012f,top,bottom,rearZ),"Rear Bumper - Exhaust Cutouts",folder,kit.transform,materials,report);
            SavePart(Diffuser(rearZ,bottom,width),"Rear Five Fin Diffuser",folder,kit.transform,materials,report);
            SavePart(RacingWing(width+.025f,deckZ,x => surface.TopBelow(x,deckZ+.06f,deckY+.016f),surface.bounds.max.y-.035f),
                "GT Racing Spoiler",folder,kit.transform,materials,report);
            SavePart(QuadExhaust(width,bottom+.042f,rearZ),"Quad Hollow Exhaust",folder,kit.transform,materials,report);
            // Reference-matched stance is ONLY on this visual copy. No wheel
            // meshes, collider locations, controller bindings or source assets change.
            foreach (string name in new[] {"FL","FR","RL","RR"})
            {
                var w=car.transform.Find(name);
                var scale=w.localScale;scale.x*=1.08f;w.localScale=scale;
                var b=w.GetComponent<Renderer>().bounds;
                var p=w.localPosition;
                float sign=Mathf.Sign(p.x),outer=sign>0?b.max.x:-b.min.x;
                float target=stockWidth+(name[0]=='F' ? .096f:.112f)-.012f;
                p.x+=sign*(target-outer);w.localPosition=p;
            }
            ValidateFit(car,kit.transform,report);
            PrefabUtility.SaveAsPrefabAsset(kit,folder+"/Red Coupe Widebody Kit.prefab");
            PrefabUtility.SaveAsPrefabAsset(car,folder+"/Red Coupe Widebody - Inspection.prefab");
            RenderViews(car,folder+"/Previews/Red Coupe Widebody");
            report.AppendLine("\n## Inspection\n");
            report.AppendLine("Open `Red Coupe Widebody - Inspection.prefab` in Prefab Mode. Individual mesh assets are in `Meshes/`; 13 independently reusable part prefabs are in `Parts/`. Six native Unity inspection renders are in `Previews/`.");
            report.AppendLine("UV0 intentionally uses the existing material palettes; UV1 is a non-overlapping secondary atlas. No new materials or shaders are introduced.");
            report.AppendLine("Front flares extend 0.096 units; rear flares 0.112 units. Mounting curves are ray-fitted to the original shell and wheel openings. The inspection copy uses a widened visual stance; stock wheel assets are unchanged.");
            report.AppendLine("Derived shell openings are cut only in the new mesh. Original cabin, doors, glass, headlights and rear lamps retain source geometry/materials. Hidden attachment returns have small deliberate overlaps, not floating butt joints.");
            File.WriteAllText(folder+"/README.md",report.ToString());
            File.WriteAllText("Library/RedCoupeWidebody.output",folder);
            AssetDatabase.Refresh();
            AssetDatabase.SaveAssets();
            Debug.Log("RED COUPE WIDEBODY BAKE PASSED: "+folder);
        }
        finally { PrefabUtility.UnloadPrefabContents(car); }
    }

    // Face splits are deliberate: broad, crisp planar facets, never smoothed-over
    // hard edges. UV0 occupies the existing paint/trim swatches; UV1 is an atlas.
    internal sealed class Model
    {
        public readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uv = new List<Vector2>();
        private readonly List<int>[] indices = { new List<int>(), new List<int>(), new List<int>(), new List<int>(), new List<int>() };

        // Preserve authored palette coordinates when extending another model's
        // existing detailed fascia rather than replacing it with generic panels.
        public void AppendMesh(Mesh source, int material = 0)
        {
            int offset = vertices.Count;
            vertices.AddRange(source.vertices);
            normals.AddRange(source.normals);
            uv.AddRange(source.uv);
            indices[material].AddRange(source.triangles.Select(i => i + offset));
        }

        public List<(Vector3 a,Vector3 b)> AppendThinSkin(Mesh skin,float thickness)
        {
            var p=skin.vertices;var n=skin.normals;var coord=skin.uv;var t=skin.triangles;
            var edges=new Dictionary<string,(Vector3 a,Vector3 b,Vector3 n,int count)>();
            string Key(Vector3 a) => Mathf.RoundToInt(a.x*100000)+","+Mathf.RoundToInt(a.y*100000)+","+Mathf.RoundToInt(a.z*100000);
            for (int i=0;i<t.Length;i+=3)
            {
                var face=Vector3.Cross(p[t[i+1]]-p[t[i]],p[t[i+2]]-p[t[i]]);
                face/=face.magnitude;
                if (face.y<.25f) continue;
                int first=vertices.Count;
                for (int k=0;k<3;k++)
                {
                    int index=t[i+k];
                    vertices.Add(p[index]);normals.Add(n[index]);uv.Add(coord[index]);indices[0].Add(first+k);
                }
                Triangle(p[t[i]]-Vector3.up*thickness,p[t[i+2]]-Vector3.up*thickness,
                    p[t[i+1]]-Vector3.up*thickness,-face,1);
                for (int k=0;k<3;k++)
                {
                    var a=p[t[i+k]];var b=p[t[i+(k+1)%3]];
                    string ka=Key(a),kb=Key(b),key=string.CompareOrdinal(ka,kb)<0?ka+"|"+kb:kb+"|"+ka;
                    if (edges.TryGetValue(key,out var e)) edges[key]=(e.a,e.b,e.n,e.count+1);
                    else edges[key]=(a,b,face,1);
                }
            }
            foreach (var e in edges.Values.Where(e=>e.count==1))
                if (Vector3.Cross(e.b-e.a,Vector3.up).sqrMagnitude>1e-10f)
                    Quad(e.a,e.b,e.b-Vector3.up*thickness,e.a-Vector3.up*thickness,Vector3.Cross(e.b-e.a,e.n));
            return edges.Values.Where(e=>e.count==1).Select(e=>(e.a,e.b)).ToList();
        }

        public void AppendMirroredZ(Model source)
        {
            int offset=vertices.Count;
            vertices.AddRange(source.vertices.Select(p => new Vector3(p.x,p.y,-p.z)));
            normals.AddRange(source.normals.Select(p => new Vector3(p.x,p.y,-p.z)));
            uv.AddRange(source.uv);
            for (int s = 0; s < indices.Length; s++)
                for (int i = 0; i < source.indices[s].Count; i += 3)
                {
                    indices[s].Add(source.indices[s][i]+offset);
                    indices[s].Add(source.indices[s][i+2]+offset);
                    indices[s].Add(source.indices[s][i+1]+offset);
                }
        }

        private Vector2 PaletteUV(Vector2 p, int material)
        {
            if (material == 0) return new Vector2(.30f + .04f * p.x, .67f + .035f * p.y);
            // Cast alloy uses a wheel AO atlas. Stay on its clean white island,
            // never stretch spokes, machining marks or wheel logos over pipes.
            if (material == 2) return new Vector2(.70f + .02f * p.x, .86f + .02f * p.y);
            if (material == 3 || material == 4) return new Vector2(.88f + .025f * p.x, .035f + .025f * p.y);
            return new Vector2(.15f + .65f * p.x, .15f + .65f * p.y);
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, int material = 0)
        {
            var n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-16f) throw new InvalidOperationException("Degenerate authored triangle: "+
                a.ToString("F7")+" / "+b.ToString("F7")+" / "+c.ToString("F7"));
            if (Vector3.Dot(n, outward) < 0) { var t = b; b = c; c = t; n = -n; }
            n/=n.magnitude;
            int start = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            normals.Add(n); normals.Add(n); normals.Add(n);
            uv.Add(PaletteUV(Vector2.zero, material)); uv.Add(PaletteUV(Vector2.right, material));
            uv.Add(PaletteUV(Vector2.up, material));
            indices[material].AddRange(new[] { start, start + 1, start + 2 });
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, int material = 0)
        {
            var face=Vector3.Cross(b-a,c-a)+Vector3.Cross(c-a,d-a);
            if (Vector3.Dot(face,outward)<0) { var swap=b;b=d;d=swap;face=-face; }
            if (face.sqrMagnitude<1e-16f) throw new InvalidOperationException("Degenerate authored quad.");
            face/=face.magnitude;
            int first=vertices.Count;
            vertices.AddRange(new[] {a,b,c,d});
            normals.AddRange(new[] {face,face,face,face});
            uv.AddRange(new[] {PaletteUV(Vector2.zero,material),PaletteUV(Vector2.right,material),
                PaletteUV(Vector2.one,material),PaletteUV(Vector2.up,material)});
            indices[material].AddRange(new[] {first,first+1,first+2,first,first+2,first+3});
        }

        public void Box(Vector3 center, Vector3 size, int material = 0)
        {
            var p = new Vector3[8];
            for (int i = 0; i < 8; i++)
                p[i] = center + Vector3.Scale(size * .5f, new Vector3((i & 1) == 0 ? -1 : 1,
                    (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            Quad(p[0], p[4], p[6], p[2], Vector3.left, material);
            Quad(p[1], p[3], p[7], p[5], Vector3.right, material);
            Quad(p[0], p[1], p[5], p[4], Vector3.down, material);
            Quad(p[2], p[6], p[7], p[3], Vector3.up, material);
            Quad(p[0], p[2], p[3], p[1], Vector3.back, material);
            Quad(p[4], p[5], p[7], p[6], Vector3.forward, material);
        }

        public void Prism(Vector2[] polygon, Vector3 origin, Vector3 u, Vector3 v, float thickness, int material = 0)
        {
            Vector3 n = Vector3.Cross(u, v).normalized;
            var front = polygon.Select(p => origin + u * p.x + v * p.y + n * thickness * .5f).ToArray();
            var back = front.Select(p => p - n * thickness).ToArray();
            var remaining = Enumerable.Range(0, polygon.Length).ToList();
            float area = 0;
            for (int i = 0; i < polygon.Length; i++)
                area += Cross(polygon[i], polygon[(i + 1) % polygon.Length]);
            if (area < 0) remaining.Reverse();
            int guard = 0;
            while (remaining.Count > 2 && guard++ < polygon.Length * polygon.Length)
            {
                bool clipped = false;
                for (int j = 0; j < remaining.Count; j++)
                {
                    int a = remaining[(j + remaining.Count - 1) % remaining.Count], b = remaining[j],
                        c = remaining[(j + 1) % remaining.Count];
                    if (Cross(polygon[b] - polygon[a], polygon[c] - polygon[b]) <= 1e-9f) continue;
                    bool contains = remaining.Any(k => k != a && k != b && k != c &&
                        Inside(polygon[k], polygon[a], polygon[b], polygon[c]));
                    if (contains) continue;
                    Triangle(front[a], front[b], front[c], n, material);
                    Triangle(back[a], back[b], back[c], -n, material);
                    remaining.RemoveAt(j); clipped = true; break;
                }
                if (!clipped) throw new InvalidOperationException("Could not triangulate authored panel.");
            }
            var centroid = front.Aggregate(Vector3.zero, (sum, p) => sum + p) / front.Length;
            for (int i = 0; i < polygon.Length; i++)
            {
                int j = (i + 1) % polygon.Length;
                Quad(front[i], back[i], back[j], front[j], (front[i] + front[j]) * .5f - centroid, material);
            }
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        private static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c) =>
            Cross(b - a, p - a) >= -1e-9f && Cross(c - b, p - b) >= -1e-9f && Cross(a - c, p - c) >= -1e-9f;

        // Closed polygonal cylinder; optional open, thick-walled exhaust tube.
        public void Tube(Vector3 start, Vector3 end, float radius, float bore = 0, int sides = 12, int material = 2)
        {
            Vector3 axis = (end - start).normalized;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) < .8f ? Vector3.up : Vector3.forward).normalized;
            Vector3 v = Vector3.Cross(axis, u);
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides, b = (i + 1) * Mathf.PI * 2 / sides;
                Vector3 r0 = u * Mathf.Cos(a) + v * Mathf.Sin(a), r1 = u * Mathf.Cos(b) + v * Mathf.Sin(b);
                Vector3 p0 = start + r0 * radius, p1 = start + r1 * radius;
                Vector3 q0 = end + r0 * radius, q1 = end + r1 * radius;
                Quad(p0, p1, q1, q0, r0 + r1, material);
                if (bore > 0)
                {
                    Vector3 x0 = start + r0 * bore, x1 = start + r1 * bore;
                    Vector3 y0 = end + r0 * bore, y1 = end + r1 * bore;
                    Quad(x0, y0, y1, x1, -r0 - r1, 1);
                    Quad(q0, q1, y1, y0, axis, material);
                    Quad(p0, x0, x1, p1, -axis, material);
                }
                else
                {
                    Triangle(start, p1, p0, -axis, material);
                    Triangle(end, q0, q1, axis, material);
                }
            }
        }

        public Mesh Mesh(string name)
        {
            var m = new Mesh { name = name, indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(vertices); m.SetNormals(normals); m.SetUVs(0, uv);
            m.SetColors(Enumerable.Repeat(Color.white, vertices.Count).ToList());
            m.subMeshCount = indices.Length;
            for (int s = 0; s < indices.Length; s++) m.SetTriangles(indices[s], s, false);
            m.RecalculateBounds();
            m.RecalculateTangents();
            Unwrapping.GenerateSecondaryUVSet(m);
            return m;
        }
    }
}
