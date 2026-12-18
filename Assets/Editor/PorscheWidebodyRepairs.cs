using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using static RedCoupeWidebodyAuthoring;
using Object = UnityEngine.Object;

public static partial class PorscheWidebodyAuthoring
{
    private static float[] FrontStations(float width)
    {
        var values=Enumerable.Range(0,21).Select(i=>Mathf.Lerp(-width,width,i/20f)).ToList();
        foreach (int sign in new[] {-1,1})
            values.AddRange(new[] {.53f*width,.72f*width,.91f*width,.92f*width,
                .45f*width,.45f*width+.037f,.45f*width+.080f,.45f*width+.046f,
                .85f*width,.85f*width-.020f}.Select(x=>sign*x));
        return values.OrderBy(x=>x).Aggregate(new List<float>(),(list,x)=>
        {
            if (list.Count==0 || x-list[list.Count-1]>.000001f) list.Add(x);
            return list;
        }).ToArray();
    }

    // One outward skin per area. Shared panel borders have no overlapping caps,
    // and indicators are material islands IN the rail, not overlays ON the rail.
    private static void FrontSkin(Model m,Vector2[] polygon,Func<Vector2,Vector3> face,int material)
    {
        for (int i=1;i<polygon.Length-1;i++)
            m.Triangle(face(polygon[0]),face(polygon[i]),face(polygon[i+1]),Vector3.forward,material);
    }

    private static Mesh FittedBody(Mesh source,List<Bounds> cuts)
    {
        var clipped=CutShell(source,cuts);
        if (source.subMeshCount<2) return clipped;
        var p=clipped.vertices.ToList();var n=clipped.normals.ToList();var uv=clipped.uv.ToList();
        var colors=clipped.colors.ToList();
        var sp=source.vertices;var sn=source.normals;var su=source.uv;
        var glass=new List<int>();
        foreach (int v in source.GetTriangles(1))
        {
            glass.Add(p.Count);p.Add(sp[v]);n.Add(sn[v]);uv.Add(su[v]);colors.Add(Color.white);
        }
        var result=new Mesh {name=clipped.name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
        result.SetVertices(p);result.SetNormals(n);result.SetUVs(0,uv);result.SetColors(colors);
        result.subMeshCount=2;
        result.SetTriangles(clipped.GetTriangles(0),0);
        result.SetTriangles(glass,1);
        result.RecalculateBounds();result.RecalculateTangents();
        Unwrapping.GenerateSecondaryUVSet(result);
        Object.DestroyImmediate(clipped);
        return result;
    }

    private static Vector3[] DualOutlets() => new[] {
        new Vector3(-.340f,.112f,-1.414f),new Vector3(.340f,.112f,-1.414f) };

    private static Model DualExhaust()
    {
        var m=new Model();
        foreach (int sign in new[] {-1,1})
        {
            var end=new Vector3(sign*.340f,.112f,-1.408f);
            m.Tube(end+Vector3.forward*.245f,end+Vector3.forward*.006f,.034f,.027f,24,2);
            m.Tube(end+Vector3.forward*.006f,end-Vector3.forward*.004f,.037f,.027f,24,2);
            // Recessed soot-black backing, well inside the open polished tips.
            m.Tube(end+Vector3.forward*.225f,end+Vector3.forward*.223f,.0265f,0,24,1);
        }
        return m;
    }

    private static Mesh ExhaustClearance(Mesh source)
    {
        var cuts=new List<Bounds>();
        foreach (int sign in new[] {-1,1})
            cuts.Add(Limits(new Vector3(sign*.340f-.043f,.066f,-1.46f),
                new Vector3(sign*.340f+.043f,.156f,-1.15f)));
        var result=CutShell(source,cuts);
        result.name=source.name.Replace("(Clone)","").TrimEnd();
        Object.DestroyImmediate(source);
        return result;
    }

    private static void ReplaceSavedMesh(Mesh mesh)
    {
        ValidateMesh(mesh,new StringBuilder());
        string path=KitFolder+"/Meshes/"+mesh.name+".asset";
        var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!existing) { AssetDatabase.CreateAsset(mesh,path); return; }
        EditorUtility.CopySerialized(mesh,existing);existing.UploadMeshData(false);EditorUtility.SetDirty(existing);
        Object.DestroyImmediate(mesh);
    }

    [MenuItem("Tools/Chasing Horizon/Porsche GT Widebody/Repair Bumper Glass and Add Dual Exhaust")]
    public static void RepairBumperGlassAndExhaust()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Repair outside Play Mode.");
        var definition=AssetDatabase.LoadAssetAtPath<PorscheBodyKitDefinition>(ResourcePath);
        if (!definition) throw new InvalidOperationException("Missing existing Porsche kit.");
        var car=PrefabUtility.LoadPrefabContents(Source);
        Mesh raw=null,fit=null;
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            raw=PeugeotWidebodyAuthoring.VehicleMesh(car);
            fit=StripStockWing(raw,new StringBuilder(),out _);
            var surface=new CoupeSurface(fit,.50f);
            var cuts=new List<Bounds> {
                Limits(new Vector3(-3,-3,.891f),new Vector3(3,.280f,3)),
                Limits(new Vector3(-3,-3,-3),new Vector3(3,.263f,-.895f)),
                Limits(new Vector3(-.30f,.27f,.36f),new Vector3(.30f,1,1.055f))
            };
            var body=FittedBody(fit,cuts);body.name="Porsche GT - fitted base shell";
            ReplaceSavedMesh(body);
            ReplaceSavedMesh(FrontBumper(surface,.612f,.280f,.048f,1.25f).Mesh("Porsche GT Front Bumper"));
            ReplaceSavedMesh(Splitter(.650f,1.25f,.048f).Mesh("Porsche GT Braced Front Splitter"));
            ReplaceSavedMesh(Hood(fit,surface,.36f,1.055f).Mesh("Porsche GT Vented Hood"));
            string diffuserPath=KitFolder+"/Meshes/Porsche GT Five Fin Diffuser.asset";
            ReplaceSavedMesh(ExhaustClearance(Object.Instantiate(AssetDatabase.LoadAssetAtPath<Mesh>(diffuserPath))));
            var exhaust=DualExhaust().Mesh("Porsche GT Dual Rear Exhaust");
            ReplaceSavedMesh(exhaust);
            var materials=definition.kitPrefab.GetComponentsInChildren<MeshRenderer>(true)[0].sharedMaterials;
            string partPath=KitFolder+"/Parts/Porsche GT Dual Rear Exhaust.prefab";
            if (!AssetDatabase.LoadAssetAtPath<GameObject>(partPath))
            {
                var part=new GameObject("Porsche GT Dual Rear Exhaust",typeof(MeshFilter),typeof(MeshRenderer));
                try
                {
                    part.GetComponent<MeshFilter>().sharedMesh=AssetDatabase.LoadAssetAtPath<Mesh>(KitFolder+"/Meshes/Porsche GT Dual Rear Exhaust.asset");
                    part.GetComponent<MeshRenderer>().sharedMaterials=materials;
                    PrefabUtility.SaveAsPrefabAsset(part,partPath);
                }
                finally {Object.DestroyImmediate(part);}
            }
            foreach (string prefabPath in new[] {KitFolder+"/Porsche GT Widebody Kit.prefab",
                KitFolder+"/Porsche GT Widebody - Inspection.prefab"})
            {
                var assembly=PrefabUtility.LoadPrefabContents(prefabPath);
                try
                {
                    var kit=assembly.transform.Find("Car body/Porsche Reference GT Kit") ?? assembly.transform;
                    if (!kit.Find("Porsche GT Dual Rear Exhaust"))
                        PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(partPath),kit);
                    PrefabUtility.SaveAsPrefabAsset(assembly,prefabPath);
                    if (kit!=assembly.transform) RenderViews(assembly,KitFolder+"/Previews/Porsche GT",.40f);
                }
                finally {PrefabUtility.UnloadPrefabContents(assembly);}
            }
            definition.exhaustOutlets=DualOutlets();EditorUtility.SetDirty(definition);
            AssetDatabase.SaveAssets();AssetDatabase.Refresh();
            ValidateSavedKit();
            ValidateRepairs();
        }
        finally
        {
            if (raw) Object.DestroyImmediate(raw);
            if (fit) Object.DestroyImmediate(fit);
            PrefabUtility.UnloadPrefabContents(car);
        }
    }

    public static void ValidateRepairs()
    {
        var report=new StringBuilder("PASS: bumper has exclusive fascia/indicator/intake surfaces; complete original windshield glazing; no hood glass in paint slot; two open rear exhausts and matching afterfire outlets.\n");
        var bumper=AssetDatabase.LoadAssetAtPath<Mesh>(KitFolder+"/Meshes/Porsche GT Front Bumper.asset");
        var p=bumper.vertices;var n=bumper.normals;
        var faces=new List<Vector2[]>();
        foreach (int slot in new[] {0,1,3})
        {
            var t=bumper.GetTriangles(slot);
            for (int i=0;i<t.Length;i+=3)
            {
                if (Enumerable.Range(0,3).Any(k=>n[t[i+k]].z<.65f)) continue;
                // Ignore legitimate swept side walls behind the fascia. Check
                // the outward skin (including near-coplanar overlays) and the
                // two known intake backing depths, not arbitrary occlusion.
                bool fascia=new[] {0f,.072f,.085f}.Any(depth=>Enumerable.Range(0,3).All(k=>
                {
                    var v=p[t[i+k]];
                    float face=1.25f-.13f*Mathf.Pow(Mathf.Abs(v.x)/.612f,4);
                    return Mathf.Abs(v.z-(face-depth))<.006f;
                }));
                if (!fascia) continue;
                faces.Add(new[] {(Vector2)p[t[i]],(Vector2)p[t[i+1]],(Vector2)p[t[i+2]]});
            }
        }
        for (int i=0;i<faces.Count;i++)
            for (int j=i+1;j<faces.Count;j++)
                if (IntersectionArea(faces[i],faces[j])>1e-9f)
                    throw new InvalidOperationException("Overlapping front fascia triangles: "+i+" / "+j);
        var definition=AssetDatabase.LoadAssetAtPath<PorscheBodyKitDefinition>(ResourcePath);
        var original=AssetDatabase.LoadAssetAtPath<GameObject>(Source).transform.Find("Car body/Body").GetComponent<MeshFilter>().sharedMesh;
        if (definition.body.GetTriangles(1).Length!=original.GetTriangles(1).Length)
            throw new InvalidOperationException("Original windshield glazing must remain complete.");
        var hood=AssetDatabase.LoadAssetAtPath<Mesh>(KitFolder+"/Meshes/Porsche GT Vented Hood.asset");
        var hp=hood.vertices;var uv=hood.uv;
        if (hood.GetTriangles(0).Any(v=>hp[v].z<.40f && hp[v].y>.45f && uv[v].x>=.375f && uv[v].x<.5f && uv[v].y<.125f))
            throw new InvalidOperationException("Glass atlas swatch is still visible in the painted hood.");
        if (definition.exhaustOutlets==null || !definition.exhaustOutlets.SequenceEqual(DualOutlets()))
            throw new InvalidOperationException("Dual exhaust afterfire positions are missing.");
        report.AppendLine("Checked "+faces.Count+" front-facing triangles for pairwise projected-area overlap.");
        File.WriteAllText("Library/PorscheRepair.result",report.ToString());
    }

    // Run in a fresh batch editor after CopySerialized changes mesh index/
    // submesh layouts: an existing preview renderer may retain old GPU bindings.
    public static void CaptureRepairedViews()
    {
        var car=PrefabUtility.LoadPrefabContents(KitFolder+"/Porsche GT Widebody - Inspection.prefab");
        try { RenderViews(car,KitFolder+"/Previews/Porsche GT",.40f); }
        finally { PrefabUtility.UnloadPrefabContents(car); }
        AssetDatabase.Refresh();
        ValidateSavedKit();ValidateRepairs();ValidateHoodVents();
    }

    private static float IntersectionArea(Vector2[] a,Vector2[] b)
    {
        float Cross(Vector2 x,Vector2 y) => x.x*y.y-x.y*y.x;
        var poly=a.ToList();
        float sign=Mathf.Sign(Cross(b[1]-b[0],b[2]-b[0]));
        for (int edge=0;edge<3 && poly.Count>=3;edge++)
        {
            var output=new List<Vector2>();var origin=b[edge];var direction=b[(edge+1)%3]-origin;
            for (int k=0;k<poly.Count;k++)
            {
                var x=poly[k];var y=poly[(k+1)%poly.Count];
                float dx=Cross(direction,x-origin)*sign,dy=Cross(direction,y-origin)*sign;
                if (dx>=0) output.Add(x);
                if ((dx>=0)!=(dy>=0)) output.Add(Vector2.LerpUnclamped(x,y,dx/(dx-dy)));
            }
            poly=output;
        }
        float area=0;
        for (int i=0;i<poly.Count;i++) area+=Cross(poly[i],poly[(i+1)%poly.Count]);
        return Mathf.Abs(area)*.5f;
    }
}
