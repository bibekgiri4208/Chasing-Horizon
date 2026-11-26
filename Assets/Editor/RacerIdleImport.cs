using UnityEditor;
using UnityEngine;

// Keep the default idle on the imported racer, so existing instances inherit it
// without replacing their transform, materials or unsaved scene placement.
internal sealed class RacerIdleImport : AssetPostprocessor
{
    private const string Folder = "Assets/3D Models/Racer girl/";
    private const string Model = Folder + "source/Racer_girl.fbx";
    private const string Controller = Folder + "Animation/Racer Idle.controller";

    private void OnPreprocessModel()
    {
        if (assetPath == Model) context.DependsOnArtifact(Controller);
    }

    private void OnPostprocessModel(GameObject racer)
    {
        if (assetPath != Model) return;
        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Controller);
        if (!controller) return;

        if (!racer.TryGetComponent(out Animator animator)) animator = racer.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
    }
}
