using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class RedCoupeBodyKitVisual : MonoBehaviour
{
    private static readonly string[] WheelNames = { "FL", "FR", "RL", "RR" };
    private RedCoupeBodyKitDefinition definition, driftKingDefinition;
    private MeshFilter body, headlights, bodyInk, brakeInk;
    private Mesh stockBody, stockHeadlights, stockBodyInk, stockBrakeInk;
    private readonly Transform[] wheels = new Transform[4];
    private readonly Vector3[] stockWheelPositions = new Vector3[4], stockWheelScales = new Vector3[4];
    private ExhaustAfterfire afterfire;
    private Vector3[] stockOutlets;
    private GameObject kit, driftKingKit;
    private MeshRenderer[] paintRenderers, driftKingPaint;
    public int Option { get; private set; }
    public bool IsWidebody => Option == GarageBodyKit.Widebody;
    public bool IsDriftKing => Option == GarageBodyKit.DriftKing;
    public bool IsInitialized => definition && body;
    public Transform KitRoot => IsDriftKing ? driftKingKit.transform : kit ? kit.transform : null;
    public IReadOnlyList<MeshRenderer> PaintRenderers => IsDriftKing ? driftKingPaint : paintRenderers;

    public bool Initialize(RedCoupeBodyKitDefinition source)
    {
        if (IsInitialized) return true;
        var pivot = transform.Find("Car body");
        body = pivot ? pivot.GetComponent<MeshFilter>() : null;
        if (!body || !source || !source.kitPrefab || !source.body ||
            source.wheelOffsets == null || source.wheelOffsets.Length != 4 ||
            source.wheelScaleMultipliers == null || source.wheelScaleMultipliers.Length != 4 ||
            source.exhaustOutlets == null || source.exhaustOutlets.Length != 4)
        {
            Debug.LogError("Cannot fit the Red Coupe body kit: the original body or kit assets are missing.", this);
            return false;
        }
        definition = source;
        stockBody = body.sharedMesh;
        foreach (var filter in GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.name == "Inset rally lenses") headlights = filter;
            if (filter.name != "Toon Panel Lines") continue;
            if (filter.transform.parent == pivot) bodyInk = filter;
            else if (filter.transform.parent && filter.transform.parent.name == "Brake Lights") brakeInk = filter;
        }
        stockHeadlights = headlights ? headlights.sharedMesh : null;
        stockBodyInk = bodyInk ? bodyInk.sharedMesh : null;
        stockBrakeInk = brakeInk ? brakeInk.sharedMesh : null;
        for (int i = 0; i < wheels.Length; i++)
        {
            wheels[i] = transform.Find(WheelNames[i]);
            if (!wheels[i]) continue;
            stockWheelPositions[i] = wheels[i].localPosition;
            stockWheelScales[i] = wheels[i].localScale;
        }
        afterfire = GetComponent<ExhaustAfterfire>();
        if (afterfire) stockOutlets = afterfire.GetOutletPositions();
        kit = Instantiate(source.kitPrefab, pivot, false);
        kit.name = "Equipped Red Coupe Widebody";
        kit.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        kit.transform.localScale = Vector3.one;
        foreach (Transform child in kit.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = pivot.gameObject.layer;
        paintRenderers = kit.GetComponentsInChildren<MeshRenderer>(true);
        kit.SetActive(false);
        return true;
    }

    public bool InitializeDriftKing(RedCoupeBodyKitDefinition source)
    {
        if (driftKingDefinition) return true;
        if (!IsInitialized || !source || !source.kitPrefab || !source.body || !source.headlights ||
            !source.bodyInk || !source.brakeInk || source.wheelOffsets?.Length != 4 ||
            source.wheelScaleMultipliers?.Length != 4 || source.exhaustOutlets?.Length != 4)
        {
            Debug.LogError("Cannot fit Red Coupe Drift King: missing baked assets.", this);
            return false;
        }
        driftKingDefinition = source;
        driftKingKit = Instantiate(source.kitPrefab, body.transform, false);
        driftKingKit.name = "Equipped Red Coupe Drift King";
        foreach (var child in driftKingKit.GetComponentsInChildren<Transform>(true))
            child.gameObject.layer = body.gameObject.layer;
        driftKingPaint = driftKingKit.GetComponentsInChildren<MeshRenderer>(true);
        driftKingKit.SetActive(false);
        return true;
    }

    public void SetWidebody(bool enabled) => SetOption(enabled ? GarageBodyKit.Widebody : GarageBodyKit.Factory);

    public void SetOption(int option)
    {
        option = GarageBodyKit.Clamp(GarageCar.RedCoupe, option);
        if (!IsInitialized || Option == option || (option == GarageBodyKit.DriftKing && !driftKingDefinition)) return;
        var selected = option == GarageBodyKit.DriftKing ? driftKingDefinition :
            option == GarageBodyKit.Widebody ? definition : null;
        body.sharedMesh = selected ? selected.body : stockBody;
        Swap(headlights, selected ? selected.headlights : stockHeadlights);
        Swap(bodyInk, selected ? selected.bodyInk : stockBodyInk);
        Swap(brakeInk, selected ? selected.brakeInk : stockBrakeInk);
        for (int i = 0; i < wheels.Length; i++)
        {
            if (!wheels[i]) continue;
            wheels[i].localPosition = stockWheelPositions[i] + (selected ? selected.wheelOffsets[i] : Vector3.zero);
            wheels[i].localScale = selected
                ? Vector3.Scale(stockWheelScales[i], selected.wheelScaleMultipliers[i]) : stockWheelScales[i];
        }
        if (afterfire) afterfire.SetOutletPositions(selected ? selected.exhaustOutlets : stockOutlets);
        kit.SetActive(option == GarageBodyKit.Widebody);
        if (driftKingKit) driftKingKit.SetActive(option == GarageBodyKit.DriftKing);
        Option = option;
    }

    private static void Swap(MeshFilter filter, Mesh mesh)
    {
        if (filter && mesh) filter.sharedMesh = mesh;
    }
}
