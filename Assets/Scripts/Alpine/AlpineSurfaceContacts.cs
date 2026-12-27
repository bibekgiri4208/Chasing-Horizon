using System.Collections.Concurrent;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using Unity.Collections;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    private readonly ConcurrentDictionary<EntityId, Vector3[]> surfaceContactNormals =
        new ConcurrentDictionary<EntityId, Vector3[]>();
    private BoxCollider contactChassis;
    private EntityId contactChassisId;
    private bool surfaceContactsEnabled, previousModifiableContacts;
    private long correctedSurfaceEdges;
    private readonly Stack<List<Vector3>> contactVertexBuffers = new Stack<List<Vector3>>();
    private readonly Stack<List<int>> contactIndexBuffers = new Stack<List<int>>();

    public long CorrectedSurfaceEdges => Interlocked.Read(ref correctedSurfaceEdges);

    private void EnableSurfaceContacts()
    {
        DisableSurfaceContacts();
        if (!driver || !driver.TryGetComponent(out contactChassis)) return;
        contactChassisId = contactChassis.GetEntityId();
        previousModifiableContacts = contactChassis.hasModifiableContacts;
        contactChassis.hasModifiableContacts = true;
        surfaceContactsEnabled = true;
        Physics.ContactModifyEvent += ModifySurfaceContacts;
        Physics.ContactModifyEventCCD += ModifySurfaceContactsCCD;
    }

    private void DisableSurfaceContacts()
    {
        if (surfaceContactsEnabled)
        {
            Physics.ContactModifyEvent -= ModifySurfaceContacts;
            Physics.ContactModifyEventCCD -= ModifySurfaceContactsCCD;
            if (contactChassis) contactChassis.hasModifiableContacts = previousModifiableContacts;
        }
        surfaceContactsEnabled = false;
        contactChassis = null;
        surfaceContactNormals.Clear();
    }

    private void RegisterSurfaceContacts(GameObject root)
    {
        Drain(RegisterSurfaceContactSteps(root));
    }

    private IEnumerator RegisterSurfaceContactSteps(GameObject root)
    {
        if (!surfaceContactsEnabled) yield break;
        var vertices=contactVertexBuffers.Count>0?contactVertexBuffers.Pop():new List<Vector3>(32768);
        var triangles=contactIndexBuffers.Count>0?contactIndexBuffers.Pop():new List<int>(32768);
        try
        {
        var colliders = root.GetComponentsInChildren<MeshCollider>(true);
        for (int index = 0; index < colliders.Length; index++)
        {
            var collider = colliders[index];
            if (bakedTouge) StartupProgress = .82f + .16f * index / colliders.Length;
            else if (bakedSpawn && root == bakedSpawn.gameObject) StartupProgress = .86f + .10f * index / colliders.Length;
            streamingOperation="Contact mesh readback";
            Mesh mesh = collider.sharedMesh;
            if (!mesh || !mesh.isReadable || collider.attachedRigidbody) continue;
            mesh.GetVertices(vertices); mesh.GetTriangles(triangles,0);
            var normals = new Vector3[triangles.Count / 3];
            Matrix4x4 normalMatrix = collider.transform.localToWorldMatrix.inverse.transpose;
            yield return null;
            for (int i = 0; i < triangles.Count; i += 3)
            {
                streamingOperation="Contact face normals";
                Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
                normals[i / 3] = normalMatrix.MultiplyVector(Vector3.Cross(b - a, c - a)).normalized;
                if ((i/3&255)==255) yield return null;
            }
            surfaceContactNormals[collider.GetEntityId()] = normals;
        }
        }
        finally
        {
            vertices.Clear();triangles.Clear();
            contactVertexBuffers.Push(vertices);contactIndexBuffers.Push(triangles);
        }
    }

    private void UnregisterSurfaceContacts(GameObject root)
    {
        if (surfaceContactNormals.IsEmpty) return;
        foreach (var collider in root.GetComponentsInChildren<MeshCollider>(true))
            surfaceContactNormals.TryRemove(collider.GetEntityId(), out _);
    }

    private void ModifySurfaceContacts(PhysicsScene scene, NativeArray<ModifiableContactPair> pairs) =>
        CorrectSurfaceContacts(pairs, false);

    private void ModifySurfaceContactsCCD(PhysicsScene scene, NativeArray<ModifiableContactPair> pairs) =>
        CorrectSurfaceContacts(pairs, true);

    private void CorrectSurfaceContacts(NativeArray<ModifiableContactPair> pairs, bool ccd)
    {
        // May run on a physics worker. Only use immutable managed face data,
        // the concurrent lookup, and Unity's thread-safe contact-pair API here.
        foreach (var pair in pairs)
        {
            // Unity places a non-convex mesh in the second slot of the pair.
            if (pair.colliderEntityId != contactChassisId ||
                !surfaceContactNormals.TryGetValue(pair.otherColliderEntityId, out var normals)) continue;
            for (int i = 0; i < pair.contactCount; i++)
            {
                uint face = pair.GetFaceIndex(i);
                if (face >= normals.Length ||
                    !TryCorrectContactNormal(normals[face], pair.GetNormal(i), ccd, out Vector3 normal)) continue;
                pair.SetNormal(i, normal);
                Interlocked.Increment(ref correctedSurfaceEdges);
            }
        }
    }

    private static bool TryCorrectContactNormal(Vector3 faceNormal, Vector3 solverNormal, bool ccd, out Vector3 normal)
    {
        // Correct a false sideways mesh-edge normal, not a real wall or cliff.
        // Keep the contact itself so the chassis still collides with the floor.
        // CCD modification normals are inverted by Unity after this callback.
        normal = ccd ? -faceNormal : faceNormal;
        return faceNormal.y >= .75f && Mathf.Abs(Vector3.Dot(solverNormal, normal)) < .65f;
    }
}
