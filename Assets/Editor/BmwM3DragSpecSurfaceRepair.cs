using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using static RedCoupeWidebodyAuthoring;
using Object = UnityEngine.Object;

// Explicit, GUID-preserving repair of the hood and its two fitted body meshes.
public static class BmwM3DragSpecSurfaceRepair
{
    private const string Result = "Library/BmwM3DragSpecSurfaceRepair.result";

    [MenuItem("Tools/Chasing Horizon/BMW M3 Drag Spec/Repair Hood Vents and Windshield Edge")]
    public static void Repair()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Repair in Edit Mode; the running game is not interrupted.");
        var stock = AssetDatabase.LoadAssetAtPath<GameObject>(BmwM3WidebodyAuthoring.Source);
        var report = new StringBuilder();
        var original = BmwM3WidebodyAuthoring.VehicleMesh(stock);
        Mesh source = null, shell = null, runtime = null, hood = null;
        try
        {
            source = BmwM3WidebodyAuthoring.StripStockAero(original,report);
            var surface = new CoupeSurface(source,.5754f);
            shell = BmwM3DragSpecAuthoring.FittedShell(source);
            hood = BmwM3DragSpecAuthoring.Hood(surface,source).Mesh("Central Scoop and Eight Louver Hood");
            ValidateMesh(shell,report); ValidateMesh(hood,report);
            ValidateSurfaces(source,shell,hood);
            var matrix = stock.transform.Find("Car body/Body").worldToLocalMatrix*stock.transform.localToWorldMatrix;
            runtime = Object.Instantiate(shell);
            runtime.vertices = runtime.vertices.Select(matrix.MultiplyPoint3x4).ToArray();
            runtime.normals = runtime.normals.Select(n=>matrix.inverse.transpose.MultiplyVector(n).normalized).ToArray();
            runtime.RecalculateBounds(); runtime.RecalculateTangents();
            Update(shell,BmwM3DragSpecAuthoring.KitFolder+"/Meshes/BMW M3 Drag Spec Fitted Shell.asset");
            Update(runtime,BmwM3DragSpecAuthoring.Output+"/BMW M3 Drag Spec Garage Body.asset");
            Update(hood,BmwM3DragSpecAuthoring.KitFolder+"/Meshes/Central Scoop and Eight Louver Hood.asset");
            BmwM3DragSpecValidation.ValidateSavedKit();
            RefreshInspectionViews();
            File.WriteAllText(Result,"PASS: eight hood vents have separate 8 mm painted returns, " +
                "11 mm-deep liner starts and solid inset blades. Complete original glass retained; " +
                "hood starts ahead of the windshield/cowl and contains opaque source faces only. " +
                "Only hood, fitted inspection shell and runtime body meshes updated; GUIDs preserved.\n"+report);
            Debug.Log("BMW M3 hood flicker and windshield-edge repair passed.");
        }
        finally
        {
            Object.DestroyImmediate(original);
            if (source) Object.DestroyImmediate(source);
            if (shell) Object.DestroyImmediate(shell);
            if (runtime) Object.DestroyImmediate(runtime);
            if (hood) Object.DestroyImmediate(hood);
        }
    }

    private static void Update(Mesh replacement,string path)
    {
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!saved) throw new InvalidOperationException("Missing repair target: "+path);
        // CopySerialized does not reliably invalidate Unity 6's GPU vertex/index
        // buffers when the unwrap changes layout. Reassign every mesh stream so
        // both live renderers and inspection renders receive the repaired data.
        saved.Clear(false);
        saved.indexFormat=replacement.indexFormat;
        saved.vertices=replacement.vertices;
        saved.normals=replacement.normals;
        saved.tangents=replacement.tangents;
        saved.uv=replacement.uv;
        saved.uv2=replacement.uv2;
        saved.colors=replacement.colors;
        saved.subMeshCount=replacement.subMeshCount;
        for (int s=0;s<replacement.subMeshCount;s++)
            saved.SetTriangles(replacement.GetTriangles(s),s,false);
        saved.bounds=replacement.bounds;
        saved.UploadMeshData(false);
        EditorUtility.SetDirty(saved);
        // Never save unrelated open scenes or other dirty user assets.
        AssetDatabase.SaveAssetIfDirty(saved);
    }

    private static void ValidateGlass(Mesh source,Mesh shell)
    {
        var a = source.GetTriangles(1); var b = shell.GetTriangles(1);
        if (a.Length != b.Length) throw new InvalidOperationException("Windshield/glass faces were clipped.");
        string[] Faces(Mesh mesh,int[] triangles)
        {
            var points = mesh.vertices; var uv = mesh.uv;
            string Vertex(int i) => Vector3Int.RoundToInt(points[i]*1000000).ToString()+
                "/"+Vector2Int.RoundToInt(uv[i]*1000000);
            return Enumerable.Range(0,triangles.Length/3).Select(t=>string.Join("|",
                new[] { Vertex(triangles[t*3]),Vertex(triangles[t*3+1]),Vertex(triangles[t*3+2]) }
                    .OrderBy(v=>v,StringComparer.Ordinal))).OrderBy(v=>v,StringComparer.Ordinal).ToArray();
        }
        if (!Faces(source,a).SequenceEqual(Faces(shell,b)))
            throw new InvalidOperationException("Original glass geometry or atlas coordinates changed.");
    }

    internal static void ValidateSurfaces(Mesh source,Mesh shell,Mesh hood)
    {
        ValidateGlass(source,shell);
        ValidateVentSeparation(new CoupeSurface(source,.5754f),hood);
    }

    private static void ValidateVentSeparation(CoupeSurface source,Mesh hood)
    {
        var points = hood.vertices;
        var uv = hood.uv;
        for (int i=0;i<points.Length;i++)
        {
            if (points[i].z<.6199f)
                throw new InvalidOperationException("Hood includes a windshield/cowl fragment.");
            if (uv[i].x>=.375f && uv[i].x<.5f && uv[i].y<.125f)
                throw new InvalidOperationException("Glass atlas data was flattened into hood paint.");
        }
        foreach (int i in hood.GetTriangles(1).Distinct())
        {
            var p = points[i];
            if (Mathf.Abs(p.x)<.2249f || Mathf.Abs(p.x)>.3351f || p.z<.70f || p.z>1.0f) continue;
            // Material one also includes the legitimate 8 mm hood underside.
            // No black surface may enter the painted return's 0–8 mm interval;
            // the independently authored liner itself starts at 11 mm.
            float depth = source.Top(p.x,p.z)-p.y;
            if (depth<.0078f)
                throw new InvalidOperationException("Vent liner overlaps the hood's painted return at "+
                    p.ToString("F5")+"; depth="+depth.ToString("F6"));
        }
    }

    private static void CaptureGlancingViews()
    {
        var preview = new PreviewRenderUtility();
        try
        {
            var visual = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                BmwM3DragSpecAuthoring.KitFolder+"/BMW M3 Drag Spec - Inspection.prefab"));
            visual.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            preview.AddSingleGO(visual);
            preview.camera.nearClipPlane=.01f; preview.camera.farClipPlane=10;
            preview.camera.orthographic=true; preview.camera.orthographicSize=.43f;
            preview.camera.clearFlags=CameraClearFlags.SolidColor;
            preview.camera.backgroundColor=new Color(.12f,.15f,.19f);
            preview.ambientColor=new Color(.46f,.48f,.53f);
            preview.lights[0].intensity=1.4f;
            preview.lights[0].transform.rotation=Quaternion.Euler(40,-35,0);
            preview.lights[1].intensity=.65f;
            preview.lights[1].transform.rotation=Quaternion.Euler(25,140,0);
            var positions = new[] { new Vector3(.9f,.64f,1.7f),new Vector3(-.9f,.64f,1.7f),
                new Vector3(0,.565f,1.8f),new Vector3(.35f,.95f,1.40f) };
            string[] names = { "HoodGlancingRight","HoodGlancingLeft","HoodGlancingFront","WindshieldEdge" };
            for (int i=0;i<positions.Length;i++)
            {
                preview.camera.transform.position=positions[i];
                preview.camera.transform.LookAt(i==3 ? new Vector3(0,.56f,.55f) : new Vector3(0,.515f,.85f));
                preview.BeginStaticPreview(new Rect(0,0,1280,960)); preview.Render(true);
                var texture=preview.EndStaticPreview();
                File.WriteAllBytes(BmwM3DragSpecAuthoring.KitFolder+"/Previews/BMW M3 Drag Spec-"+names[i]+".png",
                    texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
            }
        }
        finally { preview.Cleanup(); }
        AssetDatabase.Refresh();
    }

    public static void RefreshInspectionViews()
    {
        BmwM3DragSpecAuthoring.RefreshViews();
        CaptureGlancingViews();
    }
}
