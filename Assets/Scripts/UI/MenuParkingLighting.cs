using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Camera-scoped lighting accents: shared driving materials are never edited.
[ExecuteAlways, DisallowMultipleComponent]
public sealed class MenuParkingLighting : MonoBehaviour
{
    [SerializeField] private Camera menuCamera;
    [SerializeField, Range(1f, 1.5f)] private float sunlightBoost = 1.3f;
    [SerializeField, Range(0f, .2f)] private float warmBounce = .075f;
    [SerializeField, Range(0f, 1f)] private float reflections = .45f;
    [SerializeField] private Color warmTint = new Color(1f,.86f,.67f);

    private static readonly int LightId = Shader.PropertyToID("_MenuParkingLight");
    private static readonly int TintId = Shader.PropertyToID("_MenuParkingWarmTint");

    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += BeginCamera;
        RenderPipelineManager.endCameraRendering += EndCamera;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeginCamera;
        RenderPipelineManager.endCameraRendering -= EndCamera;
        Shader.SetGlobalVector(LightId,Vector4.zero);
        Shader.SetGlobalColor(TintId,Color.black);
    }

    private void BeginCamera(ScriptableRenderContext context, Camera camera)
    {
        bool preview = camera == menuCamera ||
            (camera.cameraType == CameraType.SceneView && SceneManager.GetActiveScene() == gameObject.scene);
        Color tint = QualitySettings.activeColorSpace == ColorSpace.Linear ? warmTint.linear : warmTint;
        var commands = CommandBufferPool.Get("Menu parking sunlight");
        commands.SetGlobalVector(LightId,preview ?
            new Vector4(1,Mathf.Clamp(sunlightBoost,1,1.5f),Mathf.Clamp(warmBounce,0,.2f),Mathf.Clamp01(reflections)) :
            Vector4.zero);
        commands.SetGlobalColor(TintId,tint);
        context.ExecuteCommandBuffer(commands);
        CommandBufferPool.Release(commands);
    }

    private void EndCamera(ScriptableRenderContext context, Camera camera)
    {
        // Do not carry menu-only highlights into UI compositing, reflection
        // captures, another scene's camera or a later driving scene.
        var commands = CommandBufferPool.Get("End menu parking sunlight");
        commands.SetGlobalVector(LightId,Vector4.zero);
        context.ExecuteCommandBuffer(commands);
        CommandBufferPool.Release(commands);
    }
}
