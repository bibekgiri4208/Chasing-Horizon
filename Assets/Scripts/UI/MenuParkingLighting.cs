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
    private static readonly int ContactId = Shader.PropertyToID("_TougeChassis");
    private static readonly int FootprintId = Shader.PropertyToID("_TougeFootprint");
    private RacingChaseCamera chase;
    private BoxCollider chassis;

    private void OnEnable()
    {
        chase = GetComponent<RacingChaseCamera>();
        RenderPipelineManager.beginCameraRendering += BeginCamera;
        RenderPipelineManager.endCameraRendering += EndCamera;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeginCamera;
        RenderPipelineManager.endCameraRendering -= EndCamera;
        Shader.SetGlobalVector(LightId,Vector4.zero);
        Shader.SetGlobalColor(TintId,Color.black);
        Shader.SetGlobalVector(ContactId,Vector4.zero);
    }

    private bool AppliesTo(Camera camera) => camera == menuCamera ||
            (camera.cameraType == CameraType.SceneView && SceneManager.GetActiveScene() == gameObject.scene);

    private void BeginCamera(ScriptableRenderContext context, Camera camera)
    {
        if (!AppliesTo(camera)) return;
        Color tint = QualitySettings.activeColorSpace == ColorSpace.Linear ? warmTint.linear : warmTint;
        var commands = CommandBufferPool.Get("Menu parking sunlight");
        commands.SetGlobalVector(LightId,
            new Vector4(1,Mathf.Clamp(sunlightBoost,1,1.5f),Mathf.Clamp(warmBounce,0,.2f),Mathf.Clamp01(reflections)));
        commands.SetGlobalColor(TintId,tint);
        // Soft contact beneath the active car, aligned with its actual yaw
        // during a slide. No decal mesh to clip through a banked corner.
        if (chase && chase.Target)
        {
            var car = chase.Target.transform;
            if (!chassis || chassis.transform != car) chassis = car.GetComponent<BoxCollider>();
            var centre = car.TransformPoint(chassis.center);
            var size = Vector3.Scale(chassis.size, car.lossyScale);
            var forward = new Vector2(car.forward.x, car.forward.z).normalized;
            commands.SetGlobalVector(ContactId, new Vector4(centre.x, centre.y - size.y*.5f, centre.z, 1));
            commands.SetGlobalVector(FootprintId, new Vector4(forward.x, forward.y, size.x*.5f, size.z*.5f));
        }
        context.ExecuteCommandBuffer(commands);
        CommandBufferPool.Release(commands);
    }

    private void EndCamera(ScriptableRenderContext context, Camera camera)
    {
        if (!AppliesTo(camera)) return;
        var commands = CommandBufferPool.Get("End menu parking sunlight");
        commands.SetGlobalVector(LightId,Vector4.zero);
        commands.SetGlobalVector(ContactId,Vector4.zero);
        context.ExecuteCommandBuffer(commands);
        CommandBufferPool.Release(commands);
    }
}
