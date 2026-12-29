using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class MenuDriftingLeaves
{
    [Header("Visible parking-lot ground only")]
    [SerializeField, Range(0, 400)] private int fallenLeafCount = 72;

    private MeshFilter parkingSurface;
    private Mesh groundMesh;
    private MeshRenderer groundRenderer;
    private Matrix4x4 groundView, groundProjection, groundSurface;
    private int builtGroundCount = -1;
    private Mesh sourceGroundMesh;
    private MainMenuController parkingMenu;
    private Transform clearanceCar, groundCar;
    private Bounds clearanceBounds;
    private Rect carFootprint, groundCarFootprint;
    private Matrix4x4 worldToCar, groundPavementToCar;

    private void UpdateCarClearance()
    {
        if (!parkingMenu) parkingMenu = FindAnyObjectByType<MainMenuController>();
        clearanceCar = parkingMenu && parkingMenu.menuCamera == view ? parkingMenu.displayCar : null;
        if (!clearanceCar) return;
        if (!parkingMenu.TryGetShowcaseBounds(out clearanceBounds))
        {
            clearanceCar = null;
            return;
        }
        worldToCar = clearanceCar.worldToLocalMatrix;
        Vector3 scale = clearanceCar.lossyScale;
        float marginX = .12f / Mathf.Max(.001f, Mathf.Abs(scale.x));
        float marginZ = .12f / Mathf.Max(.001f, Mathf.Abs(scale.z));
        carFootprint = Rect.MinMaxRect(clearanceBounds.min.x - marginX, clearanceBounds.min.z - marginZ,
            clearanceBounds.max.x + marginX, clearanceBounds.max.z + marginZ);
    }

    private bool InsideCar(Vector3 worldPosition)
    {
        if (!clearanceCar) return false;
        Vector3 point = worldToCar.MultiplyPoint3x4(worldPosition);
        return carFootprint.Contains(new Vector2(point.x, point.z)) && point.y < clearanceBounds.max.y + .1f;
    }

    private void FindParkingSurface()
    {
        if (parkingSurface) return;
        foreach (var root in gameObject.scene.GetRootGameObjects())
        {
            if (root.name != "Sakura Parking Lot") continue;
            var asphalt = root.transform.Find("Asphalt");
            if (asphalt) parkingSurface = asphalt.GetComponent<MeshFilter>();
            break;
        }
    }

    private void RefreshGround()
    {
        if (!parkingSurface || !parkingSurface.sharedMesh)
        {
            if (groundRenderer) groundRenderer.enabled = false;
            return;
        }
        int count = Mathf.Clamp(fallenLeafCount, 0, 400);
        Matrix4x4 surfaceMatrix = parkingSurface.transform.localToWorldMatrix;
        Matrix4x4 pavementToCar = clearanceCar ? worldToCar * surfaceMatrix : Matrix4x4.identity;
        if (groundMesh && builtGroundCount == count && sourceGroundMesh == parkingSurface.sharedMesh &&
            groundView == view.worldToCameraMatrix && groundProjection == view.projectionMatrix &&
            groundSurface == surfaceMatrix && groundCar == clearanceCar &&
            (!clearanceCar || (groundCarFootprint == carFootprint && groundPavementToCar == pavementToCar)))
        {
            if (groundRenderer.sharedMaterial != leafMaterial) groundRenderer.sharedMaterial = leafMaterial;
            return;
        }
        if (!groundMesh)
        {
            groundMesh = new Mesh { name = "Visible parking-lot fallen green leaves", hideFlags = HideFlags.HideAndDontSave };
            var batch = new GameObject("Fallen green leaves - Main Camera frame", typeof(MeshFilter), typeof(MeshRenderer))
                { hideFlags = HideFlags.HideAndDontSave, layer = gameObject.layer };
            // A sibling, not a camera child: settled leaves never follow camera motion.
            batch.transform.SetParent(parkingSurface.transform, false);
            batch.GetComponent<MeshFilter>().sharedMesh = groundMesh;
            groundRenderer = batch.GetComponent<MeshRenderer>();
            groundRenderer.shadowCastingMode = ShadowCastingMode.Off;
            groundRenderer.receiveShadows = false;
            groundRenderer.lightProbeUsage = LightProbeUsage.Off;
            groundRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            groundRenderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            groundRenderer.enabled = false;
        }
        groundView = view.worldToCameraMatrix;
        groundProjection = view.projectionMatrix;
        groundSurface = surfaceMatrix;
        groundCar = clearanceCar;
        groundCarFootprint = carFootprint;
        groundPavementToCar = pavementToCar;
        builtGroundCount = count;
        sourceGroundMesh = parkingSurface.sharedMesh;
        var rng = new System.Random(6895);
        float Range(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
        var points = new List<Vector3>(count * 6);
        var tint = new List<Color32>(count * 6);
        var uv = new List<Vector2>(count * 6);
        var indices = new List<int>(count * 12);
        Bounds bounds = parkingSurface.sharedMesh.bounds;
        int[] shape = { 0, 3, 1, 1, 3, 4, 1, 4, 2, 2, 4, 5 };
        var leaf = new Vector3[6];
        for (int attempt = 0; points.Count < count * 6 && attempt < count * 80; attempt++)
        {
            // Sample actual pavement area, not screen pixels. Equal screen-space
            // spacing concentrates large leaves at the camera's feet; world-space
            // scatter also reaches the farther parking bays naturally.
            Vector3 center = new Vector3(Range(bounds.min.x + .12f, bounds.max.x - .12f), .008f,
                Range(bounds.min.z + .12f, bounds.max.z - .12f));
            Vector3 screen = view.WorldToViewportPoint(parkingSurface.transform.TransformPoint(center));
            if (screen.z <= view.nearClipPlane || screen.z > Mathf.Min(18, view.farClipPlane) ||
                screen.x < .02f || screen.x > .98f || screen.y < .02f || screen.y > .98f) continue;
            // Don't spend geometry behind the main menu's opaque button column.
            if (screen.x < .39f && screen.y > .12f) continue;
            if (InsideCar(parkingSurface.transform.TransformPoint(center))) continue;
            float angle = Range(0, Mathf.PI * 2);
            float length = Range(.045f, .105f);
            Vector3 along = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (length * .5f);
            Vector3 across = Vector3.Cross(Vector3.up, along) * Range(.43f, .62f);
            center.y = .008f; // Above road markings, without a camera-facing depth bias.
            Vector3 fold = Vector3.up * Range(.001f, .004f);
            leaf[0] = center - along - across;
            leaf[1] = center - along + fold;
            leaf[2] = center - along + across;
            leaf[3] = center + along - across;
            leaf[4] = center + along + fold;
            leaf[5] = center + along + across;
            bool inside = true;
            Vector2 carMin = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 carMax = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            foreach (Vector3 point in leaf)
            {
                Vector3 p = view.WorldToViewportPoint(parkingSurface.transform.TransformPoint(point));
                inside &= p.z > view.nearClipPlane && p.z < view.farClipPlane &&
                    p.x >= .015f && p.x <= .985f && p.y >= .018f && p.y <= .985f;
                if (clearanceCar)
                {
                    Vector3 carPoint = pavementToCar.MultiplyPoint3x4(point);
                    var xz = new Vector2(carPoint.x, carPoint.z);
                    carMin = Vector2.Min(carMin, xz);
                    carMax = Vector2.Max(carMax, xz);
                }
            }
            if (!inside) continue;
            // Test the whole leaf, including its tips, not only its center.
            if (clearanceCar && Rect.MinMaxRect(carMin.x, carMin.y, carMax.x, carMax.y).Overlaps(carFootprint)) continue;
            int first = points.Count;
            Color color = Color.Lerp(darkTint, lightTint, Range(.15f, .95f));
            color.a = 1;
            Color32 pigment = linear ? color.linear : color;
            for (int j = 0; j < leaf.Length; j++)
            {
                points.Add(leaf[j]);
                tint.Add(pigment);
                uv.Add(new Vector2(j % 3 * .5f, j / 3));
            }
            foreach (int index in shape) indices.Add(first + index);
        }
        groundMesh.Clear();
        groundMesh.SetVertices(points);
        groundMesh.SetColors(tint);
        groundMesh.SetUVs(0, uv);
        groundMesh.SetTriangles(indices, 0);
        groundMesh.RecalculateBounds();
        groundRenderer.sharedMaterial = leafMaterial;
    }

    private void ReleaseGround()
    {
        if (groundRenderer)
        {
            groundRenderer.enabled = false;
            Release(groundRenderer.gameObject);
        }
        if (groundMesh) Release(groundMesh);
        groundRenderer = null;
        groundMesh = null;
        builtGroundCount = -1;
    }
}
