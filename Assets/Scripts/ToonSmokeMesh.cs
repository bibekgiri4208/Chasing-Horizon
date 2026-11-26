using System.Collections.Generic;
using UnityEngine;

// Closed cloud volumes with irregular, angular lobes. No billboards or textures.
internal static class ToonSmokeMesh
{
    public static Mesh Create(int variant)
    {
        const int rows = 11, slices = 19, lobeCount = 7;
        var vertices = new List<Vector3>((rows - 1) * slices + 2);
        var triangles = new List<int>((rows - 1) * slices * 6);
        var directions = new Vector3[lobeCount];
        var heights = new float[lobeCount];
        for (int j = 0; j < lobeCount; j++)
        {
            float y = 1f - (2f * j + 1f) / lobeCount;
            float ring = Mathf.Sqrt(1f - y * y);
            float angle = j * 2.39996f + variant * .67f + Mathf.Sin(j * 3.5f + variant) * .21f;
            float wobble = Mathf.Sin(j * 3.18f + variant * 2.37f);
            directions[j] = new Vector3(Mathf.Cos(angle) * ring, y, Mathf.Sin(angle) * ring);
            heights[j] = .175f + .055f * wobble;
        }

        // Angular ridges overlap in one watertight mesh. Uneven peaks and
        // skew break up the outline without adding separate little spheres.
        Vector3 Surface(Vector3 ray)
        {
            float reach = .355f;
            for (int j = 0; j < lobeCount; j++)
            {
                float crease = (ray - directions[j]).magnitude;
                float shoulder = Mathf.Clamp01(1.28f - crease * 1.65f);
                reach = Mathf.Max(reach, .355f + heights[j] * shoulder);
            }
            float creaseWobble = Mathf.Sin(ray.x * 10f + ray.y * 5f - variant)
                * Mathf.Sin(ray.z * 8f + ray.y * 7f + variant);
            var p = ray * (reach + .024f * creaseWobble);
            return new Vector3(p.x * 1.21f + p.y * .17f, p.y * .89f, p.z * 1.08f - p.x * .14f);
        }

        vertices.Add(Surface(Vector3.up));
        for (int row = 1; row < rows; row++)
        {
            float elevation = Mathf.PI * row / rows;
            for (int col = 0; col < slices; col++)
            {
                float angle = 2f * Mathf.PI * (col + (row % 2) * .36f) / slices;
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
                if ((row & 1) == 0)
                {
                    Triangle(a, b, a + slices);
                    Triangle(b, b + slices, a + slices);
                }
                else
                {
                    Triangle(a, b, b + slices);
                    Triangle(a, b + slices, a + slices);
                }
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
