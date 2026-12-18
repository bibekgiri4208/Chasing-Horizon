using UnityEngine;

// Scene identity and inspection facade. Desert and Alpine now use exactly the
// same proven drift/collision/streaming implementation instead of separate games.
[ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(AlpineEndlessRoad))]
public sealed class DesertDuneEndless : MonoBehaviour
{
    public AlpineEndlessRoad Course => GetComponent<AlpineEndlessRoad>();
    public int seed => Course.seed;
    public ArcadeCarController driver => Course.driver;
    public bool StartupReady => Course.StartupReady;
    public float StartupProgress => Course.StartupProgress;
    public int LiveChunks => Course.LiveRoadChunks;
    public int OriginShifts => Course.OriginShifts;
    public Vector3 RoadPosition(double distance) => Course.SampleAtDistance(distance).position;

    [ContextMenu("Rebuild Desert Dune Preview")]
    public void Rebuild() => Course.Rebuild();
}
