using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class BmwM3BodyKitVisual : MonoBehaviour
{
    private BmwM3BodyKitDefinition definition;
    private BmwM3BodyKitDefinition dragDefinition;
    private MeshFilter body, ink;
    private Mesh stockBody, stockInk;
    private readonly Transform[] wheels = new Transform[4];
    private readonly Vector3[] positions = new Vector3[4], scales = new Vector3[4];
    private ExhaustAfterfire afterfire;
    private Vector3[] stockOutlets;
    private Vector3[] stockDirections;
    private GameObject kit;
    private GameObject dragKit;
    private MeshRenderer[] paintRenderers;
    private MeshRenderer[] dragPaintRenderers;

    public int Option { get; private set; }
    public bool IsWidebody => Option == GarageBodyKit.Widebody;
    public bool IsDragSpec => Option == GarageBodyKit.DragSpec;
    public bool IsInitialized => definition && body;
    public Transform KitRoot => IsDragSpec && dragKit ? dragKit.transform : kit ? kit.transform : null;
    public IReadOnlyList<MeshRenderer> PaintRenderers => IsDragSpec ? dragPaintRenderers : paintRenderers;

    public bool Initialize(BmwM3BodyKitDefinition source)
    {
        if (IsInitialized) return true;
        var pivot = transform.Find("Car body");
        var shell = pivot ? pivot.Find("Body") : null;
        body = shell ? shell.GetComponent<MeshFilter>() : null;
        var lines = shell ? shell.Find("Toon Panel Lines") : null;
        ink = lines ? lines.GetComponent<MeshFilter>() : null;
        if (!body || !source || !source.body || !source.bodyInk || !source.kitPrefab ||
            source.wheelOffsets == null || source.wheelOffsets.Length != 4 ||
            source.wheelScaleMultipliers == null || source.wheelScaleMultipliers.Length != 4 ||
            source.exhaustOutlets == null || source.exhaustOutlets.Length != 4)
        {
            Debug.LogError("Cannot fit the BMW M3 body kit: missing original body or baked assets.", this);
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
        if (afterfire)
        {
            stockOutlets = afterfire.GetOutletPositions();
            stockDirections = afterfire.GetOutletDirections();
        }
        kit = Instantiate(source.kitPrefab, pivot, false);
        kit.name = "Equipped BMW M3 Widebody";
        foreach (var child in kit.GetComponentsInChildren<Transform>(true))
            child.gameObject.layer = pivot.gameObject.layer;
        paintRenderers = kit.GetComponentsInChildren<MeshRenderer>(true);
        kit.SetActive(false);
        return true;
    }

    public void SetWidebody(bool enabled)
    {
        SetOption(enabled ? GarageBodyKit.Widebody : GarageBodyKit.Factory);
    }

    public bool InitializeDragSpec(BmwM3BodyKitDefinition source)
    {
        if (dragDefinition) return true;
        if (!IsInitialized || !source || !source.body || !source.bodyInk || !source.kitPrefab ||
            source.wheelOffsets == null || source.wheelOffsets.Length != 4 ||
            source.wheelScaleMultipliers == null || source.wheelScaleMultipliers.Length != 4 ||
            source.exhaustOutlets == null || source.exhaustOutlets.Length != 2)
        {
            Debug.LogError("Cannot fit BMW M3 Drag Spec: missing baked assets.", this);
            return false;
        }
        dragDefinition = source;
        dragKit = Instantiate(source.kitPrefab, transform.Find("Car body"), false);
        dragKit.name = "Equipped BMW M3 Drag Spec";
        foreach (var child in dragKit.GetComponentsInChildren<Transform>(true))
            child.gameObject.layer = kit.layer;
        dragPaintRenderers = dragKit.GetComponentsInChildren<MeshRenderer>(true);
        dragKit.SetActive(false);
        return true;
    }

    public void SetOption(int option)
    {
        option = GarageBodyKit.Clamp(GarageCar.BmwM3, option);
        if (!IsInitialized || Option == option || (option == GarageBodyKit.DragSpec && !dragDefinition)) return;
        var selected = option == GarageBodyKit.DragSpec ? dragDefinition :
            option == GarageBodyKit.Widebody ? definition : null;
        body.sharedMesh = selected ? selected.body : stockBody;
        if (ink) ink.sharedMesh = selected ? selected.bodyInk : stockInk;
        for (int i = 0; i < wheels.Length; i++)
        {
            wheels[i].localPosition = positions[i] + (selected ? selected.wheelOffsets[i] : Vector3.zero);
            wheels[i].localScale = selected ? Vector3.Scale(scales[i], selected.wheelScaleMultipliers[i]) : scales[i];
        }
        if (afterfire) afterfire.SetOutletPositions(selected ? selected.exhaustOutlets : stockOutlets,
            selected ? null : stockDirections);
        kit.SetActive(option == GarageBodyKit.Widebody);
        if (dragKit) dragKit.SetActive(option == GarageBodyKit.DragSpec);
        Option = option;
    }
}
