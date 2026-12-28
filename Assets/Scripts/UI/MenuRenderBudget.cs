using UnityEngine;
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
    public UniversalRenderPipelineAsset ActivePipeline => menuPipeline;

    private void OnEnable()
    {
        // Do not change the editor's quality settings just by opening a scene.
        if (Application.isPlaying) Apply();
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

    private void OnDisable() => Restore();
    private void OnDestroy() => Restore();

    public void Restore()
    {
        if (!menuPipeline) return;
        if (QualitySettings.renderPipeline == menuPipeline)
            QualitySettings.renderPipeline = previousOverride;
        if (Application.isPlaying) Destroy(menuPipeline);
        else DestroyImmediate(menuPipeline);
        menuPipeline = null;
        previousOverride = null;
    }
}
