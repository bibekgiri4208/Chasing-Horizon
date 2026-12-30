using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
[RequireComponent(typeof(ArcadeCarController))]
[DefaultExecutionOrder(25)]
public sealed class TireSkidMarks : MonoBehaviour
{
    [Header("Drift detection")]
    [SerializeField, Min(1f)] private float minimumSpeedKmh = 12f;
    [SerializeField, Range(1f, 45f)] private float startSlipAngle = 12f;
    [SerializeField, Range(0f, 45f)] private float endSlipAngle = 7f;
    [SerializeField, Min(0.1f)] private float minimumLateralSpeed = 1.5f;
    [SerializeField] private LayerMask markableLayers = ~0;
    [SerializeField] private bool markTerrain;

    [Header("Rubber trails")]
    [SerializeField] private Material markMaterial;
    [SerializeField, Range(0.5f, 1.5f)] private float widthScale = 0.9f;
    [SerializeField, Min(1f)] private float lifetime = 35f;
    [SerializeField, Min(0.1f)] private float fadeDuration = 8f;
    [SerializeField, Range(128, 8192)] private int maximumSegments = 4096;
    [SerializeField, Min(0.02f)] private float sampleDistance = 0.12f;
    [SerializeField, Min(0.2f)] private float maximumGap = 1.5f;
    [SerializeField, Range(0.001f, 0.02f)] private float surfaceOffset = 0.006f;

    private sealed class Stroke
    {
        public bool hasPoint, hasEdges;
        public Vector3 point, normal, left, right, direction;
        public Collider surface;
        public float time, distance, alpha;
        public int lastSegment = -1;
        public uint lastSerial;
    }

    // Match the controller's wheel order: front left/right, rear left/right.
    private readonly Stroke[] strokes = { new Stroke(), new Stroke(), new Stroke(), new Stroke() };
    private ArcadeCarController car;
    private GameObject marksObject;
    private Mesh mesh;
    private Vector3[] vertices;
    private Vector2[] coordinates, birthTimes;
    private Color32[] colors;
    private uint[] serials;
    private int capacity, nextSegment, resetRevision;
    private uint serial;
    private bool dirty;

    private void Awake()
    {
        car = GetComponent<ArcadeCarController>();
        resetRevision = car.ResetRevision;
    }

    private void FixedUpdate()
    {
        if (car == null || !car.isActiveAndEnabled || car.ResetRevision != resetRevision)
        {
            BreakStrokes();
            if (car != null) resetRevision = car.ResetRevision;
            return;
        }
        for (int i = 0; i < strokes.Length; i++)
        {
            Stroke stroke = strokes[i];
            if (!car.TryGetWheelContact(i, out ArcadeCarController.WheelContact contact)
                || car.Water?.Submerged(i) == true || !CanMark(contact))
            {
                EndStroke(stroke);
                continue;
            }
            Vector3 forward = Vector3.ProjectOnPlane(car.transform.forward, contact.normal).normalized;
            Vector3 right = Vector3.Cross(contact.normal, forward);
            float longitudinal = Mathf.Abs(Vector3.Dot(contact.velocity, forward));
            float lateral = Mathf.Abs(Vector3.Dot(contact.velocity, right));
            float angle = Mathf.Atan2(lateral, Mathf.Max(0.5f, longitudinal)) * Mathf.Rad2Deg;
            bool sliding = angle >= (stroke.hasPoint ? endSlipAngle : startSlipAngle)
                && lateral >= minimumLateralSpeed * (stroke.hasPoint ? 0.65f : 1f);
            // The handbrake mechanically locks the rear wheels in the controller.
            // It can leave rubber in a straight slide too, but never at rest.
            bool lockedRearWheel = i >= 2 && car.IsHandbraking;
            if (!sliding && !lockedRearWheel)
            {
                EndStroke(stroke);
                continue;
            }
            float strength = Mathf.InverseLerp(minimumLateralSpeed, minimumLateralSpeed + 4f, lateral);
            if (lockedRearWheel) strength = Mathf.Max(strength, 0.65f);
            Sample(stroke, contact, Mathf.Lerp(0.35f, 0.95f, strength));
        }
    }

    private bool CanMark(ArcadeCarController.WheelContact contact)
    {
        return contact.surface != null && contact.surface.attachedRigidbody == null
            && (markTerrain || !(contact.surface is TerrainCollider))
            && (markableLayers.value & (1 << contact.surface.gameObject.layer)) != 0
            && contact.load > 1f && contact.velocity.sqrMagnitude >= Mathf.Pow(minimumSpeedKmh / 3.6f, 2f);
    }

    private void Seed(Stroke stroke, ArcadeCarController.WheelContact contact)
    {
        stroke.hasPoint = true;
        stroke.point = contact.point;
        stroke.normal = contact.normal;
        stroke.surface = contact.surface;
        stroke.time = Time.time;
        stroke.distance = stroke.alpha = 0f;
    }

    private void Sample(Stroke stroke, ArcadeCarController.WheelContact contact, float alpha)
    {
        if (!stroke.hasPoint)
        {
            Seed(stroke, contact);
            return;
        }
        Vector3 delta = contact.point - stroke.point;
        float distance = delta.magnitude;
        if (contact.surface != stroke.surface || distance > maximumGap
            || Vector3.Dot(contact.normal, stroke.normal) < 0.8f || Time.time - stroke.time > 0.25f)
        {
            EndStroke(stroke);
            Seed(stroke, contact);
            return;
        }
        if (distance < sampleDistance)
            return;
        Vector3 direction = Vector3.ProjectOnPlane(delta, contact.normal).normalized;
        if (direction.sqrMagnitude < 0.5f || (stroke.hasEdges && Vector3.Dot(direction, stroke.direction) < 0.25f))
        {
            EndStroke(stroke);
            Seed(stroke, contact);
            return;
        }
        Vector3 side = Vector3.Cross(contact.normal, direction).normalized * (contact.width * widthScale * 0.5f);
        Vector3 center = contact.point + contact.normal * surfaceOffset;
        Vector3 left = center - side, right = center + side;
        if (!stroke.hasEdges)
        {
            Vector3 previousSide = Vector3.ProjectOnPlane(side, stroke.normal).normalized * side.magnitude;
            Vector3 previousCenter = stroke.point + stroke.normal * surfaceOffset;
            stroke.left = previousCenter - previousSide;
            stroke.right = previousCenter + previousSide;
        }
        if (!EnsureMesh()) return;
        int segment = nextSegment;
        int start = segment * 4;
        vertices[start] = stroke.left;
        vertices[start + 1] = stroke.right;
        vertices[start + 2] = left;
        vertices[start + 3] = right;
        coordinates[start] = new Vector2(0f, stroke.distance);
        coordinates[start + 1] = new Vector2(1f, stroke.distance);
        coordinates[start + 2] = new Vector2(0f, stroke.distance + distance);
        coordinates[start + 3] = new Vector2(1f, stroke.distance + distance);
        birthTimes[start] = birthTimes[start + 1] = new Vector2(stroke.time, 0f);
        birthTimes[start + 2] = birthTimes[start + 3] = new Vector2(Time.time, 0f);
        colors[start] = colors[start + 1] = new Color(1f, 1f, 1f, stroke.alpha);
        colors[start + 2] = colors[start + 3] = new Color(1f, 1f, 1f, alpha);
        serials[segment] = ++serial;
        stroke.lastSegment = segment;
        stroke.lastSerial = serial;
        nextSegment = (segment + 1) % capacity;
        dirty = true;
        stroke.point = contact.point;
        stroke.normal = contact.normal;
        stroke.left = left;
        stroke.right = right;
        stroke.direction = direction;
        stroke.distance += distance;
        stroke.time = Time.time;
        stroke.alpha = alpha;
        stroke.hasEdges = true;
    }

    private bool EnsureMesh()
    {
        if (mesh != null) return true;
        if (markMaterial == null)
        {
            Debug.LogWarning("Assign a tyre mark material to enable drift trails.", this);
            enabled = false;
            return false;
        }
        capacity = Mathf.Clamp(maximumSegments, 128, 8192);
        vertices = new Vector3[capacity * 4];
        coordinates = new Vector2[vertices.Length];
        birthTimes = new Vector2[vertices.Length];
        colors = new Color32[vertices.Length];
        serials = new uint[capacity];
        var triangles = new int[capacity * 6];
        for (int i = 0; i < capacity; i++)
        {
            int vertex = i * 4, triangle = i * 6;
            triangles[triangle] = vertex;
            triangles[triangle + 1] = vertex + 2;
            triangles[triangle + 2] = vertex + 1;
            triangles[triangle + 3] = vertex + 2;
            triangles[triangle + 4] = vertex + 3;
            triangles[triangle + 5] = vertex + 1;
        }
        mesh = new Mesh { name = "Drift tyre marks (bounded ring)" };
        mesh.MarkDynamic();
        mesh.vertices = vertices;
        mesh.uv = coordinates;
        mesh.uv2 = birthTimes;
        mesh.colors32 = colors;
        mesh.triangles = triangles;
        marksObject = new GameObject("Tyre Marks - " + name) { hideFlags = HideFlags.DontSave };
        SceneManager.MoveGameObjectToScene(marksObject, gameObject.scene);
        marksObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = marksObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = markMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        var properties = new MaterialPropertyBlock();
        properties.SetFloat("_Lifetime", lifetime);
        properties.SetFloat("_FadeDuration", Mathf.Min(fadeDuration, lifetime));
        renderer.SetPropertyBlock(properties);
        return true;
    }

    private void LateUpdate()
    {
        if (!dirty || mesh == null) return;
        mesh.vertices = vertices;
        mesh.uv = coordinates;
        mesh.uv2 = birthTimes;
        mesh.colors32 = colors;
        mesh.RecalculateBounds();
        dirty = false;
    }

    private void EndStroke(Stroke stroke)
    {
        // Soft trail end, guarded against this ring slot having been reused.
        if (stroke.lastSegment >= 0 && serials != null && serials[stroke.lastSegment] == stroke.lastSerial)
        {
            int end = stroke.lastSegment * 4 + 2;
            colors[end].a = colors[end + 1].a = 0;
            dirty = true;
        }
        stroke.hasPoint = stroke.hasEdges = false;
        stroke.surface = null;
        stroke.lastSegment = -1;
    }

    private void BreakStrokes()
    {
        foreach (Stroke stroke in strokes) EndStroke(stroke);
    }

    public void ClearForOriginShift()
    {
        BreakStrokes();
        if (colors == null) return;
        System.Array.Clear(colors, 0, colors.Length);
        dirty = true;
    }

    private void OnDisable()
    {
        BreakStrokes();
        LateUpdate(); // Existing world-space marks can finish fading on their own.
    }

    private void OnDestroy()
    {
        if (Application.isPlaying)
        {
            if (marksObject != null) Destroy(marksObject);
            if (mesh != null) Destroy(mesh);
        }
        else
        {
            if (marksObject != null) DestroyImmediate(marksObject);
            if (mesh != null) DestroyImmediate(mesh);
        }
    }

    private void OnValidate()
    {
        endSlipAngle = Mathf.Min(endSlipAngle, startSlipAngle);
        fadeDuration = Mathf.Clamp(fadeDuration, 0.1f, lifetime);
        maximumGap = Mathf.Max(maximumGap, sampleDistance * 2f);
    }
}
