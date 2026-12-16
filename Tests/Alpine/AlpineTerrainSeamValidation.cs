using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Check actual fine/far boundary vertices, not an analytic height field alone.
public static class AlpineTerrainSeamValidation
{
    private static readonly Dictionary<Vector2Int,float> Distant=new Dictionary<Vector2Int,float>();
    private static readonly HashSet<Mesh> Indexed=new HashSet<Mesh>();
    private static int joins;
    private static float maximum;

    public static void Check(AlpineEndlessRoad course)
    {
        var offset=course.AtmosphereOrigin(100000);
        var filters=course.GetComponentsInChildren<MeshFilter>();
        foreach(var filter in filters)
        {
            if(filter.name!="Distant Ground Continuation"||!Indexed.Add(filter.sharedMesh))continue;
            foreach(Vector3 vertex in filter.sharedMesh.vertices)
            {
                Vector3 world=filter.transform.TransformPoint(vertex)+offset;
                Distant[Key(world)]=world.y;
            }
        }
        Vector4 bounds=Shader.GetGlobalVector("_AlpineWaterBounds");
        foreach(var filter in filters)
        {
            if(filter.name!="Faceted Meadow")continue;
            foreach(Vector3 vertex in filter.sharedMesh.vertices)
            {
                Vector3 world=filter.transform.TransformPoint(vertex);
                if(world.x<bounds.x-.001f||world.x>bounds.z+.001f||
                    world.z<bounds.y-.001f||world.z>bounds.w+.001f)continue;
                if(Mathf.Min(Mathf.Min(Mathf.Abs(world.x-bounds.x),Mathf.Abs(world.x-bounds.z)),
                    Mathf.Min(Mathf.Abs(world.z-bounds.y),Mathf.Abs(world.z-bounds.w)))>.001f)continue;
                Vector3 logical=world+offset;
                // Ribbon-clipped vertices need not lie on a terrain grid corner.
                if(Mathf.Abs(logical.x/4-Mathf.Round(logical.x/4))>.0001f||
                    Mathf.Abs(logical.z/4-Mathf.Round(logical.z/4))>.0001f)continue;
                if(!Distant.TryGetValue(Key(logical),out float height))
                    throw new Exception("Distant terrain has no stitched vertex at "+logical);
                float error=Mathf.Abs(height-logical.y);
                maximum=Mathf.Max(maximum,error);
                joins++;
                if(error>.002f)throw new Exception("Fine/far terrain height gap "+error+"m at "+logical);
            }
        }
    }
    private static Vector2Int Key(Vector3 p)=>new Vector2Int(Mathf.RoundToInt(p.x*100),Mathf.RoundToInt(p.z*100));
    public static void Write()
    {
        if(joins==0)throw new Exception("No terrain LOD boundary joins checked.");
        File.WriteAllText("TerrainSeamResult.txt","PASS: "+joins+
            " actual fine/far boundary vertex comparisons; maximum height gap "+maximum.ToString("F5")+"m.");
    }
}
