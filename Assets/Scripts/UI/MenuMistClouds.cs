using System;
using UnityEngine;
using UnityEngine.Rendering;

// A small, prewarmed field of cloud particles. Positions live in the authored
// landscape frame, not camera space, so camera sway retains real parallax.
[ExecuteAlways, DisallowMultipleComponent]
public sealed class MenuMistClouds : MonoBehaviour
{
    [SerializeField] private Camera menuCamera;
    [SerializeField] private Material mistMaterial;
    [SerializeField, Range(12, 48)] private int cloudCount = 30;
    [SerializeField, Range(0f, 1f)] private float opacity = .82f;
    [SerializeField, Min(0f)] private float driftSpeed = 1.8f;
    [SerializeField] private int seed = 48271;

    private struct Cloud
    {
        public Vector3 center;
        public Vector2 size;
        public float phase, speed, alpha, span;
    }

    private Cloud[] clouds;
    private Vector3[] centers, vertices;
    private Vector2[] uv, variation;
    private Color32[] colors;
    private int[] order;
    private float[] depths, fades;
    private Mesh mesh;
    private MeshRenderer cloudRenderer;
    private MaterialPropertyBlock properties;
    private double clockOrigin;
    private float previewTime = -1f;
    private int builtCount, builtSeed;

    private void OnEnable()
    {
        clockOrigin = Clock;
        RenderPipelineManager.beginCameraRendering += BeforeCamera;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeCamera;
        Release();
    }

    private static double Clock => Application.isPlaying ? Time.unscaledTimeAsDouble : Time.realtimeSinceStartupAsDouble;

    // Deterministic editor/test preview; a negative value restores live drift.
    public void PreviewAtTime(float seconds) => previewTime = seconds;

    private void BeforeCamera(ScriptableRenderContext context, Camera camera)
    {
        if (!mistMaterial || !menuCamera)
        {
            if (cloudRenderer) cloudRenderer.enabled = false;
            return;
        }
        if (camera != menuCamera && camera.cameraType != CameraType.SceneView) return;
        if (camera.cameraType == CameraType.SceneView &&
            UnityEngine.SceneManagement.SceneManager.GetActiveScene() != gameObject.scene) return;
        if (!mesh || builtCount != Mathf.Clamp(cloudCount, 12, 48) || builtSeed != seed) Build();
        double time = previewTime >= 0 ? previewTime : Clock - clockOrigin;
        WriteClouds(camera, time);
    }

    private void Build()
    {
        Release();
        builtCount = Mathf.Clamp(cloudCount, 12, 48);
        builtSeed = seed;
        var random = new System.Random(seed);
        float Range(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
        clouds = new Cloud[builtCount];
        centers = new Vector3[builtCount];
        fades = new float[builtCount];
        order = new int[builtCount];
        depths = new float[builtCount];
        vertices = new Vector3[builtCount * 4];
        uv = new Vector2[vertices.Length];
        variation = new Vector2[vertices.Length];
        colors = new Color32[vertices.Length];
        var triangles = new int[builtCount * 6];
        for (int i = 0; i < builtCount; i++)
        {
            float fraction = (i + .5f) / builtCount;
            int layer = fraction < .4f ? 0 : fraction < .74f ? 1 : 2;
            float depth = layer == 0 ? Range(1700,1880) : layer == 1 ? Range(780,1120) : Range(360,570);
            float height = 2f * depth * Mathf.Tan(27.5f * Mathf.Deg2Rad);
            float width = height * (1672f / 941f);
            // Mountain feet, far hill saddles, then the lower wooded valley.
            // No particles are placed near the car, village or snowy summits.
            float x = Range(.16f,1.08f);
            float y = layer == 0 ? Range(.67f,.735f) : layer == 1 ? Range(.64f,.7f) : Range(.62f,.672f);
            clouds[i] = new Cloud
            {
                center = new Vector3((x-.5f)*width,(y-.5f)*height,depth),
                size = layer == 0 ? new Vector2(Range(160,340),Range(55,100)) :
                    layer == 1 ? new Vector2(Range(125,265),Range(40,70)) :
                    new Vector2(Range(64,135),Range(20,36)),
                phase = Range(0,Mathf.PI*2),
                speed = Range(.7f,1.35f),
                alpha = layer == 0 ? Range(.36f,.49f) : Range(.3f,.44f),
                span = width * 1.4f
            };
            int v = i*4, t = i*6;
            uv[v] = Vector2.zero; uv[v+1] = Vector2.right;
            uv[v+2] = Vector2.one; uv[v+3] = Vector2.up;
            for (int k = 0; k < 4; k++) variation[v+k] = new Vector2(clouds[i].phase,i*.731f);
            triangles[t] = v; triangles[t+1] = v+2; triangles[t+2] = v+1;
            triangles[t+3] = v; triangles[t+4] = v+3; triangles[t+5] = v+2;
        }
        mesh = new Mesh { name = "Layered valley cloud particles", hideFlags = HideFlags.HideAndDontSave };
        mesh.MarkDynamic();
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.uv2 = variation;
        mesh.colors32 = colors;
        mesh.triangles = triangles;
        var batch = new GameObject("Drifting valley mist particles", typeof(MeshFilter), typeof(MeshRenderer))
            { hideFlags = HideFlags.HideAndDontSave, layer = gameObject.layer };
        batch.transform.SetParent(transform,false);
        batch.GetComponent<MeshFilter>().sharedMesh = mesh;
        cloudRenderer = batch.GetComponent<MeshRenderer>();
        cloudRenderer.sharedMaterial = mistMaterial;
        cloudRenderer.shadowCastingMode = ShadowCastingMode.Off;
        cloudRenderer.receiveShadows = false;
        cloudRenderer.lightProbeUsage = LightProbeUsage.Off;
        cloudRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        cloudRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        properties = new MaterialPropertyBlock();
    }

    private void WriteClouds(Camera camera, double time)
    {
        float t = (float)time;
        Vector3 right = transform.InverseTransformDirection(camera.transform.right);
        Vector3 up = transform.InverseTransformDirection(camera.transform.up);
        for (int i = 0; i < clouds.Length; i++)
        {
            Cloud cloud = clouds[i];
            // Wrap only at the faded, off-screen edges, not across a visible
            // cloud. Each layer keeps its own gentle speed and buoyancy.
            float x = (float)((cloud.center.x + time*driftSpeed*cloud.speed + cloud.span*.5) % cloud.span);
            if (x < 0) x += cloud.span;
            x -= cloud.span*.5f;
            centers[i] = cloud.center;
            centers[i].x = x;
            centers[i].y += Mathf.Sin(t*.07f+cloud.phase)*cloud.size.y*.16f;
            float edge = Mathf.Abs(x)/(cloud.span*.5f);
            fades[i] = 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.78f,1,edge));
            depths[i] = Vector3.Dot(transform.TransformPoint(centers[i])-camera.transform.position,camera.transform.forward);
            order[i] = i;
        }
        // Transparent particles must sort individually, including Scene view
        // and the garage's alternate viewpoints; sorting just one batch won't.
        for (int i = 1; i < order.Length; i++)
        {
            int item = order[i], j = i-1;
            while (j >= 0 && depths[order[j]] < depths[item])
            {
                order[j+1] = order[j];
                j--;
            }
            order[j+1] = item;
        }
        for (int slot = 0; slot < order.Length; slot++)
        {
            int index = order[slot], first = slot*4;
            Cloud cloud = clouds[index];
            Vector3 r = right * (cloud.size.x*.5f*(1+.06f*Mathf.Sin(t*.05f+cloud.phase)));
            Vector3 u = up * (cloud.size.y*.5f*(1+.1f*Mathf.Sin(t*.09f+cloud.phase)));
            Vector3 center = centers[index];
            vertices[first] = center-r-u; vertices[first+1] = center+r-u;
            vertices[first+2] = center+r+u; vertices[first+3] = center-r+u;
            float breath = .78f+.22f*Mathf.Sin(t*.035f+cloud.phase);
            Color32 tint = new Color(1,1,1,cloud.alpha*fades[index]*breath);
            for (int k = 0; k < 4; k++)
            {
                colors[first+k] = tint;
                variation[first+k] = new Vector2(cloud.phase,index*.731f);
            }
        }
        mesh.vertices = vertices;
        mesh.colors32 = colors;
        mesh.uv2 = variation;
        mesh.RecalculateBounds();
        properties.SetFloat("_MistTime",t);
        properties.SetFloat("_Opacity",Mathf.Clamp01(opacity));
        cloudRenderer.SetPropertyBlock(properties);
        cloudRenderer.sharedMaterial = mistMaterial;
        cloudRenderer.enabled = isActiveAndEnabled;
    }

    private void Release()
    {
        if (cloudRenderer)
        {
            cloudRenderer.enabled = false;
            if (Application.isPlaying) Destroy(cloudRenderer.gameObject);
            else DestroyImmediate(cloudRenderer.gameObject);
        }
        if (mesh)
        {
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }
        mesh = null;
        cloudRenderer = null;
    }
}
