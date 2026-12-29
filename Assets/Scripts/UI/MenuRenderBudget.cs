using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Own a temporary pipeline instance while the menu is active. Never edit the
// shared quality asset: driving scenes must get their original shadow budget.
[DisallowMultipleComponent]
public sealed class MenuRenderBudget : MonoBehaviour
{
    [SerializeField, Min(1f)] private float shadowDistance = 45f;
    [SerializeField, Range(1, 2)] private int shadowCascades = 2;

    private RenderPipelineAsset previousOverride;
    private UniversalRenderPipelineAsset menuPipeline;
    private MainMenuController menu;
    private RTHandle creaseCoverage;
    private Matrix4x4 lastCarProjection;
    private int lastInkFrame, lastRevision, inkSamples;
    public UniversalRenderPipelineAsset ActivePipeline => menuPipeline;

    // Average subpixel crease hits only when successive frames describe
    // the same parked car. The silhouette and scene colour stay live.
    internal RTHandle AccumulateCreases(Camera view, int width, int height, out float weight)
    {
        weight = 1f;
        if (!Application.isPlaying || !menu || menu.ShowcaseMoving || view.targetTexture ||
            !SystemInfo.IsFormatSupported(GraphicsFormat.R8_UNorm, GraphicsFormatUsage.Blend)) return null;

        var descriptor = new RenderTextureDescriptor(width, height, GraphicsFormat.R8_UNorm, 0);
        bool allocated = RenderingUtils.ReAllocateHandleIfNeeded(ref creaseCoverage, descriptor,
            FilterMode.Bilinear, TextureWrapMode.Clamp, name: "Parked car crease coverage");
        Matrix4x4 projection = view.nonJitteredProjectionMatrix * view.worldToCameraMatrix *
            menu.displayCar.localToWorldMatrix;
        if (allocated || lastInkFrame != Time.frameCount - 1 || lastRevision != menu.ShowcaseRevision ||
            lastCarProjection != projection)
            inkSamples = 0;
        lastCarProjection = projection;
        lastRevision = menu.ShowcaseRevision;
        lastInkFrame = Time.frameCount;
        inkSamples = Mathf.Min(inkSamples + 1, 12);
        weight = 1f / inkSamples;
        return creaseCoverage;
    }

    // Limit the ink filters, not the resolution of the masks. Never crop a
    // near-plane crossing (e.g. the under-hood camera) or an unknown view.
    internal Rect InkRegion(Camera view, int width, int height, float stroke)
    {
        if (!menu) menu = FindAnyObjectByType<MainMenuController>();
        if (!menu || view != menu.menuCamera || view.stereoEnabled || view.allowDynamicResolution ||
            view.rect != new Rect(0, 0, 1, 1) || !menu.TryGetShowcaseBounds(out var bounds)) return default;

        Matrix4x4 toWorld = menu.displayCar.localToWorldMatrix;
        Vector2 min = Vector2.one, max = Vector2.zero;
        for (int i = 0; i < 8; i++)
        {
            Vector3 point = view.WorldToViewportPoint(toWorld.MultiplyPoint3x4(MainMenuController.BoundsCorner(bounds, i)));
            if (point.z <= view.nearClipPlane) return default;
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }

        // ScreenStyle.hlsl uses 1080p reference pixels. Include both sample
        // rings plus bilinear footprints, MSAA edges and projection jitter.
        int pad = Mathf.CeilToInt(Mathf.Max(stroke * 1.1f, 1.08f) * height / 1080f) + 4;
        int left = Mathf.Max(0, Mathf.FloorToInt(min.x * width) - pad);
        int right = Mathf.Min(width, Mathf.CeilToInt(max.x * width) + pad);
        // Intermediate targets can be flipped vertically. Cover either origin.
        int inset = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(min.y, 1f - max.y) * height) - pad);
        if (right <= left || height <= 2 * inset) return default;
        return Rect.MinMaxRect(left, inset, right, height - inset);
    }

    private void OnEnable()
    {
        // Do not change the editor's quality settings just by opening a scene.
        if (!Application.isPlaying) return;
        RenderPipelineManager.activeRenderPipelineCreated += ConfigureUpscaling;
        Apply();
    }

    private void ConfigureUpscaling()
    {
        // URP Auto switches to nearest-neighbour at exactly 50% scale.
        if (menuPipeline && GraphicsSettings.currentRenderPipeline == menuPipeline &&
            RenderPipelineManager.currentPipeline is UniversalRenderPipeline urp)
            urp.SetUpscaler("unity.bilinear");
    }

    private void Update()
    {
        // Respect an explicit platform/quality switch made while the menu is
        // open. Rebuild from that new profile, not from the old menu clone.
        if (Application.isPlaying && QualitySettings.renderPipeline != menuPipeline) Apply();
    }

    public void Apply()
    {
        if (menuPipeline && QualitySettings.renderPipeline == menuPipeline) return;
        Restore();
        var source = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (!source) return;
        previousOverride = QualitySettings.renderPipeline;
        menuPipeline = Instantiate(source);
        menuPipeline.name = source.name + " (menu shadows)";
        menuPipeline.hideFlags = HideFlags.HideAndDontSave;
        LimitShadows();
        // Keep the existing near-cascade split, shadow resolution, soft-shadow
        // filtering, render scale, AA, HDR and all renderer features unchanged.
        QualitySettings.renderPipeline = menuPipeline;
    }

    internal void LimitShadows()
    {
        menuPipeline.shadowDistance = Mathf.Min(menuPipeline.shadowDistance, Mathf.Max(1, shadowDistance));
        menuPipeline.shadowCascadeCount = Mathf.Min(menuPipeline.shadowCascadeCount, Mathf.Clamp(shadowCascades, 1, 2));
    }

    private void OnDisable()
    {
        RenderPipelineManager.activeRenderPipelineCreated -= ConfigureUpscaling;
        Restore();
    }
    private void OnDestroy() => Restore();

    public void Restore()
    {
        creaseCoverage?.Release();
        creaseCoverage = null;
        if (!menuPipeline) return;
        if (QualitySettings.renderPipeline == menuPipeline)
            QualitySettings.renderPipeline = previousOverride;
        if (Application.isPlaying) Destroy(menuPipeline);
        else DestroyImmediate(menuPipeline);
        menuPipeline = null;
        previousOverride = null;
    }
}
