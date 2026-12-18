using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class PorscheBodyKitVisual : MonoBehaviour
{
    private PorscheBodyKitDefinition definition;
    private MeshFilter body, ink;
    private Mesh stockBody, stockInk;
    private MeshRenderer bodyRenderer;
    private Material[] stockMaterials;
    private readonly Transform[] wheels = new Transform[4];
    private readonly Vector3[] positions = new Vector3[4], scales = new Vector3[4];
    private GameObject kit;
    private MeshRenderer[] paintRenderers;
    private ExhaustAfterfire afterfire;
    private Vector3[] stockOutlets, stockDirections;

    public bool IsWidebody { get; private set; }
    public bool IsInitialized => definition && body;
    public Transform KitRoot => kit ? kit.transform : null;
    public IReadOnlyList<MeshRenderer> PaintRenderers => paintRenderers;

    public bool Initialize(PorscheBodyKitDefinition source)
    {
        if (IsInitialized) return true;
        var pivot = transform.Find("Car body");
        var shell = pivot ? pivot.Find("Body") : null;
        body = shell ? shell.GetComponent<MeshFilter>() : null;
        bodyRenderer = shell ? shell.GetComponent<MeshRenderer>() : null;
        var lines = shell ? shell.Find("Toon Panel Lines") : null;
        ink = lines ? lines.GetComponent<MeshFilter>() : null;
        if (!body || !bodyRenderer || !source || !source.body || !source.bodyInk ||
            !source.coachwork || !source.kitPrefab || source.wheelOffsets == null ||
            source.wheelOffsets.Length != 4 || source.wheelScaleMultipliers == null ||
            source.wheelScaleMultipliers.Length != 4)
        {
            Debug.LogError("Cannot fit Porsche GT Widebody: missing original body or baked assets.", this);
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
        stockMaterials = bodyRenderer.sharedMaterials;
        afterfire = GetComponent<ExhaustAfterfire>();
        if (afterfire)
        {
            stockOutlets = afterfire.GetOutletPositions();
            stockDirections = afterfire.GetOutletDirections();
        }
        kit = Instantiate(source.kitPrefab, pivot, false);
        kit.name = "Equipped Porsche GT Widebody";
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
        var materials = (Material[])stockMaterials.Clone();
        if (enabled) materials[0] = definition.coachwork;
        bodyRenderer.sharedMaterials = materials;
        for (int i = 0; i < wheels.Length; i++)
        {
            wheels[i].localPosition = positions[i] + (enabled ? definition.wheelOffsets[i] : Vector3.zero);
            wheels[i].localScale = enabled ? Vector3.Scale(scales[i], definition.wheelScaleMultipliers[i]) : scales[i];
        }
        if (afterfire)
            afterfire.SetOutletPositions(enabled && definition.exhaustOutlets!=null && definition.exhaustOutlets.Length==2 ?
                definition.exhaustOutlets : stockOutlets,
                enabled ? null : stockDirections);
        kit.SetActive(enabled);
        IsWidebody = enabled;
    }
}
