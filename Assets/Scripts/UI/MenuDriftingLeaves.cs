using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(50)]
public sealed class MenuDriftingLeaves : MonoBehaviour
{
    [SerializeField] private Material leafMaterial;
    [SerializeField, Range(8, 64)] private int leafCount = 36;
    [SerializeField] private Color lightTint = new Color32(160, 193, 73, 255);
    [SerializeField] private Color darkTint = new Color32(75, 126, 41, 255);

    private const float HalfWidth = .43f;
    private const float HalfLength = .5f;
    private const float Fold = .09f;
    private const float SurfaceGap = .004f;
    private const float LandingTime = .25f;
    private const int VerticesPerPetal = 6;
    private static readonly Vector3 KeyLight = new Vector3(-.52f, .68f, -.51f).normalized;

    private readonly System.Random random = new System.Random(51431);
    private Camera view;
    private MenuPetalContacts contacts;
    private Mesh mesh;
    private MeshRenderer leafRenderer;
    private Petal[] petals;
    private Vector3[] vertices;
    private Color32[] colors;
    private float breezeTime;

    private struct Petal
    {
        public Vector3 position, velocity, slip;
        public Quaternion rotation, impactRotation, restRotation;
        public Transform support;
        public Vector3 localContact, localNormal;
        public float age, life, size, phase, spin, frequency, fallSpeed, tint, opacity, restAge, restLife;
        public bool resting;
    }

    private void LateUpdate()
    {
        if (!leafMaterial) return;
        if (!mesh) CreateBatch();

        float dt = Mathf.Min(Time.unscaledDeltaTime, .045f);
        breezeTime += dt;
        bool showcaseMoved = contacts.UpdateShowcase();
        Matrix4x4 toLocal = transform.worldToLocalMatrix;
        bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
        for (int i = 0; i < petals.Length; i++)
        {
            ref Petal petal = ref petals[i];
            if (petal.resting ? petal.restAge >= petal.restLife : petal.age >= petal.life)
                Spawn(ref petal);
            // A garage rotation can sweep the car into a petal between updates.
            if (showcaseMoved && !petal.resting && contacts.IsOccupied(petal.position, petal.size * .67f))
                Spawn(ref petal);
            if (petal.resting)
                UpdateRest(ref petal, dt);
            else if (petal.life > 0f)
                Fly(ref petal, dt);
            WritePetal(i * VerticesPerPetal, petal, toLocal, linear);
        }

        mesh.SetVertices(vertices);
        mesh.SetColors(colors);
        mesh.RecalculateBounds();
        leafRenderer.enabled = true;
    }

    private void Fly(ref Petal petal, float dt)
    {
        petal.age += dt;
        float wave = petal.phase + petal.age * petal.frequency;
        float gust = Mathf.PerlinNoise(petal.position.x * .18f + breezeTime * .19f, petal.position.z * .16f + 50f);
        float crosswind = Mathf.PerlinNoise(petal.position.z * .14f - breezeTime * .13f, petal.phase);
        Vector3 airSpeed = new Vector3((gust - .41f) * 1.18f, -petal.fallSpeed, (crosswind - .5f) * .82f);
        airSpeed += new Vector3(Mathf.Sin(wave) * .21f, Mathf.Cos(wave * 2f) * .11f, Mathf.Cos(wave * .83f) * .16f);
        petal.slip *= Mathf.Exp(-dt * 8f);
        petal.velocity = Vector3.Lerp(petal.velocity, airSpeed + petal.slip, 1f - Mathf.Exp(-dt * 3.4f));
        petal.rotation = Quaternion.Euler(46f * Mathf.Sin(wave * .79f), petal.phase * Mathf.Rad2Deg + petal.age * petal.spin,
            43f * Mathf.Sin(wave) + 18f * Mathf.Sin(wave * 1.86f));
        Move(ref petal, petal.velocity * dt);
    }

    private void Move(ref Petal petal, Vector3 delta)
    {
        float distance = delta.magnitude;
        if (distance <= .00001f) return;
        Vector3 direction = delta / distance;
        float radius = petal.size * .67f;
        if (!contacts.Sweep(petal.position, radius, direction, distance, out RaycastHit hit))
        {
            petal.position += delta;
            return;
        }

        // A sweep can report an interpolated normal at a mesh edge. A short
        // ray into the face gives a stable landing plane instead of the edge.
        Vector3 normal = contacts.SurfaceNormal(hit);
        petal.position += direction * hit.distance + normal * SurfaceGap;
        if (normal.y < .44f)
        {
            petal.velocity = Vector3.ProjectOnPlane(petal.velocity, normal) * .62f + normal * .10f;
            petal.slip = normal * .42f;
            return;
        }

        petal.resting = true;
        petal.support = hit.transform;
        petal.localContact = petal.support.InverseTransformPoint(hit.point);
        petal.localNormal = petal.support.localToWorldMatrix.transpose.MultiplyVector(normal).normalized;
        Vector3 along = Vector3.ProjectOnPlane(petal.rotation * Vector3.up, normal).normalized;
        if (along.sqrMagnitude < .5f) along = Vector3.ProjectOnPlane(Vector3.forward, normal).normalized;
        Quaternion rest = Quaternion.LookRotation(normal, along);
        Quaternion toSurface = Quaternion.Inverse(petal.support.rotation);
        petal.impactRotation = toSurface * petal.rotation;
        petal.restRotation = toSurface * rest;
        petal.restAge = 0f;
        petal.restLife = Range(2.4f, 4.8f);
        UpdateRest(ref petal, 0f);
    }

    private void UpdateRest(ref Petal petal, float dt)
    {
        if (!petal.support || !petal.support.gameObject.activeInHierarchy)
        {
            petal.restAge = petal.restLife;
            return;
        }
        petal.restAge += dt;
        float settle = Mathf.SmoothStep(0f, 1f, petal.restAge / LandingTime);
        petal.rotation = petal.support.rotation * Quaternion.Slerp(petal.impactRotation, petal.restRotation, settle);
        Vector3 normal = petal.support.worldToLocalMatrix.transpose.MultiplyVector(petal.localNormal).normalized;
        // Keep the whole folded petal above the contact plane while it rolls flat.
        float clearance = petal.size * (Mathf.Abs(Vector3.Dot(normal, petal.rotation * Vector3.right)) * HalfWidth +
            Mathf.Abs(Vector3.Dot(normal, petal.rotation * Vector3.up)) * HalfLength +
            Mathf.Max(0f, -Vector3.Dot(normal, petal.rotation * Vector3.forward)) * Fold);
        petal.position = petal.support.TransformPoint(petal.localContact) + normal * (clearance + SurfaceGap);
    }

    private void Spawn(ref Petal petal)
    {
        petal = default;
        for (int attempt = 0; attempt < 8; attempt++)
        {
            bool near = Range(0f, 1f) < .18f;
            float depth = near ? Range(2.35f, 4f) : Range(4f, 17f);
            float x = Range(-.06f, 1.06f);
            float y = Range(.72f, 1.12f);
            petal.position = view.ViewportToWorldPoint(new Vector3(x, y, depth));
            petal.size = near ? Range(.028f, .047f) : Range(.041f, .088f);
            if (contacts.IsOccupied(petal.position, petal.size * .67f)) continue;

            petal.fallSpeed = Range(.28f, .67f);
            petal.velocity = new Vector3(Range(-.16f, .23f), -petal.fallSpeed, Range(-.18f, .25f));
            petal.phase = Range(0f, Mathf.PI * 2f);
            petal.spin = Range(34f, 94f) * (Range(0f, 1f) < .5f ? -1f : 1f);
            petal.frequency = Range(2.0f, 4.7f);
            petal.life = Range(10f, 15f);
            petal.tint = Range(.28f, .92f);
            petal.opacity = Range(.72f, .94f);
            return;
        }
    }

    private void WritePetal(int first, Petal petal, Matrix4x4 toLocal, bool linear)
    {
        Vector3 center = toLocal.MultiplyPoint3x4(petal.position);
        Vector3 right = toLocal.MultiplyVector(petal.rotation * Vector3.right) * (HalfWidth * petal.size);
        Vector3 up = toLocal.MultiplyVector(petal.rotation * Vector3.up) * (HalfLength * petal.size);
        Vector3 fold = toLocal.MultiplyVector(petal.rotation * Vector3.forward) * (Fold * petal.size);
        vertices[first] = center - right - up;
        vertices[first + 1] = center - up + fold;
        vertices[first + 2] = center + right - up;
        vertices[first + 3] = center - right + up;
        vertices[first + 4] = center + up + fold;
        vertices[first + 5] = center + right + up;
        float light = Mathf.Abs(Vector3.Dot(petal.rotation * Vector3.forward, KeyLight));
        Color color = Color.Lerp(darkTint, lightTint, .62f * petal.tint + .38f * light);
        float appear = Mathf.SmoothStep(0f, 1f, petal.age / 1.1f);
        float vanish = petal.resting ? (petal.restLife - petal.restAge) / .9f : (petal.life - petal.age) / 1.5f;
        float nearFade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.3f, 2.2f, center.z));
        color.a = petal.opacity * appear * Mathf.SmoothStep(0f, 1f, vanish) * nearFade;
        Color32 tint = linear ? color.linear : color;
        for (int i = 0; i < VerticesPerPetal; i++) colors[first + i] = tint;
    }

    private void CreateBatch()
    {
        view = GetComponent<Camera>();
        contacts = new MenuPetalContacts(gameObject.scene, view);
        contacts.UpdateShowcase();
        petals = new Petal[leafCount];
        vertices = new Vector3[leafCount * VerticesPerPetal];
        colors = new Color32[vertices.Length];
        var uv = new Vector2[vertices.Length];
        var indices = new int[leafCount * 12];
        int[] shape = { 0, 3, 1, 1, 3, 4, 1, 4, 2, 2, 4, 5 };
        for (int i = 0; i < petals.Length; i++)
        {
            ref Petal petal = ref petals[i];
            Spawn(ref petal);
            if (petal.life > 0f) Fly(ref petal, Range(0f, 3.8f));
            int first = i * VerticesPerPetal;
            for (int j = 0; j < VerticesPerPetal; j++) uv[first + j] = new Vector2(j % 3 * .5f, j / 3);
            for (int j = 0; j < shape.Length; j++) indices[i * shape.Length + j] = first + shape[j];
        }
        mesh = new Mesh { name = "Falling sakura petals", hideFlags = HideFlags.DontSave };
        mesh.MarkDynamic();
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.SetTriangles(indices, 0, false);
        var batch = new GameObject("Falling sakura petals", typeof(MeshFilter), typeof(MeshRenderer))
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
        ReleaseBatch();
    }

    private void OnDestroy() => ReleaseBatch();

    private void ReleaseBatch()
    {
        contacts?.Dispose();
        contacts = null;
        if (leafRenderer)
        {
            leafRenderer.enabled = false;
            Destroy(leafRenderer.gameObject);
        }
        leafRenderer = null;
        if (mesh) Destroy(mesh);
        mesh = null;
    }
}
