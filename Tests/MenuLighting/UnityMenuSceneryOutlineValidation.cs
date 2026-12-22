using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Copy to an isolated project's Assets/Editor. BuildAndReview authors/captures
// that copy; Run validates an already-authored scene without saving it.
public static class UnityMenuSceneryOutlineValidation
{
    private static readonly string Output=Path.Combine(Path.GetTempPath(),"opencode");

    public static void BuildAndReview()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        var lot=GameObject.Find("Sakura Parking Lot").transform;
        var sources=lot.GetComponentsInChildren<MeshFilter>();
        var meshes=sources.Select(f=>f.sharedMesh).ToArray();
        var transforms=sources.Select(f=>f.transform.localToWorldMatrix).ToArray();
        var materials=sources.Select(f=>f.GetComponent<MeshRenderer>().sharedMaterials).ToArray();
        Capture("menu-scenery-ink-before.png");
        MenuSceneryOutlineAuthoring.Build();
        for(int i=0;i<sources.Length;i++)
            Require(sources[i].sharedMesh==meshes[i] && sources[i].transform.localToWorldMatrix==transforms[i] &&
                sources[i].GetComponent<MeshRenderer>().sharedMaterials.SequenceEqual(materials[i]),
                "Original geometry, materials and transforms are untouched");
        Validate();
    }

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        Validate();
    }

    private static void Validate()
    {
        var group=GameObject.Find(MenuSceneryOutlineAuthoring.ObjectName);
        Require(group,"Scenery ink batch exists");
        var renderer=group.GetComponent<MeshRenderer>();
        var mesh=group.GetComponent<MeshFilter>().sharedMesh;
        Require(mesh && mesh.subMeshCount==1 && renderer.sharedMaterials.Length==1,
            "One outline mesh/material instead of per-object renderers or fullscreen passes");
        Require(mesh.name==Path.GetFileNameWithoutExtension(MenuSceneryOutlineAuthoring.MeshPath),
            "Main mesh object name matches its asset filename");
        Require(renderer.shadowCastingMode==ShadowCastingMode.Off && !renderer.receiveShadows &&
            renderer.lightProbeUsage==LightProbeUsage.Off && renderer.reflectionProbeUsage==ReflectionProbeUsage.Off,
            "Ink does not add shadow/probe work");
        Require(group.transform.localToWorldMatrix==Matrix4x4.identity,"World-space baked batch");
        var colors=mesh.colors32;
        var lot=GameObject.Find("Sakura Parking Lot").transform;
        var remaining=lot.GetComponentsInChildren<MeshFilter>().Where(f=>
            f.sharedMesh && f.GetComponent<MeshRenderer>() && f.GetComponent<MeshRenderer>().enabled).ToArray();
        for(byte role=1;role<=4;role++)
            Require(colors.Any(c=>c.b==role)==remaining.Any(f=>
                MenuSceneryOutlineAuthoring.Classify(f.transform,lot)==(MenuSceneryOutlineAuthoring.Kind)role),
                "Ink categories match the remaining scene models");
        foreach(var p in mesh.vertices)
            Require(!float.IsNaN(p.sqrMagnitude) && !float.IsInfinity(p.sqrMagnitude),"Finite hull positions");
        foreach(var n in mesh.normals)
            Require(Mathf.Abs(n.sqrMagnitude-1)<.005f,"Welded, unit extrusion normals");
        Capture("menu-scenery-ink-after.png");
        Require(!ShaderUtil.ShaderHasError(renderer.sharedMaterial.shader),"Outline shader compiles");
        Debug.Log($"MENU SCENERY INK PASS: source-matched scenery, one batch, {mesh.vertexCount} welded vertices, " +
            "no source mesh/material edits and no extra shadow passes.");
    }

    private static void Capture(string name)
    {
        var menu=UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
        var budget=menu.menuCamera.GetComponent<MenuRenderBudget>();
        var lot=GameObject.Find("Sakura Parking Lot");
        var air=lot.GetComponent<AlpineAtmosphere>();
        var hills=lot.transform.Find("Highlands/Blue ridges").GetComponent<MeshRenderer>().sharedMaterial;
        var mountain=GameObject.Find("Machapuchare - Annapurna mountain billboard").GetComponent<MeshRenderer>().sharedMaterial;
        var clouds=UnityEngine.Object.FindAnyObjectByType<MenuMistClouds>();
        Vector2 wind=air.wind;
        float hillTime=hills.GetFloat("_WeatherTime"),mountainTime=mountain.GetFloat("_WeatherTime");
        try
        {
            budget.Apply();
            air.wind=Vector2.zero;
            hills.SetFloat("_WeatherTime",0); mountain.SetFloat("_WeatherTime",0);
            clouds.PreviewAtTime(0);
            MainMenuBuilder.CapturePreview();
            File.Copy(Path.Combine(Output,"chasing-horizon-main-menu.png"),Path.Combine(Output,name),true);
        }
        finally
        {
            air.wind=wind;
            hills.SetFloat("_WeatherTime",hillTime); mountain.SetFloat("_WeatherTime",mountainTime);
            clouds.PreviewAtTime(-1);
            budget.Restore();
        }
    }

    private static void Require(bool condition,string message)
    {
        if(!condition)throw new InvalidOperationException(message);
    }
}
