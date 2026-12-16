using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Reproduces missing terrain in the RETAINED tile window, away from active
// road meshes. Road-centre-only tests cannot find these unfilled ribbon cuts.
[InitializeOnLoad]
public static class AlpineMissingGroundReproduction
{
    private const string Running = "AlpineMissingGround.Running";
    private const string Verify = "AlpineMissingGround.Verify";
    private static readonly FieldInfo PathField = typeof(AlpineEndlessRoad).GetField("path",BindingFlags.Instance|BindingFlags.NonPublic);
    private static readonly MethodInfo Height = typeof(AlpineEndlessRoad).GetMethod("TerrainMeshHeight",BindingFlags.Instance|BindingFlags.NonPublic);
    private static AlpineEndlessRoad course;
    private static int lastFrame;

    static AlpineMissingGroundReproduction() { EditorApplication.update += Tick; }
    public static void Begin()
    {
        AudioListener.volume=0; AudioListener.pause=true;
        EditorSceneManager.OpenScene(AlpineEndlessBuilder.ScenePath);
        SessionState.SetBool(Running,true);
        EditorApplication.isPlaying=true;
    }
    public static void Check()
    {
        SessionState.SetBool(Verify,true);
        Begin();
    }
    private static void Tick()
    {
        if(!SessionState.GetBool(Running,false)||!EditorApplication.isPlaying||EditorApplication.isCompiling) return;
        try
        {
            if(!course)
            {
                course=UnityEngine.Object.FindAnyObjectByType<AlpineEndlessRoad>();
                if(!course||!course.driver||PathField.GetValue(course)==null) {course=null;return;}
                course.driver.enabled=false;
                course.driver.Body.isKinematic=true;
                foreach(var source in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include))
                    source.mute=true;
            }
            if(lastFrame==Time.frameCount||!course.StreamingReady) return;
            lastFrame=Time.frameCount;
            var path=(AlpineRoadPath)PathField.GetValue(course);
            if(course.DistanceTravelled<1100)
            {
                var next=path.Samples.First(s=>s.distance>=course.DistanceTravelled+32);
                course.driver.Body.position=next.position+Vector3.up*.35f;
                course.driver.transform.position=course.driver.Body.position;
                Physics.SyncTransforms();
                return;
            }
            var bounds=Shader.GetGlobalVector("_AlpineWaterBounds");
            var offset=course.AtmosphereOrigin(100000);
            int missing=0,tested=0;
            var report=new System.Text.StringBuilder();
            foreach(var s in path.Samples.Where(s=>s.distance<course.DistanceTravelled-course.roadBehind-30&&
                s.distance>course.DistanceTravelled-900).Where((s,i)=>i%8==0))
            {
                var p=s.position;
                if(p.x<bounds.x+8||p.x>bounds.z-8||p.z<bounds.y+8||p.z>bounds.w-8) continue;
                var water=AlpineLandscape.SampleWater(p.x+offset.x,p.z+offset.z,course.seed);
                if(water.shoreDistance<10) continue;
                float y=(float)Height.Invoke(course,new object[]{(double)p.x+offset.x,(double)p.z+offset.z});
                var hits=Physics.RaycastAll(new Vector3(p.x,y+3,p.z),Vector3.down,6)
                    .Where(h=>!h.collider.attachedRigidbody).ToArray();
                tested++;
                if(hits.Length==0)
                {
                    missing++;
                    if(missing<6) report.AppendLine("Missing shared visual/collider ground at "+p+", retired road d="+s.distance+", expected ground Y="+y);
                }
            }
            bool verify=SessionState.GetBool(Verify,false);
            report.Insert(0,(verify?(missing==0?"PASS":"FAIL"):(missing>0?"REPRODUCED":"NOT REPRODUCED"))+": "+missing+"/"+tested+
                " retired-road probes have no ground inside the retained scenery window.\n");
            File.WriteAllText(verify?"MissingFacesFixed.txt":"MissingFacesRootCause.txt",report.ToString());
            SessionState.SetBool(Running,false);
            SessionState.SetBool(Verify,false);
            EditorApplication.Exit((verify?missing==0:missing>0)?0:1);
        }
        catch(Exception e)
        {
            File.WriteAllText("MissingFacesRootCause.txt",e.ToString());
            SessionState.SetBool(Running,false);
            EditorApplication.Exit(1);
        }
    }
}
