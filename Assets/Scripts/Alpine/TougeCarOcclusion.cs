using UnityEngine;
using UnityEngine.Rendering;

// One camera-scoped upload for asphalt, painted lines and the gravel verge.
// The two parking areas are far apart; at most six displays are nearby.
internal sealed class TougeCarOcclusion
{
    internal static readonly int CountId = Shader.PropertyToID("_TougeCarCount");
    internal static readonly int InkRangeId = Shader.PropertyToID("_TougeInkRange");
    private static readonly int ContactsId = Shader.PropertyToID("_TougeContacts");
    private const int MaxCars = 8, Stride = 7;
    private readonly Vector4[] contacts = new Vector4[MaxCars * Stride];
    private int count;

    internal void Publish(CommandBuffer commands, Camera camera, RacingChaseCamera chase)
    {
        // A four-pixel stroke at 6 m in the 60-degree chase view. This stays
        // active even when all parked cars are beyond the contact-shadow range.
        float range = camera.orthographic ? 0 : 6f * camera.projectionMatrix.m11 * Mathf.Tan(30f * Mathf.Deg2Rad);
        commands.SetGlobalFloat(InkRangeId, range);
        count = 0;
        Vector3 eye = camera.transform.position;
        var scene = chase.gameObject.scene;
        if (chase.Target && chase.Target.gameObject.activeInHierarchy)
            Add(chase.Target.transform, eye, chase.Target, null);
        foreach (var car in ArcadeCarController.RunningCars)
            if (car && car != chase.Target && car.gameObject.scene == scene)
                Add(car.transform, eye, car, null);
        foreach (var display in TougeParkedCar.Active)
            if (display && display.gameObject.scene == scene)
                Add(display.transform, eye, null, display);
        commands.SetGlobalInteger(CountId, count);
        if (count > 0) commands.SetGlobalVectorArray(ContactsId, contacts);
    }

    private void Add(Transform car, Vector3 eye, ArcadeCarController driver, TougeParkedCar display)
    {
        float distanceSq = (eye - car.position).sqrMagnitude;
        // Fade out before parked displays reach their lowest quality LOD cutoff.
        float range = display ? 24 : 36;
        if (count == MaxCars || distanceSq >= range * range || !car.TryGetComponent<BoxCollider>(out var box)) return;
        float fade = 1 - Mathf.InverseLerp(.4f, 1, distanceSq / (range * range));
        Vector3 centre = car.TransformPoint(box.center - Vector3.up * (box.size.y * .5f));
        Vector3 halfSize = Vector3.Scale(box.size, car.lossyScale) * .5f;
        Vector3 right = car.right, ahead = car.forward;
        int start = count++ * Stride;
        contacts[start] = new Vector4(centre.x, centre.y, centre.z, fade);
        contacts[start + 1] = new Vector4(right.x, right.y, right.z, halfSize.x);
        contacts[start + 2] = new Vector4(ahead.x, ahead.y, ahead.z, halfSize.z);
        for (int i = 0; i < 4; i++)
        {
            Vector4 tread = Vector4.zero;
            if (driver && driver.TryGetWheelVisualContact(i, out var point, out float radius, out var forward))
                tread = Tread(point, forward, radius);
            else if (display && display.Wheels[i])
                tread = Tread(display.Wheels[i].position, ahead, halfSize.x * .36f);
            contacts[start + 3 + i] = tread;
        }
    }

    private static Vector4 Tread(Vector3 point, Vector3 forward, float radius) =>
        new(point.x, point.z, forward.x / radius, forward.z / radius);
}
