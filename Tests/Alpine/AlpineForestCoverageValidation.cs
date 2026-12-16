// Editor-only coverage diagnostic. Uses the production forest vertex/alpha/LOD
// paths, not a proxy forest mesh. It is stripped from normal player rendering.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class AlpineForestCoverageValidation
{
    public static double Check(AlpineEndlessRoad course,Camera camera)
    {
        var renderers=UnityEngine.Object.FindObjectsByType<MeshRenderer>();
        var enabled=renderers.ToDictionary(r=>r,r=>r.enabled);
        var materials=renderers.ToDictionary(r=>r,r=>r.sharedMaterials);
        var patches=course.GetComponentsInChildren<AlpineForestPatch>();
        var patchEnabled=patches.ToDictionary(p=>p,p=>p.enabled);
        var clones=new Dictionary<Material,Material>();
        var forest=(Material)typeof(AlpineEndlessRoad).GetField("runtimeForestMaterial",
            BindingFlags.Instance|BindingFlags.NonPublic).GetValue(course);
        var air=course.GetComponent<AlpineAtmosphere>();
        bool airEnabled=air.enabled;
        var cameraData=camera.GetUniversalAdditionalCameraData();
        bool post=cameraData.renderPostProcessing;
        var clear=camera.clearFlags;var background=camera.backgroundColor;
        var previousTarget=camera.targetTexture;var previousActive=RenderTexture.active;
        var target=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        target.antiAliasing=4;
        var image=new Texture2D(1920,1080,TextureFormat.RGB24,false);
        try
        {
            air.enabled=false;cameraData.renderPostProcessing=false;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
            camera.targetTexture=target;
            foreach(var renderer in renderers)
            {
                bool ground=renderer.name=="Faceted Meadow"||renderer.name=="Distant Ground Continuation"||
                    renderer.name.StartsWith("Alpine Mountain Range");
                bool crowns=renderer.sharedMaterial&&renderer.sharedMaterial.shader==forest.shader;
                if(!ground&&!crowns){renderer.enabled=false;continue;}
                if(!ground)continue;
                var replacement=renderer.sharedMaterials.Select(m=>
                {
                    if(!clones.TryGetValue(m,out var clone))
                    {
                        clone=new Material(m);clone.SetColor("_BaseColor",Color.white);clones[m]=clone;
                    }
                    return clone;
                }).ToArray();
                renderer.sharedMaterials=replacement;
            }
            foreach(var patch in patches)patch.enabled=false;
            foreach(var renderer in renderers)
                if(renderer.sharedMaterial&&renderer.sharedMaterial.shader==forest.shader)renderer.enabled=false;
            Color32[] groundPixels=Capture("DenseCoverageGround.png");
            foreach(var clone in clones.Values)clone.SetColor("_BaseColor",Color.black);
            foreach(var patch in patches)patch.enabled=patchEnabled[patch];
            foreach(var renderer in renderers)
                if(renderer.sharedMaterial&&renderer.sharedMaterial.shader==forest.shader)renderer.enabled=enabled[renderer];
            forest.EnableKeyword("ALPINE_FOREST_COVERAGE");
            Color32[] coverPixels=Capture("DenseCoverageCanopy.png");
            int groundCount=0,covered=0;
            var missing=new Vector2Int(-1,-1);
            // Interior of the distant forested slope, excluding intentional
            // road/lake clearances and the silhouette/sky boundary.
            for(int y=380;y<630;y++)
                for(int x=900;x<1700;x++)
                {
                    int index=y*target.width+x;
                    Color32 g=groundPixels[index],c=coverPixels[index];
                    if(g.r+g.g+g.b<15)continue;
                    groundCount++;
                    if(c.r>240&&c.g>240&&c.b>240)covered++;
                    else if(missing.x<0)missing=new Vector2Int(x,y);
                }
            double ratio=covered/(double)Math.Max(1,groundCount);
            File.WriteAllText("ForestDenseCoverageResult.txt","Production forest canopy coverage in fixed distant-slope ROI: "+
                covered+"/"+groundCount+" terrain pixels ("+(ratio*100).ToString("F4")+"%); "+
                "4x MSAA; fog/post disabled for measurement; original terrain LOD clipping retained. "+
                "This is one targeted view, not proof for every route/camera.");
            if(ratio<.995)
            {
                const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
                var canopyField=typeof(AlpineForestPatch).GetField("canopyMeshes",flags);
                var rootsField=typeof(AlpineForestPatch).GetField("localMatrices",flags);
                var windows=typeof(AlpineForestPatch).GetField("landscapeWindow",flags);
                var details=new StringBuilder("Canopy patch geometry and renderer state:\n");
                Ray ray=camera.ScreenPointToRay(new Vector3(missing.x+.5f,missing.y+.5f,0));
                details.AppendLine("Missing pixel "+missing+" ray "+ray);
                details.AppendLine("Terrain: "+Trace(ray,false));
                details.AppendLine("Canopy: "+Trace(ray,true));
                foreach(var patch in patches)
                {
                    Vector3 p=patch.transform.position;
                    if(p.x<128||p.x>768||p.z<128||p.z>1024)continue;
                    var meshes=(Mesh[])canopyField.GetValue(patch);
                    details.AppendLine("Patch "+p+" window "+windows.GetValue(patch)+" trees "+patch.TreeCount+
                        " canopy parts "+(meshes==null?0:meshes.Length));
                    foreach(var renderer in patch.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var props=new MaterialPropertyBlock();renderer.GetPropertyBlock(props);
                        Mesh mesh=renderer.GetComponent<MeshFilter>().sharedMesh;
                        details.AppendLine("  "+renderer.name+" enabled "+renderer.enabled+" bounds "+renderer.bounds+
                            " vertices "+mesh.vertexCount+" range "+props.GetVector("_ForestRange")+
                            " canopy "+props.GetFloat("_ForestCanopy")+" billboard "+props.GetFloat("_ForestBillboard")+
                            " first vertex "+(mesh.vertexCount>0?mesh.vertices[0].ToString():"empty"));
                    }
                }
                File.WriteAllText("ForestCanopyGeometryDiagnostic.txt",details.ToString());
                var canopies=patches.ToDictionary(p=>p,p=>(Mesh[])canopyField.GetValue(p));
                var roots=patches.ToDictionary(p=>p,p=>(Matrix4x4[])rootsField.GetValue(p));
                try
                {
                    foreach(var patch in patches)canopyField.SetValue(patch,Array.Empty<Mesh>());
                    foreach(var renderer in renderers)
                        if(renderer.sharedMaterial&&renderer.sharedMaterial.shader==forest.shader)renderer.enabled=false;
                    Capture("DenseCoverageTreesOnly.png");
                    foreach(var patch in patches)
                    {
                        canopyField.SetValue(patch,canopies[patch]);
                        rootsField.SetValue(patch,Array.Empty<Matrix4x4>());
                    }
                    foreach(var renderer in renderers)
                        if(renderer.sharedMaterial&&renderer.sharedMaterial.shader==forest.shader)renderer.enabled=enabled[renderer];
                    Capture("DenseCoverageCanopyOnly.png");
                    var plain=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                    plain.SetColor("_BaseColor",Color.white);
                    try
                    {
                        foreach(var renderer in renderers)
                            if(renderer.sharedMaterial&&renderer.sharedMaterial.shader==forest.shader)
                                renderer.sharedMaterial=plain;
                        Capture("DenseCoverageRawCanopy.png");
                    }
                    finally {UnityEngine.Object.DestroyImmediate(plain);}
                }
                finally
                {
                    foreach(var patch in patches)
                    {
                        canopyField.SetValue(patch,canopies[patch]);rootsField.SetValue(patch,roots[patch]);
                    }
                }
            }
            if(groundCount<10000||ratio<.995)
                throw new Exception("Exposed ground remains inside the distant dense forest: "+(ratio*100).ToString("F4")+"% covered.");
            return ratio;
        }
        finally
        {
            forest.DisableKeyword("ALPINE_FOREST_COVERAGE");
            foreach(var renderer in renderers)
            {
                renderer.sharedMaterials=materials[renderer];renderer.enabled=enabled[renderer];
            }
            foreach(var patch in patches)patch.enabled=patchEnabled[patch];
            foreach(var clone in clones.Values)UnityEngine.Object.DestroyImmediate(clone);
            air.enabled=airEnabled;cameraData.renderPostProcessing=post;
            camera.clearFlags=clear;camera.backgroundColor=background;
            camera.targetTexture=previousTarget;RenderTexture.active=previousActive;
            target.Release();UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(image);
        }
        Color32[] Capture(string file)
        {
            camera.Render();camera.Render();RenderTexture.active=target;
            image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();
            File.WriteAllBytes("ForestCaptures/"+file,image.EncodeToPNG());
            return image.GetPixels32();
        }
        string Trace(Ray ray,bool canopy)
        {
            float nearest=float.PositiveInfinity;
            string description="no front-facing triangle";
            Vector4 window=Shader.GetGlobalVector("_AlpineWaterBounds");
            foreach(var renderer in renderers)
            {
                bool ground=renderer.name=="Faceted Meadow"||renderer.name=="Distant Ground Continuation"||
                    renderer.name.StartsWith("Alpine Mountain Range");
                bool tree=renderer.sharedMaterial&&renderer.sharedMaterial.shader==forest.shader;
                if(!(canopy?tree:ground)||!renderer.enabled||!renderer.bounds.IntersectRay(ray))continue;
                Mesh mesh=renderer.GetComponent<MeshFilter>().sharedMesh;
                Vector3[] vertices=mesh.vertices;int[] indices=mesh.triangles;
                Matrix4x4 matrix=renderer.localToWorldMatrix;
                var properties=new MaterialPropertyBlock();renderer.GetPropertyBlock(properties);
                for(int i=0;i<indices.Length;i+=3)
                {
                    Vector3 a=matrix.MultiplyPoint3x4(vertices[indices[i]]);
                    Vector3 b=matrix.MultiplyPoint3x4(vertices[indices[i+1]]);
                    Vector3 c=matrix.MultiplyPoint3x4(vertices[indices[i+2]]);
                    Vector3 edge=b-a,other=c-a,p=Vector3.Cross(ray.direction,other);
                    float determinant=Vector3.Dot(edge,p);
                    if(determinant<.000001f)continue;
                    Vector3 delta=ray.origin-a;
                    float u=Vector3.Dot(delta,p)/determinant;
                    if(u<0||u>1)continue;
                    Vector3 q=Vector3.Cross(delta,edge);
                    float v=Vector3.Dot(ray.direction,q)/determinant;
                    if(v<0||u+v>1)continue;
                    float distance=Vector3.Dot(other,q)/determinant;
                    if(distance<=0||distance>=nearest)continue;
                    Vector3 hit=ray.GetPoint(distance);
                    bool inside=hit.x>=window.x&&hit.x<=window.z&&hit.z>=window.y&&hit.z<=window.w;
                    float owner=properties.GetFloat("_ForestWindow");
                    if(canopy&&((owner>.5f&&!inside)||(owner<-.5f&&inside)))continue;
                    if(!canopy&&((properties.GetFloat("_Backdrop")>.5f&&inside)||
                        (properties.GetFloat("_DetailedGround")>.5f&&!inside)))continue;
                    nearest=distance;description=renderer.name+" at "+renderer.transform.position+
                        " hit "+hit+" distance "+distance;
                }
            }
            return description;
        }
    }
}
