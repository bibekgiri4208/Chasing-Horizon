using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways, DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(50)]
public sealed partial class MenuDriftingLeaves : MonoBehaviour
{
    [SerializeField] private Material leafMaterial;
    [SerializeField, Range(8, 96)] private int leafCount = 16;
    [SerializeField] private Color lightTint = new Color32(148, 180, 78, 255);
    [SerializeField] private Color darkTint = new Color32(72, 116, 61, 255);

    private const float HalfWidth = .32f;
    private const float HalfLength = .5f;
    private const float Fold = .055f;
    private const int VerticesPerPetal = 6;
    private static readonly Vector3 KeyLight = new Vector3(-.52f, .68f, -.51f).normalized;

    private System.Random random = new System.Random(51431);
    private Camera view;
    private Mesh mesh;
    private MeshRenderer leafRenderer;
    private Petal[] petals;
    private Vector3[] vertices;
    private Color32[] colors;
    private float breezeTime;
    private float heightAtUnitDepth;
    private bool linear;
    private Matrix4x4 previousCameraToWorld;
    private double lastUpdate;
    private bool preview;

    private struct Petal
    {
        // Stored in view space, but reprojected when the camera moves so the
        // air volume has real near/far parallax. No physics or landing state.
        public Vector3 position, velocity;
        public Quaternion rotation;
        public float depth, age, life, size, phase, spin, frequency, fallSpeed, tint;
    }

    private static double Clock => Application.isPlaying ? Time.unscaledTimeAsDouble : Time.realtimeSinceStartupAsDouble;

    private void OnEnable()
    {
        view = GetComponent<Camera>();
        lastUpdate = Clock;
        RenderPipelineManager.beginCameraRendering += BeforeCamera;
        RenderPipelineManager.endCameraRendering += AfterCamera;
    }

    // Deterministic captures without entering Play Mode. Negative restores live drift.
    public void PreviewAtTime(float seconds)
    {
        preview = seconds >= 0;
        if (!preview) { lastUpdate = Clock; return; }
        ReleaseBatch();
        random = new System.Random(51431);
        breezeTime = 0;
        Advance(0);
        for (float remaining = seconds; remaining > 0; remaining -= 1f / 60f)
            Advance(Mathf.Min(remaining, 1f / 60f));
    }

    private void BeforeCamera(ScriptableRenderContext context, Camera camera)
    {
        SetRenderersVisible(false);
        if (camera != view || !view.enabled || !leafMaterial) return;
        // The final camera pose is available here. Simulate and upload together
        // instead of rebuilding the same mesh in LateUpdate and again at render.
        double now = Clock;
        Advance(preview ? 0f : Mathf.Clamp((float)(now - lastUpdate), 0f, .045f));
        lastUpdate = now;
        RefreshGround();
        SetRenderersVisible(true);
    }

    private void AfterCamera(ScriptableRenderContext context, Camera camera) => SetRenderersVisible(false);

    private void SetRenderersVisible(bool visible)
    {
        if (leafRenderer) leafRenderer.enabled = visible && leafMaterial;
        if (groundRenderer) groundRenderer.enabled = visible && leafMaterial && groundMesh && groundMesh.vertexCount > 0;
    }

    private void Advance(float dt)
    {
        if (!leafMaterial)
        {
            SetRenderersVisible(false);
            return;
        }
        if (!view) view = GetComponent<Camera>();
        FindParkingSurface();
        UpdateCarClearance();
        if (!mesh || petals.Length != Mathf.Clamp(leafCount, 8, 96))
        {
            ReleaseBatch();
            CreateBatch();
        }

        breezeTime += dt;
        heightAtUnitDepth = 2f * Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad);
        Matrix4x4 cameraMotion = transform.worldToLocalMatrix * previousCameraToWorld;
        previousCameraToWorld = transform.localToWorldMatrix;
        // All petals share a slow breeze and occasional stronger, lifting gust.
        float gust = Mathf.SmoothStep(0f, 1f, Mathf.Sin(breezeTime * .43f - .8f) * .5f + .5f);
        Vector3 wind = new Vector3(.032f + .052f * gust + .012f * Mathf.Sin(breezeTime * .73f),
            .034f * gust, 0f);
        float follow = 1f - Mathf.Exp(-dt * 2.1f);
        for (int i = 0; i < petals.Length; i++)
        {
            ref Petal petal = ref petals[i];
            petal.position = cameraMotion.MultiplyPoint3x4(petal.position);
            petal.velocity = cameraMotion.MultiplyVector(petal.velocity);
            Fly(ref petal, dt, wind, follow);
            if (petal.age >= petal.life || !InAirFrame(petal.position))
                Spawn(ref petal, false);
            WritePetal(i * VerticesPerPetal, petal);
        }

        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.RecalculateBounds();
        if (leafRenderer.sharedMaterial != leafMaterial) leafRenderer.sharedMaterial = leafMaterial;
        // BeforeCamera enables these only for their owning Main Camera.
    }

    private float ViewHeight(float depth) => view.orthographic ? view.orthographicSize * 2f : heightAtUnitDepth * depth;

    private Vector2 ViewportPosition(Vector3 position, float height) =>
        new Vector2(.5f + position.x / (height * view.aspect), .5f + position.y / height);

    private bool InAirFrame(Vector3 position)
    {
        if (position.z < Mathf.Max(.35f, view.nearClipPlane + .1f) || position.z > view.farClipPlane) return false;
        Vector2 uv = ViewportPosition(position, ViewHeight(position.z));
        // Includes room for the entire leaf and its flutter, not just its pivot.
        if (uv.x < .045f || uv.x > .955f || uv.y < .06f || uv.y > .955f) return false;
        Vector3 world = transform.TransformPoint(position);
        if (InsideCar(world)) return false;
        if (!parkingSurface) return true;
        Vector3 local = parkingSurface.transform.InverseTransformPoint(world);
        return local.y > .06f && local.y < 6.5f;
    }

    private void Fly(ref Petal petal, float dt, Vector3 wind, float follow)
    {
        petal.age += dt;
        float wave = petal.phase + petal.age * petal.frequency;
        float height = ViewHeight(petal.depth);
        float layerSpeed = Mathf.Lerp(.48f, 1.25f, Nearness(petal.depth));
        Vector3 airSpeed = wind;
        airSpeed.x *= Mathf.Lerp(.72f, 1.24f, petal.tint);
        airSpeed.y -= petal.fallSpeed;
        petal.velocity = Vector3.Lerp(petal.velocity, airSpeed * (height * layerSpeed), follow);
        petal.position += petal.velocity * dt;
        // Bounded tilts keep the pointed leaf silhouette readable instead of flashing
        // repeatedly edge-on. Each petal rolls at its own speed through the gust.
        petal.rotation = Quaternion.Euler(46f * Mathf.Sin(wave * .71f),
            57f * Mathf.Cos(wave * .53f + petal.phase),
            petal.phase * Mathf.Rad2Deg + petal.age * petal.spin + 24f * Mathf.Sin(wave));
    }

    private void Spawn(ref Petal petal, bool prewarm)
    {
        float depth = petal.depth;
        petal = default;
        petal.depth = depth;
        float height = ViewHeight(depth);
        for (int attempt = 0; attempt < 40; attempt++)
        {
            bool fromSide = !prewarm && Range(0f, 1f) < .3f;
            float x = fromSide ? Range(.05f, .10f) : Range(.06f, .94f);
            float y = prewarm ? Range(.10f, .93f) : (fromSide ? Range(.18f, .93f) : Range(.84f, .94f));
            petal.position = new Vector3((x - .5f) * height * view.aspect, (y - .5f) * height, depth);
            if (InAirFrame(petal.position)) break;
        }
        float nearness = Nearness(depth);
        float foreground = SmoothRange(.78f, .99f, nearness);
        // Slow fine flecks behind the car, distinct middle layers, and larger
        // close-up leaves, with the largest accents in the nearest 15%.
        petal.size = (Mathf.Lerp(.0045f, .009f, nearness) + foreground * .022f) * Range(.85f, 1.15f);
        petal.fallSpeed = Range(.047f, .078f);
        petal.velocity = new Vector3(.05f, -petal.fallSpeed, 0f) * (height * Mathf.Lerp(.48f, 1.25f, nearness));
        petal.phase = Range(0f, Mathf.PI * 2f);
        petal.spin = Range(16f, 42f) * (Range(0f, 1f) < .5f ? -1f : 1f);
        petal.frequency = Range(1.25f, 2.45f);
        petal.life = Range(22f, 30f);
        petal.age = prewarm ? Range(1.5f, 8f) : 0f;
        petal.tint = Range(.25f, 1f);
        Fly(ref petal, 0f, Vector3.zero, 0f);
    }

    private void WritePetal(int first, Petal petal)
    {
        float height = ViewHeight(petal.depth);
        float nearness = Nearness(petal.depth);
        float wave = petal.phase + petal.age * petal.frequency;
        Vector3 center = petal.position + new Vector3(Mathf.Sin(wave) * .019f,
            Mathf.Sin(wave * 1.83f) * .009f, 0f) * (height * Mathf.Lerp(.5f, 1.2f, nearness));
        float size = petal.size * height;
        Vector3 right = petal.rotation * Vector3.right * (HalfWidth * size);
        Vector3 up = petal.rotation * Vector3.up * (HalfLength * size);
        Vector3 fold = petal.rotation * Vector3.forward * (Fold * size * (1f + .25f * Mathf.Sin(wave)));
        vertices[first] = center - right - up;
        vertices[first + 1] = center - up + fold;
        vertices[first + 2] = center + right - up;
        vertices[first + 3] = center - right + up;
        vertices[first + 4] = center + up + fold;
        vertices[first + 5] = center + right + up;
        float light = Mathf.Abs(Vector3.Dot(petal.rotation * Vector3.forward, KeyLight));
        Color color = Color.Lerp(darkTint, lightTint, (light > .55f ? .86f : .48f) + .1f * petal.tint);
        // Distant leaves soften toward the sunlit green tint.
        color = Color.Lerp(color, lightTint, (1f - nearness) * .4f);
        Vector2 viewport = ViewportPosition(center, ViewHeight(Mathf.Max(view.nearClipPlane, center.z)));
        float edgeFade = SmoothRange(.045f, .13f, viewport.x) *
            (1f - SmoothRange(.87f, .955f, viewport.x)) *
            SmoothRange(.06f, .15f, viewport.y) *
            (1f - SmoothRange(.87f, .955f, viewport.y));
        color.a = Mathf.SmoothStep(0f, 1f, petal.age / 1.2f) *
            Mathf.SmoothStep(0f, 1f, (petal.life - petal.age) / 2f) * edgeFade * Mathf.Lerp(.7f, 1f, nearness);
        if (!InAirFrame(petal.position)) color.a = 0;
        Color32 tint = linear ? color.linear : color;
        for (int i = 0; i < VerticesPerPetal; i++) colors[first + i] = tint;
    }

    private void CreateBatch()
    {
        view = GetComponent<Camera>();
        previousCameraToWorld = transform.localToWorldMatrix;
        heightAtUnitDepth = 2f * Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad);
        linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
        int count = Mathf.Clamp(leafCount, 8, 96);
        petals = new Petal[count];
        vertices = new Vector3[count * VerticesPerPetal];
        colors = new Color32[vertices.Length];
        var uv = new Vector2[vertices.Length];
        var indices = new int[count * 12];
        int[] shape = { 0, 3, 1, 1, 3, 4, 1, 4, 2, 2, 4, 5 };
        for (int i = 0; i < petals.Length; i++)
        {
            ref Petal petal = ref petals[i];
            // Fixed back-to-front depth slots also order transparent triangles.
            float layer = (i + .5f) / count;
            petal.depth = layer < .45f ? Mathf.Lerp(9f, 5f, layer / .45f) :
                layer < .85f ? Mathf.Lerp(4.8f, 2f, (layer - .45f) / .4f) :
                Mathf.Lerp(1.8f, .8f, (layer - .85f) / .15f);
            Spawn(ref petal, true);
            int first = i * VerticesPerPetal;
            WritePetal(first, petal);
            for (int j = 0; j < VerticesPerPetal; j++) uv[first + j] = new Vector2(j % 3 * .5f, j / 3);
            for (int j = 0; j < shape.Length; j++) indices[i * shape.Length + j] = first + shape[j];
        }
        mesh = new Mesh { name = "Drifting toon leaves", hideFlags = HideFlags.DontSave };
        mesh.MarkDynamic();
        mesh.vertices = vertices;
        mesh.colors32 = colors;
        mesh.uv = uv;
        mesh.SetTriangles(indices, 0);
        var batch = new GameObject("Windborne toon leaves", typeof(MeshFilter), typeof(MeshRenderer))
            { hideFlags = HideFlags.DontSave, layer = gameObject.layer };
        batch.transform.SetParent(transform, false);
        batch.GetComponent<MeshFilter>().sharedMesh = mesh;
        leafRenderer = batch.GetComponent<MeshRenderer>();
        leafRenderer.sharedMaterial = leafMaterial;
        leafRenderer.shadowCastingMode = ShadowCastingMode.Off;
        leafRenderer.receiveShadows = false;
        leafRenderer.lightProbeUsage = LightProbeUsage.Off;
        leafRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        leafRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        leafRenderer.enabled = false;
    }

    private float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

    private static float Nearness(float depth) => 1f - Mathf.InverseLerp(.8f, 9f, depth);

    private static float SmoothRange(float min, float max, float value) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(min, max, value));

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeCamera;
        RenderPipelineManager.endCameraRendering -= AfterCamera;
        ReleaseBatch();
        ReleaseGround();
    }

    private void OnValidate() => builtGroundCount = -1;

    private void OnDestroy()
    {
        ReleaseBatch();
        ReleaseGround();
    }

    private void ReleaseBatch()
    {
        if (leafRenderer)
        {
            leafRenderer.enabled = false;
            Release(leafRenderer.gameObject);
        }
        leafRenderer = null;
        if (mesh) Release(mesh);
        mesh = null;
        petals = null;
        vertices = null;
        colors = null;
    }

    private static void Release(Object target)
    {
        if (Application.isPlaying) Destroy(target);
        else DestroyImmediate(target);
    }
}
