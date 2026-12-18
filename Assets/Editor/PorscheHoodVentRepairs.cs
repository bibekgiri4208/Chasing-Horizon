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
    private static List<(Vector3 a,Vector3 b)> HoodSkin(Model model,Mesh skin,Rect perimeter,Rect[] openings)
    {
        var p=skin.vertices;var triangles=skin.triangles;var kept=new List<int>();
        var edges=new Dictionary<string,(Vector3 a,Vector3 b,Vector3 normal,int count)>();
        string Key(Vector3 v) => Vector3Int.RoundToInt(v*100000).ToString();
        for (int i=0;i<triangles.Length;i+=3)
        {
            var a=p[triangles[i]];var b=p[triangles[i+1]];var c=p[triangles[i+2]];
            var normal=Vector3.Cross(b-a,c-a).normalized;
            if (normal.y<.25f) continue;
            kept.AddRange(new[] {triangles[i],triangles[i+1],triangles[i+2]});
            model.Triangle(a-Vector3.up*.006f,c-Vector3.up*.006f,b-Vector3.up*.006f,-normal,1);
            for (int k=0;k<3;k++)
            {
                var x=p[triangles[i+k]];var y=p[triangles[i+(k+1)%3]];
                string kx=Key(x),ky=Key(y),key=string.CompareOrdinal(kx,ky)<0 ? kx+"|"+ky : ky+"|"+kx;
                if (edges.TryGetValue(key,out var e)) edges[key]=(e.a,e.b,e.normal,e.count+1);
                else edges[key]=(x,y,normal,1);
            }
        }
        var top=Object.Instantiate(skin);
        top.subMeshCount=1;top.SetTriangles(kept,0);model.AppendMesh(top);Object.DestroyImmediate(top);
        bool OnBoundary(Rect rect,Vector3 mid) =>
            mid.x>=rect.xMin-.00002f && mid.x<=rect.xMax+.00002f &&
            mid.z>=rect.yMin-.00002f && mid.z<=rect.yMax+.00002f &&
            (Mathf.Abs(mid.x-rect.xMin)<.00002f || Mathf.Abs(mid.x-rect.xMax)<.00002f ||
             Mathf.Abs(mid.z-rect.yMin)<.00002f || Mathf.Abs(mid.z-rect.yMax)<.00002f);
        var result=new List<(Vector3 a,Vector3 b)>();
        foreach (var e in edges.Values.Where(e=>e.count==1))
        {
            var mid=(e.a+e.b)*.5f;
            // Box clipping can leave collinear T-junctions on the interior of a
            // perfectly continuous panel. Those are not holes and must not get
            // a pair of overlapping extruded walls.
            if (!OnBoundary(perimeter,mid) && !openings.Any(rect=>OnBoundary(rect,mid))) continue;
            if (Vector3.Cross(e.b-e.a,Vector3.up).sqrMagnitude<=1e-10f) continue;
            model.Quad(e.a,e.b,e.b-Vector3.up*.006f,e.a-Vector3.up*.006f,Vector3.Cross(e.b-e.a,e.normal));
            result.Add((e.a,e.b));
        }
        return result;
    }

    private static void HoodVentWell(Model model,CoupeSurface surface,
        List<(Vector3 a,Vector3 b)> borders,Rect opening,int count,float depth)
    {
        const float skinThickness=.006f,bladeThickness=.004f;
        float floor=float.MaxValue;
        for (int i=0;i<=12;i++)
            for (int j=0;j<=12;j++)
                floor=Mathf.Min(floor,surface.Top(Mathf.Lerp(opening.xMin,opening.xMax,i/12f),
                    Mathf.Lerp(opening.yMin,opening.yMax,j/12f))-depth);
        var center=new Vector3(opening.center.x,0,opening.center.y);
        // HoodSkin already owns the first 6 mm of the opening's return.
        // Continue at its lower edge, following the actual clipped/curved border
        // rather than laying a second wall over the same rim.
        foreach (var edge in borders)
        {
            var mid=(edge.a+edge.b)*.5f;
            bool inside=mid.x>=opening.xMin-.00002f && mid.x<=opening.xMax+.00002f &&
                mid.z>=opening.yMin-.00002f && mid.z<=opening.yMax+.00002f;
            bool boundary=Mathf.Abs(mid.x-opening.xMin)<.00002f || Mathf.Abs(mid.x-opening.xMax)<.00002f ||
                Mathf.Abs(mid.z-opening.yMin)<.00002f || Mathf.Abs(mid.z-opening.yMax)<.00002f;
            if (!inside || !boundary) continue;
            if (Vector3.Cross(edge.b-edge.a,Vector3.up).sqrMagnitude<=1e-10f) continue;
            var a=edge.a-Vector3.up*skinThickness;var b=edge.b-Vector3.up*skinThickness;
            var inward=center-mid;inward.y=0;
            model.Quad(a,b,new Vector3(b.x,floor,b.z),new Vector3(a.x,floor,a.z),inward,1);
        }
        model.Quad(new Vector3(opening.xMin,floor,opening.yMin),new Vector3(opening.xMax,floor,opening.yMin),
            new Vector3(opening.xMax,floor,opening.yMax),new Vector3(opening.xMin,floor,opening.yMax),Vector3.up,1);
        float step=opening.height/count;
        for (int blade=0;blade<count;blade++)
        {
            float z=opening.yMin+(blade+.5f)*step;
            float za=z-step*.34f,zb=z+step*.34f; // Genuine gaps between blades.
            const int spans=12;
            Vector3 P(float x,float station,float drop) => new Vector3(x,surface.Top(x,station)-drop,station);
            for (int i=0;i<spans;i++)
            {
                float xa=Mathf.Lerp(opening.xMin+.0035f,opening.xMax-.0035f,i/(float)spans);
                float xb=Mathf.Lerp(opening.xMin+.0035f,opening.xMax-.0035f,(i+1)/(float)spans);
                var a=P(xa,za,.024f);var b=P(xb,za,.024f);
                var c=P(xb,zb,.011f);var d=P(xa,zb,.011f);
                var down=Vector3.down*bladeThickness;
                model.Quad(a,b,c,d,Vector3.up,1);
                model.Quad(a+down,d+down,c+down,b+down,Vector3.down,1);
                model.Quad(a,a+down,b+down,b,Vector3.back,1);
                model.Quad(d,c,c+down,d+down,Vector3.forward,1);
                if (i==0) model.Quad(a,d,d+down,a+down,Vector3.left,1);
                if (i==spans-1) model.Quad(b,b+down,c+down,c,Vector3.right,1);
            }
        }
    }

    [MenuItem("Tools/Chasing Horizon/Porsche GT Widebody/Repair Hood Vent Flickering")]
    public static void RepairHoodVents()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Repair outside Play Mode.");
        var old=AssetDatabase.LoadAssetAtPath<Mesh>(KitFolder+"/Meshes/Porsche GT Vented Hood.asset");
        int before=CoplanarHoodOverlaps(old);
        var car=PrefabUtility.LoadPrefabContents(Source);
        Mesh raw=null,fit=null;
        try
        {
            car.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            raw=PeugeotWidebodyAuthoring.VehicleMesh(car);
            fit=StripStockWing(raw,new StringBuilder(),out _);
            var repaired=Hood(fit,new CoupeSurface(fit,.50f),.36f,1.055f).Mesh("Porsche GT Vented Hood");
            ValidateMesh(repaired,new StringBuilder());
            int after=CoplanarHoodOverlaps(repaired);
            if (after!=0) { Object.DestroyImmediate(repaired);throw new InvalidOperationException("Hood still has "+after+" overlapping coplanar triangle pairs."); }
            ReplaceSavedMesh(repaired);AssetDatabase.SaveAssets();
            ValidateHoodVents();
            File.WriteAllText("Library/PorscheHoodVentsRepair.result",
                File.ReadAllText("Library/PorscheHoodVents.result")+"\nBefore repair: "+before+
                " overlapping coplanar triangle pairs; after repair: "+after+".\n");
        }
        finally
        {
            if (raw) Object.DestroyImmediate(raw);
            if (fit) Object.DestroyImmediate(fit);
            PrefabUtility.UnloadPrefabContents(car);
        }
    }

    public static void ValidateHoodVents()
    {
        var hood=AssetDatabase.LoadAssetAtPath<Mesh>(KitFolder+"/Meshes/Porsche GT Vented Hood.asset");
        ValidateMesh(hood,new StringBuilder());
        int overlaps=CoplanarHoodOverlaps(hood);
        if (overlaps!=0) throw new InvalidOperationException("Coplanar hood overlap pairs: "+overlaps);
        var p=hood.vertices;var t=hood.GetTriangles(1);
        var ventRects=new[] {new Rect(-.145f,.4851f,.290f,.25715f),
            new Rect(-.265f,.435f,.080f,.080f),new Rect(.185f,.435f,.080f,.080f)};
        foreach (var rect in ventRects)
        {
            var blades=new List<Vector2[]>();
            var floors=new List<Vector2[]>();
            for (int i=0;i<t.Length;i+=3)
            {
                var a=p[t[i]];var b=p[t[i+1]];var c=p[t[i+2]];
                var center=(a+b+c)/3;
                if (!rect.Contains(new Vector2(center.x,center.z))) continue;
                var normal=Vector3.Cross(b-a,c-a).normalized;
                if (normal.y<.25f) continue;
                var face=new[] {new Vector2(a.x,a.z),new Vector2(b.x,b.z),new Vector2(c.x,c.z)};
                if (Mathf.Abs(a.y-b.y)<.000001f && Mathf.Abs(a.y-c.y)<.000001f) floors.Add(face);
                else blades.Add(face);
            }
            for (int i=0;i<blades.Count;i++)
                for (int j=i+1;j<blades.Count;j++)
                    if (IntersectionArea(blades[i],blades[j])>2e-9f)
                        throw new InvalidOperationException("Hood louver footprints overlap.");
            if (floors.Count!=2 || blades.Count==0) throw new InvalidOperationException("Missing hood well or louver surfaces.");
        }
        File.WriteAllText("Library/PorscheHoodVents.result",
            "PASS: zero overlapping coplanar hood triangles; three separate vent wells; nonoverlapping, closed-thickness louvers; single-owner rim returns. Existing hood mesh GUID retained.\n");
    }

    private static int CoplanarHoodOverlaps(Mesh mesh)
    {
        var p=mesh.vertices;var t=mesh.triangles;int count=0;
        var diagnostics=new StringBuilder();
        var normals=new Vector3[t.Length/3];var bounds=new Bounds[normals.Length];
        for (int i=0;i<normals.Length;i++)
        {
            var a=p[t[i*3]];var b=p[t[i*3+1]];var c=p[t[i*3+2]];
            normals[i]=Vector3.Cross(b-a,c-a).normalized;
            bounds[i]=new Bounds(a,Vector3.zero);bounds[i].Encapsulate(b);bounds[i].Encapsulate(c);
            bounds[i].Expand(.000004f);
        }
        for (int i=0;i<normals.Length;i++)
            for (int j=i+1;j<normals.Length;j++)
            {
                if (!bounds[i].Intersects(bounds[j]) || Mathf.Abs(Vector3.Dot(normals[i],normals[j]))<.99999f) continue;
                var normal=normals[i];var origin=p[t[i*3]];
                if (Enumerable.Range(0,3).Any(k=>Mathf.Abs(Vector3.Dot(normal,p[t[j*3+k]]-origin))>.000002f)) continue;
                int axis=Mathf.Abs(normal.x)>Mathf.Abs(normal.y) ? 0 : 1;
                if (Mathf.Abs(normal.z)>Mathf.Abs(normal[axis])) axis=2;
                Vector2 Project(Vector3 v) => axis==0 ? new Vector2(v.y,v.z) : axis==1 ? new Vector2(v.x,v.z) : new Vector2(v.x,v.y);
                var a=Enumerable.Range(0,3).Select(k=>Project(p[t[i*3+k]])).ToArray();
                var b=Enumerable.Range(0,3).Select(k=>Project(p[t[j*3+k]])).ToArray();
                if (IntersectionArea(a,b)>2e-9f)
                {
                    count++;
                    if (count<=60) diagnostics.AppendLine($"Pair {i}/{j}, normal {normal:F6}: "+
                        string.Join(" / ",Enumerable.Range(0,3).Select(k=>p[t[i*3+k]].ToString("F6")))+" -- "+
                        string.Join(" / ",Enumerable.Range(0,3).Select(k=>p[t[j*3+k]].ToString("F6"))));
                }
            }
        if (count>0) File.WriteAllText("Library/PorscheHoodCoplanar.txt",diagnostics.ToString());
        return count;
    }
}
