using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Scene-local controls. The renderer feature does nothing in other scenes.
[ExecuteAlways, DisallowMultipleComponent]
public sealed class AlpineAtmosphere : MonoBehaviour
{
    [Header("Distant aerial perspective")]
    public Color hazeColor = new Color(.69f, .79f, .85f);
    [Range(0f, .003f)] public float hazeDensity = .00032f;
    [Min(20f)] public float hazeHeight = 1100f;
    [Min(100f)] public float maximumDistance = 3600f;

    [Header("Low-lying, drifting valley mist")]
    public Color mistColor = new Color(.78f, .83f, .82f);
    [Range(0f, .015f)] public float mistDensity = .00045f;
    public float mistBaseHeight = 3f;
    [Min(1f)] public float mistHeight = 18f;
    [Min(50f)] public float mistDistance = 520f;
    [Min(100f)] public float noiseRepeatDistance = 2000f;
    [Range(0f, 1f)] public float patchiness = .75f;
    public Vector2 wind = new Vector2(.65f, .22f);
    [Min(0f)] public float clearDistance = 18f;
    [Min(1f)] public float nearFadeDistance = 55f;
    [Range(0f, 1f)] public float sunScattering = .45f;

    [Header("Rendering cost")]
    [Range(12, 40)] public int raySteps = 24;
    [Range(2, 4)] public int downsample = 3;
    public bool sunShadows = true;

    private static readonly List<AlpineAtmosphere> Instances = new List<AlpineAtmosphere>();
    private AlpineEndlessRoad course;
    private void OnEnable() { course = GetComponent<AlpineEndlessRoad>(); Instances.Add(this); }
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
