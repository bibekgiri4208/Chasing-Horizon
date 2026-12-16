using System.Collections.Generic;
using System.Diagnostics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

// One cullable batch per terrain patch, never one object/update per tree.
[ExecuteAlways, DisallowMultipleComponent]
public sealed class AlpineForestPatch : MonoBehaviour
{
    private static readonly List<AlpineForestPatch> Active = new List<AlpineForestPatch>();
    private static readonly Plane[] Planes = new Plane[6];
    private static Mesh nearMesh, distantMesh;
    private static int users;
    private static readonly ProfilerMarker RenderMarker=new ProfilerMarker("Alpine.ForestCullAndSubmit");
    private Matrix4x4[] localMatrices, worldMatrices;
    private Matrix4x4[] nearMatrices;
    private Matrix4x4 previousTransform;
    private Bounds localBounds, worldBounds;
    private Material material;
    private MaterialPropertyBlock nearProperties, distantProperties;
    private MaterialPropertyBlock canopyProperties;
    private Mesh[] canopyMeshes;
    private bool initialized;
    private int landscapeWindow;
    public int TreeCount => localMatrices == null ? 0 : localMatrices.Length;
    public static int LivePatches => Active.Count;
    public static int LastCameraDraws { get; private set; }
    public static int LastCameraTrees { get; private set; }
    public static double LastCameraCpuMilliseconds { get; private set; }

    public void Initialize(List<Matrix4x4> trees, Bounds bounds, Material forestMaterial, int window,Mesh[] canopy=null)
    {
        localMatrices=trees.ToArray();
        worldMatrices=new Matrix4x4[localMatrices.Length];
        localBounds=bounds;
        material=forestMaterial;
        landscapeWindow=window;
        nearProperties=Properties(new Vector4(0,240,0,12),window,0);
        distantProperties=Properties(new Vector4(228,1100,12,50),window,0);
        canopyProperties=Properties(new Vector4(1050,3600,50,150),window,1);
        canopyMeshes=canopy;
        previousTransform=Matrix4x4.zero;
        initialized=true;
        if(users++==0)CreateMeshes();
    }

    public static MaterialPropertyBlock Properties(Vector4 range,int window,float canopy)
    {
        var properties=new MaterialPropertyBlock();
        properties.SetVector("_ForestRange",range);
        properties.SetFloat("_ForestWindow",window);
        properties.SetFloat("_ForestCanopy",canopy);
        return properties;
    }

    private void OnEnable()
    {
        if(Active.Count==0)RenderPipelineManager.beginCameraRendering+=Render;
        Active.Add(this);
    }

    private void OnDisable()
    {
        Active.Remove(this);
        if(Active.Count==0)RenderPipelineManager.beginCameraRendering-=Render;
    }

    private void OnDestroy()
    {
        if(initialized&&--users==0)
        {
            Dispose(nearMesh);Dispose(distantMesh);
            nearMesh=distantMesh=null;
        }
    }

    private static void Render(ScriptableRenderContext context,Camera camera)
    {
        long start=Stopwatch.GetTimestamp();
        using(RenderMarker.Auto())RenderVisible(camera);
        LastCameraCpuMilliseconds=(Stopwatch.GetTimestamp()-start)*1000.0/Stopwatch.Frequency;
    }

    private static void RenderVisible(Camera camera)
    {
        if(!camera||camera.cameraType==CameraType.Preview||camera.cameraType==CameraType.Reflection)return;
        if(!SystemInfo.supportsInstancing)return;
        GeometryUtility.CalculateFrustumPlanes(camera,Planes);
        LastCameraDraws=LastCameraTrees=0;
        Material previousMaterial=null;
        var air=AlpineAtmosphere.ForCamera(camera);
        foreach(var patch in Active)
        {
            if(!patch||!patch.initialized||!patch.material||
                (camera.cullingMask&(1<<patch.gameObject.layer))==0||
                (camera.cameraType!=CameraType.SceneView&&patch.gameObject.scene!=camera.gameObject.scene))continue;
            if(previousMaterial!=patch.material)
            {
                Color haze=air?air.hazeColor:Color.gray;
                if(QualitySettings.activeColorSpace==ColorSpace.Linear)haze=haze.linear;
                patch.material.SetVector("_ForestHazeColor",haze);
                patch.material.SetFloat("_ForestHazeDensity",air?air.hazeDensity:0);
                previousMaterial=patch.material;
            }
            Matrix4x4 matrix=patch.transform.localToWorldMatrix;
            if(matrix!=patch.previousTransform)
            {
                for(int i=0;i<patch.TreeCount;i++)patch.worldMatrices[i]=matrix*patch.localMatrices[i];
                patch.worldBounds=new Bounds(matrix.MultiplyPoint3x4(patch.localBounds.center),
                    Vector3.Scale(patch.localBounds.size,patch.transform.lossyScale));
                patch.previousTransform=matrix;
            }
            if(!GeometryUtility.TestPlanesAABB(Planes,patch.worldBounds))continue;
            float distance=Vector3.Distance(camera.transform.position,patch.worldBounds.center);
            float radius=patch.worldBounds.extents.magnitude;
            if(patch.TreeCount>0)
            {
                if(distance-radius<240)patch.Draw(camera,nearMesh,patch.nearProperties,true);
                if(distance+radius>228&&distance-radius<1100)patch.Draw(camera,distantMesh,patch.distantProperties);
            }
            if(patch.canopyMeshes!=null&&distance+radius>1050&&distance-radius<3600)
            {
                var settings=patch.Settings(camera,patch.canopyProperties);
                foreach(var part in patch.canopyMeshes)
                    if(part){Graphics.RenderMesh(settings,part,0,matrix);LastCameraDraws++;}
            }
        }
    }

    private void Draw(Camera camera,Mesh mesh,MaterialPropertyBlock properties,bool shadows=false)
    {
        var settings=Settings(camera,properties);
        settings.shadowCastingMode=shadows&&landscapeWindow>0?ShadowCastingMode.On:ShadowCastingMode.Off;
        Matrix4x4[] instances=worldMatrices;
        int total=TreeCount;
        if(shadows)
        {
            // Do not even submit detailed geometry for far roots in a batch
            // whose aggregate bounds happen to reach the near range.
            total=0;
            Vector4 window=Shader.GetGlobalVector("_AlpineWaterBounds");
            foreach(var instance in worldMatrices)
            {
                Vector3 root=instance.GetColumn(3);
                if((root-camera.transform.position).sqrMagnitude>=240*240)continue;
                bool inside=root.x>=window.x&&root.x<=window.z&&root.z>=window.y&&root.z<=window.w;
                if((landscapeWindow>0&&!inside)||(landscapeWindow<0&&inside))continue;
                if(nearMatrices==null)nearMatrices=new Matrix4x4[TreeCount];
                nearMatrices[total++]=instance;
            }
            instances=nearMatrices;
        }
        for(int first=0;first<total;first+=500)
        {
            int count=Mathf.Min(500,total-first);
            Graphics.RenderMeshInstanced(settings,mesh,0,instances,count,first);
            LastCameraDraws++;LastCameraTrees+=count;
        }
    }

    private RenderParams Settings(Camera camera,MaterialPropertyBlock properties)
    {
        return new RenderParams(material) {
            camera=camera,worldBounds=worldBounds,matProps=properties,
            shadowCastingMode=ShadowCastingMode.Off,receiveShadows=true,
            lightProbeUsage=LightProbeUsage.Off,layer=gameObject.layer
        };
    }

    private static void CreateMeshes()
    {
        nearMesh=DetailedPineMesh();
        distantMesh=TreeMesh("Unified five-tier pine, simplified",5,6);
    }

    private static Mesh DetailedPineMesh()
    {
        var tree=new AlpineMesh();var ink=new AlpineMesh();
        tree.Pine(Vector3.zero,8,1.8f,0,new Color(.48f,.55f,.30f),ink);
        var body=tree.Bake("Shared five-tier pine",null,null);
        var lines=ink.Bake("Shared pine branch ink",null,null);
        var mesh=new Mesh {name="Unified five-tier pine, near",hideFlags=HideFlags.HideAndDontSave};
        mesh.CombineMeshes(new[] {
            new CombineInstance {mesh=body.GetComponent<MeshFilter>().sharedMesh},
            new CombineInstance {mesh=lines.GetComponent<MeshFilter>().sharedMesh}
        },true,false);
        var vertices=mesh.vertices;
        for(int i=0;i<vertices.Length;i++)vertices[i]/=8;
        mesh.vertices=vertices;mesh.RecalculateBounds();
        AlpineMesh.Release(body);AlpineMesh.Release(lines);
        return mesh;
    }

    private static Mesh TreeMesh(string name,int tiers,int sides)
    {
        var builder=new AlpineMesh();
        for(int side=0;side<3;side++)
        {
            float a=side*Mathf.PI*2/3,b=(side+1)*Mathf.PI*2/3;
            Vector3 p=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*.017f;
            Vector3 q=new Vector3(Mathf.Cos(b),0,Mathf.Sin(b))*.017f;
            builder.Quad(p,p+Vector3.up*.54f,q+Vector3.up*.54f,q,new Color(.34f,.26f,.21f));
        }
        float[] bottoms={.25f,.41f,.57f,.72f,.85f},tops={.59f,.73f,.86f,.96f,1.04f};
        for(int tier=0;tier<tiers;tier++)
        {
            float bottom=bottoms[tier],top=tops[tier];
            float radius=.225f*(1-tier*.19f);
            Vector3 lean=Vector3.right*.022f*top;
            for(int side=0;side<sides;side++)
            {
                float a=side*Mathf.PI*2/sides,b=(side+1)*Mathf.PI*2/sides;
                Vector3 p=lean*.5f+new Vector3(Mathf.Cos(a)*radius,bottom+(side%2)*.024f,Mathf.Sin(a)*radius);
                Vector3 q=lean*.5f+new Vector3(Mathf.Cos(b)*radius,bottom+((side+1)%2)*.024f,Mathf.Sin(b)*radius);
                Color pigment=new Color(.48f,.55f,.30f);
                builder.Triangle(p,lean+Vector3.up*top,q,pigment);
                builder.Triangle(q,lean*.5f+Vector3.up*bottom,p,pigment*.82f);
            }
        }
        var root=builder.Bake(name,null,null);
        var mesh=root.GetComponent<MeshFilter>().sharedMesh;
        mesh.hideFlags=HideFlags.HideAndDontSave;
        root.GetComponent<MeshFilter>().sharedMesh=null;
        Dispose(root);
        return mesh;
    }

    private static void Dispose(Object value)
    {
        if(Application.isPlaying)Object.Destroy(value);
        else Object.DestroyImmediate(value);
    }
}
