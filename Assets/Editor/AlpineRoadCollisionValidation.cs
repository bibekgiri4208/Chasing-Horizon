using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

public static class AlpineRoadCollisionValidation
{
    [MenuItem("Tools/Chasing Horizon/Validate Alpine Edge Clipping")]
    public static void Validate()
    {
        // Previously one point was considered inside the -epsilon plane, while
        // intersections were calculated against zero. This case extrapolated
        // an edge intersection several metres outside the source triangle.
        Type road = typeof(AlpineEndlessRoad);
        Type pointType = road.GetNestedType("GradePoint", BindingFlags.NonPublic);
        MethodInfo clip = road.GetMethod("Clip", BindingFlags.Static | BindingFlags.NonPublic);
        FieldInfo position = pointType.GetField("position");
        Vector3[] points =
        {
            new Vector3(-.0000005f, 0, 0),
            new Vector3(-.000002f, 0, 10),
            new Vector3(1, 0, 5)
        };
        Array source = Array.CreateInstance(pointType, 3), result = Array.CreateInstance(pointType, 8);
        for (int i = 0; i < 3; i++)
            source.SetValue(Activator.CreateInstance(pointType, new object[] { points[i], 0f }), i);
        int count = (int)clip.Invoke(null, new object[] { source, 3, result, Vector3.zero, Vector3.forward });
        if (count < 3) throw new Exception("Clipping removed a valid road surface.");
        for (int i = 0; i < count; i++)
        {
            Vector3 p = (Vector3)position.GetValue(result.GetValue(i));
            if (p.x < -.000001f || p.x > 1.000001f || p.z < -.000001f || p.z > 10.000001f)
                throw new Exception("Road clipping extrapolated outside the source triangle: " + p);
        }
        if (!AlpineMesh.IsStableSurfaceTriangle(Vector3.zero, Vector3.forward * 4, new Vector3(4, 0, 4)))
            throw new Exception("Valid ground triangle was rejected.");
        if (AlpineMesh.IsStableSurfaceTriangle(Vector3.zero, new Vector3(0, 0, 4), new Vector3(.00000001f, 0, 4)))
            throw new Exception("Unstable collision sliver was accepted.");
        MethodInfo correct = road.GetMethod("TryCorrectContactNormal", BindingFlags.Static | BindingFlags.NonPublic);
        CheckNormal(Vector3.up, Vector3.right, false, true, Vector3.up);
        CheckNormal(Vector3.up, Vector3.left, true, true, Vector3.down);
        CheckNormal(Vector3.up, Vector3.up, false, false, Vector3.up);
        CheckNormal(Vector3.right, Vector3.right, false, false, Vector3.right);
        Debug.Log("ALPINE EDGE CLIPPING PASSED: bounded intersections, stable triangles, floor-edge correction, CCD orientation and unchanged wall contacts.");

        void CheckNormal(Vector3 face, Vector3 contact, bool ccd, bool expectedChange, Vector3 expectedNormal)
        {
            object[] arguments = { face, contact, ccd, Vector3.zero };
            bool changed = (bool)correct.Invoke(null, arguments);
            if (changed != expectedChange || (changed && Vector3.Distance((Vector3)arguments[3], expectedNormal) > .00001f))
                throw new Exception("Unexpected surface contact correction.");
        }
    }
}
