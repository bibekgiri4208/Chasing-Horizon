using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class DriftWheelVisual : MonoBehaviour
{
    private static readonly string[] WheelNames = { "FL", "FR", "RL", "RR" };
    private readonly MeshRenderer[] originals = new MeshRenderer[4];
    private readonly bool[] originalEnabled = new bool[4];
    private readonly MeshFilter[] fitted = new MeshFilter[4];
    private readonly GameObject[] barrels = new GameObject[4];
    private readonly DriftWheelDefinition.FactoryFit[] profiles = new DriftWheelDefinition.FactoryFit[4];
    private readonly float[] hubPlanes = new float[4], axialScales = new float[4];
    private readonly Dictionary<(Mesh, float, float, float, float, Mesh), Mesh> fittedMeshes = new();
    private DriftWheelDefinition definition;
    public int Option { get; private set; }

    public bool Initialize(DriftWheelDefinition source)
    {
        if (definition) return true;
        if (!source || source.designs == null || source.designs.Length != GarageWheels.Count - 1 ||
            !source.mirroredTurbine || source.materials == null || source.materials.Length != 5 ||
            source.factoryFits == null) return false;
        foreach (var mesh in source.designs) if (!mesh) return false;
        foreach (var material in source.materials) if (!material) return false;
        // Validate all four mounts before changing anything. Different imports
        // use different axle axes and off-centre mesh origins.
        var rims = new MeshFilter[4];
        for (int i = 0; i < rims.Length; i++)
        {
            var wheel = transform.Find(WheelNames[i]);
            if (!wheel) return false;
            foreach (var filter in wheel.GetComponentsInChildren<MeshFilter>(true))
                if (filter.name == "WheelsBase" || filter.name.StartsWith("RIM_"))
                {
                    rims[i] = filter;
                    break;
                }
            if (!rims[i] || !rims[i].sharedMesh || !rims[i].GetComponent<MeshRenderer>()) return false;
            foreach (var profile in source.factoryFits)
                if (profile != null && profile.sourceRim == rims[i].sharedMesh && profile.barrel)
                { profiles[i] = profile; break; }
            if (profiles[i] == null)
            {
                Debug.LogError("Missing measured factory rim profile for " + rims[i].sharedMesh.name, this);
                return false;
            }
        }
        definition = source;
        for (int i = 0; i < rims.Length; i++)
        {
            var rim = rims[i];
            originals[i] = rim.GetComponent<MeshRenderer>();
            originalEnabled[i] = originals[i].enabled;
            var bounds = rim.sharedMesh.bounds;
            Vector3 size = bounds.size;
            int axis = size.x <= size.y && size.x <= size.z ? 0 : size.y <= size.z ? 1 : 2;
            var model = new GameObject("Equipped drift rim").transform;
            model.gameObject.layer = rim.gameObject.layer;
            model.SetParent(rim.transform, false);
            model.localPosition = bounds.center;
            // Fit inside the original rim envelope, not the tire envelope.
            // Parent inheritance preserves every kit's offset, scale and camber.
            model.localRotation = axis == 0 ? Quaternion.Euler(0, 90, 0) :
                axis == 1 ? Quaternion.Euler(90, 0, 0) : Quaternion.identity;
            Vector3 outward = transform.right * (i % 2 == 0 ? -1 : 1);
            if (Vector3.Dot(rim.transform.TransformVector(model.localRotation * Vector3.forward), outward) < 0f)
                model.localRotation *= Quaternion.Euler(0, 180, 0);
            model.localScale = axis == 0 ? new Vector3(size.z * .5f, size.y * .5f, size.x) :
                axis == 1 ? new Vector3(size.x * .5f, size.z * .5f, size.y) :
                new Vector3(size.x * .5f, size.y * .5f, size.z);
            fitted[i] = model.gameObject.AddComponent<MeshFilter>();
            var renderer = model.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = definition.materials;
            renderer.shadowCastingMode = originals[i].shadowCastingMode;
            renderer.receiveShadows = originals[i].receiveShadows;
            renderer.renderingLayerMask = originals[i].renderingLayerMask;
            model.gameObject.SetActive(false);
            // Keep the original tire-contact bead, rolled lip, inner barrel,
            // source UVs and ambient shading. Replace only the center design.
            var barrel = new GameObject("Factory rim barrel").transform;
            barrel.gameObject.layer = rim.gameObject.layer;
            barrel.SetParent(rim.transform, false);
            barrel.SetLocalPositionAndRotation(profiles[i].center, profiles[i].rotation);
            barrel.localScale = profiles[i].scale;
            barrel.gameObject.AddComponent<MeshFilter>().sharedMesh = profiles[i].barrel;
            var barrelRenderer = barrel.gameObject.AddComponent<MeshRenderer>();
            barrelRenderer.sharedMaterials = originals[i].sharedMaterials;
            barrelRenderer.shadowCastingMode = originals[i].shadowCastingMode;
            barrelRenderer.receiveShadows = originals[i].receiveShadows;
            barrelRenderer.renderingLayerMask = originals[i].renderingLayerMask;
            barrels[i] = barrel.gameObject;
            barrels[i].SetActive(false);
        }
        return true;
    }

    public bool SetOption(int option)
    {
        if (!definition) return false;
        option = GarageWheels.Clamp(option);
        for (int i = 0; i < fitted.Length; i++)
        {
            originals[i].enabled = option == GarageWheels.Factory && originalEnabled[i];
            if (option != GarageWheels.Factory)
            {
                Vector3 scale = fitted[i].transform.localScale;
                Transform mount = fitted[i].transform.parent;
                Quaternion rotation = fitted[i].transform.localRotation;
                float radius = (mount.TransformVector(rotation * Vector3.right).magnitude * scale.x +
                    mount.TransformVector(rotation * Vector3.up).magnitude * scale.y) * .5f;
                float width = mount.TransformVector(rotation * Vector3.forward).magnitude * scale.z;
                var profile = profiles[i];
                float radiusScale = profile.faceRadiusScale;
                float ratio = radius / width * radiusScale;
                float sourceHub = .5f - GarageWheels.HubRecess(option);
                float concavity = .48f - sourceHub;
                // Retain the approved design depth and thickness, but restore
                // the earlier outward attachment just behind the outer lip.
                // The factory lip, barrel, material and tire stay untouched.
                float maximumSpan = profile.maximumConnectionPlane - profile.minimumHubPlane;
                float axialScale = Mathf.Min(ratio, maximumSpan / Mathf.Max(.001f, concavity));
                axialScale = Mathf.Round(axialScale * 10000f) / 10000f;
                float hubPlane = .5f - GarageWheels.HubRecess(option) * axialScale;
                float outerRadiusScale = profile.outerFaceRadiusScale > 0 ? profile.outerFaceRadiusScale : radiusScale;
                hubPlanes[i] = hubPlane;
                axialScales[i] = axialScale;
                Mesh source = option == 8 && i % 2 == 1 ? definition.mirroredTurbine : definition.designs[option - 1];
                var key = (source, axialScale, hubPlane, radiusScale, outerRadiusScale, profile.sourceRim);
                if (!fittedMeshes.TryGetValue(key, out var mesh))
                {
                    mesh = FitFace(source, sourceHub, axialScale, hubPlane, radiusScale, outerRadiusScale);
                    fittedMeshes.Add(key, mesh);
                }
                fitted[i].sharedMesh = mesh;
            }
            fitted[i].gameObject.SetActive(option != GarageWheels.Factory);
            barrels[i].SetActive(option != GarageWheels.Factory);
        }
        Option = option;
        return true;
    }

    public DriftWheelDefinition.FactoryFit FactoryProfile(int index) => profiles[index];
    public float FittedHubPlane(int index) => hubPlanes[index];
    public float FittedAxialScale(int index) => axialScales[index];

    private static Mesh FitFace(Mesh source, float sourceHub, float axialScale, float hubPlane,
        float radiusScale, float outerRadiusScale)
    {
        var sourceVertices = source.vertices;
        var sourceUV = source.uv;
        var sourceAnchors = source.uv2;
        var vertices = new List<Vector3>();
        var uv = new List<Vector2>();
        var map = new Dictionary<int, int>();
        int Add(int v)
        {
            if (map.TryGetValue(v, out int index)) return index;
            index = vertices.Count;
            map.Add(v, index);
            var p = sourceVertices[v];
            // Seat only the outer attachment ends against the retained lip's
            // opening; do not leave a gap where the barrel flares outward.
            float radialScale = Mathf.Lerp(radiusScale, outerRadiusScale,
                Mathf.InverseLerp(.84f, .92f, new Vector2(p.x, p.y).magnitude));
            vertices.Add(new Vector3(p.x * radialScale, p.y * radialScale,
                hubPlane + (p.z - sourceHub) * axialScale));
            uv.Add(sourceUV[v]);
            return index;
        }
        var mesh = new Mesh { name = source.name + " / factory-seated face" };
        var submeshes = new List<int>[source.subMeshCount];
        for (int sub = 0; sub < submeshes.Length; sub++)
        {
            var indices = source.GetTriangles(sub);
            submeshes[sub] = new List<int>();
            for (int t = 0; t < indices.Length; t += 3)
            {
                // Generic inspection barrels do not render on a car: use the
                // measured factory shell instead, so no doubled outer ring.
                if (sourceAnchors[indices[t]].x < .5f) continue;
                for (int j = 0; j < 3; j++) submeshes[sub].Add(Add(indices[t + j]));
            }
        }
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uv);
        mesh.subMeshCount = submeshes.Length;
        for (int sub = 0; sub < submeshes.Length; sub++) mesh.SetTriangles(submeshes[sub], sub);
        mesh.RecalculateNormals();
        SmoothRimWalls(mesh, vertices, submeshes);
        mesh.RecalculateBounds();
        return mesh;
    }

    // Templates use separate triangle corners. Smooth only constant-radius
    // walls about the axle, leaving bevels, spoke edges and lug wells sharp.
    private static void SmoothRimWalls(Mesh mesh, List<Vector3> vertices, List<int>[] submeshes)
    {
        var normals = mesh.normals;
        foreach (var indices in submeshes)
        {
            for (int i = 0; i < indices.Count; i += 3)
            {
                int a = indices[i], b = indices[i + 1], c = indices[i + 2];
                Vector3 n = normals[a];
                if (Mathf.Abs(n.z) > .001f) continue;
                Vector2 ra = vertices[a], rb = vertices[b], rc = vertices[c];
                float radius = ra.magnitude;
                if (radius < .001f || Mathf.Abs(rb.magnitude - radius) > .0001f || Mathf.Abs(rc.magnitude - radius) > .0001f)
                    continue;
                Vector2 axis = n;
                float radial = Vector2.Dot(axis, ra) / radius;
                if (Mathf.Abs(radial) < .94f) continue;
                float sign = Mathf.Sign(radial);
                normals[a] = ra * (sign / radius);
                normals[b] = rb.normalized * sign;
                normals[c] = rc.normalized * sign;
            }
        }
        mesh.SetNormals(normals);
    }

    private void OnDestroy()
    {
        for (int i = 0; i < originals.Length; i++)
        {
            if (originals[i]) originals[i].enabled = originalEnabled[i];
            if (barrels[i])
            {
                if (Application.isPlaying) Destroy(barrels[i]);
                else DestroyImmediate(barrels[i]);
            }
            if (!fitted[i]) continue;
            if (Application.isPlaying) Destroy(fitted[i].gameObject);
            else DestroyImmediate(fitted[i].gameObject);
        }
        foreach (var mesh in fittedMeshes.Values)
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        fittedMeshes.Clear();
    }
}
