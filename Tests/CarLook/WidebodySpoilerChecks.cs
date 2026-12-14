using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Copy into Assets/Editor of an isolated project, never the open working project.
// Repair mirrors only the existing fins, preserving mesh GUIDs and every other part.
public static class WidebodySpoilerChecks
{
    private static readonly string[] Cars = { "Red Coupe", "Skyline", "Tofu86", "Lancer Evo", "BMW M3", "Roadster" };
    private static readonly string[] Wings = { "GT Racing Spoiler", "Skyline GT Wing - Cobalt Endplates",
        "Tofu86 Black GT Wing", "Lancer Evo Black GT Wing", "BMW M3 Swan Neck GT Wing", "Roadster Adjustable GT Wing" };
    private static readonly StringBuilder Report = new StringBuilder();

    public static void Repair() => Execute(true);
    public static void Run() => Execute(false);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Execute(bool repair)
    {
        try
        {
            for (int car = 0; car < Cars.Length; car++) Check(car, repair);
            AssetDatabase.SaveAssets();
            File.WriteAllText("WidebodySpoilerResult.txt", "PASS\n" + Report);
            EditorApplication.Exit(0);
        }
        catch (Exception exception)
        {
            File.WriteAllText("WidebodySpoilerResult.txt", "FAIL\n" + Report + exception);
            Debug.LogException(exception);
            EditorApplication.Exit(1);
        }
    }

    private static void Check(int car, bool repair)
    {
        string folder = "Assets/3D Models/Cars/" + Cars[car] + " Widebody/Reference Kit";
        string path = folder + "/Meshes/" + Wings[car] + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        Require(mesh, "Missing wing: " + path);
        var before = Object.Instantiate(mesh);
        try
        {
            var positions = mesh.vertices;
            var normals = mesh.normals;
            var tangents = mesh.tangents;
            float halfSpan = positions.Max(p => Mathf.Abs(p.x)) - .008f;
            // Blade tips are on the span; fins sit 8 mm either side of it.
            var fin = positions.Select(p => Mathf.Abs(Mathf.Abs(Mathf.Abs(p.x) - halfSpan) - .008f) < .00001f).ToArray();
            Require(fin.Count(value => value) == 76, Cars[car] + ": expected two five-sided fins.");
            float deckZ = positions.Where(p => Mathf.Abs(Mathf.Abs(p.x) - halfSpan) < .00001f).Max(p => p.z) - .103f;
            float top = positions.Where((p, i) => fin[i]).Max(p => p.y);
            float topZ = positions.Where((p, i) => fin[i] && Mathf.Abs(p.y - top) < .00001f).Average(p => p.z);
            bool reversed = topZ > deckZ;
            if (repair && reversed)
            {
                for (int i = 0; i < positions.Length; i++)
                {
                    if (!fin[i]) continue;
                    positions[i].z = 2 * deckZ - positions[i].z;
                    normals[i].z = -normals[i].z;
                    tangents[i].z = -tangents[i].z;
                    tangents[i].w = -tangents[i].w;
                }
                mesh.vertices = positions;
                mesh.normals = normals;
                mesh.tangents = tangents;
                for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
                {
                    var triangles = mesh.GetTriangles(submesh);
                    for (int i = 0; i < triangles.Length; i += 3)
                    {
                        Require(fin[triangles[i]] == fin[triangles[i + 1]] &&
                            fin[triangles[i]] == fin[triangles[i + 2]], "Fin shares a triangle with other geometry.");
                        if (fin[triangles[i]])
                        {
                            int swap = triangles[i + 1];
                            triangles[i + 1] = triangles[i + 2];
                            triangles[i + 2] = swap;
                        }
                    }
                    mesh.SetTriangles(triangles, submesh, false);
                }
                mesh.RecalculateBounds();
                EditorUtility.SetDirty(mesh);
                topZ = positions.Where((p, i) => fin[i] && Mathf.Abs(p.y - top) < .00001f).Average(p => p.z);
            }
            Require(topZ < deckZ - .09f, Cars[car] + ": fin still faces backwards.");
            Require(mesh.vertexCount == before.vertexCount && mesh.subMeshCount == before.subMeshCount,
                "Mesh layout changed.");
            var oldPositions = before.vertices;
            var oldNormals = before.normals;
            var oldTangents = before.tangents;
            for (int i = 0; i < positions.Length; i++)
            {
                if (fin[i]) continue;
                Require(positions[i] == oldPositions[i] && normals[i] == oldNormals[i] && tangents[i] == oldTangents[i],
                    Cars[car] + ": blade, support or mounting hardware changed.");
            }
            Require(mesh.uv.SequenceEqual(before.uv) && mesh.uv2.SequenceEqual(before.uv2) &&
                mesh.colors.SequenceEqual(before.colors), "UVs or colors changed.");
            for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
            {
                var oldIndices = before.GetTriangles(submesh);
                var indices = mesh.GetTriangles(submesh);
                Require(indices.Length == oldIndices.Length, "Triangle count changed.");
                for (int i = 0; i < indices.Length; i += 3)
                    if (!fin[indices[i]])
                        Require(indices[i] == oldIndices[i] && indices[i + 1] == oldIndices[i + 1] &&
                            indices[i + 2] == oldIndices[i + 2], "Non-fin winding changed.");
            }
            RedCoupeWidebodyAuthoring.ValidateMesh(mesh, Report);
            var part = AssetDatabase.LoadAssetAtPath<GameObject>(folder + "/Parts/" + Wings[car] + ".prefab");
            var kit = AssetDatabase.LoadAssetAtPath<GameObject>(folder + "/" + Cars[car] + " Widebody Kit.prefab");
            var inspection = AssetDatabase.LoadAssetAtPath<GameObject>(folder + "/" + Cars[car] + " Widebody - Inspection.prefab");
            Require(part && part.GetComponent<MeshFilter>().sharedMesh == mesh, "Reusable part lost its mesh.");
            foreach (var prefab in new[] { kit, inspection })
                Require(prefab && prefab.GetComponentsInChildren<MeshFilter>(true).Any(f => f.sharedMesh == mesh),
                    "Fitted prefab lost its wing mesh.");
            if (repair)
            {
                // Keep each car's original framing when refreshing inspection art.
                Type author = car == 2 ? typeof(Tofu86WidebodyAuthoring) :
                    car == 3 ? typeof(LancerEvoWidebodyAuthoring) :
                    car == 4 ? typeof(BmwM3WidebodyAuthoring) : null;
                if (author != null)
                    author.GetMethod("RenderKitViews", BindingFlags.Static | BindingFlags.NonPublic)
                        .Invoke(null, new object[] { inspection });
                else
                    RedCoupeWidebodyAuthoring.RenderViews(inspection, folder + "/Previews/" + Cars[car] + " Widebody",
                        car == 1 ? .425f : car == 5 ? .43f : .27f);
            }
            Report.AppendLine(Cars[car] + ": both fins face forward; blade/stays/mounts, UVs, colors, materials and prefab references preserved.");
        }
        finally { Object.DestroyImmediate(before); }
    }
}
