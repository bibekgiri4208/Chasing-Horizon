using UnityEngine;
using UnityEngine.Pool;

// Restrict the expensive screen-space filters, not the resolution of the masks.
// An empty Rect means full frame (unknown view, cockpit or near-plane crossing).
internal struct CarInkRegion
{
    private Vector2 min, max;
    private bool visible;

    internal static bool Measure(Transform car, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        using var pool = ListPool<MeshRenderer>.Get(out var renderers);
        car.GetComponentsInChildren(false, renderers);
        Matrix4x4 toLocal = car.worldToLocalMatrix;
        foreach (var renderer in renderers)
        {
            if (!renderer.enabled || renderer.name == "Underglow light pool") continue;
            Bounds local = renderer.localBounds;
            Matrix4x4 toCar = toLocal * renderer.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 point = toCar.MultiplyPoint3x4(Corner(local, i));
                if (!found) { bounds = new Bounds(point, Vector3.zero); found = true; }
                else bounds.Encapsulate(point);
            }
        }
        return found;
    }

    private static Vector3 Corner(Bounds bounds, int i) => new Vector3(
        (i & 1) == 0 ? bounds.min.x : bounds.max.x,
        (i & 2) == 0 ? bounds.min.y : bounds.max.y,
        (i & 4) == 0 ? bounds.min.z : bounds.max.z);

    internal static Rect Project(Camera view, MenuRenderBudget menu, int width, int height, float stroke)
    {
        if (view.stereoEnabled || view.allowDynamicResolution || view.rect != new Rect(0, 0, 1, 1))
            return default;
        var region = new CarInkRegion();
        if (menu)
        {
            if (!menu.TryGetInkBounds(view, out var car, out var bounds) ||
                !region.Include(view, car, bounds)) return default;
        }
        else if (Application.isPlaying && view.TryGetComponent<RacingChaseCamera>(out var chase))
        {
            if (chase.IsFirstPerson || !chase.Target || !chase.Target.isActiveAndEnabled) return default;
            var scene = view.gameObject.scene;
            foreach (var car in ArcadeCarController.RunningCars)
                if (car && car.gameObject.scene == scene && !region.Include(view, car.transform, car.InkBounds))
                    return default;
            foreach (var car in TougeParkedCar.Active)
                if (car && car.gameObject.scene == scene && !region.Include(view, car.transform, car.InkBounds))
                    return default;
        }
        else if (Application.isPlaying && view.TryGetComponent<ChasingHorizon.Drag.DragChaseCamera>(out var drag))
        {
            if (!drag.race || !drag.race.Vehicle ||
                !region.Include(view, drag.race.Vehicle, drag.race.InkBounds)) return default;
        }
        return region.Scissor(width, height, stroke);
    }

    private bool Include(Camera view, Transform car, Bounds bounds)
    {
        if (bounds.size == Vector3.zero) return false;
        Matrix4x4 toWorld = car.localToWorldMatrix;
        Vector2 lo = Vector2.positiveInfinity, hi = Vector2.negativeInfinity;
        int behind = 0;
        for (int i = 0; i < 8; i++)
        {
            Vector3 point = view.WorldToViewportPoint(toWorld.MultiplyPoint3x4(Corner(bounds, i)));
            if (point.z <= view.nearClipPlane) { behind++; continue; }
            lo = Vector2.Min(lo, point);
            hi = Vector2.Max(hi, point);
        }
        if (behind == 8) return true;
        if (behind != 0) return false;
        if (hi.x < 0 || hi.y < 0 || lo.x > 1 || lo.y > 1) return true;
        min = visible ? Vector2.Min(min, lo) : lo;
        max = visible ? Vector2.Max(max, hi) : hi;
        visible = true;
        return true;
    }

    private Rect Scissor(int width, int height, float stroke)
    {
        if (!visible) return default;
        // Both sample rings plus bilinear footprints, MSAA and projection jitter.
        int pad = Mathf.CeilToInt(Mathf.Max(stroke * 1.1f, 1.08f) * height / 1080f) + 4;
        int left = Mathf.Max(0, Mathf.FloorToInt(min.x * width) - pad);
        int right = Mathf.Min(width, Mathf.CeilToInt(max.x * width) + pad);
        // Intermediate targets can be flipped vertically. Cover either origin.
        int inset = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(min.y, 1f - max.y) * height) - pad);
        if (right <= left || height <= 2 * inset) return default;
        return Rect.MinMaxRect(left, inset, right, height - inset);
    }
}
