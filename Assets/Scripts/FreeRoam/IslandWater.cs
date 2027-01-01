using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static UnityEngine.Mathf;
using static Island;

public sealed partial class FreeRoamWorld
{
    private const int WaterLayer = 4;
    private Camera mirror;
    private readonly UniversalRenderPipeline.SingleCameraRequest reflection = new();
    private static float Tide(float t) => .202f*Sin(.213f*t)+.092f*Sin(.349f*t+1.3f);

    // IslandTide fades the planar term to zero at 120 m. Keep a coarse
    // occupancy mask of the actual water triangles, including shallow surf.
    private const int PatchSize=8, PatchCount=2*Radius/PatchSize;
    private readonly bool[] waterPatches=new bool[PatchCount*PatchCount];
    private bool CanSeeReflection(Vector3 eye,float tide,out float left,out float right)
    {
        const float reach=120;
        left=-1; right=1;
        if(Max(Abs(eye.x),Abs(eye.z))>=Radius-reach-1 || eye.y<=island.Ground(eye.x,eye.z)) return true;
        // A drive parallel to the quay often only samples one edge of the
        // mirror. Bound that interval in clip space. Leave the render target,
        // projection, texture coordinates and pixel density untouched.
        var forward=Vector3.Reflect(view.transform.forward,Up);
        var across=Vector3.Reflect(view.transform.right,Up);
        float fov=Tan(view.fieldOfView*.5f*Deg2Rad)*view.aspect;
        float RadiusAlong(Vector3 axis)=>4*(Abs(axis.x)+Abs(axis.z))+2*Abs(axis.y);
        float dx=RadiusAlong(across),dz=RadiusAlong(forward);
        var reflectedEye=eye;
        reflectedEye.y=2*tide-eye.y;
        left=1; right=-1;
        int x0=FloorToInt((eye.x+Radius-reach)/PatchSize), x1=FloorToInt((eye.x+Radius+reach)/PatchSize);
        int z0=FloorToInt((eye.z+Radius-reach)/PatchSize), z1=FloorToInt((eye.z+Radius+reach)/PatchSize);
        for(int z=z0;z<=z1;z++)
        for(int x=x0;x<=x1;x++)
        {
            if(!waterPatches[z*PatchCount+x]) continue;
            // Include maximum displacement, plus a metre around the edges
            // for projection jitter. Never reject from a centre ray alone.
            var centre=new Vector3((x+.5f)*PatchSize-Radius,0,(z+.5f)*PatchSize-Radius);
            var patch=new Bounds(centre,new Vector3(PatchSize+2,4,PatchSize+2));
            if(patch.SqrDistance(eye)>reach*reach || !GeometryUtility.TestPlanesAABB(planes,patch)) continue;
            if(island.HiddenWater(eye,centre)) continue;
            var delta=centre-reflectedEye;
            float depth=Vector3.Dot(delta,forward);
            if(depth-dz<12)
            {
                left=-1; right=1;
                return true;
            }
            float lateral=Vector3.Dot(delta,across);
            float lo=lateral-dx,hi=lateral+dx;
            // Guard both sides for the distorted wave lookup and mip taps.
            const float guard=.36f;
            left=Min(left,lo/((lo<0 ? depth-dz : depth+dz)*fov)-guard);
            right=Max(right,hi/((hi>0 ? depth-dz : depth+dz)*fov)+guard);
            if(left<=-1 && right>=1)
            {
                left=-1; right=1;
                return true;
            }
        }
        left=Max(-1,left); right=Min(1,right);
        if(left>=right) return false;
        if(right-left<.08f) { left=-1; right=1; }
        return true;
    }

    private void ReleaseReflection()
    {
        if (!reflection.destination) return;
        if (water) water.SetTexture("_ShoreReflection",null);
        reflection.destination.Release();
        Destroy(reflection.destination);
        reflection.destination = null;
    }

    // Called after the chase camera settles and before URP renders the scene.
    // The reflected camera renders once, without water, shadows or post effects.
    private void ReflectShore()
    {
        var eye = view.transform.position;
        int k = Index(eye.x,eye.z);
        float plane = Tide(Time.time)*(island.lake[k] ? .09f : 1);
        float weight = Fade(105,70,Abs(island.shore[k]))*Fade(.12f,.7f,eye.y-plane);
        if (quality<2 || weight<=0 || !view.isActiveAndEnabled ||
            !CanSeeReflection(eye,plane,out float left,out float right))
        {
            water.SetFloat("_ReflectionWeight",0);
            if (quality<2) ReleaseReflection();
            return;
        }
        if (!mirror)
        {
            mirror = Child("Shore reflection").AddComponent<Camera>();
            mirror.enabled = false;
            mirror.cameraType = CameraType.Reflection;
            mirror.allowMSAA = false;
            var data = mirror.GetUniversalAdditionalCameraData();
            data.renderShadows = data.requiresDepthTexture = data.requiresColorTexture = false;
            data.renderPostProcessing = false;
        }
        int width = Clamp(view.pixelWidth,1,quality==3 ? 1280 : 896);
        int height = Clamp(RoundToInt(width/Max(.1f,view.aspect)),1,1280);
        if (!reflection.destination || reflection.destination.width!=width || reflection.destination.height!=height)
        {
            ReleaseReflection();
            reflection.destination = new RenderTexture(width,height,24,RenderTextureFormat.DefaultHDR) {
                name="Shore reflection", filterMode=FilterMode.Trilinear, wrapMode=TextureWrapMode.Clamp,
                useMipMap=true, autoGenerateMips=true };
            water.SetTexture("_ShoreReflection",reflection.destination);
        }
        mirror.cullingMask = view.cullingMask & ~((1<<WaterLayer) | (1<<5));
        mirror.aspect = view.aspect;
        mirror.fieldOfView = view.fieldOfView;
        // Keep the backdrop inside the frustum as the mirror tilts. An
        // oblique near clip also skews the far plane through distant islands.
        mirror.farClipPlane = view.farClipPlane;
        // Reverse the reflected up vector to retain normal triangle winding.
        // Project through this same camera in the shader, including its roll.
        var rotation = Quaternion.LookRotation(Vector3.Reflect(view.transform.forward,Up),
            -Vector3.Reflect(view.transform.up,Up));
        eye.y = 2*plane-eye.y;
        mirror.transform.SetPositionAndRotation(eye,rotation);
        mirror.ResetProjectionMatrix();
        var matrix = mirror.worldToCameraMatrix;
        var cull=mirror.projectionMatrix;
        cull.m00*=2/(right-left);
        cull.m02=(right+left)/(right-left);
        mirror.cullingMatrix=cull*matrix;
        var normal = matrix.MultiplyVector(Up);
        var point = matrix.MultiplyPoint(Up*(plane+.025f));
        mirror.projectionMatrix = mirror.CalculateObliqueMatrix(
            new Vector4(normal.x,normal.y,normal.z,-Vector3.Dot(normal,point)));

        // Instanced trees are normally submitted only to the driving camera.
        GeometryUtility.CalculateFrustumPlanes(mirror,planes);
        foreach (var grove in groves)
        {
            if (grove.bounds.SqrDistance(eye)>160*160 || !GeometryUtility.TestPlanesAABB(planes,grove.bounds)) continue;
            for (int j=0;j<grove.trees.Count;j++)
            {
                var plant=grove.trees[j];
                if (plant.species==3 || (plant.root-eye).sqrMagnitude>160*160 ||
                    !GeometryUtility.TestPlanesAABB(planes,grove.silhouettes[j])) continue;
                models[plant.model,2].Add(grove.poses[j],false,mirror);
            }
        }
        for (int j=0;j<ModelCount;j++) models[j,2].Flush(mirror);
        RenderPipeline.SubmitRenderRequest(mirror,reflection);
        water.SetMatrix("_ReflectionVP",mirror.projectionMatrix*matrix);
        water.SetFloat("_ReflectionWeight",weight);
    }

    public VehicleWaterSettings vehicleWater = new();
    private byte[] waveExposure;
    internal Texture WaterNoise => water.GetTexture("_IslandNoise");

    internal bool NearWater(Vector3 p) => isActiveAndEnabled && island != null && p.y < 4;

    // Camera immersion is independent of tyre contact (especially in chase view).
    internal Vector4 WaterView(Vector3 eye)
    {
        if (!Ready || !WaterLevel(eye,out float level) || eye.y>=level) return Vector4.zero;
        float depth=level-eye.y;
        return new Vector4(Fade(0,.16f,depth),depth,island.lake[Index(eye.x,eye.z)] ? 1 : 0,
            Max(0,level-island.Ground(eye.x,eye.z)));
    }

    // Exclude the vehicle's own waves to avoid retriggering entry bursts.
    internal bool WaterLevel(Vector3 p, out float level)
    {
        level = 0;
        if (p.y > 1.5f) return false;
        float bed = island.Ground(p.x,p.z);
        if (bed > 1.5f) return false;
        float u = Clamp((p.x + Radius) / Step, 0, N - 1.001f);
        float v = Clamp((p.z + Radius) / Step, 0, N - 1.001f);
        int k = (int)u + N * (int)v;
        u -= (int)u; v -= (int)v;
        float Interpolate(float a, float b, float c, float d) =>
            u > v ? a + (b-a)*u + (d-b)*v : a + (c-a)*v + (d-c)*u;

        // Same shelf attributes and wave phases as IslandTide.Vert. Evaluate
        // at each contact instead of reading the displaced mesh back from GPU.
        var d = island.shore;
        float bank = -Interpolate(d[k], d[k+1], d[k+N], d[k+N+1]);
        var e = waveExposure;
        float exposure = Interpolate(e[k], e[k+1], e[k+N], e[k+N+1]) / 255f;
        bool lake = island.lake[Index(p.x,p.z)];
        float strength = exposure * (lake ? .22f : 1) * (1-Fade(105,174,bank)) *
            (1-Fade(719,768,Max(Abs(p.x),Abs(p.z))));
        float shore = 1-Fade(4,34,bank);
        float x = p.x, z = p.z, t = Time.time;
        level = Tide(t) * (lake ? .09f : 1);
        level += strength*(1-.79f*shore)*(.37f*Sin(.142f*x-.087f*z-1.28f*t)
            +.21f*Sin(.199f*x-.044f*z-1.417f*t)+.155f*Sin(-.113f*x-.292f*z-1.751f*t));
        if (shore > 0)
        {
            float bend = 1.6f*Sin(.047f*x-.031f*z+.162f*t);
            float set = .68f+.32f*Sin(.314f*t+.063f*x+.041f*z+bend*.58f);
            float a = Sin(bank*.342f+1.13f*t+bend-.038f*x+.059f*z+.67f*Fade(0,1.2f,-bed));
            float b = Sin(bank*.566f+1.58f*t+.107f*x+.023f*z-.58f*bend);
            level += strength*shore*(.24f+.76f*Fade(-5,5,bank))*(.435f*set*(a+.21f*(a*a-.5f))+.144f*b);
        }
        return bed < level;
    }
}
