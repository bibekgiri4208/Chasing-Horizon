using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class Tofu86BodyKitVisual : MonoBehaviour
{
    private Tofu86BodyKitDefinition definition;
    private MeshFilter body, ink;
    private Mesh stockBody, stockInk;
    private readonly Transform[] wheels = new Transform[4];
    private readonly Vector3[] positions = new Vector3[4], scales = new Vector3[4];
    private ExhaustAfterfire afterfire;
    private Vector3[] stockOutlets;
    private GameObject kit;
    private MeshRenderer[] paintRenderers;
    private static readonly int InnerChassis = Shader.PropertyToID("_TofuWidebodyInnerChassis");
    private static readonly int Projection = Shader.PropertyToID("_GaragePaintProjection");

    public bool IsWidebody { get; private set; }
    public bool IsInitialized => definition && body;
    public Transform KitRoot => kit ? kit.transform : null;
    public IReadOnlyList<MeshRenderer> PaintRenderers => paintRenderers;

    public bool Initialize(Tofu86BodyKitDefinition source)
    {
        if (IsInitialized) return true;
        var pivot = transform.Find("Car body");
        body = pivot ? pivot.GetComponent<MeshFilter>() : null;
        var lines = pivot ? pivot.Find("Toon Panel Lines") : null;
        ink = lines ? lines.GetComponent<MeshFilter>() : null;
        if (!body || !source || !source.body || !source.bodyInk || !source.kitPrefab ||
            source.wheelOffsets == null || source.wheelOffsets.Length != 4 ||
            source.wheelScaleMultipliers == null || source.wheelScaleMultipliers.Length != 4 ||
            source.exhaustOutlets == null || source.exhaustOutlets.Length != 4)
        {
            Debug.LogError("Cannot fit the Tofu86 body kit: missing original body or baked assets.", this);
            return false;
        }
        string[] names = { "FL", "FR", "RL", "RR" };
        for (int i = 0; i < wheels.Length; i++)
        {
            wheels[i] = transform.Find(names[i]);
            if (!wheels[i]) return false;
            positions[i] = wheels[i].localPosition;
            scales[i] = wheels[i].localScale;
        }
        definition = source;
        stockBody = body.sharedMesh;
        stockInk = ink ? ink.sharedMesh : null;
        afterfire = GetComponent<ExhaustAfterfire>();
        if (afterfire) stockOutlets = afterfire.GetOutletPositions();
        kit = Instantiate(source.kitPrefab, pivot, false);
        kit.name = "Equipped Tofu86 Widebody";
        foreach (var child in kit.GetComponentsInChildren<Transform>(true))
            child.gameObject.layer = pivot.gameObject.layer;
        paintRenderers = kit.GetComponentsInChildren<MeshRenderer>(true);
        kit.SetActive(false);
        return true;
    }

    public void SetWidebody(bool enabled)
    {
        if (!IsInitialized || IsWidebody == enabled) return;
        body.sharedMesh = enabled ? definition.body : stockBody;
        if (ink) ink.sharedMesh = enabled ? definition.bodyInk : stockInk;
        for (int i = 0; i < wheels.Length; i++)
        {
            wheels[i].localPosition = positions[i] + (enabled ? definition.wheelOffsets[i] : Vector3.zero);
            wheels[i].localScale = enabled ? Vector3.Scale(scales[i], definition.wheelScaleMultipliers[i]) : scales[i];
        }
        if (afterfire) afterfire.SetOutletPositions(enabled ? definition.exhaustOutlets : stockOutlets);
        var renderer = body.GetComponent<MeshRenderer>();
        var properties = new MaterialPropertyBlock();
        for (int i = 0; i < renderer.sharedMaterials.Length; i++)
        {
            renderer.GetPropertyBlock(properties, i);
            properties.SetFloat(InnerChassis, enabled ? 1f : 0f);
            properties.SetMatrix(Projection, transform.worldToLocalMatrix * body.transform.localToWorldMatrix);
            renderer.SetPropertyBlock(properties, i);
        }
        kit.SetActive(enabled);
        IsWidebody = enabled;
    }
}
