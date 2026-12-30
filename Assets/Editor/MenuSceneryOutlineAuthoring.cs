using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Editor-baked, automatically refreshed ink. No per-object runtime scripts,
// extra renderer feature or fullscreen buffers; source geometry stays intact.
public static class MenuSceneryOutlineAuthoring
{
    public const string ObjectName = "Menu scenery toon outlines";
    public const string MeshPath = "Assets/UI/MainMenu/Outlines/Scenery outline hulls.asset";
    public const string MaterialPath = "Assets/UI/MainMenu/Outlines/Scenery ink.mat";
    public const string ScenePath = "Assets/Scenes/Main menu.unity";
    public enum Kind : byte { None, Tree, House, Hill, Pole }

    [MenuItem("Tools/Chasing Horizon/Refresh Menu Scenery Toon Outlines")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath);
        Apply(scene);
        AssetDatabase.SaveAssets();
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save scenery outlines.");
    }

    public static Kind Classify(Transform part, Transform lot)
    {
        for (var t = part; t && t != lot; t = t.parent)
        {
            if (t.name == "Maple" || t.name == "Garden maple") return Kind.Tree;
            if (t.name.EndsWith(" house",StringComparison.OrdinalIgnoreCase)) return Kind.House;
            if (t.name == "Utility pole") return Kind.Pole;
            // The ridge billboards have painted contours. A hull would ink the entire card.
            if (t.name == "Valley woodland") return Kind.Hill;
        }
        return Kind.None;
    }

    public static void Apply(Scene scene)
    {
        Bake(scene,true);
        MenuSceneryOutlineAutoRefresh.Remember(scene);
    }

    // Refresh the existing batch only. Do not recreate an intentionally
    // deleted outline object or save any of the user's open-scene edits.
    public static bool RefreshExisting(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded || scene.path!=ScenePath ||
            !scene.GetRootGameObjects().Any(go=>go.name==ObjectName)) return false;
        var mesh=Bake(scene,false);
        AssetDatabase.SaveAssetIfDirty(mesh);
        return true;
    }

    private static Mesh Bake(Scene scene, bool explicitBuild)
    {
        var lotObject = scene.GetRootGameObjects().SingleOrDefault(go=>go.name=="Sakura Parking Lot");
        var lot = lotObject ? lotObject.transform : null;
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (!material) throw new InvalidOperationException("Scenery ink material is missing.");
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var styles = new List<Color32>();
        var indices = new List<int>();
        var counts = new int[5];
        foreach (var filter in lot ? lot.GetComponentsInChildren<MeshFilter>() : Array.Empty<MeshFilter>())
        {
            var renderer = filter.GetComponent<MeshRenderer>();
            Kind kind = Classify(filter.transform,lot);
            if (!renderer || !renderer.enabled || !filter.sharedMesh || kind == Kind.None) continue;
            Append(filter,kind,vertices,normals,styles,indices);
            counts[(int)kind]++;
        }
        // A category may legitimately be empty after deleting its last model.
        // Never keep the previous category's ink just because it is now absent.
        // Update the live mesh through the Mesh API. CopySerialized can leave
        // the Scene view drawing the previous GPU buffers after a deletion.
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        bool create = !mesh;
        if (create) mesh = new Mesh { name=System.IO.Path.GetFileNameWithoutExtension(MeshPath) };
        else mesh.Clear(false);
        mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetColors(styles);
        mesh.SetTriangles(indices,0,false);
        if (vertices.Count>0) mesh.RecalculateBounds();
        var bounds = mesh.bounds;
        bounds.Expand(32);
        mesh.bounds = bounds;
        if (indices.Count>0)
        {
            mesh.OptimizeIndexBuffers();
            mesh.OptimizeReorderVertexBuffer();
        }
        if (create) AssetDatabase.CreateAsset(mesh,MeshPath);
        else EditorUtility.SetDirty(mesh);
        var group = scene.GetRootGameObjects().SingleOrDefault(go=>go.name==ObjectName);
        if (!group) group = new GameObject(ObjectName,typeof(MeshFilter),typeof(MeshRenderer));
        group.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
        group.transform.localScale=Vector3.one;
        group.GetComponent<MeshFilter>().sharedMesh=mesh;
        var ink = group.GetComponent<MeshRenderer>();
        ink.enabled=mesh.vertexCount>0;
        ink.sharedMaterial=material;
        ink.shadowCastingMode=ShadowCastingMode.Off;
        ink.receiveShadows=false;
        ink.lightProbeUsage=LightProbeUsage.Off;
        ink.reflectionProbeUsage=ReflectionProbeUsage.Off;
        ink.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        if (!Application.isBatchMode)
        {
            EditorApplication.QueuePlayerLoopUpdate();
            SceneView.RepaintAll();
        }
        if (explicitBuild)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"MENU SCENERY OUTLINES BUILT: {counts[1]} trees, {counts[2]} house parts, " +
                $"{counts[3]} hill layers and {counts[4]} poles; {mesh.vertexCount} welded vertices in one ink batch.");
        }
        return mesh;
    }

    private static void Append(MeshFilter filter, Kind kind, List<Vector3> output,
        List<Vector3> outputNormals, List<Color32> outputStyles, List<int> outputIndices)
    {
        Mesh source=filter.sharedMesh;
        Vector3[] points=source.vertices, sourceNormals=source.normals;
        if (sourceNormals.Length!=points.Length) throw new InvalidOperationException("Missing outline normals: "+filter.name);
        int offset=output.Count;
        var welded=new Dictionary<Vector3Int,int>();
        var unique=new List<Vector3>();
        var smooth=new List<Vector3>();
        var remap=new int[points.Length];
        for (int i=0;i<points.Length;i++)
        {
            Vector3Int key=Vector3Int.RoundToInt(points[i]*100000);
            if (!welded.TryGetValue(key,out int index))
            {
                index=unique.Count;
                welded.Add(key,index);
                unique.Add(points[i]);
                smooth.Add(Vector3.zero);
            }
            smooth[index]+=sourceNormals[i];
            remap[i]=offset+index;
        }
        Matrix4x4 world=filter.transform.localToWorldMatrix;
        Matrix4x4 normalMatrix=world.inverse.transpose;
        byte width=kind==Kind.House ? (byte)217 : kind==Kind.Pole ? (byte)204 : (byte)255;
        var style=new Color32(kind==Kind.Hill ? (byte)255 : (byte)0,width,(byte)kind,255);
        for (int i=0;i<unique.Count;i++)
        {
            Vector3 normal=smooth[i];
            if (normal.sqrMagnitude<.000001f) normal=unique[i]-source.bounds.center;
            if (normal.sqrMagnitude<.000001f) normal=Vector3.up;
            output.Add(world.MultiplyPoint3x4(unique[i]));
            outputNormals.Add(normalMatrix.MultiplyVector(normal.normalized).normalized);
            outputStyles.Add(style);
        }
        bool mirrored=world.determinant<0;
        var triangles=source.triangles;
        for (int i=0;i<triangles.Length;i+=3)
        {
            int a=remap[triangles[i]],b=remap[triangles[i+1]],c=remap[triangles[i+2]];
            if (a==b || b==c || c==a) continue;
            outputIndices.Add(a);
            outputIndices.Add(mirrored ? c : b);
            outputIndices.Add(mirrored ? b : c);
        }
    }
}
