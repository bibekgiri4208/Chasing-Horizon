using UnityEngine;

// A cheap, planted trigger until a car touches it. Only struck posts enter the
// dynamic simulation; debris belongs to its streamed chunk and has a short life.
[DisallowMultipleComponent]
public sealed class AlpineRoadsidePost : MonoBehaviour
{
    private Mesh sharedGeometry;
    private Rigidbody body;
    private BoxCollider shape;
    private AudioClip impactSound;
    public bool IsKnockedOver { get; private set; }

    public void Initialize(Mesh geometry, Material material, AudioClip hitSound = null)
    {
        sharedGeometry = geometry;
        impactSound = hitSound;
        gameObject.AddComponent<MeshFilter>().sharedMesh = geometry;
        var renderer = gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        var properties = new MaterialPropertyBlock();
        properties.SetColor("_OutlineColor", Color.black);
        properties.SetFloat("_OutlinePixels", 2.25f);
        renderer.SetPropertyBlock(properties);
        if (!Application.isPlaying) return;

        shape = gameObject.AddComponent<BoxCollider>();
        shape.center = Vector3.up * .41f;
        shape.size = new Vector3(.12f, .82f, .12f);
        shape.isTrigger = true;
        body = gameObject.AddComponent<Rigidbody>();
        body.mass = 3f;
        body.isKinematic = true;
        body.useGravity = false;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
    }

    public bool UsesSharedMesh(Mesh mesh) => mesh && mesh == sharedGeometry;

    private void OnTriggerEnter(Collider other) => TryKnockOver(other);
    private void OnTriggerStay(Collider other) => TryKnockOver(other);

    private void TryKnockOver(Collider other)
    {
        if (IsKnockedOver || !body || !other.attachedRigidbody) return;
        var carBody = other.attachedRigidbody;
        if (carBody.isKinematic || !carBody.TryGetComponent<ArcadeCarController>(out _)) return;
        Vector3 velocity = carBody.GetPointVelocity(transform.position + Vector3.up * .4f);
        Vector3 horizontal = Vector3.ProjectOnPlane(velocity, Vector3.up);
        if (horizontal.sqrMagnitude < .16f) return;

        IsKnockedOver = true;
        PlayImpact(horizontal.magnitude);
        shape.isTrigger = false;
        body.isKinematic = false;
        body.useGravity = true;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        // Yield without acting as a fixed barrier or catching the car chassis.
        foreach (var carShape in carBody.GetComponentsInChildren<Collider>())
            Physics.IgnoreCollision(shape, carShape);
        body.linearVelocity = Vector3.ClampMagnitude(horizontal * .65f, 22f) + Vector3.up * 1.6f;
        body.angularVelocity = Vector3.Cross(Vector3.up, horizontal.normalized) * 9f + Vector3.up * 2f;
        var renderer = GetComponent<MeshRenderer>();
        var properties = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(properties);
        properties.SetFloat("_DetailedGround", 0); // Flying debris can leave the detailed tile window.
        renderer.SetPropertyBlock(properties);
        Destroy(gameObject, 8f);
    }

    private void PlayImpact(float speed)
    {
        if (!impactSound) return;
        // Keep the sound at the strike, not attached to the flying post. The
        // road-chunk parent still carries it through floating-origin shifts.
        var emitter = new GameObject("Pole Impact Sound");
        emitter.transform.SetParent(transform.parent, false);
        emitter.transform.position = shape.bounds.center;
        var source = emitter.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.clip = impactSound;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.minDistance = 6f; // Clearly audible from the player's chase camera.
        source.maxDistance = 30f;
        source.dopplerLevel = 0f;
        source.priority = 48;
        source.bypassReverbZones = true;
        source.ignoreListenerPause = false;
        source.ignoreListenerVolume = false;
        source.volume = Mathf.Lerp(.25f, .85f, Mathf.InverseLerp(.4f, 20f, speed));
        source.pitch = Mathf.Lerp(1.08f, .94f, Mathf.InverseLerp(.4f, 25f, speed));
        source.Play();
        Destroy(emitter, impactSound.length / source.pitch + .05f);
    }
}
