using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

// Renders only the showcase meshes, with the same materials as the full-size car.
public sealed class GarageCarThumbnail : MonoBehaviour
{
    [SerializeField] private RawImage image;
    private const int Layer = 31;
    private static readonly Vector3 Stage = new Vector3(0, 300, 0);
    private Camera cameraView;
    private RenderTexture target;
    private GameObject model;
    private Transform pendingCar;
    private GarageCar pendingType;
    private int pendingStyle;

    public void Show(Transform car, GarageCar type, int style)
    {
        pendingCar = car;
        pendingType = type;
        pendingStyle = style;
    }

    private void LateUpdate() => RenderPending();

    public void RenderPending()
    {
        if (!isActiveAndEnabled || !pendingCar || !image) return;
        var car = pendingCar;
        pendingCar = null;
        if (!cameraView)
        {
            var go = new GameObject("Garage thumbnail camera") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            cameraView = go.AddComponent<Camera>();
            cameraView.enabled = false;
            cameraView.clearFlags = CameraClearFlags.SolidColor;
            cameraView.backgroundColor = new Color(0, 0, 0, 0);
            cameraView.orthographic = true;
            cameraView.cullingMask = 1 << Layer;
            cameraView.nearClipPlane = .1f;
            cameraView.farClipPlane = 12f;
            cameraView.allowHDR = false;
            target = new RenderTexture(600, 250, 24, RenderTextureFormat.ARGB32);
            cameraView.targetTexture = target;
            image.texture = target;
            image.color = Color.white;
        }
        if (model) { model.SetActive(false); Destroy(model); }
        model = new GameObject("Thumbnail meshes") { hideFlags = HideFlags.DontSave, layer = Layer };
        model.transform.SetParent(transform, false);
        model.transform.position = Stage;
        CopyMeshes(car, model.transform);
        GarageLivery.Apply(model.transform, pendingType, pendingStyle);
        Bounds bounds = new Bounds(Stage, Vector3.zero);
        foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
            bounds.Encapsulate(renderer.bounds);
        Vector3 focus = bounds.center + Vector3.up * .025f;
        cameraView.transform.position = focus + new Vector3(3.4f, 1.25f, 5f);
        cameraView.transform.LookAt(focus);
        cameraView.orthographicSize = Mathf.Max(bounds.size.y * .72f, bounds.size.z * .25f);
        cameraView.Render();
        model.SetActive(false);
    }

    private static void CopyMeshes(Transform source, Transform destination)
    {
        if (source.TryGetComponent<MeshFilter>(out var mesh) &&
            source.TryGetComponent<MeshRenderer>(out var renderer) && renderer.enabled)
        {
            destination.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
            var copy = destination.gameObject.AddComponent<MeshRenderer>();
            copy.sharedMaterials = renderer.sharedMaterials;
            copy.shadowCastingMode = ShadowCastingMode.Off;
            copy.receiveShadows = false;
        }
        foreach (Transform child in source)
        {
            if (!child.gameObject.activeSelf || !child.GetComponentInChildren<MeshRenderer>()) continue;
            var node = new GameObject(child.name) { layer = Layer };
            node.transform.SetParent(destination, false);
            node.transform.SetLocalPositionAndRotation(child.localPosition, child.localRotation);
            node.transform.localScale = child.localScale;
            CopyMeshes(child, node.transform);
        }
    }

    private void OnDestroy()
    {
        if (target)
        {
            if (cameraView) cameraView.targetTexture = null;
            target.Release();
            Destroy(target);
        }
    }
}
