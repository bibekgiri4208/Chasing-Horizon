using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class CarEngineShowcase : MonoBehaviour
{
    private sealed class Panel
    {
        public MeshFilter filter;
        public Mesh original;
        public Transform pivot;
    }

    private readonly List<Panel> panels = new();
    private readonly List<GameObject> generated = new();
    private EngineBayDefinition definition;
    private GameObject stock, turbo;
    private bool opening;
    private float openness;

    public bool IsOpen => opening;
    public Vector3 FocusPoint => transform.TransformPoint(definition
        ? new Vector3(definition.opening.center.x, definition.engineHeight, definition.opening.center.z) : Vector3.zero);
    public Vector3 ViewDirection => transform.TransformDirection(
        new Vector3(1.25f, 1.55f, definition && definition.car == GarageCar.Porsche911 ? -1.8f : 1.8f).normalized);

    public void Open(GarageCar car, int kit, int engine)
    {
        string path = $"Garage/Engines/{car}-{kit}";
        var next = Resources.Load<EngineBayDefinition>(path);
        if (!next)
        {
            Debug.LogWarning("Missing showroom engine bay: " + path, this);
            return;
        }
        if (definition != next)
        {
            Restore();
            definition = next;
            Build();
        }
        opening = true;
        enabled = true;
        if (stock) stock.transform.parent.gameObject.SetActive(true);
        SetEngine(engine);
    }

    private void Build()
    {
        // Snapshot first: generated hood meshes must not be partitioned again.
        var filters = GetComponentsInChildren<MeshFilter>(false);
        foreach (var filter in filters)
        {
            if (!filter.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.enabled) continue;
            var part = System.Array.Find(definition.parts, p => p.source == filter.sharedMesh);
            if (part == null) continue;
            var pivot = new GameObject("Showroom hood hinge").transform;
            pivot.SetParent(transform, false);
            pivot.localPosition = definition.hinge;
            generated.Add(pivot.gameObject);
            var lifted = new GameObject("Opening " + renderer.name, typeof(MeshFilter), typeof(MeshRenderer));
            lifted.layer = filter.gameObject.layer;
            lifted.transform.SetParent(filter.transform, false);
            lifted.GetComponent<MeshFilter>().sharedMesh = part.hood;
            var hoodRenderer = lifted.GetComponent<MeshRenderer>();
            hoodRenderer.sharedMaterials = renderer.sharedMaterials;
            hoodRenderer.shadowCastingMode = renderer.shadowCastingMode;
            hoodRenderer.receiveShadows = renderer.receiveShadows;
            var properties = new MaterialPropertyBlock();
            for (int i = 0; i < renderer.sharedMaterials.Length; i++)
            {
                renderer.GetPropertyBlock(properties, i);
                hoodRenderer.SetPropertyBlock(properties, i);
            }
            if (part.underside && definition.hoodLiner)
            {
                var liner = new GameObject("Hood underside", typeof(MeshFilter), typeof(MeshRenderer));
                liner.layer = filter.gameObject.layer;
                liner.transform.SetParent(lifted.transform, false);
                liner.GetComponent<MeshFilter>().sharedMesh = part.underside;
                var materials = new Material[part.underside.subMeshCount];
                for (int i = 0; i < materials.Length; i++) materials[i] = definition.hoodLiner;
                liner.GetComponent<MeshRenderer>().sharedMaterials = materials;
            }
            lifted.transform.SetParent(pivot, true);
            panels.Add(new Panel {
                filter = filter, original = filter.sharedMesh, pivot = pivot
            });
            filter.sharedMesh = part.openBody;
        }
        var bay = new GameObject("Showroom engine bay").transform;
        bay.SetParent(transform, false);
        generated.Add(bay.gameObject);
        // Models are authored inside a unit box, with their tops at y = 0.
        bay.localPosition = new Vector3(definition.opening.center.x, definition.engineHeight - .025f,
            definition.opening.center.z);
        bay.localScale = new Vector3(definition.opening.size.x * .96f,
            definition.opening.size.z * .70f, definition.opening.size.z * .96f);
        stock = Instantiate(definition.defaultEngine, bay, false);
        turbo = Instantiate(definition.turboEngine, bay, false);
        foreach (var child in bay.GetComponentsInChildren<Transform>(true))
            child.gameObject.layer = gameObject.layer;
        stock.name = "Default engine";
        turbo.name = "Turbo engine";
    }

    public void SetEngine(int option)
    {
        if (stock) stock.SetActive(GarageEngines.Clamp(option) == GarageEngines.Default);
        if (turbo) turbo.SetActive(GarageEngines.Clamp(option) == GarageEngines.Turbo);
    }

    public void Close()
    {
        // Restore original body/ink meshes exactly, including after an interrupted
        // opening animation. The garage's next kit change cannot inherit a cut mesh.
        Restore();
        enabled = false;
    }

    private void Update()
    {
        openness = Mathf.MoveTowards(openness, opening ? 1 : 0, Time.unscaledDeltaTime / .45f);
        float angle = Mathf.SmoothStep(0, 1, openness) * definition.openAngle;
        foreach (var panel in panels)
            if (panel.pivot) panel.pivot.localRotation = Quaternion.Euler(angle, 0, 0);
    }

    private void Restore()
    {
        foreach (var panel in panels)
            if (panel.filter) panel.filter.sharedMesh = panel.original;
        panels.Clear();
        foreach (var item in generated)
            if (item)
            {
                item.SetActive(false);
                item.transform.SetParent(null, false);
                if (Application.isPlaying) Destroy(item);
                else DestroyImmediate(item);
            }
        generated.Clear();
        definition = null;
        stock = turbo = null;
        openness = 0;
        opening = false;
    }

    private void OnDisable() => Restore();
    private void OnDestroy() => Restore();
}
