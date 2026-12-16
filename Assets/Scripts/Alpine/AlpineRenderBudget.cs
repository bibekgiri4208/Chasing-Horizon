using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Only the active Alpine scene uses this temporary asset. Shared PC/mobile
// pipeline assets, menu/garage settings and the user's audio are untouched.
[DisallowMultipleComponent]
public sealed class AlpineRenderBudget : MonoBehaviour
{
    private RenderPipelineAsset previousOverride;
    private UniversalRenderPipelineAsset runtimePipeline;
    public float OriginalRenderScale { get; private set; }=1;
    private void OnEnable()
    {
        if(!Application.isPlaying)return;
        var source=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if(!source||source.renderScale<=1)return;
        previousOverride=QualitySettings.renderPipeline;
        OriginalRenderScale=source.renderScale;
        runtimePipeline=Instantiate(source);
        runtimePipeline.name="Alpine native-resolution pipeline (temporary)";
        runtimePipeline.hideFlags=HideFlags.HideAndDontSave;
        runtimePipeline.renderScale=1;
        QualitySettings.renderPipeline=runtimePipeline;
    }

    private void OnDisable()
    {
        if(!runtimePipeline)return;
        if(QualitySettings.renderPipeline==runtimePipeline)QualitySettings.renderPipeline=previousOverride;
        Destroy(runtimePipeline);
        runtimePipeline=null;
    }
}
