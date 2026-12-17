using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class DriftWheelVisual : MonoBehaviour
{
    private static readonly string[] WheelNames = { "FL", "FR", "RL", "RR" };
    private readonly MeshRenderer[] originals = new MeshRenderer[4];
    private readonly bool[] originalEnabled = new bool[4];
    private readonly MeshFilter[] fitted = new MeshFilter[4];
    private readonly float[] radialToWidth = new float[4];
    private readonly Dictionary<(Mesh, float), Mesh> fittedMeshes = new();
    private DriftWheelDefinition definition;
    public int Option { get; private set; }

    public bool Initialize(DriftWheelDefinition source)
    {
        if (definition) return true;
        if (!source || source.designs == null || source.designs.Length != GarageWheels.Count - 1 ||
            !source.mirroredTurbine || source.materials == null || source.materials.Length != 5) return false;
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
            var scale = model.localScale;
            radialToWidth[i] = (scale.x + scale.y) * .5f / scale.z;
            fitted[i] = model.gameObject.AddComponent<MeshFilter>();
            var renderer = model.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = definition.materials;
            renderer.shadowCastingMode = originals[i].shadowCastingMode;
            renderer.receiveShadows = originals[i].receiveShadows;
            renderer.renderingLayerMask = originals[i].renderingLayerMask;
            model.gameObject.SetActive(false);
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
                radialToWidth[i] = Mathf.Round(radius / width * 10000f) / 10000f;
                Mesh source = option == 8 && i % 2 == 1 ? definition.mirroredTurbine : definition.designs[option - 1];
                var key = (source, radialToWidth[i]);
                if (!fittedMeshes.TryGetValue(key, out var mesh))
                {
                    mesh = Instantiate(source);
                    mesh.name = source.name + " / fitted recess";
                    var vertices = mesh.vertices;
                    var anchors = mesh.uv2;
                    for (int v = 0; v < vertices.Length; v++)
                        if (anchors[v].x > .5f)
                            vertices[v].z = .5f - (.5f - vertices[v].z) * radialToWidth[i];
                    mesh.vertices = vertices;
                    mesh.RecalculateNormals();
                    mesh.RecalculateBounds();
                    fittedMeshes.Add(key, mesh);
                }
                fitted[i].sharedMesh = mesh;
            }
            fitted[i].gameObject.SetActive(option != GarageWheels.Factory);
        }
        Option = option;
        return true;
    }

    private void OnDestroy()
    {
        for (int i = 0; i < originals.Length; i++)
        {
            if (originals[i]) originals[i].enabled = originalEnabled[i];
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
