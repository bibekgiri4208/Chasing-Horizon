using System.Collections.Generic;
using UnityEngine;

// Closed cloud volumes with rounded lobes. No billboards or texture coordinates.
internal static class ToonSmokeMesh
{
    public static Mesh Create(int variant)
    {
        const int rows = 14, slices = 24;
        var vertices = new List<Vector3>(314);
        var triangles = new List<int>(1872);
        var offsets = new Vector3[7];
        var radii = new float[offsets.Length];
        for (int j = 0; j < offsets.Length; j++)
        {
            float y = 1f - (2f * j + 1f) / offsets.Length;
            float ring = Mathf.Sqrt(1f - y * y);
            float angle = j * 2.39996f + variant * .67f;
            float wobble = Mathf.Sin(j * 3.18f + variant * 2.37f);
            offsets[j] = new Vector3(Mathf.Cos(angle) * ring, y, Mathf.Sin(angle) * ring) * (.28f + .055f * wobble);
            radii[j] = .26f + .05f * Mathf.Cos(j * 4.49f + variant * 1.62f);
        }

        // Find the cloud surface along each radial direction. Smooth the
        // overlaps so that the lobes blend together instead of intersecting.
        Vector3 Surface(Vector3 ray)
        {
            float reach = .36f;
            for (int j = 0; j < offsets.Length; j++)
            {
                float projection = Vector3.Dot(ray, offsets[j]);
                if (projection < 0f) continue;
                float d = radii[j] * radii[j] - offsets[j].sqrMagnitude + projection * projection;
                if (d <= 0f) continue;
                float edge = projection + Mathf.Sqrt(d);
                float blend = Mathf.Max(0f, .055f - Mathf.Abs(reach - edge)) / .055f;
                reach = Mathf.Max(reach, edge) + .01375f * blend * blend;
            }
            return Vector3.Scale(ray * reach, new Vector3(1.12f, .91f, 1.02f));
        }

        vertices.Add(Surface(Vector3.up));
        for (int row = 1; row < rows; row++)
        {
            float elevation = Mathf.PI * row / rows;
            for (int col = 0; col < slices; col++)
            {
                float angle = 2f * Mathf.PI * col / slices;
                vertices.Add(Surface(new Vector3(Mathf.Sin(elevation) * Mathf.Cos(angle),
                    Mathf.Cos(elevation), Mathf.Sin(elevation) * Mathf.Sin(angle))));
            }
        }
        int bottom = vertices.Count;
        vertices.Add(Surface(Vector3.down));
        void Triangle(int a, int b, int c)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }
        for (int col = 0; col < slices; col++)
        {
            int next = (col + 1) % slices;
            Triangle(0, 1 + next, 1 + col);
            for (int row = 0; row < rows - 2; row++)
            {
                int a = 1 + row * slices + col, b = 1 + row * slices + next;
                Triangle(a, b, a + slices);
                Triangle(b, b + slices, a + slices);
            }
            Triangle(bottom, bottom - slices + col, bottom - slices + next);
        }

        var mesh = new Mesh { name = "Toon smoke puff " + variant, hideFlags = HideFlags.DontSave };
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        return mesh;
    }
}
