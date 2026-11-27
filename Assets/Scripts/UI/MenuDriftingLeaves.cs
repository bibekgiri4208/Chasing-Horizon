using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
public sealed class MenuDriftingLeaves : MonoBehaviour
{
    [SerializeField] private Material leafMaterial;
    [SerializeField, Range(8, 64)] private int leafCount = 36;

    private static readonly Color LightGreen = new Color32(160, 193, 73, 255);
    private static readonly Color DarkGreen = new Color32(75, 126, 41, 255);
    private static readonly Vector3 KeyLight = new Vector3(-.52f, .68f, -.51f).normalized;
    private const float NearFadeStart = 1.2f;
    private const float NearFadeEnd = 1.65f;
    private readonly System.Random random = new System.Random(51431);
    private Camera view;
    private Mesh mesh;
    private MeshRenderer leafRenderer;
    private Leaf[] leaves;
    private Vector3[] vertices;
    private Color32[] colors;

    private struct Leaf
    {
        public Vector3 start, velocity;
        public Quaternion frame;
        public float age, life, size, phase, spin, sway, depthSway, wavelength, tint, opacity;
    }

    private void LateUpdate()
    {
        if (!leafMaterial) return;
        if (!mesh) CreateMesh();

        Matrix4x4 toLocal = transform.worldToLocalMatrix;
        bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
        float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
        for (int i = 0; i < leaves.Length; i++)
        {
            ref Leaf leaf = ref leaves[i];
            leaf.age += dt;
            if (leaf.age >= leaf.life) Respawn(ref leaf, i);
            float t = leaf.age;
            float wave = t * leaf.wavelength + leaf.phase;
            float swing = Mathf.Sin(wave);
            Vector3 tumble = new Vector3(swing * leaf.sway, Mathf.Sin(wave * 1.45f) * leaf.sway * .28f,
                Mathf.Cos(wave * .86f) * leaf.depthSway);
            Vector3 center = toLocal.MultiplyPoint3x4(leaf.start + leaf.velocity * t + leaf.frame * tumble);
            Quaternion roll = Quaternion.Euler(35f * Mathf.Sin(wave * 1.13f), t * leaf.spin + leaf.phase * 58f,
                40f * swing + Mathf.Sin(wave * .57f) * 35f);
            Quaternion rotation = leaf.frame * roll;
            // Keep the supplied 16x25 silhouette in proportion as it tumbles.
            Vector3 right = toLocal.MultiplyVector(rotation * Vector3.right) * (leaf.size * .32f);
            Vector3 up = toLocal.MultiplyVector(rotation * Vector3.up) * (leaf.size * .5f);
            int j = i * 4;
            vertices[j] = center - right - up;
            vertices[j + 1] = center + right - up;
            vertices[j + 2] = center - right + up;
            vertices[j + 3] = center + right + up;
            float sideLight = Mathf.Abs(Vector3.Dot(roll * Vector3.forward, KeyLight));
            Color color = Color.Lerp(DarkGreen, LightGreen, .52f * leaf.tint + .48f * sideLight);
            float fadeIn = Mathf.SmoothStep(0f, 1f, t / .55f);
            float fadeOut = Mathf.SmoothStep(0f, 1f, (leaf.life - t) / 1.1f);
            // Ease leaves out if their tumble or a camera reframe brings them too close.
            float nearFade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(NearFadeStart, NearFadeEnd, center.z));
            color.a = leaf.opacity * fadeIn * fadeOut * nearFade;
            colors[j] = colors[j + 1] = colors[j + 2] = colors[j + 3] = linear ? color.linear : color;
        }

        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.RecalculateBounds();
        leafRenderer.enabled = true;
    }

    private void Respawn(ref Leaf leaf, int index)
    {
        // Draw distant leaves first. Reserve a few slots for quick close passes
        // rather than making every leaf large enough to cross the whole view.
        int foregroundCount = Mathf.Max(1, leaves.Length / 7);
        int ambientCount = leaves.Length - foregroundCount;
        bool foreground = index >= ambientCount;
        float layer = (float)index / (leaves.Length - 1);
        float band = foreground ? (index - ambientCount + Range(.1f, .9f)) / foregroundCount
            : (index + Range(.1f, .9f)) / ambientCount;
        float depth = foreground ? Mathf.Lerp(2.35f, 1.55f, band) : Mathf.Lerp(18f, 2.5f, band);
        depth = Mathf.Max(depth, view.nearClipPlane + .34f);
        bool fromSide = Range(0f, 1f) < (foreground ? .48f : .21f);
        float x = fromSide ? Range(-.16f, -.065f) : Range(foreground ? .09f : -.12f, foreground ? .66f : 1.04f);
        float y = fromSide ? Range(.56f, .98f) : Range(.90f, 1.13f);
        float height = 2f * depth * Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad);
        leaf.start = view.ViewportToWorldPoint(new Vector3(x, y, depth));
        leaf.frame = transform.rotation;
        float across = foreground ? Range(.16f, .27f) : Range(.035f, .095f);
        float fall = foreground ? Range(.15f, .27f) : Range(.073f, .135f);
        float towardsLens = foreground ? Range(-.019f, .016f) * depth : Range(-.10f, .16f);
        leaf.velocity = transform.right * (height * view.aspect * across)
            + Vector3.down * (height * fall) + transform.forward * towardsLens;
        leaf.age = 0f;
        leaf.life = foreground ? Range(4.5f, 6.5f) : Range(6.6f, 9.4f);
        leaf.size = height * (foreground ? Range(.036f, .056f) : Range(.010f, .026f) * Mathf.Lerp(.47f, 1f, layer));
        leaf.phase = Range(0f, Mathf.PI * 2f);
        leaf.spin = Range(49f, 143f) * (Range(0f, 1f) < .5f ? -1f : 1f);
        leaf.sway = height * (foreground ? Range(.028f, .070f) : Range(.015f, .042f));
        leaf.depthSway = leaf.sway * .74f;
        leaf.wavelength = Range(1.3f, 3.2f);
        leaf.tint = Range(0f, 1f);
        leaf.opacity = foreground ? Range(.66f, .83f) : Mathf.Lerp(.58f, .95f, layer);
    }

    private void CreateMesh()
    {
        view = GetComponent<Camera>();
        leaves = new Leaf[leafCount];
        vertices = new Vector3[leafCount * 4];
        colors = new Color32[vertices.Length];
        var uv = new Vector2[vertices.Length];
        var indices = new int[leafCount * 6];
        for (int i = 0; i < leaves.Length; i++)
        {
            Respawn(ref leaves[i], i);
            leaves[i].age = Range(0f, leaves[i].life);
            int j = i * 4, k = i * 6;
            uv[j] = Vector2.zero;
            uv[j + 1] = Vector2.right;
            uv[j + 2] = Vector2.up;
            uv[j + 3] = Vector2.one;
            indices[k] = j;
            indices[k + 1] = j + 2;
            indices[k + 2] = j + 1;
            indices[k + 3] = j + 1;
            indices[k + 4] = j + 2;
            indices[k + 5] = j + 3;
        }

        mesh = new Mesh { name = "Drifting menu leaves", hideFlags = HideFlags.DontSave };
        mesh.MarkDynamic();
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.SetTriangles(indices, 0, false);
        var batch = new GameObject("Drifting green leaves", typeof(MeshFilter), typeof(MeshRenderer))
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

    private void OnDisable()
    {
        if (leafRenderer) leafRenderer.enabled = false;
    }

    private void OnDestroy()
    {
        if (leafRenderer) Destroy(leafRenderer.gameObject);
        if (mesh) Destroy(mesh);
    }
}
