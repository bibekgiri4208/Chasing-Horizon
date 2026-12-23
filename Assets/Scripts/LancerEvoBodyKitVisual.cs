using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class LancerEvoBodyKitVisual : MonoBehaviour
{
    private MeshFilter body, ink;
    private Mesh stockBody, stockInk;
    private readonly Transform[] wheels = new Transform[4];
    private readonly Vector3[] positions = new Vector3[4], scales = new Vector3[4];
    private ExhaustAfterfire afterfire;
    private Vector3[] stockOutlets, stockDirections;
    private readonly GameObject[] kits = new GameObject[GarageBodyKit.Count];
    private readonly MeshRenderer[][] paintRenderers = new MeshRenderer[GarageBodyKit.Count][];
    private readonly RearWheel[] rears = new RearWheel[2];
    private struct RearWheel
    {
        public MeshFilter filter;
        public MeshRenderer renderer;
        public Mesh tire;
        public Material[] materials;
        public GameObject rim;
        public bool rimActive;
    }

    public int Option { get; private set; }
    public bool IsWidebody => Option == GarageBodyKit.Widebody;
    public bool IsDragSpec => Option == GarageBodyKit.DragSpec;
    public Transform KitRoot => kits[Option] ? kits[Option].transform : null;
    public IReadOnlyList<MeshRenderer> PaintRenderers => paintRenderers[Option];

    private bool CaptureFactory()
    {
        var pivot = transform.Find("Car body");
        var shell = pivot ? pivot.Find("Body") : null;
        body = shell ? shell.GetComponent<MeshFilter>() : null;
        var lines = shell ? shell.Find("Toon Panel Lines") : null;
        ink = lines ? lines.GetComponent<MeshFilter>() : null;
        if (!body) return false;
        string[] names = { "FL", "FR", "RL", "RR" };
        for (int i = 0; i < wheels.Length; i++)
        {
            wheels[i] = transform.Find(names[i]);
            if (!wheels[i]) return false;
            positions[i] = wheels[i].localPosition;
            scales[i] = wheels[i].localScale;
            if (i < 2) continue;
            var rim = wheels[i].Find("RIM_RR");
            if (!rim || !wheels[i].TryGetComponent<MeshFilter>(out var filter) ||
                !wheels[i].TryGetComponent<MeshRenderer>(out var renderer)) return false;
            rears[i-2] = new RearWheel {
                filter = filter, renderer = renderer, tire = filter.sharedMesh, materials = renderer.sharedMaterials,
                rim = rim.gameObject, rimActive = rim.gameObject.activeSelf
            };
        }
        stockBody = body.sharedMesh;
        // Older render-only garage showcases have no separate panel-ink child.
        stockInk = ink ? ink.sharedMesh : null;
        afterfire = GetComponent<ExhaustAfterfire>();
        if (afterfire)
        {
            stockOutlets = afterfire.GetOutletPositions();
            stockDirections = afterfire.GetOutletDirections();
        }
        return true;
    }

    public bool SetOption(int option, LancerEvoBodyKitDefinition source)
    {
        if (Option == option) return true;
        bool drag = option == GarageBodyKit.DragSpec;
        if (option != GarageBodyKit.Factory && (!source || !source.body || !source.bodyInk || !source.kitPrefab ||
            source.wheelOffsets?.Length != 4 || source.wheelScaleMultipliers?.Length != 4 ||
            source.exhaustOutlets?.Length != (drag ? 2 : 4) ||
            (drag && (!source.rearSlick || source.rearSlickMaterials?.Length != source.rearSlick.subMeshCount))))
        {
            Debug.LogError("Missing Lancer Evo kit assets for " + GarageBodyKit.Name(option), this);
            return false;
        }
        if (!stockBody && !CaptureFactory()) return false;
        if (source && !kits[option])
        {
            var pivot = body.transform.parent;
            var kit = kits[option] = Instantiate(source.kitPrefab, pivot, false);
            kit.name = drag ? "Equipped Lancer Evo Drag Spec" : "Equipped Lancer Evo Widebody";
            foreach (var child in kit.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = pivot.gameObject.layer;
            paintRenderers[option] = kit.GetComponentsInChildren<MeshRenderer>(true);
        }
        body.sharedMesh = source ? source.body : stockBody;
        if (ink) ink.sharedMesh = source ? source.bodyInk : stockInk;
        for (int i = 0; i < wheels.Length; i++)
        {
            wheels[i].localPosition = positions[i] + (source ? source.wheelOffsets[i] : Vector3.zero);
            wheels[i].localScale = source ? Vector3.Scale(scales[i], source.wheelScaleMultipliers[i]) : scales[i];
        }
        // Drift rim faces and barrels live under the factory rim. Hide that whole
        // branch so wheel previews can still update it while the slick is fitted.
        if (drag != IsDragSpec)
            foreach (var rear in rears)
            {
                rear.filter.sharedMesh = drag ? source.rearSlick : rear.tire;
                rear.renderer.sharedMaterials = drag ? source.rearSlickMaterials : rear.materials;
                rear.rim.SetActive(!drag && rear.rimActive);
            }
        if (afterfire) afterfire.SetOutletPositions(source ? source.exhaustOutlets : stockOutlets,
            source ? null : stockDirections);
        if (kits[Option]) kits[Option].SetActive(false);
        if (kits[option]) kits[option].SetActive(true);
        Option = option;
        return true;
    }
}
