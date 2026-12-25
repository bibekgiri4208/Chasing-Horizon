using System.Collections.Generic;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    private sealed partial class HillsideBuilder
    {
        // Condensed block capitals in a ten-unit cap height. The face is local
        // -Z, so the word runs from east to west when read from the lake.
        private const float LetterUnit = .75f;
        private const float LetterDepth = .68f;

        private void Pokhara()
        {
            const string word = "POKHARA";
            float[] widths = {6.8f,7.4f,7.25f,7,7.6f,7.25f,7.6f};
            // Give the round bowls room at the oblique approach. Tuck the
            // two sloping A's closer to the neighbouring vertical strokes.
            float[] gaps = {1.65f,1.47f,1.16f,.93f,.96f,.94f,0};
            float span = 0;
            foreach (float gap in gaps) span += gap;
            foreach (float width in widths) span += width;
            float x = -span*LetterUnit*.5f;
            for (int i = 0; i < word.Length; i++)
            {
                float width = widths[i]*LetterUnit;
                // A slight bow follows the crest. Each capital stays plumb and
                // stands just clear of the highest point under its lower edge.
                float t = (i-3)/3f;
                float z = .85f*t*t;
                float baseY = float.MinValue;
                for (int j = 0; j <= 8; j++)
                    baseY = Mathf.Max(baseY,Ground(x+width*j/8,z+LetterDepth));
                var origin = new Vector3(x,baseY+.27f,z);
                LetterShell(origin,LetterContours(word[i],distant ? 3 : 7));
                LetterStands(origin,word[i],width);
                x += width+gaps[i]*LetterUnit;
            }
        }

        // Clockwise outside, counter-clockwise inside. The counters are open
        // all the way through, with the same metal returns as the outer rim.
        private static List<Vector2[]> LetterContours(char letter, int steps)
        {
            var loops = new List<Vector2[]>();
            var path = new List<Vector2>();
            void Point(float x, float y) => path.Add(new Vector2(x,y));
            void Arc(float x, float y, float rx, float ry, int quadrant, float sweep = 1)
            {
                for (int i = 0; i <= steps; i++)
                {
                    float angle = (quadrant-sweep*i/steps)*Mathf.PI*.5f;
                    Point(x+rx*Mathf.Cos(angle), y+ry*Mathf.Sin(angle));
                }
            }
            void Close(bool hole = false)
            {
                if (hole) path.Reverse();
                loops.Add(path.ToArray());
                path.Clear();
            }
            switch (letter)
            {
                case 'P':
                case 'R':
                    Point(0,0); Point(0,10);
                    Arc(4,7.35f,2.8f,2.65f,1);
                    Arc(4,6.42f,2.8f,2.65f,0,letter == 'R' ? .83f : 1);
                    if (letter == 'R')
                    {
                        // Join the diagonal directly to the lower bowl.
                        Point(7.25f,0); Point(4.95f,0); Point(2.96f,3.77f);
                    }
                    Point(2,3.77f); Point(2,0);
                    Close();
                    Point(2,5.5f); Point(2,8.25f);
                    Arc(3.59f,7.12f,1.2f,1.13f,1);
                    Arc(3.59f,6.63f,1.2f,1.13f,0);
                    Close(true);
                    break;
                case 'O':
                    void Oval(float r, float h)
                    {
                        Arc(3.35f,6.9f,r,h,2); Arc(4.05f,6.9f,r,h,1);
                        Arc(4.05f,3.1f,r,h,0); Arc(3.35f,3.1f,r,h,-1);
                    }
                    Oval(3.35f,3.22f); Close();
                    Oval(1.35f,1.41f); Close(true);
                    break;
                case 'K':
                    Point(0,0); Point(0,10); Point(2,10); Point(2,5.72f);
                    Point(4.86f,10); Point(7.2f,10); Point(4,5.53f);
                    Point(7.25f,0); Point(4.96f,0); Point(2.69f,3.9f);
                    Point(2,2.92f); Point(2,0); Close();
                    break;
                case 'H':
                    Point(0,0); Point(0,10); Point(2,10); Point(2,6.04f);
                    Point(5,6.04f); Point(5,10); Point(7,10); Point(7,0);
                    Point(5,0); Point(5,4.16f); Point(2,4.16f); Point(2,0); Close();
                    break;
                case 'A':
                    Point(0,0); Point(2.6f,10); Point(5,10); Point(7.6f,0);
                    Point(5.56f,0); Point(5.07f,2.05f); Point(2.53f,2.05f); Point(2.04f,0);
                    Close();
                    Point(2.94f,3.78f); Point(3.75f,7.7f); Point(3.85f,7.7f); Point(4.66f,3.78f);
                    Close(true);
                    break;
            }
            return loops;
        }

        private void LetterShell(Vector3 origin, List<Vector2[]> loops)
        {
            Color enamel = new Color32(255,254,246,255);
            // Ink the actual bevels, including the counters. Unlike the
            // close-up silhouette hull, these lines remain on the distant sign.
            Color ink = new Color32(22,29,42,255);
            Color back = new Color32(201,210,217,255);
            Color edge = new Color32(160,174,188,255);
            const float stroke = .11f;
            const float faceZ = -.07f, backZ = LetterDepth+.06f;
            // At distance the two ink strips meet at the side's midline,
            // replacing the narrow silver return with a single dark edge.
            float frontEdge = distant ? LetterDepth*.5f : 0;
            float backEdge = distant ? frontEdge : LetterDepth;
            Vector3 At(Vector2 p, float z) => origin+new Vector3(p.x*LetterUnit,p.y*LetterUnit,z);
            void Panel(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
            {
                mesh.Quad(a,b,c,d,color);
                // Only the silhouette should have ink, not the fill triangles.
                mesh.SetLastQuadUV(Vector2.zero,Vector2.zero);
            }
            var heights = new List<float>();
            foreach (var loop in loops)
            {
                var front = new Vector2[loop.Length];
                for (int i = 0; i < loop.Length; i++)
                {
                    Vector2 p = loop[i];
                    Vector2 a = (p-loop[(i+loop.Length-1)%loop.Length]).normalized;
                    Vector2 b = (loop[(i+1)%loop.Length]-p).normalized;
                    Vector2 tangent = (a+b)/(1+Vector2.Dot(a,b));
                    front[i] = p + new Vector2(tangent.y,-tangent.x)*stroke;
                    // Snap symmetric arcs to matching scanlines.
                    front[i].y = Mathf.Round(front[i].y*10000)*.0001f;
                }
                for (int i = 0; i < loop.Length; i++)
                {
                    int j = (i+1)%loop.Length;
                    Vector3 a = At(loop[i],frontEdge), b = At(loop[j],frontEdge);
                    Vector3 c = At(loop[i],backEdge), d = At(loop[j],backEdge);
                    Panel(At(front[i],faceZ),a,b,At(front[j],faceZ),ink);
                    if (!distant) Panel(a,c,d,b,edge);
                    Panel(c,At(front[i],backZ),At(front[j],backZ),d,ink);
                    heights.Add(front[i].y);
                }
                front.CopyTo(loop,0);
            }
            // Between two consecutive vertex heights every outline edge is
            // linear. Pair crossings to fill the solid spans around the holes.
            heights.Sort();
            var spans = new List<Vector2>();
            for (int k = 1; k < heights.Count; k++)
            {
                float y0 = heights[k-1], y1 = heights[k], mid = (y0+y1)*.5f;
                if (y1-y0 < .00001f) continue;
                spans.Clear();
                foreach (var loop in loops)
                    for (int i = 0; i < loop.Length; i++)
                    {
                        Vector2 a = loop[i], b = loop[(i+1)%loop.Length];
                        if ((a.y > mid) == (b.y > mid)) continue;
                        float slope = (b.x-a.x)/(b.y-a.y);
                        spans.Add(new Vector2(a.x+(y0-a.y)*slope,a.x+(y1-a.y)*slope));
                    }
                spans.Sort((a,b) => (a.x+a.y).CompareTo(b.x+b.y));
                for (int s = 0; s < spans.Count; s += 2)
                {
                    var l = spans[s]; var r = spans[s+1];
                    Vector2 a = new(l.x,y0), b = new(l.y,y1), c = new(r.y,y1), d = new(r.x,y0);
                    int first = mesh.VertexCount;
                    Panel(At(a,faceZ),At(b,faceZ),At(c,faceZ),At(d,faceZ),enamel);
                    mesh.SetPanelFinish(first, 238);
                    Panel(At(d,backZ),At(c,backZ),At(b,backZ),At(a,backZ),back);
                }
            }
        }

        private void LetterStands(Vector3 origin, char letter, float width)
        {
            Color steel = new Color32(77,91,103,255);
            Color concrete = new Color32(171,169,158,255);
            for (int side = 0; side < (letter == 'P' ? 1 : 2); side++)
            {
                float x = origin.x+(side == 0 ? .77f : width-.77f);
                float z = origin.z+LetterDepth+.16f;
                if (distant)
                {
                    // Only the short part of the leg below the letter reads
                    // at this scale. Extend directly into the ground.
                    Foot(x,z,.2f,.2f,origin.y+.75f,steel);
                    continue;
                }
                float top = Ground(x,z)+.21f;
                Foot(x,z,.61f,.58f,top,concrete);
                float rise = letter == 'A' ? 5.75f : side == 1 && (letter == 'K' || letter == 'R') ? 2.9f : 6.68f;
                float lean = letter == 'A' ? (side == 0 ? 1.46f : -1.46f) : rise < 3 ? -1.7f : 0;
                Vector3 start = new(x,top,z), end = new(x+lean,origin.y+rise,z);
                PadBeam(mesh,start,end,.18f,steel);
                Box(x,top+.036f,z,.45f,.08f,.42f,Slate);
                float aft = z+rise*.48f;
                float pad = Ground(x,aft)+.18f;
                Foot(x,aft,.51f,.51f,pad,concrete);
                Vector3 anchor = new(x,pad,aft);
                PadBeam(mesh,anchor,end,.125f,steel);
                PadBeam(mesh,Vector3.Lerp(start,end,.42f),Vector3.Lerp(anchor,end,.42f),.085f,Slate);
                foreach (float f in new[] {.24f,.62f,.95f})
                {
                    var joint = Vector3.Lerp(start,end,f);
                    Box(joint.x,joint.y,z-.075f,.38f,.23f,.18f,Slate);
                }
            }
        }
    }
}
