using UnityEngine;

// Shared project meshes: course teardown must NOT destroy these asset meshes.
[ExecuteAlways]
public sealed class TougeParkedCar : MonoBehaviour
{
    public GarageCar car;
    public int paint;
    public float groundOffset;
    public MeshRenderer[] kitPaintRenderers;
    internal static readonly System.Collections.Generic.List<TougeParkedCar> Active = new();
    internal Transform[] Wheels { get; private set; }
    internal Bounds InkBounds { get; private set; }

    // Keep the original painted body, lights and wheels in the middle distance.
    // The add-on kit alone can have over 30k triangles just in the four flares.
    public void ConfigureDisplayRange()
    {
        var all = GetComponentsInChildren<MeshRenderer>(true);
        var stock = System.Array.FindAll(all, r => System.Array.IndexOf(kitPaintRenderers,r) < 0);
        var group = gameObject.AddComponent<LODGroup>();
        group.SetLODs(new[] { new LOD(.19f,all), new LOD(.052f,stock) });
        group.RecalculateBounds();
    }

    private void OnDisable() => Active.Remove(this);

    private void OnEnable()
    {
        if (Application.isPlaying && CarInkRegion.Measure(transform, out var bounds)) InkBounds = bounds;
        Wheels = new[] { transform.Find("FL"), transform.Find("FR"), transform.Find("RL"), transform.Find("RR") };
        Active.Add(this);
        GarageLivery.Apply(transform, car, paint);
        var body = transform.Find("Car body");
        var renderer = body ? (body.Find("Body") ?? body).GetComponent<MeshRenderer>() : null;
        if (!renderer || kitPaintRenderers == null) return;
        var bodyProperties = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(bodyProperties, 0);
        foreach (var part in kitPaintRenderers)
        {
            if (!part) continue;
            var block = new MaterialPropertyBlock();
            part.GetPropertyBlock(block,0);
            block.SetFloat(GarageLivery.Enabled,1);
            block.SetColor(GarageLivery.PaintColor,GarageLivery.ColorFor(car,paint));
            block.SetVector("_GaragePaintRegion",bodyProperties.GetVector("_GaragePaintRegion"));
            block.SetFloat("_GaragePaintLowerPanels",0);
            block.SetMatrix("_GaragePaintProjection",transform.worldToLocalMatrix*part.transform.localToWorldMatrix);
            GarageLivery.ApplyKitProperties(part,block);
        }
    }
}
