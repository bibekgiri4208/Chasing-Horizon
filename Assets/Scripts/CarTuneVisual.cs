using UnityEngine;

// Static showroom wheels; driving composes the same camber before wheel spin.
[DisallowMultipleComponent]
public sealed class CarTuneVisual : MonoBehaviour
{
    private static readonly string[] WheelNames = { "FL", "FR", "RL", "RR" };
    private readonly Transform[] wheels = new Transform[4];
    private readonly Vector3[] positions = new Vector3[4];
    private readonly Quaternion[] rotations = new Quaternion[4];
    private bool initialized, posed;
    public int Option { get; private set; }

    public bool SetOption(int option)
    {
        if (!initialized)
        {
            for (int i = 0; i < wheels.Length; i++)
            {
                wheels[i] = transform.Find(WheelNames[i]);
                if (!wheels[i]) return false;
            }
            initialized = true;
        }
        RestorePose();
        Option = GarageTunes.Clamp(option);
        RefreshPose();
        return true;
    }

    // Body-kit fitting must see the unmodified mounts, including on first fit.
    public void RestorePose()
    {
        if (!posed) return;
        for (int i = 0; i < wheels.Length; i++)
            if (wheels[i]) wheels[i].SetLocalPositionAndRotation(positions[i], rotations[i]);
        posed = false;
    }

    public void RefreshPose()
    {
        RestorePose();
        if (!initialized || Option == GarageTunes.Default) return;
        for (int i = 0; i < wheels.Length; i++)
        {
            var wheel = wheels[i];
            positions[i] = wheel.localPosition;
            rotations[i] = wheel.localRotation;
            // Imports have different axle axes and sometimes off-centre pivots.
            // Rotate the entire tire/rim assembly around its measured centre.
            Bounds bounds = new Bounds();
            bool found = false;
            foreach (var filter in wheel.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh) continue;
                var mesh = filter.sharedMesh.bounds;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 point = mesh.center + Vector3.Scale(mesh.extents, new Vector3(
                        (corner & 1) == 0 ? -1f : 1f,
                        (corner & 2) == 0 ? -1f : 1f,
                        (corner & 4) == 0 ? -1f : 1f));
                    point = transform.InverseTransformPoint(filter.transform.TransformPoint(point));
                    if (!found) { bounds = new Bounds(point, Vector3.zero); found = true; }
                    else bounds.Encapsulate(point);
                }
            }
            Vector3 center = found ? transform.TransformPoint(bounds.center) : wheel.position;
            Quaternion tilt = transform.rotation * GarageTunes.WheelRotation(Option, i) * Quaternion.Inverse(transform.rotation);
            wheel.SetPositionAndRotation(center + tilt * (wheel.position - center), tilt * wheel.rotation);
        }
        posed = true;
    }

    private void OnDestroy() => RestorePose();
}
