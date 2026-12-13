using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Query copies live in a separate physics scene, so petals can hit the visible
// meshes even when the showcase car's gameplay colliders are disabled.
internal sealed class MenuPetalContacts
{
    private readonly struct Surface
    {
        public readonly MeshRenderer Source;
        public readonly MeshCollider Collider;

        public Surface(MeshRenderer source, MeshCollider collider)
        {
            Source = source;
            Collider = collider;
        }
    }

    private readonly Scene scene;
    private readonly PhysicsScene physics;
    private readonly Dictionary<Transform, List<Surface>> cars = new();
    private readonly Dictionary<Mesh, bool> contactGeometry = new();
    private readonly Collider[] overlaps = new Collider[1];
    private readonly MainMenuController menu;
    private List<Surface> activeCar;
    private Transform currentCar;

    internal MenuPetalContacts(Scene menuScene, Camera view)
    {
        scene = SceneManager.CreateScene("Menu Petal Contacts", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
        physics = scene.GetPhysicsScene();
        foreach (GameObject root in menuScene.GetRootGameObjects())
        {
            if (root.TryGetComponent(out MainMenuController controller)) menu = controller;
            if (root.name is "ShrineGateFenceTogether" or "super gate" or "Street_Lamp" or "Street_Lamp (1)")
                AddGroup(root.transform);
            if (root.name != "Countryside - Blossom Bend") continue;

            AddGroup(root.transform.Find("Curved tarmac"));
            AddGroup(root.transform.Find("Rolling flower verges"));
            AddGroup(root.transform.Find("Segmented far kerb"));
            AddGroup(root.transform.Find("Shrine overlook/Two-tier shrine hall"));
            AddGroup(root.transform.Find("Shrine overlook/Vermilion fence"));
            AddGroup(root.transform.Find("Shrine overlook/Street lamp - left verge"));

            var grove = root.transform.Find("Concept sheet sakura");
            if (grove)
                foreach (Transform tree in grove)
                    if ((tree.position - view.transform.position).sqrMagnitude < 24f * 24f)
                        AddGroup(tree);
        }
        Physics.SyncTransforms();
    }

    private List<Surface> AddGroup(Transform group)
    {
        var surfaces = new List<Surface>();
        if (!group) return surfaces;
        foreach (var renderer in group.GetComponentsInChildren<MeshRenderer>())
        {
            if (!renderer.enabled || !renderer.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh) continue;
            // Shader-expanded ink ribbons have zero-area CPU triangles. They
            // are visible decoration, not surfaces PhysX can cook for petals.
            if (!HasContactSurface(renderer)) continue;
            if (!HasContactGeometry(filter.sharedMesh)) continue;
            var copy = new GameObject(renderer.name) { hideFlags = HideFlags.DontSave };
            SceneManager.MoveGameObjectToScene(copy, scene);
            MatchTransform(renderer.transform, copy.transform);
            var collider = copy.AddComponent<MeshCollider>();
            collider.sharedMesh = filter.sharedMesh;
            surfaces.Add(new Surface(renderer, collider));
        }
        return surfaces;
    }

    private static bool HasContactSurface(MeshRenderer renderer)
    {
        foreach (var material in renderer.sharedMaterials)
            if (material && material.GetTag("MenuPetalContact", false, "") != "Ignore") return true;
        return false;
    }

    private bool HasContactGeometry(Mesh mesh)
    {
        if (contactGeometry.TryGetValue(mesh, out bool valid)) return valid;
        // Do not rely on a material/name alone: old showcase copies can carry
        // an ordinary material on shader-expanded, zero-area ribbon geometry.
        // Imported non-readable physical meshes remain Unity's responsibility.
        if (!mesh.isReadable) return contactGeometry[mesh] = true;
        var vertices = mesh.vertices;
        for (int sub = 0; sub < mesh.subMeshCount; sub++)
        {
            if (mesh.GetTopology(sub) != MeshTopology.Triangles) continue;
            var indices = mesh.GetTriangles(sub);
            for (int i = 0; i + 2 < indices.Length; i += 3)
            {
                Vector3 cross = Vector3.Cross(vertices[indices[i + 1]] - vertices[indices[i]],
                    vertices[indices[i + 2]] - vertices[indices[i]]);
                float area = cross.sqrMagnitude;
                // No fixed world-unit epsilon: FBX bodies can use very small
                // local vertices under large transform scales.
                if (area > 0 && !float.IsInfinity(area) && !float.IsNaN(area))
                    return contactGeometry[mesh] = true;
            }
        }
        return contactGeometry[mesh] = false;
    }

    private static bool MatchTransform(Transform source, Transform copy)
    {
        Vector3 position = source.position;
        Quaternion rotation = source.rotation;
        Vector3 scale = source.lossyScale;
        if (copy.position == position && copy.rotation == rotation && copy.localScale == scale) return false;
        copy.SetPositionAndRotation(position, rotation);
        copy.localScale = scale;
        return true;
    }

    internal bool UpdateShowcase()
    {
        Transform showcase = menu ? menu.displayCar : null;
        bool changed = showcase != currentCar;
        if (changed)
        {
            if (activeCar != null)
                foreach (var surface in activeCar) surface.Collider.gameObject.SetActive(false);
            currentCar = showcase;
            activeCar = null;
            if (currentCar)
            {
                if (!cars.TryGetValue(currentCar, out activeCar))
                {
                    activeCar = AddGroup(currentCar);
                    cars.Add(currentCar, activeCar);
                }
                foreach (var surface in activeCar) surface.Collider.gameObject.SetActive(true);
            }
        }
        if (activeCar != null)
            foreach (var surface in activeCar)
                changed |= MatchTransform(surface.Source.transform, surface.Collider.transform);
        if (changed) Physics.SyncTransforms();
        return changed;
    }

    internal bool IsOccupied(Vector3 center, float radius) =>
        physics.OverlapSphere(center, radius, overlaps, Physics.AllLayers, QueryTriggerInteraction.Ignore) > 0;

    internal bool Sweep(Vector3 start, float radius, Vector3 direction, float distance, out RaycastHit hit) =>
        physics.SphereCast(start, radius, direction, out hit, distance, Physics.AllLayers, QueryTriggerInteraction.Ignore);

    internal Vector3 SurfaceNormal(RaycastHit hit)
    {
        var ray = new Ray(hit.point + hit.normal * .014f, -hit.normal);
        return hit.collider.Raycast(ray, out RaycastHit face, .028f) ? face.normal : hit.normal;
    }

    internal void Dispose()
    {
        if (scene.IsValid() && scene.isLoaded)
            SceneManager.UnloadSceneAsync(scene);
    }
}
