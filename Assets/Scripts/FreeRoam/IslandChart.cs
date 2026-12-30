using UnityEngine;
using UnityEngine.UI;

// Rebuilt when the pause page opens. No second camera, map texture or
// per-frame work, and the chart cannot diverge from the driving geometry.
public sealed class IslandChart : MaskableGraphic
{
    internal static readonly Color32 Harbour = new(255, 158, 201, 255), Beacon = new(255, 210, 95, 255),
        Sea = new(15, 133, 164, 255), Position = new(255, 255, 255, 255);
    internal static readonly Color32[] Ink = {
        new(255,232,38,255),new(255,66,76,255),new(255,153,33,255),
        new(80,246,249,255),new(218,210,201,255),new(255,255,255,255),new(255,255,255,255) };
    private static readonly Color32 Edge = new(20, 36, 49, 255);
    private FreeRoamWorld world;
    internal void Bind(FreeRoamWorld source)
    {
        world = source;
        raycastTarget = false;
        SetVerticesDirty();
    }
    protected override void OnEnable()
    {
        base.OnEnable();
        SetVerticesDirty();
    }
    protected override void OnPopulateMesh(VertexHelper v)
    {
        v.Clear();
        if (!world || !world.Ready) return;
        var map = world.island;
        var rect = rectTransform.rect;
        const int span = 1440, cells=120;
        Vector2 Project(Vector3 p) => rect.center + new Vector2(p.x, p.z) * (rect.width / span);
        void Strip(Vector2 a, Vector2 b, float width, Color32 color)
        {
            var n = (b - a).normalized;
            var side = new Vector2(-n.y, n.x) * width;
            a -= n * .4f; b += n * .4f;
            int k = v.currentVertCount;
            v.AddVert(a + side, color, Vector2.zero); v.AddVert(b + side, color, Vector2.zero);
            v.AddVert(b - side, color, Vector2.zero); v.AddVert(a - side, color, Vector2.zero);
            v.AddTriangle(k, k + 1, k + 2); v.AddTriangle(k, k + 2, k + 3);
        }
        for (int j = 0; j <= cells; j++)
            for (int i = 0; i <= cells; i++)
            {
                int x = i * (span/cells) - span/2, z = j * (span/cells) - span/2;
                float h = map.Ground(x, z);
                Color c = h < 0 ? Sea : Color.Lerp(new Color32(96,136,62,255), new Color32(64,73,67,255), h/65);
                if(h>=0 && h<3) c=Color.Lerp(new Color32(241,211,139,255),c,h/3);
                c *= h < 0 ? .6f + .8f * Mathf.Clamp01(1+h/12) : Mathf.Clamp(.85f+.023f*(map.Ground(x+9,z-9)-h),.5f,1.25f);
                c.a = 1;
                int k = v.currentVertCount;
                v.AddVert(Project(new Vector3(x, 0, z)), c, Vector2.zero);
                if (i == 0 || j == 0) continue;
                v.AddTriangle(k - cells-2, k - 1, k); v.AddTriangle(k - cells-2, k, k - cells-1);
            }
        for (int pass = 0; pass < 2; pass++)
        foreach (var road in map.roads)
        {
            var samples=road.path;
            float width=road.kind==Island.Route.Highway ? 2.1f : road.kind==Island.Route.Village ? 1.25f : 1.55f;
            for (int i = 0; i < samples.Count - 1; i += 4)
            {
                if(pass==1 && road.kind==Island.Route.Link && i%8!=0) continue;
                Strip(Project(samples[i].p), Project(samples[Mathf.Min(i + 4, samples.Count - 1)].p),
                    pass == 0 ? width+1.35f : width, pass == 0 ? Edge : Ink[(int)road.kind]);
            }
        }
        void Mark(Vector3 p, Color32 color)
        {
            var a = Project(p); var b = new Vector2(5,5);
            Strip(a - b, a + b, 7.5f, Edge);
            Strip(a - b*.75f, a + b*.75f, 5.4f, color);
        }
        Mark(Island.Beacon, Beacon);
        Mark(Island.Point(398,655), Harbour);
        var car = Camera.main.GetComponent<RacingChaseCamera>().Target.transform;
        var center = Project(car.position);
        var f = new Vector2(car.forward.x, car.forward.z).normalized;
        var r = new Vector2(f.y, -f.x);
        for (int pass = 0; pass < 2; pass++)
        {
            Color32 tint = pass == 0 ? Edge : Position;
            float size = pass == 0 ? 15 : 11;
            int k = v.currentVertCount;
            v.AddVert(center + f * size, tint, Vector2.zero);
            v.AddVert(center + (r - f) * size * .7f, tint, Vector2.zero);
            v.AddVert(center - (r + f) * size * .7f, tint, Vector2.zero);
            v.AddTriangle(k, k + 1, k + 2);
        }
    }
}

internal sealed class IslandMapIcon : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper v)
    {
        v.Clear();
        var rect = rectTransform.rect;
        for (int i = 0; i < 3; i++)
        {
            float x = rect.xMin + i * 16;
            float y = rect.yMin + (i == 1 ? 8 : 0);
            float fold = i == 1 ? -8 : 8;
            int k = v.currentVertCount;
            v.AddVert(new Vector2(x, y), color, Vector2.zero);
            v.AddVert(new Vector2(x, y + 34), color, Vector2.zero);
            v.AddVert(new Vector2(x + 12, y + 34 + fold), color, Vector2.zero);
            v.AddVert(new Vector2(x + 12, y + fold), color, Vector2.zero);
            v.AddTriangle(k, k + 1, k + 2);
            v.AddTriangle(k, k + 2, k + 3);
        }
    }
}
