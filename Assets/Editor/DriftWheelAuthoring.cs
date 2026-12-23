using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

// Actual bevelled 3D rims; no image planes or wheel decals.
public static class DriftWheelAuthoring
{
    public const string Folder = "Assets/Resources/Garage/DriftWheelPack";

    [MenuItem("Tools/Chasing Horizon/Build Drift Wheel Pack")]
    public static void Build()
    {
        Directory.CreateDirectory(Folder);
        AssetDatabase.Refresh();
        var materials = new[] {
            Material("Satin silver", new Color32(163, 155, 169, 255)),
            Material("Machined lip", new Color32(190, 184, 194, 255)),
            Material("Recessed hardware", new Color32(41, 38, 49, 255)),
            Material("Inner barrel", new Color32(81, 75, 93, 255)),
            Material("Spoke sides", new Color32(116, 109, 126, 255))
        };
        var meshes = new Mesh[GarageWheels.Count - 1];
        for (int i = 0; i < meshes.Length; i++)
        {
            var mesh = Create(i + 1);
            // Verify the approved six-spoke prototype before building the rest.
            if (i == 0 && (Vector3.Distance(mesh.bounds.size, new Vector3(2, 2, 1)) > .00001f ||
                mesh.uv2.Length != mesh.vertexCount || mesh.subMeshCount != 5))
                throw new InvalidOperationException("Six-spoke prototype failed its normalized fit check.");
            string path = Folder + "/" + GarageWheels.Name(i + 1) + ".asset";
            var previous = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (previous)
            {
                CopyMesh(mesh, previous);
                UnityEngine.Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(previous);
                meshes[i] = previous;
            }
            else { AssetDatabase.CreateAsset(mesh, path); meshes[i] = mesh; }
            // Individually usable model assets, also suitable for inspecting in the editor.
            var root = new GameObject(GarageWheels.Name(i + 1));
            root.AddComponent<MeshFilter>().sharedMesh = meshes[i];
            root.AddComponent<MeshRenderer>().sharedMaterials = materials;
            PrefabUtility.SaveAsPrefabAsset(root, Folder + "/" + GarageWheels.Name(i + 1) + ".prefab");
            UnityEngine.Object.DestroyImmediate(root);
        }
        const string definitionPath = "Assets/Resources/Garage/DriftWheels.asset";
        var definition = AssetDatabase.LoadAssetAtPath<DriftWheelDefinition>(definitionPath);
        if (!definition)
        {
            definition = ScriptableObject.CreateInstance<DriftWheelDefinition>();
            AssetDatabase.CreateAsset(definition, definitionPath);
        }
        definition.designs = meshes;
        var mirrored = UnityEngine.Object.Instantiate(meshes[7]);
        mirrored.name = "TURBINE - opposite side";
        var positions = mirrored.vertices;
        for (int i = 0; i < positions.Length; i++) positions[i].x = -positions[i].x;
        mirrored.vertices = positions;
        for (int sub = 0; sub < mirrored.subMeshCount; sub++)
        {
            var indices = mirrored.GetTriangles(sub);
            for (int i = 0; i < indices.Length; i += 3)
                (indices[i], indices[i + 2]) = (indices[i + 2], indices[i]);
            mirrored.SetTriangles(indices, sub);
        }
        mirrored.RecalculateNormals();
        const string mirroredPath = Folder + "/TURBINE - opposite side.asset";
        var previousMirror = AssetDatabase.LoadAssetAtPath<Mesh>(mirroredPath);
        if (previousMirror)
        {
            CopyMesh(mirrored, previousMirror);
            UnityEngine.Object.DestroyImmediate(mirrored);
            EditorUtility.SetDirty(previousMirror);
            mirrored = previousMirror;
        }
        else AssetDatabase.CreateAsset(mirrored, mirroredPath);
        definition.mirroredTurbine = mirrored;
        var mirroredRoot = new GameObject(mirrored.name);
        mirroredRoot.AddComponent<MeshFilter>().sharedMesh = mirrored;
        mirroredRoot.AddComponent<MeshRenderer>().sharedMaterials = materials;
        PrefabUtility.SaveAsPrefabAsset(mirroredRoot, Folder + "/TURBINE - opposite side.prefab");
        UnityEngine.Object.DestroyImmediate(mirroredRoot);
        definition.materials = materials;
        definition.factoryFits = new[] {
            BuildFactoryFit("Assets/Prefab/Cars/Red Coupe.prefab", "Cast alloy", .70f, .066f, .912f, .078f, .026f, .300f),
            BuildFactoryFit("Assets/Prefab/Cars/Tofu86.prefab", "Eight six alloy", .89f, .425f, .90f, .388f, .276f, .425f)
        };
        EditorUtility.SetDirty(definition);
        AssetDatabase.SaveAssets();
        ExportModels();
    }

    private static DriftWheelDefinition.FactoryFit BuildFactoryFit(
        string prefabPath, string name, float minimumRadius, float connectionZ, float connectionRadius,
        float hubPlane, float minimumHubPlane, float maximumConnectionPlane)
    {
        var car = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        var wheel = car.transform.Find("FR");
        MeshFilter rim = null;
        foreach (var filter in wheel.GetComponentsInChildren<MeshFilter>(true))
            if (filter.name == "WheelsBase" || filter.name.StartsWith("RIM_")) { rim = filter; break; }
        if (!rim || !rim.sharedMesh) throw new InvalidOperationException("Missing factory wheel: " + prefabPath);
        Mesh source = rim.sharedMesh;
        Bounds bounds = source.bounds;
        Vector3 size = bounds.size;
        int axis = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
        Quaternion rotation = axis == 0 ? Quaternion.Euler(0, 90, 0) :
            axis == 1 ? Quaternion.Euler(90, 0, 0) : Quaternion.identity;
        if (Vector3.Dot(rim.transform.TransformVector(rotation * Vector3.forward), car.transform.right) < 0)
            rotation *= Quaternion.Euler(0, 180, 0);
        Vector3 scale = axis == 0 ? new Vector3(size.z * .5f, size.y * .5f, size.x) :
            axis == 1 ? new Vector3(size.x * .5f, size.z * .5f, size.y) :
            new Vector3(size.x * .5f, size.y * .5f, size.z);
        Matrix4x4 toCanonical = Matrix4x4.TRS(bounds.center, rotation, scale).inverse;
        var sourceVertices = source.vertices;
        var sourceNormals = source.normals;
        var sourceUV = source.uv;
        var canonical = new Vector3[sourceVertices.Length];
        for (int i = 0; i < canonical.Length; i++) canonical[i] = toCanonical.MultiplyPoint3x4(sourceVertices[i]);
        float MeasuredPlane(float target)
        {
            float nearest = canonical[0].z;
            foreach (var p in canonical)
                if (Mathf.Abs(p.z - target) < Mathf.Abs(nearest - target)) nearest = p.z;
            return nearest;
        }
        // Select the measured spoke-to-barrel join, not the most outward bead
        // flange. The two source wheels have different authored seat depths.
        var connection = new List<Vector3>();
        foreach (var v in canonical)
        {
            float radius = new Vector2(v.x, v.y).magnitude;
            if (Mathf.Abs(v.z - connectionZ) < .001f && Mathf.Abs(radius - connectionRadius) < .005f)
                connection.Add(v);
        }
        if (connection.Count == 0) throw new InvalidOperationException("Factory spoke join not found: " + name);
        float measuredPlane = 0, measuredRadius = 0;
        foreach (var v in connection) { measuredPlane += v.z; measuredRadius += new Vector2(v.x, v.y).magnitude; }
        measuredPlane /= connection.Count;
        measuredRadius /= connection.Count;
        float outerOpeningRadius = float.PositiveInfinity;
        foreach (var p in canonical)
        {
            float radius = new Vector2(p.x, p.y).magnitude;
            if (p.z > .43f && radius > .85f) outerOpeningRadius = Mathf.Min(outerOpeningRadius, radius);
        }
        if (float.IsPositiveInfinity(outerOpeningRadius))
            throw new InvalidOperationException("Factory outer lip opening not found: " + name);
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uv = new List<Vector2>();
        var map = new Dictionary<int, int>();
        int Add(int sourceIndex)
        {
            if (map.TryGetValue(sourceIndex, out int index)) return index;
            index = vertices.Count;
            map.Add(sourceIndex, index);
            vertices.Add(canonical[sourceIndex]);
            normals.Add(toCanonical.inverse.transpose.MultiplyVector(sourceNormals[sourceIndex]).normalized);
            uv.Add(sourceUV[sourceIndex]);
            return index;
        }
        var indices = new List<int>[source.subMeshCount];
        var shellMask = FactoryShellMask(source, canonical, minimumRadius);
        int triangleOffset = 0;
        for (int sub = 0; sub < indices.Length; sub++)
        {
            indices[sub] = new List<int>();
            var triangles = source.GetTriangles(sub);
            for (int t = 0; t < triangles.Length; t += 3)
            {
                if (!shellMask[triangleOffset++]) continue;
                for (int j = 0; j < 3; j++) indices[sub].Add(Add(triangles[t + j]));
            }
        }
        var barrel = new Mesh { name = name + " - original lip and shaded barrel" };
        barrel.SetVertices(vertices);
        barrel.SetNormals(normals);
        barrel.SetUVs(0, uv);
        barrel.subMeshCount = indices.Length;
        for (int sub = 0; sub < indices.Length; sub++) barrel.SetTriangles(indices[sub], sub);
        barrel.RecalculateBounds();
        string path = Folder + "/Factory - " + name + " barrel.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing)
        {
            CopyMesh(barrel, existing);
            UnityEngine.Object.DestroyImmediate(barrel);
            barrel = existing;
        }
        else AssetDatabase.CreateAsset(barrel, path);
        return new DriftWheelDefinition.FactoryFit {
            sourceRim = source, barrel = barrel, center = bounds.center, rotation = rotation, scale = scale,
            faceRadiusScale = measuredRadius / .92f, connectionPlane = measuredPlane,
            outerFaceRadiusScale = outerOpeningRadius / .92f,
            hubPlane = MeasuredPlane(hubPlane), minimumHubPlane = MeasuredPlane(minimumHubPlane),
            maximumConnectionPlane = MeasuredPlane(maximumConnectionPlane)
        };
    }

    private static bool[] FactoryShellMask(Mesh source, Vector3[] positions, float minimumRadius)
    {
        var triangles = source.triangles;
        var uv = source.uv;
        int count = triangles.Length / 3;
        var parents = new int[count];
        int Root(int n)
        {
            while (parents[n] != n) { parents[n] = parents[parents[n]]; n = parents[n]; }
            return n;
        }
        for (int i = 0; i < count; i++) parents[i] = i;
        // Original spoke sides have tips inside the barrel. Reject their entire
        // UV islands, not just their inner triangles, to avoid leftover spokes.
        var edges = new Dictionary<(int, int, int, int), int>();
        if (minimumRadius < .8f)
            for (int t = 0; t < count; t++)
                for (int edge = 0; edge < 3; edge++)
                {
                    Vector2 a = uv[triangles[t * 3 + edge]], b = uv[triangles[t * 3 + (edge + 1) % 3]];
                    int ax = Mathf.RoundToInt(a.x * 100000), ay = Mathf.RoundToInt(a.y * 100000);
                    int bx = Mathf.RoundToInt(b.x * 100000), by = Mathf.RoundToInt(b.y * 100000);
                    if (ax > bx || (ax == bx && ay > by)) { (ax, bx) = (bx, ax); (ay, by) = (by, ay); }
                    var key = (ax, ay, bx, by);
                    if (edges.TryGetValue(key, out int other)) parents[Root(t)] = Root(other);
                    else edges.Add(key, t);
                }
        var minima = new float[count];
        for (int i = 0; i < count; i++) minima[i] = float.PositiveInfinity;
        for (int t = 0; t < count; t++)
        {
            int root = Root(t);
            for (int j = 0; j < 3; j++)
            {
                var p = positions[triangles[t * 3 + j]];
                minima[root] = Mathf.Min(minima[root], new Vector2(p.x, p.y).magnitude);
            }
        }
        var mask = new bool[count];
        for (int t = 0; t < count; t++) mask[t] = minima[Root(t)] >= minimumRadius;
        return mask;
    }

    [MenuItem("Tools/Chasing Horizon/Export Drift Wheel OBJ Models")]
    public static void ExportModels()
    {
        const string directory = "ArtSource/DriftWheels";
        var pack = Resources.Load<DriftWheelDefinition>("Garage/DriftWheels");
        if (!pack) throw new InvalidOperationException("Build the wheel pack first.");
        Directory.CreateDirectory(directory);
        string Number(float value) => value.ToString("G9", CultureInfo.InvariantCulture);
        var materialText = new StringBuilder("# Solid material colors. No wheel photographs or image maps.\n");
        for (int i = 0; i < pack.materials.Length; i++)
        {
            Color color = pack.materials[i].GetColor("_BaseColor");
            materialText.AppendLine($"newmtl material_{i}");
            materialText.AppendLine($"Kd {Number(color.r)} {Number(color.g)} {Number(color.b)}");
            materialText.AppendLine("Ka 0.1 0.1 0.1\nKs 0 0 0\nillum 1\n");
        }
        File.WriteAllText(directory + "/DriftWheels.mtl", materialText.ToString());
        var models = new List<Mesh>(pack.designs) { pack.mirroredTurbine };
        foreach (var mesh in models)
        {
            var text = new StringBuilder("# Actual 3D rim geometry; radius 1, normalized barrel width 1.\nmtllib DriftWheels.mtl\n");
            text.AppendLine("o " + mesh.name.Replace(' ', '_'));
            foreach (var v in mesh.vertices) text.AppendLine($"v {Number(-v.x)} {Number(v.y)} {Number(v.z)}");
            foreach (var uv in mesh.uv) text.AppendLine($"vt {Number(uv.x)} {Number(uv.y)}");
            foreach (var n in mesh.normals) text.AppendLine($"vn {Number(-n.x)} {Number(n.y)} {Number(n.z)}");
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                text.AppendLine($"usemtl material_{sub}");
                var triangles = mesh.GetTriangles(sub);
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    int a = triangles[t] + 1, b = triangles[t + 2] + 1, c = triangles[t + 1] + 1;
                    text.AppendLine($"f {a}/{a}/{a} {b}/{b}/{b} {c}/{c}/{c}");
                }
            }
            File.WriteAllText(directory + "/" + mesh.name + ".obj", text.ToString());
        }
    }

    private static void CopyMesh(Mesh source, Mesh destination)
    {
        // Copy through the mesh API so repeated explicit builds invalidate the
        // GPU buffers as well as serialized data (submesh counts can change).
        destination.Clear();
        destination.indexFormat = source.indexFormat;
        destination.vertices = source.vertices;
        destination.uv = source.uv;
        destination.uv2 = source.uv2;
        destination.normals = source.normals;
        destination.subMeshCount = source.subMeshCount;
        for (int i = 0; i < source.subMeshCount; i++) destination.SetTriangles(source.GetTriangles(i), i);
        destination.bounds = source.bounds;
        destination.name = source.name;
        destination.UploadMeshData(false);
        EditorUtility.SetDirty(destination);
    }

    private static Material Material(string name, Color tint)
    {
        string path = Folder + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!material)
        {
            material = new Material(Shader.Find("Chasing Horizon/Matte Facets Ink"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = Shader.Find("Chasing Horizon/Matte Facets Ink");
        material.SetColor("_BaseColor", tint);
        material.SetFloat("_CarSilhouetteMask", 1);
        material.SetFloat("_CarToon", 0);
        EditorUtility.SetDirty(material);
        return material;
    }

    public static Mesh Create(int option)
    {
        if (option <= GarageWheels.Factory || option >= GarageWheels.Count)
            throw new ArgumentOutOfRangeException(nameof(option));
        var b = new Builder();
        // PDF dimensions: outer/inner lip 1/.91 R, 32 radial segments,
        // one lip bevel. The barrel alone scales axially to match the original.
        b.Lathe(new[] {
            new Vector2(1, -.5f), new Vector2(1, .48f), new Vector2(.98f, .5f),
            new Vector2(.91f, .5f), new Vector2(.91f, -.5f), new Vector2(1, -.5f)
        }, new[] { 3, 1, 1, 3, 3 });
        b.FaceGeometry = true;
        const int side = 1;
        {
            switch (option)
            {
                case 1:
                    Spokes(b, 6, .190f / 2, .160f / 2, .5f - .14f, .48f, side, 0);
                    break;
                case 2: // Five deeply dished spokes and a visibly recessed hub.
                    Spokes(b, 5, .270f / 2, .200f / 2, .5f - .28f, .48f, side, 18, true);
                    break;
                case 3: // Two opposing sets of ten diagonal beams.
                    for (int i = 0; i < 10; i++)
                        for (int direction = -1; direction <= 1; direction += 2)
                            b.Bar(Polar(.28f, i * 36f), Polar(.92f, i * 36f + direction * 36),
                                .060f / 2, .5f - .12f, .48f, side, .045f / 2);
                    break;
                case 4: // Six tapered, forged-style spokes with angular shoulders.
                    Spokes(b, 6, .240f / 2, .220f / 2, .5f - .08f, .48f, side, 15);
                    break;
                case 5: // Written specification overrides the inconsistent artwork:
                    // Six main stems, each splitting at .52 R.
                    for (int i = 0; i < 6; i++)
                    {
                        float a = 90 + i * 60;
                        Vector2 radial = Polar(1, a), tangent = Polar(1, a + 90);
                        Vector2 left = Polar(.92f, a - 13), right = Polar(.92f, a + 13);
                        b.Polygon(new List<Vector2> {
                            radial * .27f - tangent * .09f,
                            radial * .52f - tangent * .09f,
                            left - Polar(.04f, a - 13 + 90),
                            left + Polar(.04f, a - 13 + 90),
                            radial * .56f,
                            right - Polar(.04f, a + 13 + 90),
                            right + Polar(.04f, a + 13 + 90),
                            radial * .52f + tangent * .09f,
                            radial * .27f + tangent * .09f
                        }, p => Mathf.Lerp(.5f - .13f, .48f, Mathf.InverseLerp(.29f, .92f, p.magnitude)),
                            .14f, side, 0);
                    }
                    break;
                case 6:
                    Spokes(b, 8, .130f / 2, .100f / 2, .5f - .10f, .48f, side, 0);
                    break;
                case 7:
                    // Eight actual peripheral slots, no painted-on dark patches.
                    b.Dish();
                    break;
                case 8:
                    for (int i = 0; i < 5; i++)
                    {
                        var centers = new Vector2[4];
                        var tangents = new Vector2[4];
                        var widths = new float[4];
                        var depths = new float[4];
                        for (int j = 0; j <= 3; j++)
                        {
                            float t = j / 3f, r = Mathf.Lerp(.27f, .92f, t);
                            float angle = i * 72 + 44 * t * t;
                            centers[j] = Polar(r, angle);
                            tangents[j] = Polar(1, angle + 90);
                            widths[j] = Mathf.Lerp(.18f, .27f, t) / 2;
                            depths[j] = Mathf.Lerp(.5f - .12f, .48f, t);
                        }
                        b.Loft(centers, tangents, widths, depths, .14f);
                    }
                    break;
                case 9: // Three broad, gently swept retro spokes.
                    for (int i = 0; i < 3; i++)
                    {
                        var centers = new Vector2[5];
                        var tangents = new Vector2[5];
                        var widths = new[] { .145f, .18f, .195f, .215f, .245f };
                        var depths = new float[5];
                        for (int j = 0; j < centers.Length; j++)
                        {
                            float t = j / 4f, angle = -90 + i * 120 + 3 * Mathf.Sin(t * Mathf.PI);
                            centers[j] = Polar(Mathf.Lerp(.23f, .90f, t), angle);
                            tangents[j] = Polar(1, angle + 90);
                            depths[j] = Mathf.Lerp(.34f, .48f, t);
                        }
                        b.Loft(centers, tangents, widths, depths, .14f);
                    }
                    break;
                case 10:
                    Spokes(b, 4, .17f, .17f, .36f, .48f, side, 0, false, .23f);
                    break;
                case 11: // Four rounded petal-shaped openings through a solid face.
                    b.PerforatedDish(4, .61f, .275f, .255f, 2, .34f);
                    break;
                case 12:
                    Spokes(b, 4, .17f, .17f, .36f, .48f, side, 0, false, .23f);
                    // A separate assembly flange and twenty seated fasteners.
                    b.Annulus(.84f, .94f, .475f, .385f, 0, 360, side, 0, 40);
                    b.AssemblyBolts();
                    break;
                case 13:
                    for (int i = 0; i < 5; i++)
                    {
                        Vector2 radial = Polar(1, 90 + i * 72), tangent = Polar(1, 180 + i * 72);
                        b.Loft(new[] { radial * .23f, radial * .45f, radial * .70f, radial * .90f },
                            new[] { tangent, tangent, tangent, tangent },
                            new[] { .13f, .12f, .17f, .22f }, new[] { .34f, .39f, .44f, .48f }, .14f);
                    }
                    break;
                case 14:
                    b.SlottedSpokes(5, 90, .37f, .18f, .69f, .18f, .042f);
                    break;
                case 15:
                    b.PerforatedDish(12, .775f, .115f, .062f, 6, .34f);
                    break;
                case 16:
                    b.SlottedSpokes(3, 90, .38f, .20f, .63f, .255f, .044f);
                    break;
            }
            float hubZ = .5f - GarageWheels.HubRecess(option);
            b.Hub(hubZ);
        }
        return b.Mesh(GarageWheels.Name(option));
    }

    private static Vector2 Polar(float r, float angle)
    {
        float a = angle * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
    }

    private static void Spokes(Builder b, int count, float innerWidth, float outerWidth,
        float hubZ, float outerZ, int side, float phase, bool concave = false, float rootRadius = .27f)
    {
        for (int i = 0; i < count; i++)
        {
            float a = (phase + i * 360f / count) * Mathf.Deg2Rad;
            var radial = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var tangent = new Vector2(-radial.y, radial.x);
            float t = (.57f - rootRadius) / (.92f - rootRadius);
            b.Loft(concave ? new[] { radial * rootRadius, radial * .57f, radial * .92f } :
                    new[] { radial * rootRadius, radial * .92f },
                concave ? new[] { tangent, tangent, tangent } : new[] { tangent, tangent },
                concave ? new[] { innerWidth, Mathf.Lerp(innerWidth, outerWidth, t), outerWidth } :
                    new[] { innerWidth, outerWidth },
                concave ? new[] { hubZ, Mathf.Lerp(hubZ, outerZ, t * t), outerZ } : new[] { hubZ, outerZ }, .14f);
        }
    }

    private sealed class Builder
    {
        private readonly List<Vector3> vertices = new();
        private readonly List<Vector2> uv = new();
        private readonly List<Vector2> anchors = new();
        private readonly List<int>[] triangles = { new(), new(), new(), new(), new() };
        public bool FaceGeometry { get; set; }

        private void Tri(Vector3 a, Vector3 b, Vector3 c, int sub)
        {
            if (Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-12f) return;
            int start = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            uv.Add((Vector2)a * .5f + Vector2.one * .5f);
            uv.Add((Vector2)b * .5f + Vector2.one * .5f);
            uv.Add((Vector2)c * .5f + Vector2.one * .5f);
            for (int i = 0; i < 3; i++) anchors.Add(FaceGeometry ? Vector2.right : Vector2.zero);
            triangles[sub].Add(start); triangles[sub].Add(start + 1); triangles[sub].Add(start + 2);
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int sub, int side = 1)
        {
            if (side > 0) { Tri(a, b, c, sub); Tri(a, c, d, sub); }
            else { Tri(c, b, a, sub); Tri(d, c, a, sub); }
        }

        private static Vector3 P(Vector2 p, float z, int side) => new Vector3(p.x, p.y, z * side);

        public void Lathe(Vector2[] profile, int[] subs)
        {
            const int segments = 32;
            for (int j = 0; j < profile.Length - 1; j++)
                for (int i = 0; i < segments; i++)
                {
                    Vector2 a = Polar(profile[j].x, i * 360f / segments);
                    Vector2 b = Polar(profile[j].x, (i + 1) * 360f / segments);
                    Vector2 c = Polar(profile[j + 1].x, (i + 1) * 360f / segments);
                    Vector2 d = Polar(profile[j + 1].x, i * 360f / segments);
                    Quad(P(a, profile[j].y, 1), P(b, profile[j].y, 1),
                        P(c, profile[j + 1].y, 1), P(d, profile[j + 1].y, 1), subs[j]);
                }
        }

        public void Annulus(float inner, float outer, float front, float back,
            float from, float to, int side, int sub, int segments = 32, float? outerFront = null)
        {
            float of = outerFront ?? front, ob = back + of - front;
            int steps = Mathf.Max(1, Mathf.CeilToInt((to - from) / 360 * segments));
            for (int i = 0; i < steps; i++)
            {
                float a = Mathf.Lerp(from, to, i / (float)steps);
                float b = Mathf.Lerp(from, to, (i + 1f) / steps);
                var p = Polar(inner, a); var q = Polar(outer, a);
                var r = Polar(outer, b); var s = Polar(inner, b);
                Quad(P(p, front, side), P(q, of, side), P(r, of, side), P(s, front, side), sub, side);
                Quad(P(s, back, side), P(r, ob, side), P(q, ob, side), P(p, back, side), 4, side);
                Quad(P(q, ob, side), P(r, ob, side), P(r, of, side), P(q, of, side), 4, side);
                if (inner > 0)
                    Quad(P(s, back, side), P(p, back, side), P(p, front, side), P(s, front, side), 4, side);
                if (i == 0 && to - from < 359)
                    Quad(P(p, back, side), P(q, ob, side), P(q, of, side), P(p, front, side), 4, side);
                if (i == steps - 1 && to - from < 359)
                    Quad(P(r, ob, side), P(s, back, side), P(s, front, side), P(r, of, side), 4, side);
            }
        }

        public void Disc(Vector2 center, float radius, float z, int side, int sub, int segments)
        {
            for (int i = 0; i < segments; i++)
            {
                var a = P(center, z, side);
                var b = P(center + Polar(radius, i * 360f / segments), z, side);
                var c = P(center + Polar(radius, (i + 1) * 360f / segments), z, side);
                if (side > 0) Tri(a, b, c, sub); else Tri(c, b, a, sub);
            }
        }

        public void Hub(float front)
        {
            const float backOffset = .10f, wellDepth = .045f;
            // A solid hub with five actual hexagonal bores in its front surface.
            // The old planar cap/nut discs could read as painted-on details.
            for (int lug = 0; lug < 5; lug++)
            {
                float angle = 90 + lug * 72;
                Vector2 center = Polar(.21f, angle);
                var boundary = new[] {
                    Polar(.13f, angle - 36), Polar(.29f, angle - 36), Polar(.29f, angle),
                    Polar(.29f, angle + 36), Polar(.13f, angle + 36), Polar(.13f, angle)
                };
                for (int edge = 0; edge < 6; edge++)
                {
                    int next = (edge + 1) % 6;
                    Vector2 holeA = center + Polar(.038f, angle - 150 + edge * 60);
                    Vector2 holeB = center + Polar(.038f, angle - 150 + (edge + 1) * 60);
                    Quad(P(boundary[edge], front, 1), P(boundary[next], front, 1),
                        P(holeB, front, 1), P(holeA, front, 1), 0);
                    Quad(P(holeA, front, 1), P(holeB, front, 1),
                        P(holeB, front - wellDepth, 1), P(holeA, front - wellDepth, 1), 4);
                    Tri(P(center, front - wellDepth, 1), P(holeA, front - wellDepth, 1),
                        P(holeB, front - wellDepth, 1), 2);
                }
                Cylinder(center, .026f, front - .006f, front - .032f, 6, 1, 2);
                for (int arc = 0; arc < 2; arc++)
                {
                    Vector2 a = Polar(.29f, angle - 36 + arc * 36);
                    Vector2 b = Polar(.29f, angle + arc * 36);
                    Quad(P(a, front - backOffset, 1), P(b, front - backOffset, 1),
                        P(b, front, 1), P(a, front, 1), 4);
                    Tri(P(Vector2.zero, front - backOffset, 1), P(b, front - backOffset, 1),
                        P(a, front - backOffset, 1), 4);
                }
            }
            Disc(Vector2.zero, .14f, front, 1, 0, 10);
            // Raised, bevelled center cap with a real cylindrical sidewall.
            for (int i = 0; i < 10; i++)
            {
                float a = i * 36, b = (i + 1) * 36;
                Vector2 lowerA = Polar(.14f, a), lowerB = Polar(.14f, b);
                Vector2 upperA = Polar(.132f, a), upperB = Polar(.132f, b);
                Quad(P(lowerA, front - .002f, 1), P(lowerB, front - .002f, 1),
                    P(lowerB, front + .015f, 1), P(lowerA, front + .015f, 1), 4);
                Quad(P(lowerA, front + .015f, 1), P(lowerB, front + .015f, 1),
                    P(upperB, front + .025f, 1), P(upperA, front + .025f, 1), 1);
                Tri(P(Vector2.zero, front + .025f, 1), P(upperA, front + .025f, 1),
                    P(upperB, front + .025f, 1), 1);
            }
        }

        private void Cylinder(Vector2 center, float radius, float front, float back,
            int segments, int faceMaterial, int sideMaterial)
        {
            for (int i = 0; i < segments; i++)
            {
                Vector2 a = center + Polar(radius, i * 360f / segments);
                Vector2 b = center + Polar(radius, (i + 1) * 360f / segments);
                Tri(P(center, front, 1), P(a, front, 1), P(b, front, 1), faceMaterial);
                Quad(P(a, back, 1), P(b, back, 1), P(b, front, 1), P(a, front, 1), sideMaterial);
            }
        }

        public void Dish()
        {
            const float innerZ = .318f, outerZ = .46f, thickness = .14f;
            for (int slot = 0; slot < 8; slot++)
            {
                float start = slot * 45, end = start + 26;
                var angles = new[] { start, end, start + 45 };
                for (int segment = 0; segment < 2; segment++)
                {
                    float a = angles[segment], b = angles[segment + 1];
                    Vector2 ia = Polar(.69f, a), ib = Polar(.69f, b);
                    Vector2 oa = Polar(.85f, a), ob = Polar(.85f, b);
                    // Inner disc, outer band and bridges are one continuous
                    // surface. No invisible internal ring walls waste triangles.
                    Vector2 ca = Polar(.27f, a), cb = Polar(.27f, b);
                    Quad(P(ca, innerZ, 1), P(ia, innerZ, 1), P(ib, innerZ, 1), P(cb, innerZ, 1), 0);
                    Quad(P(cb, innerZ - thickness, 1), P(ib, innerZ - thickness, 1),
                        P(ia, innerZ - thickness, 1), P(ca, innerZ - thickness, 1), 4);
                    Vector2 ea = Polar(.94f, a), eb = Polar(.94f, b);
                    Quad(P(oa, outerZ, 1), P(ea, .48f, 1), P(eb, .48f, 1), P(ob, outerZ, 1), 0);
                    Quad(P(oa, outerZ - thickness, 1), P(ea, .48f - thickness, 1),
                        P(eb, .48f - thickness, 1), P(ob, outerZ - thickness, 1), 4, -1);
                    if (segment == 1)
                    {
                        Quad(P(ia, innerZ, 1), P(oa, outerZ, 1), P(ob, outerZ, 1), P(ib, innerZ, 1), 0);
                        Quad(P(ia, innerZ - thickness, 1), P(oa, outerZ - thickness, 1),
                            P(ob, outerZ - thickness, 1), P(ib, innerZ - thickness, 1), 4, -1);
                    }
                    else
                    {
                        // Four extruded slot walls; the outer plate edge seats
                        // inside the hollow barrel and needs no duplicate wall.
                        var ifa = P(ia, innerZ, 1); var ifb = P(ib, innerZ, 1);
                        var iba = P(ia, innerZ - thickness, 1); var ibb = P(ib, innerZ - thickness, 1);
                        var ofa = P(oa, outerZ, 1); var ofb = P(ob, outerZ, 1);
                        var oba = P(oa, outerZ - thickness, 1); var obb = P(ob, outerZ - thickness, 1);
                        Quad(iba, ibb, ifb, ifa, 4);
                        Quad(obb, oba, ofa, ofb, 4);
                        Quad(oba, iba, ifa, ofa, 4);
                        Quad(ibb, obb, ofb, ifb, 4);
                    }
                }
            }
        }

        // Build a continuous plate around each real opening. Adjacent sectors
        // share their boundary; only the holes have extruded walls/chamfers.
        public void PerforatedDish(int count, float holeRadius, float radialHalfWidth,
            float tangentHalfWidth, float power, float hubZ)
        {
            int edgeSteps = count >= 8 ? 2 : 4;
            for (int sector = 0; sector < count; sector++)
            {
                float angle = 90 + (sector + .5f) * 360f / count, half = 180f / count;
                var boundary = new List<Vector2>();
                for (int j = 0; j < edgeSteps; j++)
                    boundary.Add(Polar(Mathf.Lerp(.27f, .94f, j / (float)edgeSteps), angle - half));
                for (int j = 0; j < edgeSteps; j++)
                    boundary.Add(Polar(.94f, angle - half + 2 * half * j / edgeSteps));
                for (int j = 0; j < edgeSteps; j++)
                    boundary.Add(Polar(Mathf.Lerp(.94f, .27f, j / (float)edgeSteps), angle + half));
                for (int j = 0; j < edgeSteps; j++)
                    boundary.Add(Polar(.27f, angle + half - 2 * half * j / edgeSteps));
                Vector2 radial = Polar(1, angle), tangent = Polar(1, angle + 90);
                Vector2 center = radial * holeRadius;
                var hole = new List<Vector2>();
                for (int j = 0; j < boundary.Count; j++)
                {
                    Vector2 direction = Polar(1, j * 360f / boundary.Count - 135);
                    hole.Add(center +
                        radial * (radialHalfWidth * Mathf.Sign(direction.x) * Mathf.Pow(Mathf.Abs(direction.x), 2 / power)) +
                        tangent * (tangentHalfWidth * Mathf.Sign(direction.y) * Mathf.Pow(Mathf.Abs(direction.y), 2 / power)));
                }
                PiercedPlate(boundary, hole, p => Mathf.Lerp(hubZ, .48f,
                    Mathf.InverseLerp(.27f, .94f, p.magnitude)), .14f, false);
            }
        }

        public void SlottedSpokes(int count, float phase, float hubZ, float halfWidth,
            float slotRadius, float slotHalfLength, float slotHalfWidth)
        {
            for (int spoke = 0; spoke < count; spoke++)
            {
                Vector2 radial = Polar(1, phase + spoke * 360f / count);
                Vector2 tangent = Polar(1, phase + spoke * 360f / count + 90);
                // Counterclockwise outline, including end midpoints so the
                // slot reaches its full length and has rounded end sections.
                var outline = new[] {
                    new Vector2(.23f, -halfWidth * .70f), new Vector2(.48f, -halfWidth * .80f),
                    new Vector2(.68f, -halfWidth), new Vector2(.91f, -halfWidth),
                    new Vector2(.93f, -halfWidth * .70f), new Vector2(.93f, 0),
                    new Vector2(.93f, halfWidth * .70f),
                    new Vector2(.91f, halfWidth), new Vector2(.68f, halfWidth),
                    new Vector2(.48f, halfWidth * .80f), new Vector2(.23f, halfWidth * .70f),
                    new Vector2(.23f, 0)
                };
                var boundary = new List<Vector2>();
                var hole = new List<Vector2>();
                for (int j = 0; j < outline.Length; j++)
                {
                    Vector2 p = outline[j];
                    boundary.Add(radial * p.x + tangent * p.y);
                    Vector2 direction = Polar(1, j * 360f / outline.Length - 150);
                    Vector2 h = new Vector2(slotRadius +
                        slotHalfLength * Mathf.Sign(direction.x) * Mathf.Pow(Mathf.Abs(direction.x), 1f / 3),
                        slotHalfWidth * Mathf.Sign(direction.y) * Mathf.Pow(Mathf.Abs(direction.y), 1f / 3));
                    hole.Add(radial * h.x + tangent * h.y);
                }
                PiercedPlate(boundary, hole, p => Mathf.Lerp(hubZ - .02f, .48f,
                    Mathf.InverseLerp(.23f, .93f, p.magnitude)), .14f, true);
            }
        }

        private void PiercedPlate(List<Vector2> boundary, List<Vector2> hole,
            Func<Vector2, float> depth, float thickness, bool outerWalls)
        {
            Vector2 center = Vector2.zero;
            foreach (var p in hole) center += p;
            center /= hole.Count;
            for (int i = 0; i < boundary.Count; i++)
            {
                int j = (i + 1) % boundary.Count;
                Vector2 a = boundary[i], b = boundary[j], h = hole[i], k = hole[j];
                Vector2 c = k + (k - center).normalized * .012f;
                Vector2 d = h + (h - center).normalized * .012f;
                Vector2 fa = outerWalls ? a + (center - a).normalized * .012f : a;
                Vector2 fb = outerWalls ? b + (center - b).normalized * .012f : b;
                Quad(P(fa, depth(fa), 1), P(fb, depth(fb), 1), P(c, depth(c), 1), P(d, depth(d), 1), 0);
                Quad(P(d, depth(d), 1), P(c, depth(c), 1),
                    P(k, depth(k) - .012f, 1), P(h, depth(h) - .012f, 1), 0);
                Quad(P(h, depth(h) - .012f, 1), P(k, depth(k) - .012f, 1),
                    P(k, depth(k) - thickness, 1), P(h, depth(h) - thickness, 1), 4);
                Quad(P(a, depth(a) - thickness, 1), P(h, depth(h) - thickness, 1),
                    P(k, depth(k) - thickness, 1), P(b, depth(b) - thickness, 1), 4);
                if (!outerWalls) continue;
                Quad(P(a, depth(a) - .012f, 1), P(b, depth(b) - .012f, 1),
                    P(fb, depth(fb), 1), P(fa, depth(fa), 1), 0);
                Quad(P(a, depth(a) - thickness, 1), P(b, depth(b) - thickness, 1),
                    P(b, depth(b) - .012f, 1), P(a, depth(a) - .012f, 1), 4);
            }
        }

        public void AssemblyBolts()
        {
            for (int bolt = 0; bolt < 20; bolt++)
            {
                Vector2 center = Polar(.885f, 9 + bolt * 18);
                // Solid dark socket with a raised hex head and a machined edge.
                Cylinder(center, .027f, .480f, .463f, 8, 2, 4);
                Cylinder(center, .017f, .487f, .477f, 6, 1, 2);
                Cylinder(center, .008f, .488f, .485f, 6, 2, 2);
            }
        }

        public void Bar(Vector2 a, Vector2 b, float width, float nearZ, float farZ, int side, float tipWidth = -1)
        {
            Vector2 tangent = new Vector2(-(b - a).y, (b - a).x).normalized;
            if (tipWidth < 0) tipWidth = width;
            Loft(new[] { a, b }, new[] { tangent, tangent }, new[] { width, tipWidth },
                new[] { nearZ, farZ }, .10f);
        }

        public void Loft(Vector2[] centers, Vector2[] tangents, float[] widths, float[] depths, float thickness)
        {
            var sections = new Vector3[centers.Length][];
            for (int row = 0; row < centers.Length; row++)
            {
                float width = widths[row], front = depths[row], bevel = Mathf.Min(.012f, width * .3f);
                var center = centers[row];
                var tangent = tangents[row];
                sections[row] = new[] {
                    P(center - tangent * (width - bevel), front, 1),
                    P(center + tangent * (width - bevel), front, 1),
                    P(center + tangent * width, front - bevel, 1),
                    P(center + tangent * width, front - thickness, 1),
                    P(center - tangent * width, front - thickness, 1),
                    P(center - tangent * width, front - bevel, 1)
                };
                if (row == 0) continue;
                for (int edge = 0; edge < 6; edge++)
                {
                    int next = (edge + 1) % 6;
                    int sub = edge == 0 || edge == 1 || edge == 5 ? 0 : 4;
                    Quad(sections[row - 1][edge], sections[row][edge], sections[row][next],
                        sections[row - 1][next], sub);
                }
            }
            for (int i = 1; i < 5; i++)
            {
                Tri(sections[0][0], sections[0][i], sections[0][i + 1], 4);
                int end = sections.Length - 1;
                Tri(sections[end][0], sections[end][i + 1], sections[end][i], 4);
            }
        }

        public void Polygon(List<Vector2> points, Func<Vector2, float> depth, float thickness, int side, int sub)
        {
            float area = 0;
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 a = points[i], b = points[(i + 1) % points.Count];
                area += a.x * b.y - b.x * a.y;
            }
            if (area < 0) points.Reverse();
            var front = new List<Vector2>();
            // Constant-width edge chamfers, not a scaled-down flat silhouette.
            for (int i = 0; i < points.Count; i++)
            {
                Vector2 previous = points[(i + points.Count - 1) % points.Count], p = points[i];
                Vector2 next = points[(i + 1) % points.Count];
                Vector2 edgeA = (p - previous).normalized, edgeB = (next - p).normalized;
                Vector2 normalA = new Vector2(-edgeA.y, edgeA.x), normalB = new Vector2(-edgeB.y, edgeB.x);
                Vector2 inset = (normalA + normalB).normalized;
                float bevel = Mathf.Min(.012f, Mathf.Min(Vector2.Distance(p, previous), Vector2.Distance(p, next)) * .20f);
                float distance = bevel / Mathf.Max(.15f, Vector2.Dot(inset, normalB));
                distance = Mathf.Min(distance, Mathf.Min(Vector2.Distance(p, previous), Vector2.Distance(p, next)) * .30f);
                front.Add(p + inset * distance);
            }
            float bevelDepth = Mathf.Min(.012f, thickness * .20f);
            for (int i = 0; i < points.Count; i++)
            {
                int j = (i + 1) % points.Count;
                var a = points[i]; var b = points[j];
                var c = front[j]; var d = front[i];
                Quad(P(a, depth(a) - thickness, side), P(b, depth(b) - thickness, side),
                    P(b, depth(b) - bevelDepth, side), P(a, depth(a) - bevelDepth, side), 4, side);
                Quad(P(a, depth(a) - bevelDepth, side), P(b, depth(b) - bevelDepth, side),
                    P(c, depth(c), side), P(d, depth(d), side), sub, side);
                Quad(P(d, depth(d) - thickness, side), P(c, depth(c) - thickness, side),
                    P(b, depth(b) - thickness, side), P(a, depth(a) - thickness, side), 4, side);
            }
            var remaining = new List<int>();
            for (int i = 0; i < front.Count; i++) remaining.Add(i);
            int guard = 0;
            while (remaining.Count > 2 && guard++ < 512)
            {
                bool clipped = false;
                for (int k = 0; k < remaining.Count; k++)
                {
                    int ia = remaining[(k + remaining.Count - 1) % remaining.Count];
                    int ib = remaining[k], ic = remaining[(k + 1) % remaining.Count];
                    Vector2 a = front[ia], b = front[ib], c = front[ic];
                    if (Cross(b - a, c - b) <= 0) continue;
                    bool contains = false;
                    foreach (int index in remaining)
                        if (index != ia && index != ib && index != ic && Inside(front[index], a, b, c))
                        { contains = true; break; }
                    if (contains) continue;
                    if (side > 0) Tri(P(a, depth(a), side), P(b, depth(b), side), P(c, depth(c), side), sub);
                    else Tri(P(c, depth(c), side), P(b, depth(b), side), P(a, depth(a), side), sub);
                    // Close the underside as well.
                    if (side > 0) Tri(P(c, depth(c) - thickness, side), P(b, depth(b) - thickness, side), P(a, depth(a) - thickness, side), 4);
                    else Tri(P(a, depth(a) - thickness, side), P(b, depth(b) - thickness, side), P(c, depth(c) - thickness, side), 4);
                    remaining.RemoveAt(k);
                    clipped = true;
                    break;
                }
                if (!clipped) throw new InvalidOperationException("Cannot triangulate drift rim polygon.");
            }
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
        private static bool Inside(Vector2 p, Vector2 a, Vector2 b, Vector2 c) =>
            Cross(b - a, p - a) >= 0 && Cross(c - b, p - b) >= 0 && Cross(a - c, p - c) >= 0;

        public Mesh Mesh(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetUVs(1, anchors);
            mesh.subMeshCount = triangles.Length;
            for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
