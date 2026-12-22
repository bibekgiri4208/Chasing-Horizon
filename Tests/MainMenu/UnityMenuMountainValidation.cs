using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Copy into an isolated project's Assets/Editor folder, then run with
// -batchmode -executeMethod UnityMenuMountainValidation.Run -quit.
public static class UnityMenuMountainValidation
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        var lot = GameObject.Find("Sakura Parking Lot");
        Require(lot, "Menu lot exists");
        var farRange = lot.transform.Find("Highlands/Blue ridges");
        var ridges = farRange.GetComponent<MeshFilter>().sharedMesh;
        const int columns = 320, rows = 37;
        Require(ridges.vertexCount == columns * rows, "Mountain grid resolution");
        Require(ridges.colors32.All(c => c.a == 160), "Far terrain uses continuous landscape lighting");
        var vertices = ridges.vertices;
        var normals = ridges.normals;
        foreach (var p in vertices)
            Require(!float.IsNaN(p.sqrMagnitude) && !float.IsInfinity(p.sqrMagnitude), "Finite mountain geometry");
        foreach (var n in normals)
            Require(n.y > 0 && Mathf.Abs(n.sqrMagnitude - 1) < .001f, "Upward unit mountain normals");

        var crestHeight = new float[columns];
        var crestRadius = new float[columns];
        for (int i = 0; i < columns; i++)
        {
            var crest = Enumerable.Range(0, rows).Select(j => vertices[j * columns + i])
                .OrderByDescending(p => p.y).First();
            var worldCrest = lot.transform.InverseTransformPoint(farRange.TransformPoint(crest));
            crestHeight[i] = worldCrest.y;
            crestRadius[i] = new Vector2(worldCrest.x, worldCrest.z).magnitude;
        }
        Require(crestRadius.Max() - crestRadius.Min() > 12, "Crests do not follow a circular wave band");
        Require(crestHeight.Max() > 100 && crestRadius.Min() > 900,
            "Full-scale mountains stand beyond the valley, not next to the village");
        int peaks = 0;
        for (int i = 0; i < columns; i++)
            if (crestHeight[i] > crestHeight[(i + columns - 1) % columns] &&
                crestHeight[i] > crestHeight[(i + 1) % columns]) peaks++;
        // Peak count is diagnostic, not an art-quality target. Forcing many
        // sharp peaks produced the unwanted picket-fence/pyramid silhouette.

        float previousRadius = 0, previousTone = 0;
        foreach (string name in new[] { "Foothills - near", "Foothills - middle" })
        {
            var layer = lot.transform.Find("Highlands/" + name);
            Require(layer && layer.gameObject.activeInHierarchy, "Visible depth layer: " + name);
            Require(layer.localPosition == Vector3.zero && layer.localScale.x >= 5 &&
                layer.localScale.z == layer.localScale.x, "Terrain layers use real landscape distances");
            var mesh = layer.GetComponent<MeshFilter>().sharedMesh;
            var renderer = layer.GetComponent<MeshRenderer>();
            Require(mesh.vertexCount == 256 * 25 && mesh.bounds.size.y > 5,
                "Solid, independently modelled hill layer");
            Require(mesh.colors32.All(c => c.a == 160) && !ShaderUtil.ShaderHasError(renderer.sharedMaterial.shader),
                "Terrain-specific form lighting compiles without affecting prop finishes");
            Require(renderer.enabled && renderer.sharedMaterial ==
                lot.transform.Find("Highlands/Blue ridges").GetComponent<MeshRenderer>().sharedMaterial,
                "Depth layers use the menu landscape material");
            var points = mesh.vertices;
            foreach (var p in points)
                Require(!float.IsNaN(p.sqrMagnitude) && !float.IsInfinity(p.sqrMagnitude), "Finite layered hill geometry");
            float radius = Enumerable.Range(0, 256).Average(i =>
            {
                var crest = Enumerable.Range(0, 25).Select(j => points[j * 256 + i])
                    .OrderByDescending(p => p.y).First();
                var worldCrest = lot.transform.InverseTransformPoint(layer.TransformPoint(crest));
                return new Vector2(worldCrest.x, worldCrest.z).magnitude;
            });
            float tone = mesh.colors.Average(c => c.grayscale);
            Require(radius > previousRadius + 100, "Large open gaps between landscape layers");
            Require(tone > previousTone, "Darker nearby hills and lighter middle hills");
            previousRadius = radius;
            previousTone = tone;
        }
        Require(crestRadius.Average() > previousRadius + 400, "Far range remains well behind both hill layers");
        var valley = lot.transform.Find("Highlands/Open valley");
        var woods = lot.transform.Find("Highlands/Valley woodland");
        Require(valley && valley.GetComponent<MeshFilter>().sharedMesh.bounds.size.x > 3000,
            "Continuous valley floor connects the village and distant landscape");
        Require(woods && woods.GetComponent<MeshFilter>().sharedMesh.vertices.All(p =>
            new Vector2(p.x, p.z).magnitude > 60), "Small woodland scale cues are set back from the houses");
        Require(woods.GetComponent<MeshFilter>().sharedMesh.colors32.Any(c => c.a == 176),
            "Distant canopies share the landscape's form lighting");
        var menu = UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
        var air = lot.GetComponent<AlpineAtmosphere>();
        Require(menu.menuCamera.farClipPlane >= 2400 && air.maximumDistance >= 2400,
            "Camera and atmosphere cover the full landscape");
        Require(air.farBlurStart >= 150 && air.farBlurRadius < 1.5f,
            "Do not flatten all landscape planes with the same strong blur");

        var sectors = lot.GetComponentsInChildren<MeshFilter>(true).Where(f => f.name == "Coppice")
            .OrderBy(f => Mathf.Repeat(Mathf.Atan2(f.transform.localPosition.x,
                f.transform.localPosition.z) * Mathf.Rad2Deg + 1, 360)).ToArray();
        Require(sectors.Length == 14, "All wooded foothill sectors retained");
        for (int s = 0; s < sectors.Length; s++)
        {
            var a = sectors[s];
            var b = sectors[(s + 1) % sectors.Length];
            var av = a.sharedMesh.vertices;
            var bv = b.sharedMesh.vertices;
            var an = a.sharedMesh.normals;
            var bn = b.sharedMesh.normals;
            Require(av.Length == 25 * 9, "Open foothill mesh without hidden rear skirts");
            Require(Mathf.Abs(a.transform.localScale.y - .07f) < .001f,
                "The old village-edge hill wall is flattened");
            Require(!a.GetComponent<MeshRenderer>().enabled,
                "The old hill wall cannot crowd the houses or hide the valley");
            for (int row = 0; row < 9; row++)
            {
                Require(Vector3.Distance(a.transform.TransformPoint(av[row * 25 + 24]),
                    b.transform.TransformPoint(bv[row * 25])) < .001f, "Watertight foothill sector joins");
                Require(Vector3.Dot(a.transform.TransformDirection(an[row * 25 + 24]),
                    b.transform.TransformDirection(bn[row * 25])) > .999f, "Seamless foothill lighting");
            }
        }
        Debug.Log($"MOUNTAINS PASS: {peaks} skyline peaks, crest elevation " +
            $"{crestHeight.Min():F1}..{crestHeight.Max():F1}, crest radius " +
            $"{crestRadius.Min():F1}..{crestRadius.Max():F1}, two depth-separated hill layers, fourteen seamless wooded sectors.");
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
