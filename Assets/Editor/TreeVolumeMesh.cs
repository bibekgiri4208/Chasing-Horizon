using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

public static partial class SakuraTreeModels
{
    private sealed class Design
    {
        private static readonly Vector3 Light = new Vector3(-.56f, .81f, -.29f).normalized;
        private readonly string name;
        private readonly int originX, groundY, height;
        private readonly List<Knot[]> limbs = new();
        private readonly List<(Vector3 center, Vector3 radius)> crowns = new();
        private readonly List<Vector3> points = new();
        private readonly List<int> indices = new();
        private readonly List<Color32> colors = new();
        private readonly struct Knot
        {
            public readonly Vector3 Position;
            public readonly float Radius;
            public Knot(Vector3 position, float radius) { Position = position; Radius = radius; }
        }

        internal bool Green { get; }

        internal Design(string variant, int originX, int groundY, int height, bool green = false)
        {
            name = green ? variant : "Sakura " + variant;
            this.originX = originX;
            this.groundY = groundY;
            this.height = height;
            Green = green;
        }

        private Vector3 Point(float x, float y, float depth) =>
            new Vector3((x - originX) / height, (groundY - y) / height, depth / height);

        internal void Wood(params (float x, float y, float z, float radius)[] path) =>
            limbs.Add(path.Select(k => new Knot(Point(k.x, k.y, k.z * 1.45f), k.radius / height)).ToArray());

        internal void Roots(float x, float y, float width)
        {
            Wood((x, y - 27, 3, width * .65f), (x - width * .72f, y - 11, -6, width * .37f),
                (x - width * 1.48f, y, -12, width * .11f));
            Wood((x, y - 24, 0, width * .60f), (x + width * .63f, y - 11, 9, width * .34f),
                (x + width * 1.34f, y, 19, width * .10f));
            Wood((x, y - 23, 1, width * .59f), (x + width * .23f, y - 12, -width * .59f, width * .34f),
                (x + width * .47f, y, -width * 1.21f, width * .11f));
        }

        // Recover the spacing and relative sizes from the concept, then sculpt
        // each cluster as a full-depth rounded solid, with no front outline mesh.
        internal void Crown(float depth, float thickness, string outline)
        {
            var projected = outline.Split(' ').Select(pair =>
            {
                var xy = pair.Split(',');
                return new Vector2(int.Parse(xy[0]), int.Parse(xy[1]));
            }).ToArray();
            float left = projected.Min(p => p.x), right = projected.Max(p => p.x);
            float top = projected.Min(p => p.y), bottom = projected.Max(p => p.y);
            float width = (right - left) * .5f;
            Foliage((left + right) * .5f, (top + bottom) * .5f, depth * 1.55f,
                width, (bottom - top) * .52f, Mathf.Max(width * .70f, thickness * 1.48f));
        }

        internal void Foliage(float x, float y, float z, float rx, float ry, float rz) =>
            crowns.Add((Point(x, y, z), new Vector3(rx, ry, rz) / height));

        private List<Knot[]> BranchesInDepth()
        {
            var branches = limbs.Select(limb => (Knot[])limb.Clone()).ToList();
            var scaffold = limbs.SelectMany(limb => limb).Where(k => k.Position.y > .14f).ToArray();
            foreach (var branch in branches)
            {
                Knot tip = branch[^1];
                if (tip.Position.y < .22f || tip.Radius > .032f) continue;
                int closest = Enumerable.Range(0, crowns.Count).OrderBy(i =>
                {
                    var crown = crowns[i];
                    var q = tip.Position - crown.center;
                    return Mathf.Pow(q.x / crown.radius.x, 2) + Mathf.Pow(q.y / crown.radius.y, 2) +
                        .11f * Mathf.Pow(q.z / crown.radius.z, 2);
                }).First();
                Vector3 target = crowns[closest].center;
                branch[^1] = new Knot(Vector3.Lerp(tip.Position, target, .88f), Mathf.Max(.0075f, tip.Radius));
            }

            for (int i = 0; i < crowns.Count; i++)
            {
                var (center, radius) = crowns[i];
                Vector3 target = center + new Vector3(0f, -.12f * radius.y, .52f * radius.z);
                Knot join = scaffold.OrderBy(k => (k.Position - target + Vector3.up * .14f).sqrMagnitude +
                    (k.Position.y > target.y - .05f ? 1f : 0f)).First();
                Vector3 elbow = Vector3.Lerp(join.Position, target, .59f) + new Vector3(0f, -.040f, radius.z * .21f);
                branches.Add(new[] { new Knot(join.Position, join.Radius * .72f),
                    new Knot(elbow, Mathf.Clamp(radius.x * .14f, .012f, .034f)), new Knot(target, .009f) });
            }
            return branches;
        }

        internal Mesh CreateMesh()
        {
            BuildWood(BranchesInDepth());
            int count = crowns.Count;
            for (int i = 0; i < count; i++)
            {
                var (center, radii) = crowns[i];
                DrawCrown(center, radii, i);
                // Smaller rear growth breaks up the outline as the tree rotates.
                if (radii.x >= .15f)
                    DrawCrown(center + new Vector3(radii.x * (i % 2 == 0 ? -.23f : .27f), -.08f * radii.y, .62f * radii.z),
                        Vector3.Scale(radii, new Vector3(.67f, .78f, .64f)), count + i);
            }
            var mesh = new Mesh { name = name, indexFormat = points.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        private static readonly Vector3[] SpherePoints =
        {
            new(-1, 1.618034f, 0), new(1, 1.618034f, 0), new(-1, -1.618034f, 0), new(1, -1.618034f, 0),
            new(0, -1, 1.618034f), new(0, 1, 1.618034f), new(0, -1, -1.618034f), new(0, 1, -1.618034f),
            new(1.618034f, 0, -1), new(1.618034f, 0, 1), new(-1.618034f, 0, -1), new(-1.618034f, 0, 1)
        };
        private static readonly (int a, int b, int c)[] SphereFaces =
        {
            (0,11,5),(0,5,1),(0,1,7),(0,7,10),(0,10,11),(1,5,9),(5,11,4),(11,10,2),(10,7,6),(7,1,8),
            (3,9,4),(3,4,2),(3,2,6),(3,6,8),(3,8,9),(4,9,5),(2,4,11),(6,2,10),(8,6,7),(9,8,1)
        };

        private void DrawCrown(Vector3 center, Vector3 radius, int seed)
        {
            var random = new System.Random(originX * 71 + name.Length * 167 + seed * 373);
            float Jitter(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
            var directions = SpherePoints.Select(p => p.normalized).ToList();
            var faces = SphereFaces.ToList();
            var rotation = Quaternion.Euler(Jitter(-24f, 24f), Jitter(0f, 360f), Jitter(-35f, 35f));
            int detail = radius.x > .125f || Green ? 2 : 1;
            for (int level = 0; level < detail; level++)
            {
                var mids = new Dictionary<(int, int), int>();
                int Mid(int a, int b)
                {
                    var edge = (Math.Min(a, b), Math.Max(a, b));
                    if (mids.TryGetValue(edge, out int id)) return id;
                    id = directions.Count;
                    directions.Add(Vector3.Lerp(directions[a], directions[b], Jitter(.37f, .63f)).normalized);
                    mids.Add(edge, id);
                    return id;
                }
                var divided = new List<(int, int, int)>(faces.Count * 4);
                foreach (var (a, b, c) in faces)
                {
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    divided.Add((a, ab, ca)); divided.Add((ab, b, bc));
                    divided.Add((ca, bc, c)); divided.Add((ab, bc, ca));
                }
                faces = divided;
            }
            float phase = Jitter(0f, 8f);
            Vector3[] shell = directions.Select(dir =>
            {
                Vector3 d = rotation * dir;
                float lobes = Mathf.Sin(d.x * 7.3f + d.y * 3.8f + phase) *
                    Mathf.Cos(d.z * 6.4f - d.y * 3.9f + phase);
                float swell = .94f + lobes * .12f + Jitter(-.044f, .044f);
                Vector3 p = Vector3.Scale(radius, d * swell);
                p.x += d.y * radius.x * .12f;
                p.z += d.y * radius.z * .09f;
                return center + p;
            }).ToArray();

            Color bottom = Green ? (Color)new Color32(65, 88, 48, 255) : new Color32(179, 65, 125, 255);
            Color middle = Green ? (Color)new Color32(130, 157, 79, 255) : new Color32(235, 105, 162, 255);
            Color top = Green ? (Color)new Color32(187, 199, 115, 255) : new Color32(255, 177, 210, 255);
            if (Green && name.Contains("Spreading")) { middle = new Color32(132, 142, 67, 255); top = new Color32(186, 186, 108, 255); }
            float bias = Jitter(-.07f, .055f);
            foreach (var (a, b, c) in faces)
            {
                Vector3 normal = Vector3.Cross(shell[b] - shell[a], shell[c] - shell[a]).normalized;
                float elevation = ((shell[a].y + shell[b].y + shell[c].y) / 3f - center.y) / radius.y;
                float tone = Mathf.Clamp01(.53f + elevation * .25f + Vector3.Dot(normal, Light) * .27f + bias + Jitter(-.12f, .12f));
                Color pigment = tone < .5f ? Color.Lerp(bottom, middle, tone * 2f) : Color.Lerp(middle, top, tone * 2f - 1f);
                int start = points.Count;
                points.Add(shell[a]); points.Add(shell[b]); points.Add(shell[c]);
                Color32 paint = pigment.linear;
                colors.Add(paint); colors.Add(paint); colors.Add(paint);
                indices.Add(start); indices.Add(start + 1); indices.Add(start + 2);
            }
        }

        private void BuildWood(List<Knot[]> branches)
        {
            var capsules = new List<Segment>();
            foreach (var branch in branches)
                for (int i = 1; i < branch.Length; i++)
                    capsules.Add(new Segment(branch[i - 1], branch[i]));

            float Distance(Vector3 p)
            {
                float distance = .10f;
                foreach (var capsule in capsules)
                {
                    if (!capsule.Bounds.Contains(p)) continue;
                    float next = capsule.Distance(p);
                    float smoothing = Mathf.Min(.020f, capsule.Radius * .36f);
                    float blend = Mathf.Max(smoothing - Mathf.Abs(distance - next), 0f);
                    distance = Mathf.Min(distance, next) - blend * blend * (.25f / smoothing);
                }
                float grain = Mathf.Sin(p.y * 25f + p.x * 18f) * Mathf.Sin(p.z * 31f - p.x * 28f);
                return Mathf.Max(-p.y, distance + grain * .0038f);
            }

            var bounds = capsules[0].Bounds;
            foreach (var capsule in capsules) bounds.Encapsulate(capsule.Bounds);
            Vector3 minimum = bounds.min + Vector3.one * .0017f;
            const float step = .020f;
            int width = Mathf.CeilToInt(bounds.size.x / step) + 1;
            int height = Mathf.CeilToInt(bounds.size.y / step) + 1;
            int depth = Mathf.CeilToInt(bounds.size.z / step) + 1;
            int stride = width * height;
            int[] corners = { 0, 1, width, width + 1, stride, stride + 1, stride + width, stride + width + 1 };
            int[,] tetrahedra = { { 0, 1, 3, 7 }, { 0, 3, 2, 7 }, { 0, 2, 6, 7 },
                { 0, 6, 4, 7 }, { 0, 4, 5, 7 }, { 0, 5, 1, 7 } };
            Vector3 Position(int index) => minimum + new Vector3(index % width, index / width % height, index / stride) * step;
            var values = new float[stride * depth];
            for (int i = 0; i < values.Length; i++) values[i] = Distance(Position(i));

            // An identical tetrahedral split in every cell resolves ambiguous
            // crossings. The edge cache welds the isosurface across grid cells.
            var intersections = new Dictionary<(int, int), int>();
            int Crossing(int a, int b)
            {
                var edge = (Mathf.Min(a, b), Mathf.Max(a, b));
                if (intersections.TryGetValue(edge, out int vertex)) return vertex;
                float t = Mathf.Clamp(values[a] / (values[a] - values[b]), .008f, .992f);
                Vector3 p = Vector3.Lerp(Position(a), Position(b), t);
                vertex = points.Count;
                intersections.Add(edge, vertex);
                points.Add(p);
                float d = step * .37f;
                var normal = new Vector3(
                    Distance(p + Vector3.right * d) - Distance(p - Vector3.right * d),
                    Distance(p + Vector3.up * d) - Distance(p - Vector3.up * d),
                    Distance(p + Vector3.forward * d) - Distance(p - Vector3.forward * d)).normalized;
                float lit = Mathf.Clamp01(.57f + Vector3.Dot(normal, Light) * .43f +
                    .14f * Mathf.Sin(p.x * 19f - p.y * 9f + p.z * 22f) * Mathf.Cos(p.z * 28f + p.y * 8f));
                colors.Add(Color.Lerp(new Color32(73, 41, 49, 255), new Color32(177, 96, 66, 255), lit).linear);
                return vertex;
            }

            void Face(int a, int b, int c, Vector3 outward)
            {
                if (Vector3.Dot(Vector3.Cross(points[b] - points[a], points[c] - points[a]), outward) < 0f)
                    (b, c) = (c, b);
                indices.Add(a); indices.Add(b); indices.Add(c);
            }

            var inside = new int[4];
            var outside = new int[4];
            for (int z = 0; z < depth - 1; z++)
                for (int y = 0; y < height - 1; y++)
                    for (int x = 0; x < width - 1; x++)
                    {
                        int cell = x + y * width + z * stride;
                        bool same = true;
                        for (int i = 1; i < corners.Length; i++)
                            if ((values[cell] < 0f) != (values[cell + corners[i]] < 0f)) { same = false; break; }
                        if (same) continue;
                        for (int j = 0; j < 6; j++)
                        {
                            int n = 0, m = 0;
                            for (int i = 0; i < 4; i++)
                            {
                                int index = cell + corners[tetrahedra[j, i]];
                                if (values[index] < 0f) inside[n++] = index;
                                else outside[m++] = index;
                            }
                            if (n is 0 or 4) continue;
                            Vector3 outward = Position(outside[0]) - Position(inside[0]);
                            if (n == 2)
                            {
                                int a = Crossing(inside[0], outside[0]), b = Crossing(inside[0], outside[1]);
                                int c = Crossing(inside[1], outside[1]), d = Crossing(inside[1], outside[0]);
                                Face(a, b, c, outward);
                                Face(a, c, d, outward);
                            }
                            else
                            {
                                int lone = n == 1 ? inside[0] : outside[0];
                                var others = n == 1 ? outside : inside;
                                Face(Crossing(lone, others[0]), Crossing(lone, others[1]), Crossing(lone, others[2]), outward);
                            }
                        }
                    }
            RemoveTrunkFragments();
        }

        private void RemoveTrunkFragments()
        {
            // The ground cut can leave tiny isolated cells at the end of thin
            // roots. The connected bark shell is the only component to retain.
            int[] parent = Enumerable.Range(0, points.Count).ToArray();
            int Root(int point)
            {
                while (parent[point] != point)
                {
                    parent[point] = parent[parent[point]];
                    point = parent[point];
                }
                return point;
            }
            for (int i = 0; i < indices.Count; i += 3)
            {
                int root = Root(indices[i]);
                parent[Root(indices[i + 1])] = root;
                parent[Root(indices[i + 2])] = root;
            }
            var components = parent.Select(Root).GroupBy(root => root).OrderByDescending(group => group.Count()).ToArray();
            if (components.Length == 1) return;
            int trunk = components[0].Key;
            for (int i = 0; i < points.Count; i++) parent[i] = Root(i);
            int written = 0;
            for (int read = 0; read < indices.Count; read += 3)
            {
                if (parent[indices[read]] != trunk) continue;
                indices[written++] = indices[read];
                indices[written++] = indices[read + 1];
                indices[written++] = indices[read + 2];
            }
            indices.RemoveRange(written, indices.Count - written);
            var newIndex = new int[points.Count];
            written = 0;
            for (int i = 0; i < parent.Length; i++)
            {
                if (parent[i] != trunk) continue;
                newIndex[i] = written;
                points[written] = points[i];
                colors[written++] = colors[i];
            }
            points.RemoveRange(written, points.Count - written);
            colors.RemoveRange(written, colors.Count - written);
            for (int i = 0; i < indices.Count; i++) indices[i] = newIndex[indices[i]];
        }

        private readonly struct Segment
        {
            private readonly Vector3 start, direction, across, up;
            private readonly float lengthSquared, startRadius, endRadius;
            public readonly Bounds Bounds;
            public readonly float Radius;

            public Segment(Knot a, Knot b)
            {
                start = a.Position;
                direction = b.Position - start;
                lengthSquared = Mathf.Max(direction.sqrMagnitude, .000001f);
                Vector3 axis = direction.normalized;
                var perpendicular = Mathf.Abs(axis.z) < .95f ? Vector3.forward : Vector3.right;
                across = Vector3.Cross(axis, perpendicular).normalized;
                up = Vector3.Cross(across, axis);
                startRadius = Mathf.Max(.018f, a.Radius);
                endRadius = Mathf.Max(.018f, b.Radius);
                Radius = Mathf.Max(startRadius, endRadius);
                var bounds = new Bounds(a.Position, Vector3.zero);
                bounds.Encapsulate(b.Position);
                bounds.Expand(2f * (Radius + .044f));
                Bounds = bounds;
            }

            public float Distance(Vector3 point)
            {
                float t = Mathf.Clamp01(Vector3.Dot(point - start, direction) / lengthSquared);
                Vector3 offset = point - start - direction * t;
                float radius = Mathf.Lerp(startRadius, endRadius, t);
                if (radius > .034f)
                {
                    // Broad trunks have seven slightly twisted faces; small
                    // twigs keep round sections so the tips don't fragment.
                    const float sector = 2f * Mathf.PI / 7f;
                    float angle = Mathf.Atan2(Vector3.Dot(offset, up), Vector3.Dot(offset, across)) + point.y * 1.8f;
                    float face = (angle / sector - Mathf.Round(angle / sector)) * sector;
                    radius *= Mathf.Lerp(.91f / Mathf.Cos(face), 1f, .26f);
                }
                return offset.magnitude - radius;
            }
        }
    }
}
