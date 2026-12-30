using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Scene-local controls. The renderer feature does nothing in other scenes.
[ExecuteAlways, DisallowMultipleComponent]
public sealed class AlpineAtmosphere : MonoBehaviour
{
    [Header("Distant aerial perspective")]
    public Color hazeColor = new Color(.69f, .79f, .85f);
    [Range(0f, .003f)] public float hazeDensity = .00042f;
    [Min(20f)] public float hazeHeight = 1100f;
    [Min(100f)] public float maximumDistance = 3600f;

    [Header("Low-lying, drifting valley mist")]
    public Color mistColor = new Color(.78f, .83f, .82f);
    [Range(0f, .015f)] public float mistDensity = .0014f;
    public float mistBaseHeight = 32f;
    [Min(1f)] public float mistHeight = 42f;
    [Min(50f)] public float mistDistance = 1000f;
    [Min(100f)] public float noiseRepeatDistance = 2000f;
    [Range(0f, 1f)] public float patchiness = .75f;
    public Vector2 wind = new Vector2(.65f, .22f);
    [Min(0f)] public float clearDistance = 28f;
    [Min(1f)] public float nearFadeDistance = 85f;
    [Range(0f, 1f)] public float sunScattering = .45f;
    [Range(0f, 1f)] public float valleySunShafts;
    [Range(0f, 1f)] public float ridgeMist;

    [Header("Local volumetric light (zero density disables the pass)")]
    [Range(0f, .03f)] public float localFogDensity;
    [Range(0f, 3f)] public float shaftStrength = 1f;
    [System.NonSerialized] public float localGroundOffset;
    public Color shaftColor = new Color(1f, .88f, .66f);
    [Tooltip("World XZ offset toward the canopy per metre of height. Zero follows the main light.")]
    public Vector2 shaftSlope;
    [Tooltip("Up to eight openings: world X, Z at ground level, radius in metres, intensity.")]
    public Vector4[] sunOpenings = System.Array.Empty<Vector4>();

    [Header("Rendering cost")]
    [Tooltip("Six height-integrated noise samples, without volumetric shadow marching. Retains the same depth-aware composite.")]
    public bool lightweightMist = true;
    [Range(12, 40)] public int raySteps = 24;
    [Range(2, 4)] public int downsample = 3;
    public bool sunShadows = true;
    [Tooltip("Keep thin foreground geometry in the atmosphere's MSAA depth resolve.")]
    public bool protectForegroundEdges;

    [Header("Optional distant softening (off on driving tracks)")]
    [Min(0f)] public float farBlurStart = 18f;
    [Min(1f)] public float farBlurEnd = 64f;
    [Range(0f, 4f)] public float farBlurRadius = 0f;

    private static readonly List<AlpineAtmosphere> Instances = new List<AlpineAtmosphere>();
    private AlpineEndlessRoad course;
    private FreeRoamWorld island;
    internal bool HasRoad => course || island;
    internal bool IsIsland => island;
    internal Vector4 WaterView(Camera camera) => island && camera.cameraType==CameraType.Game
        ? island.WaterView(camera.transform.position) : Vector4.zero;
    private void OnEnable() { course = GetComponent<AlpineEndlessRoad>(); island = GetComponent<FreeRoamWorld>(); Instances.Add(this); }
    private void OnDisable() { Instances.Remove(this); }

    public static AlpineAtmosphere ForCamera(Camera camera)
    {
        if (!camera || camera.orthographic ||
            (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView)) return null;
        Scene scene = camera.cameraType == CameraType.SceneView ? SceneManager.GetActiveScene() : camera.gameObject.scene;
        for (int i = 0; i < Instances.Count; i++)
            if (Instances[i] && Instances[i].isActiveAndEnabled && Instances[i].gameObject.scene == scene) return Instances[i];
        return null;
    }

    public Vector3 NoiseOrigin => course ? course.AtmosphereOrigin(Mathf.Max(100, noiseRepeatDistance)) : Vector3.zero;
}
