using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

// Checks the actual rendered/collidable mesh, not only control-point gradients.
public static class AlpineRenderedSurfaceValidation
{
    private static readonly HashSet<Mesh> Checked=new HashSet<Mesh>();
    private static readonly HashSet<(int seed,long distance)> Approaches=new HashSet<(int,long)>();
    private static int edges,apronFaces,approachSweeps;
    private static float maxEdgeTurn;
    public static void Check(AlpineEndlessRoad course,AlpineRoadPath path)
    {
        var abutments=new List<Vector3>();
        for(int i=0;i+1<path.Samples.Count;i++)
            if(path.Samples[i].bridge!=path.Samples[i+1].bridge)
            {
                var sample=path.Samples[i];
                abutments.Add(sample.position);
                var key=(course.seed,(long)(sample.distance*100));
                if(Approaches.Contains(key))continue;
                bool deck=false;
                foreach(var hit in Physics.RaycastAll(sample.position+Vector3.up*2,Vector3.down,4))
                    if(hit.collider.name=="Wooden Bridge Deck")deck=true;
                if(!deck)continue;
                Approaches.Add(key);
                foreach(float across in new[]{-3.6f,0,3.6f})
                {
                    Vector3 point=sample.position+sample.Right*across;
                    foreach(var bed in Physics.RaycastAll(point+Vector3.up*5,Vector3.down,25))
                    {
                        if(bed.collider.name!="Faceted Meadow")continue;
                        foreach(int direction in new[]{-1,1})
                        {
                            approachSweeps++;
                            foreach(var hit in Physics.SphereCastAll(bed.point+Vector3.up*.55f,.20f,
                                sample.forward*direction,1.2f))
                                if(hit.collider.name=="Graded Grass Verge"&&hit.normal.y<.65f)
                                    throw new Exception("Horizontal under-bridge sweep hit a steep apron at "+hit.point);
                        }
                        break;
                    }
                }
            }
        foreach(var filter in course.GetComponentsInChildren<MeshFilter>())
        {
            bool road=filter.name=="Alpine Asphalt"||filter.name=="Wooden Bridge Deck";
            bool apron=filter.name=="Graded Grass Verge";
            if((!road&&!apron)||!Checked.Add(filter.sharedMesh))continue;
            Mesh mesh=filter.sharedMesh;
            if(!filter.TryGetComponent<MeshCollider>(out var collider)||collider.sharedMesh!=mesh)
                throw new Exception("Rendered/collidable road surfaces differ: "+filter.name);
            var v=mesh.vertices;
            if(road)
            {
                int stride=filter.name=="Wooden Bridge Deck"?18:6;
                for(int i=0;i+stride+5<v.Length;i+=stride)
                {
                    float gap=(v[i+1]-v[i+stride]).magnitude;
                    if(gap>.01f)continue; // Distinct asphalt sections separated by a deck.
                    if(gap>.000001f)throw new Exception("Road mesh has a hairline span crack: "+gap+"m.");
                    CheckEdge(v[i+1]-v[i],v[i+stride+1]-v[i+stride]);
                    CheckEdge(v[i+2]-v[i+5],v[i+stride+2]-v[i+stride+5]);
                }
            }
            else
            {
                var indices=mesh.triangles;
                for(int i=0;i<indices.Length;i+=3)
                {
                    Vector3 a=filter.transform.TransformPoint(v[indices[i]]),
                        b=filter.transform.TransformPoint(v[indices[i+1]]),c=filter.transform.TransformPoint(v[indices[i+2]]);
                    Vector3 p=(a+b+c)/3;
                    if(!abutments.Any(q=>new Vector2(p.x-q.x,p.z-q.z).sqrMagnitude<100))continue;
                    apronFaces++;
                    Vector3 normal=Vector3.Cross(b-a,c-a).normalized;
                    if(normal.y<.65f)
                    {
                        Vector3 offset=course.AtmosphereOrigin(100000);
                        var nearest=path.Samples.OrderBy(s=>new Vector2(s.position.x-p.x,s.position.z-p.z).sqrMagnitude).Take(12);
                        File.WriteAllText("BridgeApronFailure.txt","Progress "+course.DistanceTravelled+", origin "+offset+
                            "\nTriangle "+a.ToString("F6")+" / "+b.ToString("F6")+" / "+c.ToString("F6")+
                            "\nLogical centre "+(p+offset).ToString("F6")+", normal "+normal.ToString("F6")+
                            "\nArea "+(Vector3.Cross(b-a,c-a).magnitude*.5f)+
                            "\n"+string.Join("\n",nearest.Select(s=>"d="+s.distance+" p="+s.position.ToString("F6")+
                                " shore="+s.riverShoreDistance+" bridge="+s.bridge)));
                        throw new Exception("Steep bridge-apron collision curtain remains at "+p+", normal "+normal);
                    }
                }
            }
        }
    }
    private static void CheckEdge(Vector3 a,Vector3 b)
    {
        float angle=Vector3.Angle(a,b);
        maxEdgeTurn=Mathf.Max(maxEdgeTurn,angle);
        edges++;
        if(angle>1.4f)throw new Exception("Rendered road edge is still faceted: "+angle+" degrees.");
    }
    public static void Write()
    {
        if(edges==0||apronFaces==0||approachSweeps==0)throw new Exception("Rendered-surface check has incomplete coverage: "+
            edges+" edge joins, "+apronFaces+" apron faces, "+approachSweeps+" horizontal sweeps.");
        File.WriteAllText("RenderedSurfaceResult.txt","PASS: "+edges+" actual rendered road-edge joins; maximum turn "+
            maxEdgeTurn.ToString("F3")+" degrees; "+apronFaces+
            " bridge-abutment verge collision faces checked; "+approachSweeps+" horizontal under-bridge sphere sweeps at "+
            Approaches.Count+" deck ends; no steep collision curtains; rendered/collider meshes identical.");
    }
}
