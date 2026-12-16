using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Legacy component retained for scene compatibility. It no longer clones the
// render pipeline or changes resolution/AA. Use the authored quality settings.
[DisallowMultipleComponent]
public sealed class AlpineRenderBudget : MonoBehaviour
{
    public float OriginalRenderScale { get; private set; }=1;
    private void OnEnable()
    {
        var source=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        OriginalRenderScale=source?source.renderScale:1;
    }
}
