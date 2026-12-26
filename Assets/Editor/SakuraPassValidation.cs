using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SakuraPassValidation
{
    [MenuItem("Tools/Chasing Horizon/Validate Sakura Pass")]
    public static void Validate()
    {
        const string scenePath = "Assets/Scenes/Sakura Pass.unity";
        var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(scenePath);
        bool opened = !scene.isLoaded;
        if (opened) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        try
        {
            var road = scene.GetRootGameObjects().SelectMany(g =>
                g.GetComponentsInChildren<AlpineEndlessRoad>()).Single();
            if (!road.StreamingReady || !road.sakuraPass || !road.GetComponent<TougeDownhillRun>() ||
                road.CourseLength < 1700 || road.CourseLength - road.FinishDistance < 100)
                throw new InvalidOperationException("Incomplete Sakura Pass course or race setup");
            var cars = scene.GetRootGameObjects().SelectMany(g =>
                g.GetComponentsInChildren<ArcadeCarController>(true)).ToArray();
            if (cars.Length != Enum.GetValues(typeof(GarageCar)).Length ||
                cars.Any(c => Vector3.Distance(c.transform.position, road.SampleAtDistance(7).position) > .5f))
                throw new InvalidOperationException("Check garage lineup and vehicle grid poses");
            if (!road.springBlossomMaterial || ShaderUtil.ShaderHasError(road.springBlossomMaterial.shader)
                || !road.mountainMaterial || ShaderUtil.ShaderHasError(road.mountainMaterial.shader)
                || !road.FinishPaddock || road.GetComponentsInChildren<TougeParkedCar>().Length != 6)
                throw new InvalidOperationException("Check spring foliage, start and finish assets");
            Physics.SyncTransforms();
            float maxGrade = 0, maxTurn = 0, low = float.MaxValue, high = float.MinValue;
            float straight = 0, longest = 0, sweep = 0;
            var hits = new RaycastHit[32];
            int probes = 0;
            for (float d = 1.37f; d < road.CourseLength - 1; d += .75f)
            {
                var s = road.SampleAtDistance(d);
                var next = road.SampleAtDistance(d + 1);
                maxGrade = Mathf.Max(maxGrade, Mathf.Abs(s.forward.y) / Vector3.ProjectOnPlane(s.forward, Vector3.up).magnitude);
                float turn = Mathf.Abs(Vector3.SignedAngle(s.forward, next.forward, Vector3.up));
                maxTurn = Mathf.Max(maxTurn, turn);
                if (d > TougeDownhillRun.StartDistance && d < road.FinishDistance)
                {
                    sweep += turn * .75f;
                    straight = turn < .25f ? straight + .75f : 0;
                    longest = Mathf.Max(longest, straight);
                }
                low = Mathf.Min(low, s.position.y);
                high = Mathf.Max(high, s.position.y);
                for (int lane = -1; lane <= 1; lane++)
                {
                    Vector3 p = s.position + s.Right * (lane * (road.roadHalfWidth - .15f));
                    int count = Physics.RaycastNonAlloc(p + Vector3.up * 2, Vector3.down, hits, 2.3f);
                    bool asphalt = false;
                    for (int h = 0; h < count; h++)
                    {
                        var hit = hits[h];
                        if (!hit.transform.IsChildOf(road.transform)) continue;
                        if (hit.collider.name == "Alpine Asphalt" && Mathf.Abs(hit.point.y - p.y - .13f) < .015f)
                            asphalt = true;
                        else if (hit.point.y > p.y + .13f)
                            throw new InvalidOperationException($"Blocked at {d} m by {hit.collider.name}");
                    }
                    if (!asphalt) throw new InvalidOperationException($"Missing asphalt at {d} m, lane {lane}");
                    probes++;
                }
            }
            if (maxGrade > .09f || maxTurn > 3.9f || longest > 25 || sweep < 3200)
                throw new InvalidOperationException($"Route outside envelope: {maxGrade:P1}, {maxTurn:F2} deg/m, {longest:F1} m straight, {sweep:F0} deg");
            Debug.Log($"Sakura Pass: {probes} surface probes, {road.CourseLength:F1} m, " +
                $"height {low:F1}–{high:F1}, max grade {maxGrade:P1}, max turn {maxTurn:F2} deg/m, " +
                $"{longest:F1} m longest straight, {sweep:F0} deg total sweep, {cars.Length} grid poses.");
        }
        finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
    }
}
