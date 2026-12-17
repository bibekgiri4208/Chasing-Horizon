using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Real model silhouettes rather than nine identical generic wheel icons.
[ExecuteAlways, RequireComponent(typeof(CanvasRenderer))]
public sealed class WheelDesignGraphic : MaskableGraphic
{
    public int option;
    private static DriftWheelDefinition definition;
    private struct Face
    {
        public Vector3 a, b, c;
        public Color32 tint;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (!definition) definition = Resources.Load<DriftWheelDefinition>("Garage/DriftWheels");
        if (!definition || definition.designs == null || definition.designs.Length < 8) return;
        Vector2 center = rectTransform.rect.center;
        float scale = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * .5f;
        // Dark tire backing keeps the fine alloy silhouettes readable on cards.
        for (int i = 0; i < 40; i++)
        {
            float a = i * Mathf.PI / 20f, b = (i + 1) * Mathf.PI / 20f;
            Add(vh, center, center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * scale,
                center + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * scale, new Color32(27, 28, 36, 255));
        }
        var mesh = definition.designs[Mathf.Clamp(option - 1, 0, 7)];
        Vector3[] vertices = mesh.vertices;
        var faces = new List<Face>();
        for (int sub = 0; sub < mesh.subMeshCount; sub++)
        {
            var triangles = mesh.GetTriangles(sub);
            for (int i = 0; i < triangles.Length; i += 3)
            {
                var a = vertices[triangles[i]];
                var b = vertices[triangles[i + 1]];
                var c = vertices[triangles[i + 2]];
                if (Vector3.Cross(b - a, c - a).z <= .000001f) continue;
                faces.Add(new Face { a = a, b = b, c = c, tint = sub == 2 ?
                    new Color32(40, 40, 48, 255) : sub == 1 ? new Color32(222, 216, 225, 255) :
                    sub == 3 ? new Color32(81, 75, 93, 255) : sub == 4 ? new Color32(116, 109, 126, 255) :
                    new Color32(163, 155, 169, 255) });
            }
        }
        faces.Sort((a, b) => (a.a.z + a.b.z + a.c.z).CompareTo(b.a.z + b.b.z + b.c.z));
        foreach (var face in faces)
            Add(vh, center + (Vector2)face.a * scale * .8f, center + (Vector2)face.b * scale * .8f,
                center + (Vector2)face.c * scale * .8f, face.tint);
    }

    private static void Add(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Color32 tint)
    {
        int first = vh.currentVertCount;
        vh.AddVert(a, tint, Vector2.zero);
        vh.AddVert(b, tint, Vector2.zero);
        vh.AddVert(c, tint, Vector2.zero);
        vh.AddTriangle(first, first + 1, first + 2);
    }
}
