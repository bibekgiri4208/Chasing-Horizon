using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class AlpineRoofReproduction
{
    public static void Run()
    {
        try
        {
            EditorSceneManager.OpenScene(AlpineEndlessBuilder.ScenePath);
            var course = UnityEngine.Object.FindAnyObjectByType<AlpineEndlessRoad>();
            var floor = course.GetComponentsInChildren<MeshFilter>().FirstOrDefault(f=>f.name=="Distant Valley Meadow");
            if (!floor) { File.WriteAllText("TougeRootCause.txt","FIXED: no render-only valley-floor sheet exists."); EditorApplication.Exit(0);return; }
            var path = new AlpineRoadPath(course.seed);
            path.EnsureAhead(9000);
            var low=path.Samples.First(s=>s.position.y < -12.2f && s.position.z>0 && s.position.z<2048);
            File.WriteAllText("TougeRootCause.txt","REPRODUCED against pre-fix code: Distant Valley Meadow is a fixed Y=-12 render-only sheet. Road sample "+
                low.distance+" at "+low.position+" is underneath it. Floor has collider: "+(floor.GetComponent<Collider>()!=null)+
                ". Physics-only probes therefore pass while the visible road is buried.");
            EditorApplication.Exit(0);
        }
        catch(Exception e) {File.WriteAllText("TougeRootCause.txt",e.ToString());EditorApplication.Exit(1);}
    }
}
