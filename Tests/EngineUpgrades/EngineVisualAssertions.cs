using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static class EngineVisualAssertions
{
    private static readonly Dictionary<Mesh, (Vector3[] p, int[] t)> Geometry = new();
    public static void Compartment(Transform car, GarageCar type, int kit)
    {
        var definition = Resources.Load<EngineBayDefinition>($"Garage/Engines/{type}-{kit}");
        var liner = car.Find("Sealed engine compartment");
        Require(definition && definition.compartment && liner &&
            liner.GetComponent<MeshFilter>().sharedMesh == definition.compartment, "Fitted compartment: " + type);
        Require(liner.localPosition == Vector3.zero && liner.localScale == Vector3.one,
            "Liner must not inherit the engine presentation scale.");
        Require(liner.GetComponent<MeshRenderer>().sharedMaterial.GetColor("_BaseColor").a == 1,
            "Liner is opaque.");
        var box = definition.opening;
        var mesh = definition.compartment;
        for (int x = 0; x < 11; x++)
            for (int z = 0; z < 11; z++)
            {
                var origin = new Vector3(Mathf.Lerp(box.min.x, box.max.x, .005f+.099f*x),
                    box.max.y+.5f, Mathf.Lerp(box.min.z, box.max.z, .005f+.099f*z));
                Require(HitMesh(mesh, origin, Vector3.down, 3),
                    $"Uncovered engine-bay floor at {type}/{kit}, {x}/{z}.");
            }
        for (int i = 0; i < 16; i++)
        {
            float a = i*Mathf.PI/8;
            var origin = new Vector3(box.center.x, box.min.y-.005f, box.center.z);
            Require(HitMesh(mesh, origin, new Vector3(Mathf.Sin(a), -.15f, Mathf.Cos(a)).normalized, 3),
                "Uncovered engine-bay side/underside: " + type + "/" + kit);
        }
    }

    public static void ReferenceTurbo(Transform car)
    {
        var bay = car.Find("Showroom engine bay");
        var turbo = bay.Find("Turbo engine");
        Require(Mathf.Approximately(bay.localScale.x, bay.localScale.y),
            "The compressor's circular X/Y cross-section must not be squashed.");
        Require(turbo.GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith("Alloy intake runner ")) == 6,
            "Reference has six raised alloy intake runners.");
        Require(turbo.Find("Long red side cam cover") && turbo.Find("Yellow fluid filler cap") &&
            turbo.Find("Intercooler alloy frame"), "Reference red side cover, yellow cap and intercooler.");
        Require(turbo.Find("Large silver turbo compressor").GetComponent<MeshFilter>().sharedMesh.vertexCount > 400 &&
            turbo.Find("Deep black compressor intake").GetComponent<MeshFilter>().sharedMesh.bounds.size.z > .08f,
            "Large 3D compressor and recessed bore.");
        Require(turbo.Find("Large curved charcoal intake duct").GetComponent<MeshFilter>().sharedMesh.vertexCount > 400,
            "Continuous curved intake, not intersecting straight cylinders.");
    }

    public static void PorscheVisibility(MainMenuController menu, Transform car)
    {
        Camera camera = menu.menuCamera;
        float originalAspect = camera.aspect;
        try
        {
            foreach (float aspect in new[] { 4f/3, 16f/9, 21f/9 })
            {
                camera.aspect = aspect;
                menu.FrameShowcase();
                Vector3 rest = camera.transform.position;
                foreach (float sway in new[] { 0f, -.045f, .045f })
                {
                    camera.transform.position = rest+camera.transform.right*sway+camera.transform.up*(sway*.4f);
                    int visible = VisibleRunners(camera, car);
                    Require(visible >= 4,
                        $"Porsche camera: hood/wing/body blocks the engine ({visible}/6 visible; aspect {aspect}, sway {sway}).");
                }
            }
        }
        finally { camera.aspect = originalAspect; menu.FrameShowcase(); }
    }

    public static int VisibleRunners(Camera camera, Transform car)
    {
        var turbo = car.Find("Showroom engine bay/Turbo engine");
        int visible = 0;
        for (int i = 1; i <= 6; i++)
        {
            var runner = turbo.Find("Alloy intake runner " + i);
            var bounds = runner.GetComponent<MeshFilter>().sharedMesh.bounds;
            Vector3 point = runner.TransformPoint(bounds.center + Vector3.up*(bounds.extents.y+.001f));
            if (VisiblePoint(camera, car, point, runner)) visible++;
        }
        return visible;
    }

    public static bool VisibleCompressor(Camera camera, Transform car)
    {
        var part = car.Find("Showroom engine bay/Turbo engine/Large silver turbo compressor");
        var point = part.TransformPoint(new Vector3(0, 0, .092f));
        if (Vector3.Dot((camera.transform.position-point).normalized, part.forward) < .1f) return false;
        return VisiblePoint(camera, car, point, part);
    }

    private static bool VisiblePoint(Camera camera, Transform car, Vector3 point, Transform own)
    {
        var screen = camera.WorldToViewportPoint(point);
        if (screen.x < .47f || screen.x > .98f || screen.y < .04f || screen.y > .96f || screen.z <= 0) return false;
        Vector3 direction = (point-camera.transform.position).normalized;
        float distance = Vector3.Distance(point, camera.transform.position)-.003f;
        foreach (var filter in car.GetComponentsInChildren<MeshFilter>(false))
        {
            if (filter.transform == own || !filter.sharedMesh || !filter.sharedMesh.isReadable ||
                !filter.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.enabled) continue;
            var matrix = filter.transform.worldToLocalMatrix;
            if (HitMesh(filter.sharedMesh, matrix.MultiplyPoint3x4(camera.transform.position),
                matrix.MultiplyVector(direction), distance)) return false;
        }
        return true;
    }

    private static bool HitMesh(Mesh mesh, Vector3 origin, Vector3 direction, float limit)
    {
        if (!Geometry.TryGetValue(mesh, out var geometry))
        {
            geometry = (mesh.vertices, mesh.triangles);
            Geometry.Add(mesh, geometry);
        }
        var p = geometry.p; var t = geometry.t;
        for (int i = 0; i < t.Length; i += 3)
        {
            Vector3 a = p[t[i]], e1 = p[t[i+1]]-a, e2 = p[t[i+2]]-a;
            Vector3 h = Vector3.Cross(direction, e2);
            float determinant = Vector3.Dot(e1, h);
            if (Mathf.Abs(determinant) < 1e-9f) continue;
            float inverse = 1/determinant;
            Vector3 s = origin-a;
            float u = inverse*Vector3.Dot(s, h);
            if (u < -.00001f || u > 1.00001f) continue;
            Vector3 q = Vector3.Cross(s, e1);
            float v = inverse*Vector3.Dot(direction, q);
            if (v < -.00001f || u+v > 1.00001f) continue;
            float distance = inverse*Vector3.Dot(e2, q);
            if (distance > .00001f && distance < limit) return true;
        }
        return false;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
