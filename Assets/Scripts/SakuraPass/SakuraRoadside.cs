using System.Collections;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    private IEnumerator SpringRoadside(bool background)
    {
        var props = RentMesh();
        var rocks = RentMesh();
        var wall = RentMesh();
        try
        {
            for (int start = 60; start < FinishDistance - 38; start += 100)
            {
                for (int d = start; d < start + 100 && d < FinishDistance - 38; d += 5)
                {
                    var s = SampleAtDistance(d);
                    int outside = s.crossfall > 0 ? 1 : -1;
                    if (d % 15 == 0 && Mathf.Abs(s.crossfall) > .021f)
                        Chevron(props, s.position + Vector3.up * .04f, s.forward, s.Right, outside,
                            roadHalfWidth + 1.42f, PaddockNavy, PaddockGold);
                    uint hash = ForestHash(d, outside, seed);
                    int side = (hash & 1) == 0 ? -1 : 1;
                    bool cut = (d >= 680 && d < 755) || (d >= 970 && d < 1045) || (d >= 1140 && d < 1210);
                    // Stay on the uphill side for the entire wall, including
                    // the changes of steering lock in the two return traverses.
                    if (cut) side = d >= 970 && d < 1045 ? -1 : 1;
                    if (cut ? hash % 3 != 0 : hash % 7 == 0)
                    {
                        float size = cut ? 1.1f + hash % 6 * .35f : .52f + hash % 5 * .29f;
                        var boulder = s.position + s.Right * (side * (roadHalfWidth + size + 2.9f));
                        boulder.y = TerrainMeshHeight(boulder.x, boulder.z) - size * (cut ? .38f : .24f);
                        rocks.Limestone(boulder, size, hash % 628 * .01f, PaddockSteel);
                    }
                    if (!cut) continue;
                    var end = SampleAtDistance(d + 5);
                    Vector3 p = s.position + s.Right * (side * (roadHalfWidth + 1.95f));
                    Vector3 q = end.position + end.Right * (side * (roadHalfWidth + 1.95f));
                    // Three stepped courses of slate. A single continuous
                    // low-friction face keeps the individual joints out of physics.
                    for (int j = 0; j < 3; j++)
                    {
                        var tint = Color.Lerp(new Color(.36f, .39f, .43f), PaddockSteel, (hash + j) % 5 * .12f);
                        props.RibbonBox(p, q, s.Right, end.Right, .32f - .04f * j,
                            j == 0 ? -.65f : j * .48f, (j + 1) * .48f, tint, true, true);
                    }
                    wall.RibbonBox(p, q, s.Right, end.Right, .32f, -.65f, 1.44f, Color.white,
                        d == 680 || d == 970 || d == 1140, d == 750 || d == 1040 || d == 1205);
                }
                string label = "Ridge boulders " + start;
                foreach (var step in Steps(rocks.BakeSteps(label, generated, PropMaterial))) yield return step;
                SetStoneOutline(generated.Find(label));
                foreach (var step in Steps(props.BakeSteps("Pass chevrons and slate " + start,
                    generated, PropMaterial))) yield return step;
                props.Reuse(default);
                rocks.Reuse(default);
            }
            foreach (var step in Steps(wall.BakeSteps("Slate retaining wall", generated, PropMaterial,
                true, false, background, visible: false))) yield return step;
            generated.Find("Slate retaining wall").GetComponent<MeshCollider>().sharedMaterial = TougeRailPhysics;
        }
        finally { ReturnMesh(wall); ReturnMesh(rocks); ReturnMesh(props); }
    }
}
