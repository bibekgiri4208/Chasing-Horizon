using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
[DefaultExecutionOrder(25)]
public sealed class FrontTireSparks : MonoBehaviour
{
    [SerializeField] private Material sparkMaterial;
    [SerializeField] private LayerMask sparkLayers = ~0;
    [SerializeField, Min(1f)] private float minimumSpeedKmh = 12f;

    private static readonly int TireCenterRadius = Shader.PropertyToID("_TireCenterRadius");
    private static readonly int TireAxle = Shader.PropertyToID("_TireAxle");
    private static readonly int SparkMotion = Shader.PropertyToID("_SparkMotion");
    private readonly MeshRenderer[] renderers = new MeshRenderer[2];
    private readonly TrailState[] trails = new TrailState[2];
    private readonly SparkMesh[] meshes = new SparkMesh[2];
    private MaterialPropertyBlock properties;
    private ArcadeCarController car;
    private int resetRevision;

    private struct TrailState
    {
        public Collider surface;
        public Vector3 tailDirection;
        public float length;
    }

    private void Awake()
    {
        // A visual effect must not pull a driving controller into a static showcase.
        if (TryGetComponent(out car)) resetRevision = car.ResetRevision;
        else enabled = false;
    }

    private void LateUpdate()
    {
        if (!sparkMaterial || !car || !car.isActiveAndEnabled || resetRevision != car.ResetRevision || car.IsBurningOut)
        {
            if (car) resetRevision = car.ResetRevision;
            Clear();
            return;
        }
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        float strength = Mathf.InverseLerp(10f, 30f, Mathf.Abs(car.SlipAngle));
        float minimumSpeed = minimumSpeedKmh / 3.6f;
        for (int i = 0; i < renderers.Length; i++)
        {
            if (!car.TryGetWheelContact(i, out var contact) || car.Water?.Submerged(i) == true || contact.load <= 1f ||
                contact.surface is TerrainCollider || contact.surface.attachedRigidbody != null ||
                (sparkLayers.value & (1 << contact.surface.gameObject.layer)) == 0 ||
                !car.TryGetWheelVisualContact(i, out var visualContact, out var radius, out var wheelForward))
            {
                Clear(i);
                continue;
            }

            ref TrailState trail = ref trails[i];
            if (trail.surface != contact.surface)
            {
                meshes[i]?.Reset();
                trail = default;
                trail.surface = contact.surface;
                trail.tailDirection = -wheelForward;
            }

            float speed = contact.velocity.magnitude;
            bool emitting = car.IsArcadeDrifting && speed >= minimumSpeed;
            float speedBlend = Mathf.InverseLerp(minimumSpeed, 10f, speed);
            float maximumLength = Mathf.Clamp(radius * 3.85f, .78f, 1.12f);
            float target = emitting ? maximumLength * Mathf.Lerp(.30f, 1f, speedBlend) * Mathf.Lerp(.83f, 1f, strength) : 0f;
            // Reveal fresh geometry by distance instead of scaling a full-length shape into existence.
            float rate = target >= trail.length ? speed * .48f : emitting ? 3.5f : 6f;
            trail.length = Mathf.MoveTowards(trail.length, target, rate * dt);
            if (trail.length <= .005f)
            {
                Clear(i);
                continue;
            }

            Vector3 normal = contact.normal;
            Vector3 axle = Vector3.Cross(normal, wheelForward);
            Vector3 tailTarget = Vector3.Slerp(-wheelForward, -contact.velocity.normalized, .45f * strength);
            trail.tailDirection = Vector3.Slerp(trail.tailDirection, tailTarget, 1f - Mathf.Exp(-9f * dt));
            float bend = Mathf.Clamp(Vector3.Dot(trail.tailDirection, axle) * maximumLength / contact.width, -1.4f, 1.4f);
            var renderer = renderers[i] ? renderers[i] : (renderers[i] = CreateRenderer(i));
            float reveal = trail.length / maximumLength;
            meshes[i].Advance(Mathf.Lerp(1.05f, 2.05f, speedBlend) * Mathf.Min(dt, .08f),
                reveal, bend, emitting, Mathf.Lerp(.75f, 1f, strength));
            Vector3 footprint = contact.point + Vector3.ProjectOnPlane(visualContact - contact.point, normal);
            Vector3 origin = footprint - wheelForward * (radius * .32f) + normal * .014f;
            renderer.transform.SetPositionAndRotation(origin, Quaternion.LookRotation(wheelForward, normal));
            renderer.transform.localScale = new Vector3(contact.width, radius, maximumLength);

            Vector3 center = visualContact + normal * radius;
            properties.SetVector(TireCenterRadius, new Vector4(center.x, center.y, center.z, radius));
            properties.SetVector(TireAxle, axle);
            properties.SetVector(SparkMotion, new Vector4(reveal,
                Mathf.Lerp(.60f, 1f, strength * Mathf.Lerp(.5f, 1f, speedBlend)), 0f, 0f));
            renderer.SetPropertyBlock(properties);
            renderer.enabled = true;
        }
    }

    private MeshRenderer CreateRenderer(int index)
    {
        if (properties == null) properties = new MaterialPropertyBlock();
        meshes[index] = new SparkMesh(index);
        var child = new GameObject(index == 0 ? "Front Left Friction Sparks" : "Front Right Friction Sparks")
        {
            hideFlags = HideFlags.DontSave
        };
        child.transform.SetParent(transform, false);
        child.AddComponent<MeshFilter>().sharedMesh = meshes[index].Mesh;
        var renderer = child.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = sparkMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return renderer;
    }

    private sealed class SparkMesh
    {
        private const int Sections = 28;
        private const int StripVertices = (Sections + 1) * 2;
        private const int CrestSlots = 8;
        private const int VertexCount = StripVertices + CrestSlots * 6;
        private readonly Vector3[] vertices = new Vector3[VertexCount];
        private readonly Vector3[] uv = new Vector3[VertexCount];
        private readonly Vector4[] facets = new Vector4[VertexCount];
        private readonly Crest[] crests = new Crest[CrestSlots];
        private readonly int wheel;
        private float untilNext;
        private int nextSlot, serial;
        public readonly Mesh Mesh;

        private struct Crest
        {
            public bool live;
            public float distance, side, shape;
        }

        public SparkMesh(int wheel)
        {
            this.wheel = wheel;
            var triangles = new int[(Sections + CrestSlots) * 6];
            for (int i = 0; i <= Sections; i++)
            {
                float t = i / (float)Sections;
                Vertex(i * 2, 0f, 0f, t, -1f, false);
                Vertex(i * 2 + 1, 0f, 0f, t, 1f, false);
                if (i == Sections) continue;
                int a = i * 2, k = i * 6;
                triangles[k] = a;
                triangles[k + 1] = a + 1;
                triangles[k + 2] = a + 2;
                triangles[k + 3] = a + 1;
                triangles[k + 4] = a + 3;
                triangles[k + 5] = a + 2;
            }
            for (int i = 0; i < CrestSlots * 6; i++)
                triangles[Sections * 6 + i] = StripVertices + i;

            Mesh = new Mesh { name = "Traveling front tire sparks", hideFlags = HideFlags.DontSave };
            Mesh.MarkDynamic();
            Upload();
            Mesh.SetTriangles(triangles, 0, false);
            Mesh.bounds = new Bounds(new Vector3(0f, .36f, -.56f), new Vector3(4f, .76f, 1.30f));
            Reset();
        }

        public void Reset()
        {
            System.Array.Clear(crests, 0, crests.Length);
            untilNext = 0f;
            nextSlot = 0;
            serial = wheel * 3;
        }

        public void Advance(float step, float reveal, float bend, bool emitting, float strength)
        {
            float tailSpan = Mathf.Max(.001f, Mathf.Min(.29f, reveal * .68f));
            for (int i = 0; i <= Sections; i++)
            {
                float t = i / (float)Sections;
                float width = Mathf.Lerp(.23f, .105f, t) * Mathf.Lerp(.54f, 1f, Mathf.Clamp01(t * 12f))
                    * Mathf.Clamp01((reveal - t) / tailSpan);
                float center = bend * t * t;
                vertices[i * 2].x = center - width * (.93f + .13f * Mathf.Sin(t * 27f - 1.5f));
                vertices[i * 2 + 1].x = center + width * (.93f + .13f * Mathf.Sin(t * 27f + 1.5f));
            }

            for (int i = 0; i < crests.Length; i++)
            {
                if (!crests[i].live) continue;
                crests[i].distance += step;
                if (crests[i].distance >= reveal + .055f) crests[i].live = false;
            }
            if (emitting)
            {
                untilNext -= step;
                while (untilNext <= 0f)
                {
                    int id = serial++;
                    float shape = ((id * 7) % 11) / 10f;
                    crests[nextSlot] = new Crest
                    {
                        live = true,
                        distance = .035f - untilNext,
                        side = (id % 2 == 0 ? 1f : -1f) * Mathf.Lerp(.045f, .095f, shape),
                        shape = shape
                    };
                    nextSlot = (nextSlot + 1) % crests.Length;
                    untilNext += Mathf.Lerp(.17f, .24f, shape);
                }
            }
            else untilNext = 0f;

            for (int i = 0; i < crests.Length; i++)
            {
                Crest crest = crests[i];
                float t = crest.distance;
                // Let each crest open up just past the tread, then shrink
                // throughout its travel, not just in the final fade.
                float progress = Mathf.Clamp01(t / Mathf.Max(.001f, reveal));
                float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.035f, .15f, t));
                float size = crest.live
                    ? rise * Mathf.Lerp(1f, .19f, Mathf.Pow(progress, 1.35f))
                    : 0f;
                float life = crest.live
                    ? rise * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, .15f, reveal - t))
                    : 0f;
                // Place the peak between the feet instead of past them, so the
                // silhouette is a broad triangle rather than a long sliver.
                float root = Mathf.Max(0f, t - Mathf.Lerp(.11f, .155f, crest.shape) * size);
                float heel = Mathf.Max(root, Mathf.Min(reveal, t + Mathf.Lerp(.07f, .105f, crest.shape) * size));
                // Attach the feet to the actual strip vertices after bending and
                // tapering, inset from the soft edges even at low speeds.
                float heelCenter = .5f + crest.side * size;
                float rootX = GroundX(root, heelCenter);
                float heelHalfWidth = Mathf.Lerp(.17f, .24f, crest.shape) * size;
                float tipX = GroundX(t, .5f) + crest.side * size;
                float height = Mathf.Lerp(.36f, .57f, crest.shape) * size * strength;
                float anchor = Mathf.Lerp(root, heel, .78f);
                var foot = new Vector2(GroundX(anchor, .5f), anchor);
                int a = StripVertices + i * 6;
                Vertex(a, rootX, 0f, root, 0f, true, life, -1f, foot);
                Vertex(a + 1, GroundX(heel, heelCenter - heelHalfWidth), 0f, heel, 0f, true, life, -1f, foot);
                Vertex(a + 2, tipX, height, t, 1f, true, life, -1f, foot);
                Vertex(a + 3, rootX, 0f, root, 0f, true, life, 1f, foot);
                Vertex(a + 4, tipX, height, t, 1f, true, life, 1f, foot);
                Vertex(a + 5, GroundX(heel, heelCenter + heelHalfWidth), 0f, heel, 0f, true, life, 1f, foot);
            }
            Upload();
        }

        private float GroundX(float t, float across)
        {
            float station = Mathf.Clamp01(t) * Sections;
            int i = Mathf.Min((int)station, Sections - 1);
            float fraction = station - i;
            int left = i * 2;
            return Mathf.Lerp(Mathf.Lerp(vertices[left].x, vertices[left + 2].x, fraction),
                Mathf.Lerp(vertices[left + 1].x, vertices[left + 3].x, fraction), across);
        }

        private void Vertex(int index, float side, float height, float distance, float across, bool spike,
            float life = 0f, float face = 0f, Vector2 foot = default)
        {
            vertices[index] = new Vector3(side, height, -distance);
            uv[index] = new Vector3(distance, across, spike ? 1f : 0f);
            facets[index] = new Vector4(life, face, foot.x, foot.y);
        }

        private void Upload()
        {
            Mesh.SetVertices(vertices, 0, vertices.Length, MeshUpdateFlags.DontRecalculateBounds);
            Mesh.SetUVs(0, uv);
            Mesh.SetUVs(1, facets);
        }
    }

    private void Clear(int index)
    {
        trails[index] = default;
        if (renderers[index] && renderers[index].enabled)
        {
            renderers[index].enabled = false;
            meshes[index].Reset();
        }
    }

    private void Clear()
    {
        for (int i = 0; i < renderers.Length; i++) Clear(i);
    }

    private void OnDisable() => Clear();

    private void OnDestroy()
    {
        foreach (var renderer in renderers)
            if (renderer) Destroy(renderer.gameObject);
        foreach (var mesh in meshes)
            if (mesh != null) Destroy(mesh.Mesh);
    }
}
