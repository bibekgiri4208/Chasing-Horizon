using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(50)]
public sealed class MenuDriftingLeaves : MonoBehaviour
{
    [SerializeField] private Material leafMaterial;
    [SerializeField, Range(8, 96)] private int leafCount = 64;
    [SerializeField] private Color lightTint = new Color32(255, 218, 234, 255);
    [SerializeField] private Color darkTint = new Color32(255, 184, 215, 255);

    private const float HalfWidth = .32f;
    private const float HalfLength = .5f;
    private const float Fold = .055f;
    private const int VerticesPerPetal = 6;
    private static readonly Vector3 KeyLight = new Vector3(-.52f, .68f, -.51f).normalized;

    private readonly System.Random random = new System.Random(51431);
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

    private struct Petal
    {
        // Stored in view space, but reprojected when the camera moves so the
        // air volume has real near/far parallax. No physics or landing state.
        public Vector3 position, velocity;
        public Quaternion rotation;
        public float depth, age, life, size, phase, spin, frequency, fallSpeed, tint;
    }

    private void LateUpdate() => Advance(Mathf.Min(Time.unscaledDeltaTime, .045f));

    private void Advance(float dt)
    {
        if (!leafMaterial)
        {
            if (leafRenderer) leafRenderer.enabled = false;
            return;
        }
        if (!mesh) CreateBatch();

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
            float height = ViewHeight(Mathf.Max(view.nearClipPlane, petal.position.z));
            Vector2 viewport = ViewportPosition(petal.position, height);
            if (petal.age >= petal.life || viewport.x > 1.2f || viewport.x < -.25f ||
                viewport.y < -.2f || viewport.y > 1.3f ||
                petal.position.z < Mathf.Max(.5f, view.nearClipPlane + .1f) || petal.position.z > view.farClipPlane)
                Spawn(ref petal, false);
            Fly(ref petal, dt, wind, follow);
            WritePetal(i * VerticesPerPetal, petal);
        }

        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.RecalculateBounds();
        leafRenderer.sharedMaterial = leafMaterial;
        leafRenderer.enabled = true;
    }

    private float ViewHeight(float depth) => view.orthographic ? view.orthographicSize * 2f : heightAtUnitDepth * depth;

    private Vector2 ViewportPosition(Vector3 position, float height) =>
        new Vector2(.5f + position.x / (height * view.aspect), .5f + position.y / height);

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
        bool fromSide = !prewarm && Range(0f, 1f) < .3f;
        float x = fromSide ? Range(-.12f, -.04f) : Range(-.12f, 1.05f);
        float y = prewarm ? Range(.04f, 1.12f) : (fromSide ? Range(.22f, 1.1f) : Range(1.04f, 1.19f));
        petal.position = new Vector3((x - .5f) * height * view.aspect, (y - .5f) * height, depth);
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
        // Air perspective stays milky pink rather than becoming grey or magenta.
        color = Color.Lerp(color, lightTint, (1f - nearness) * .4f);
        Vector2 viewport = ViewportPosition(center, ViewHeight(Mathf.Max(view.nearClipPlane, center.z)));
        float edgeFade = SmoothRange(-.12f, .04f, viewport.x) *
            (1f - SmoothRange(1.02f, 1.18f, viewport.x)) *
            SmoothRange(-.12f, .06f, viewport.y) *
            (1f - SmoothRange(1.02f, 1.2f, viewport.y));
        color.a = Mathf.SmoothStep(0f, 1f, petal.age / 1.2f) *
            Mathf.SmoothStep(0f, 1f, (petal.life - petal.age) / 2f) * edgeFade * Mathf.Lerp(.7f, 1f, nearness);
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
            petal.depth = layer < .45f ? Mathf.Lerp(25f, 12f, layer / .45f) :
                layer < .85f ? Mathf.Lerp(11f, 5f, (layer - .45f) / .4f) :
                Mathf.Lerp(4.5f, 2.2f, (layer - .85f) / .15f);
            Spawn(ref petal, true);
            int first = i * VerticesPerPetal;
            WritePetal(first, petal);
            for (int j = 0; j < VerticesPerPetal; j++) uv[first + j] = new Vector2(j % 3 * .5f, j / 3);
            for (int j = 0; j < shape.Length; j++) indices[i * shape.Length + j] = first + shape[j];
        }
        mesh = new Mesh { name = "Drifting pink toon leaves", hideFlags = HideFlags.DontSave };
        mesh.MarkDynamic();
        mesh.vertices = vertices;
        mesh.colors32 = colors;
        mesh.uv = uv;
        mesh.SetTriangles(indices, 0);
        var batch = new GameObject("Windborne pink toon leaves", typeof(MeshFilter), typeof(MeshRenderer))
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
    }

    private float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

    private static float Nearness(float depth) => 1f - Mathf.InverseLerp(2.2f, 25f, depth);

    private static float SmoothRange(float min, float max, float value) =>
        Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(min, max, value));

    private void OnDisable()
    {
        ReleaseBatch();
    }

    private void OnDestroy() => ReleaseBatch();

    private void ReleaseBatch()
    {
        if (leafRenderer)
        {
            leafRenderer.enabled = false;
            Destroy(leafRenderer.gameObject);
        }
        leafRenderer = null;
        if (mesh) Destroy(mesh);
        mesh = null;
        petals = null;
        vertices = null;
        colors = null;
    }
}
