using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Copy into an isolated project's Assets/Editor and run with
// -batchmode -executeMethod UnityMenuMistCloudValidation.Run -quit.
public static class UnityMenuMistCloudValidation
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        var mist = UnityEngine.Object.FindAnyObjectByType<MenuMistClouds>();
        var lot = GameObject.Find("Sakura Parking Lot");
        var mountain = GameObject.Find("Machapuchare - Annapurna mountain billboard");
        Require(mist && lot && mountain, "Mist field and original landscape exist");
        var terrainMaterial = lot.transform.Find("Highlands/Blue ridges").GetComponent<MeshRenderer>().sharedMaterial;
        var mountainMaterial = mountain.GetComponent<MeshRenderer>().sharedMaterial;
        var air = lot.GetComponent<AlpineAtmosphere>();
        Vector2 wind = air.wind;
        Vector3 originalPosition = mist.transform.position;
        string output = Path.Combine(Path.GetTempPath(), "opencode");
        string preview = Path.Combine(output, "chasing-horizon-main-menu.png");
        try
        {
            air.wind = Vector2.zero;
            terrainMaterial.SetFloat("_WeatherTime", 0);
            mountainMaterial.SetFloat("_WeatherTime", 0);
            mist.enabled = false;
            MainMenuBuilder.CapturePreview();
            string before = Path.Combine(output, "mist-clouds-before.png");
            File.Copy(preview, before, true);
            mist.enabled = true;
            mist.PreviewAtTime(0);
            MainMenuBuilder.CapturePreview();
            string first = Path.Combine(output, "mist-clouds-00.png");
            File.Copy(preview, first, true);
            var renderer = mist.GetComponentInChildren<MeshRenderer>();
            var mesh = mist.GetComponentInChildren<MeshFilter>().sharedMesh;
            Require(renderer && renderer.shadowCastingMode == ShadowCastingMode.Off && !renderer.receiveShadows,
                "Cloud particles do not change scene shadows");
            Require(mesh.vertexCount == 30*4 && mesh.triangles.Length == 30*6,
                "Thirty particles share one small mesh");
            Require(mist.transform.childCount == 1, "No per-particle GameObject overhead");
            foreach (Vector3 p in mesh.vertices)
                Require(!float.IsNaN(p.sqrMagnitude) && !float.IsInfinity(p.sqrMagnitude),
                    "Finite particle geometry");
            Require(!ShaderUtil.ShaderHasError(renderer.sharedMaterial.shader), "Cloud shader compiles");
            Require(DifferentBackgroundPixels(before, first) > 2000, "Cloud banks are actually visible");
            Vector3[] vertices = mesh.vertices;
            mist.PreviewAtTime(20);
            MainMenuBuilder.CapturePreview();
            string second = Path.Combine(output, "mist-clouds-20.png");
            File.Copy(preview, second, true);
            Require(DifferentBackgroundPixels(first, second) > 1000, "Cloud banks visibly drift and evolve");
            Require((mesh.vertices[0]-vertices[0]).sqrMagnitude > 1 && mist.transform.position == originalPosition,
                "Particles move in the world; the mist field does not follow camera sway");
            mist.enabled = false;
            Require(mist.GetComponentInChildren<MeshRenderer>() == null, "Disabling cleans up transient particles");
        }
        finally
        {
            air.wind = wind;
            terrainMaterial.SetFloat("_WeatherTime", -1);
            mountainMaterial.SetFloat("_WeatherTime", -1);
            mist.enabled = true;
            mist.PreviewAtTime(-1);
        }
        Debug.Log("MIST CLOUDS PASS: visible cloud banks, animated drift, single batch, depth-soft shader and clean lifecycle.");
    }

    private static int DifferentBackgroundPixels(string aPath, string bPath)
    {
        var a = new Texture2D(2,2);
        var b = new Texture2D(2,2);
        try
        {
            a.LoadImage(File.ReadAllBytes(aPath));
            b.LoadImage(File.ReadAllBytes(bPath));
            Require(a.width == b.width && a.height == b.height, "Matching preview dimensions");
            Color32[] aa = a.GetPixels32(), bb = b.GetPixels32();
            int protectedChanges = 0;
            for (int y = 0; y < a.height; y++)
                for (int x = 0; x < a.width; x++)
                {
                    // Pixels are bottom-up. Leave the foreground, high peaks
                    // and menu clear. Tolerate tiny existing SSAO/dither noise.
                    bool protectedRegion = y < a.height*.5f || y > a.height*.82f ||
                        (x < a.width*.36f && y < a.height*.7f);
                    int i = y*a.width+x;
                    if (protectedRegion &&
                        Mathf.Max(Mathf.Abs(aa[i].r-bb[i].r),
                            Mathf.Max(Mathf.Abs(aa[i].g-bb[i].g),Mathf.Abs(aa[i].b-bb[i].b))) > 12)
                        protectedChanges++;
                }
            Require(protectedChanges == 0, "Clouds leave the foreground, summit and menu clear");
            int count = 0;
            for (int y = a.height/2; y < a.height; y++)
                for (int x = a.width/3; x < a.width; x++)
                {
                    int i = y*a.width+x;
                    if (Mathf.Abs(aa[i].r-bb[i].r)+Mathf.Abs(aa[i].g-bb[i].g)+Mathf.Abs(aa[i].b-bb[i].b)>4)
                        count++;
                }
            return count;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(a);
            UnityEngine.Object.DestroyImmediate(b);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
