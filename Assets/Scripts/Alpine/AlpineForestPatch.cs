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
    private static Mesh distantMesh;
    private static int users;
    private static readonly ProfilerMarker RenderMarker=new ProfilerMarker("Alpine.ForestCullAndSubmit");
    [SerializeField, HideInInspector] private Matrix4x4[] localMatrices;
    private Matrix4x4[] worldMatrices;
    private Matrix4x4[] visibleMatrices;
    private float[] lodThresholds;
    private readonly Dictionary<EntityId,sbyte[]> cameraVisibility=new Dictionary<EntityId,sbyte[]>();
    private Matrix4x4 previousTransform;
    private Matrix4x4 previousInstanceTransform;
    [SerializeField, HideInInspector] private Bounds localBounds;
    private Bounds worldBounds;
    private Material material;
    private MaterialPropertyBlock distantProperties;
    private MaterialPropertyBlock canopyProperties;
    private Mesh[] canopyMeshes;
    private MeshRenderer[] canopyRenderers;
    private bool initialized;
    private int landscapeWindow;
    private float maximumDrawDistance = 1100;
    public int TreeCount => localMatrices == null ? 0 : localMatrices.Length;
    public static int LivePatches => Active.Count;
    public static int LastCameraDraws { get; private set; }
    public static int LastCameraTrees { get; private set; }
    public static double LastCameraCpuMilliseconds { get; private set; }

    public void Initialize(List<Matrix4x4> trees, Bounds bounds, Material forestMaterial, int window,Mesh[] canopy=null,
        float maxDistance=1100)
    {
        localMatrices=trees.ToArray();
        localBounds=bounds;
        InitializeBatch(forestMaterial, window, canopy, maxDistance);
    }

    internal void RestoreTouge(Material forestMaterial) => InitializeBatch(forestMaterial, 0, null, 1200);

    private void InitializeBatch(Material forestMaterial, int window, Mesh[] canopy, float maxDistance)
    {
        worldMatrices=new Matrix4x4[localMatrices.Length];
        lodThresholds=new float[localMatrices.Length];
        material=forestMaterial;
        landscapeWindow=window;
        maximumDrawDistance=maxDistance;
        distantProperties=Properties(new Vector4(0,maxDistance+8,0,0),window,0);
        distantProperties.SetFloat("_ForestBillboard",1);
        canopyProperties=Properties(new Vector4(90,3600,0,150),window,1);
        canopyMeshes=canopy;
        canopyRenderers=GetComponentsInChildren<MeshRenderer>(true);
        foreach(var renderer in canopyRenderers)
        {
            renderer.SetPropertyBlock(canopyProperties);
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.enabled=enabled;
        }
        previousTransform=Matrix4x4.zero;
        initialized=true;
        if(users++==0)distantMesh=CreateTreeCard();
    }

    public static MaterialPropertyBlock Properties(Vector4 range,int window,float canopy)
    {
        var properties=new MaterialPropertyBlock();
        properties.SetVector("_ForestRange",range);
        properties.SetFloat("_ForestWindow",window);
        properties.SetFloat("_ForestCanopy",canopy);
        properties.SetFloat("_ForestBillboard",0);
        return properties;
    }

    private void OnEnable()
    {
        if(canopyRenderers!=null)
            foreach(var renderer in canopyRenderers)if(renderer)renderer.enabled=true;
        if(Active.Count==0)RenderPipelineManager.beginCameraRendering+=Render;
        Active.Add(this);
    }

    private void OnDisable()
    {
        if(canopyRenderers!=null)
            foreach(var renderer in canopyRenderers)if(renderer)renderer.enabled=false;
        Active.Remove(this);
        if(Active.Count==0)RenderPipelineManager.beginCameraRendering-=Render;
    }

    private void OnDestroy()
    {
        if(initialized&&--users==0)
        {
            Dispose(distantMesh);
            distantMesh=null;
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
                patch.worldBounds=new Bounds(matrix.MultiplyPoint3x4(patch.localBounds.center),
                    Vector3.Scale(patch.localBounds.size,patch.transform.lossyScale));
                patch.previousTransform=matrix;
            }
            int planeMask=FrustumMask(patch.worldBounds);
            if(planeMask<0)continue;
            float distance=Vector3.Distance(camera.transform.position,patch.worldBounds.center);
            float radius=patch.worldBounds.extents.magnitude;
            if(patch.TreeCount>0&&distance-radius<patch.maximumDrawDistance)
            {
                var atlas=patch.material.GetTexture("_TreeAtlas");
                if(atlas&&atlas.width>=1024)
                {
                    patch.UpdateInstances(matrix);
                    patch.Draw(camera,distantMesh,patch.distantProperties,planeMask);
                }
            }
            // Canopy uses the existing, tightly bounded MeshRenderers. Let
            // Unity cull/queue them natively, rather than resubmitting static
            // geometry from the camera-render callback.
        }
    }

    private void UpdateInstances(Matrix4x4 matrix)
    {
        if(matrix==previousInstanceTransform)return;
        // Rebase only the roots this camera can actually draw. Rebuilding every
        // retained/off-screen band's matrices caused avoidable large CPU bursts.
        for(int i=0;i<TreeCount;i++)
        {
            Matrix4x4 tree=matrix*localMatrices[i];
            worldMatrices[i]=tree;
            float seed=Mathf.Abs(tree.m00*.1031f+tree.m11*.11369f+tree.m20*.13787f+tree.m13*.0871f);
            seed-=Mathf.Floor(seed);
            lodThresholds[i]=maximumDrawDistance-50*seed;
        }
        previousInstanceTransform=matrix;
    }

    private static int FrustumMask(Bounds bounds)
    {
        int mask=0;
        for(int i=0;i<6;i++)
        {
            Vector3 n=Planes[i].normal,e=bounds.extents;
            float radius=Mathf.Abs(n.x)*e.x+Mathf.Abs(n.y)*e.y+Mathf.Abs(n.z)*e.z;
            float distance=Planes[i].GetDistanceToPoint(bounds.center);
            if(distance+radius<0)return -1;
            if(distance-radius<0)mask|=1<<i;
        }
        return mask;
    }

    private static bool TreeVisible(Vector3 root,float height,int planeMask)
    {
        Vector3 center=root+Vector3.up*(height*.52f);
        float radius=height*.76f;
        for(int i=0;i<6;i++)
            if((planeMask&(1<<i))!=0&&Planes[i].GetDistanceToPoint(center)<-radius)return false;
        return true;
    }

    private void Draw(Camera camera,Mesh mesh,MaterialPropertyBlock properties,int planeMask)
    {
        var settings=Settings(camera,properties);
        Matrix4x4[] instances=worldMatrices;
        int total=0;
        EntityId cameraId=camera.GetEntityId();
        if(!cameraVisibility.TryGetValue(cameraId,out var visible))
        {
            if(cameraVisibility.Count>=4)cameraVisibility.Clear();
            visible=new sbyte[TreeCount];cameraVisibility[cameraId]=visible;
        }
        if(visibleMatrices==null)visibleMatrices=new Matrix4x4[TreeCount];
        Vector3 focus=camera.transform.position;
        Vector4 window=Shader.GetGlobalVector("_AlpineWaterBounds");
        for(int i=0;i<TreeCount;i++)
        {
            Matrix4x4 matrix=worldMatrices[i];
            Vector3 root=matrix.GetColumn(3);
            bool inside=root.x>=window.x&&root.x<=window.z&&root.z>=window.y&&root.z<=window.w;
            if((landscapeWindow>0&&!inside)||(landscapeWindow<0&&inside))continue;
            float threshold=lodThresholds[i],distanceSquared=(root-focus).sqrMagnitude;
            if(visible[i]==0)visible[i]=(sbyte)(distanceSquared<threshold*threshold?1:-1);
            else if(visible[i]>0&&distanceSquared>(threshold+4)*(threshold+4))visible[i]=-1;
            else if(visible[i]<0&&distanceSquared<(threshold-4)*(threshold-4))visible[i]=1;
            if(visible[i]>0&&(planeMask==0||TreeVisible(root,matrix.m11,planeMask)))visibleMatrices[total++]=matrix;
        }
        instances=visibleMatrices;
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

    internal static Mesh CreateTreeCard()
    {
        var card=new Mesh {name="Tree impostor (two triangles)",hideFlags=HideFlags.HideAndDontSave};
        card.vertices=new[] {
            new Vector3(-.390625f,-.105f,0),new Vector3(-.390625f,1.145f,0),
            new Vector3(.390625f,1.145f,0),new Vector3(.390625f,-.105f,0)
        };
        card.normals=new[]{Vector3.back,Vector3.back,Vector3.back,Vector3.back};
        card.colors=new[]{Color.white,Color.white,Color.white,Color.white};
        card.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};
        card.triangles=new[]{0,1,2,0,2,3};card.RecalculateBounds();
        return card;
    }

    private static void Dispose(Object value)
    {
        if(Application.isPlaying)Object.Destroy(value);
        else Object.DestroyImmediate(value);
    }
}
