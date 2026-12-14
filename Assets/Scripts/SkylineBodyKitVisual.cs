using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class SkylineBodyKitVisual : MonoBehaviour
{
    private static readonly string[] WheelNames = { "FL", "FR", "RL", "RR" };
    private SkylineBodyKitDefinition definition;
    private MeshFilter body, brakeLenses, bodyInk, brakeInk;
    private Mesh stockBody, stockBrakeLenses, stockBodyInk, stockBrakeInk;
    private readonly Transform[] wheels = new Transform[4];
    private readonly Vector3[] stockWheelPositions = new Vector3[4], stockWheelScales = new Vector3[4];
    private ExhaustAfterfire afterfire;
    private Vector3[] stockOutlets;
    private GameObject kit;
    private MeshRenderer[] paintRenderers;

    public bool IsWidebody { get; private set; }
    public bool IsInitialized => definition && body;
    public Transform KitRoot => kit ? kit.transform : null;
    public IReadOnlyList<MeshRenderer> PaintRenderers => paintRenderers;

    public bool Initialize(SkylineBodyKitDefinition source)
    {
        if (IsInitialized) return true;
        var pivot = transform.Find("Car body");
        var shell = pivot ? pivot.Find("Body") : null;
        var lamps = pivot ? pivot.Find("Brake Lights") : null;
        body = shell ? shell.GetComponent<MeshFilter>() : null;
        brakeLenses = lamps ? lamps.GetComponent<MeshFilter>() : null;
        var shellInk = shell ? shell.Find("Toon Panel Lines") : null;
        var lampInk = lamps ? lamps.Find("Toon Panel Lines") : null;
        bodyInk = shellInk ? shellInk.GetComponent<MeshFilter>() : null;
        brakeInk = lampInk ? lampInk.GetComponent<MeshFilter>() : null;
        if (!body || !brakeLenses || !source || !source.kitPrefab ||
            !source.body || !source.brakeLenses || !source.bodyInk || !source.brakeInk ||
            source.wheelOffsets == null || source.wheelOffsets.Length != 4 ||
            source.wheelScaleMultipliers == null || source.wheelScaleMultipliers.Length != 4 ||
            source.exhaustOutlets == null || source.exhaustOutlets.Length != 4)
        {
            Debug.LogError("Cannot fit the Skyline body kit: the original body or baked assets are missing.", this);
            return false;
        }
        for (int i = 0; i < wheels.Length; i++)
        {
            wheels[i] = transform.Find(WheelNames[i]);
            if (!wheels[i])
            {
                Debug.LogError("Cannot fit the Skyline body kit: missing wheel "+WheelNames[i], this);
                return false;
            }
            stockWheelPositions[i] = wheels[i].localPosition;
            stockWheelScales[i] = wheels[i].localScale;
        }
        definition = source;
        stockBody = body.sharedMesh;
        stockBrakeLenses = brakeLenses.sharedMesh;
        // Older render-only garage showcases omit the separately baked ink nodes.
        // Track prefabs retain them and must swap both streams with the shell.
        stockBodyInk = bodyInk ? bodyInk.sharedMesh : null;
        stockBrakeInk = brakeInk ? brakeInk.sharedMesh : null;
        afterfire = GetComponent<ExhaustAfterfire>();
        if (afterfire) stockOutlets = afterfire.GetOutletPositions();
        kit = Instantiate(source.kitPrefab, pivot, false);
        kit.name = "Equipped Skyline Widebody";
        kit.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        kit.transform.localScale = Vector3.one;
        foreach (Transform child in kit.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = pivot.gameObject.layer;
        paintRenderers = kit.GetComponentsInChildren<MeshRenderer>(true);
        kit.SetActive(false);
        return true;
    }

    public void SetWidebody(bool enabled)
    {
        if (!IsInitialized || IsWidebody == enabled) return;
        body.sharedMesh = enabled ? definition.body : stockBody;
        brakeLenses.sharedMesh = enabled ? definition.brakeLenses : stockBrakeLenses;
        if (bodyInk) bodyInk.sharedMesh = enabled ? definition.bodyInk : stockBodyInk;
        if (brakeInk) brakeInk.sharedMesh = enabled ? definition.brakeInk : stockBrakeInk;
        for (int i = 0; i < wheels.Length; i++)
        {
            wheels[i].localPosition = stockWheelPositions[i] + (enabled ? definition.wheelOffsets[i] : Vector3.zero);
            wheels[i].localScale = enabled
                ? Vector3.Scale(stockWheelScales[i], definition.wheelScaleMultipliers[i]) : stockWheelScales[i];
        }
        if (afterfire) afterfire.SetOutletPositions(enabled ? definition.exhaustOutlets : stockOutlets);
        kit.SetActive(enabled);
        IsWidebody = enabled;
    }
}
