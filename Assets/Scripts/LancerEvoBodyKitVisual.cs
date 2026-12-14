using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class LancerEvoBodyKitVisual : MonoBehaviour
{
    private LancerEvoBodyKitDefinition definition;
    private MeshFilter body, ink;
    private Mesh stockBody, stockInk;
    private readonly Transform[] wheels = new Transform[4];
    private readonly Vector3[] positions = new Vector3[4], scales = new Vector3[4];
    private ExhaustAfterfire afterfire;
    private Vector3[] stockOutlets;
    private GameObject kit;
    private MeshRenderer[] paintRenderers;

    public bool IsWidebody { get; private set; }
    public bool IsInitialized => definition && body;
    public Transform KitRoot => kit ? kit.transform : null;
    public IReadOnlyList<MeshRenderer> PaintRenderers => paintRenderers;

    public bool Initialize(LancerEvoBodyKitDefinition source)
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
            Debug.LogError("Cannot fit the Lancer Evo body kit: missing original body or baked assets.", this);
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
        // Older render-only garage showcases have no separate panel-ink child.
        stockInk = ink ? ink.sharedMesh : null;
        afterfire = GetComponent<ExhaustAfterfire>();
        if (afterfire) stockOutlets = afterfire.GetOutletPositions();
        kit = Instantiate(source.kitPrefab, pivot, false);
        kit.name = "Equipped Lancer Evo Widebody";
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
        kit.SetActive(enabled);
        IsWidebody = enabled;
    }
}
