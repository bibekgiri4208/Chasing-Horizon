// Isolated project only; run with -noaudio. Fixed-camera, controlled-time
// renders measure actual white-foam coverage, not just water-colour changes.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[InitializeOnLoad]
public static class AlpineWaterFoamValidation
{
    private const string Running="AlpineWaterFoamValidation.Running";
    private static int warmup;
    private static Camera camera;
    private static float renderTime;
    static AlpineWaterFoamValidation(){EditorApplication.update+=Update;}
    public static void Begin()
    {
        EditorSceneManager.OpenScene(AlpineEndlessBuilder.ScenePath);
        SessionState.SetBool(Running,true);EditorApplication.isPlaying=true;
    }
    private static void Update()
    {
        if(!SessionState.GetBool(Running,false)||!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
        try
        {
            var course=UnityEngine.Object.FindAnyObjectByType<AlpineEndlessRoad>();
            if(!course||!course.driver||!course.StreamingReady||warmup++<40)return;
            course.driver.enabled=false;course.driver.Body.isKinematic=true;
            typeof(AlpineEndlessRoad).GetField("started",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(course,false);
            camera=Camera.main;camera.GetComponent<RacingChaseCamera>().enabled=false;camera.enabled=false;
            var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var aa=camera.GetUniversalAdditionalCameraData();
            if(!pipeline||Mathf.Abs(pipeline.renderScale-1.5f)>.0001f||pipeline.msaaSampleCount!=4||
                aa.antialiasing!=AntialiasingMode.SubpixelMorphologicalAntiAliasing||aa.antialiasingQuality!=AntialiasingQuality.High)
                throw new Exception("Expected authored 1.5x / 4x MSAA / High SMAA.");
            var shader=course.waterMaterial.shader;
            if(!shader.isSupported||ShaderUtil.GetShaderMessages(shader).Any(m=>m.severity.ToString()=="Error"))
                throw new Exception("Water shader unsupported or failed to compile.");
            var material=new Material(course.waterMaterial);
            var renderers=course.GetComponentsInChildren<MeshRenderer>().Where(r=>r.sharedMaterial==course.waterMaterial).ToArray();
            foreach(var renderer in renderers)renderer.sharedMaterial=material;
            var target=new RenderTexture(1200,800,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            target.antiAliasing=4;
            var image=new Texture2D(1200,800,TextureFormat.RGB24,false);
            var oldActive=RenderTexture.active;var oldTarget=camera.targetTexture;
            bool dither=aa.dithering;
            var report=new StringBuilder("Authored quality: 1.5x render scale; 4x MSAA; High SMAA. Muted isolated editor.\n"+
                "Fixed camera; controlled shader time; foam mask = white-foam minus black-foam colour render (>160/255).\n"+
                "Post dithering disabled for diagnostic only. No terrain, road, bridge or water geometry edits.\n");
            Directory.CreateDirectory("DynamicWaterCaptures");
            try
            {
                camera.targetTexture=target;aa.dithering=false;
                foreach(bool river in new[]{false,true})
                {
                    string label=river?"River":"Lake";
                    var candidates=new List<(Vector3 point,float score)>();
                    foreach(var renderer in renderers.Where(r=>r.name=="Turquoise Alpine Water"))
                    {
                        var mesh=renderer.GetComponent<MeshFilter>().sharedMesh;
                        var vertices=mesh.vertices;var colors=mesh.colors;
                        for(int i=0;i<vertices.Length;i++)
                        {
                            if((colors[i].a>.5f)!=river||colors[i].r*8<.015f||colors[i].r*8>.08f)continue;
                            Vector3 p=renderer.transform.TransformPoint(vertices[i]);
                            candidates.Add((p,Vector3.SqrMagnitude(p-course.driver.transform.position)));
                        }
                    }
                    if(candidates.Count==0)throw new Exception("No actual "+label+" bank found.");
                    Vector3 bank=candidates.OrderBy(p=>p.score).First().point;
                    camera.transform.SetPositionAndRotation(bank+new Vector3(10,14,-10),
                        Quaternion.LookRotation(new Vector3(-10,-14,10)));
                    var a=Mask(20);var repeated=Mask(20);var b=Mask(21.2f);
                    int coverage=a.Count(v=>v),same=Changed(a,repeated),changed=Changed(a,b);
                    if(coverage<300||same>30||changed<150)
                        throw new Exception(label+" foam coverage/repeat/motion failed: "+coverage+"/"+same+"/"+changed);
                    float flow=material.GetFloat("_FlowSpeed");
                    float wave=material.GetFloat("_WaveHeight");
                    material.SetFloat("_FlowSpeed",0);
                    material.SetFloat("_WaveHeight",0);
                    var stillA=Mask(20);var stillB=Mask(21.2f);
                    material.SetFloat("_FlowSpeed",flow);
                    material.SetFloat("_WaveHeight",wave);
                    int deform=Changed(stillA,stillB);
                    if(deform<150)throw new Exception(label+" foam only translates, insufficient shape evolution: "+deform);
                    report.AppendLine(label+": bank "+bank+"; "+coverage+" bright foam pixels; same-time XOR "+same+
                        "; moving-time XOR "+changed+"; zero-advection/zero-displacement shape-change XOR "+deform+".");
                    var frames=new List<byte[]>(60);
                    for(int frame=0;frame<60;frame++)
                    {
                        renderTime=20+frame/20f;
                        Capture();
                        frames.Add(image.EncodeToJPG(90));
                        if(frame%20==0)File.WriteAllBytes("DynamicWaterCaptures/"+label+"-"+frame.ToString("D3")+".png",image.EncodeToPNG());
                    }
                    // Reuse the existing silent Motion-JPEG writer, avoiding an
                    // external encoder or any audio track.
                    typeof(AlpineForestMotionValidation).GetMethod("WriteAvi",BindingFlags.Static|BindingFlags.NonPublic)
                        .Invoke(null,new object[]{"DynamicWaterCaptures/"+label+"Foam.avi",frames,1200,800,20});
                }
                report.AppendLine("PASS: shader compiled; actual bank foam moves AND deforms at both lake and river. "+
                    "Six colour PNGs and two silent 3-second clips require visual review. Not an FPS benchmark or universal shimmer guarantee.");
                File.WriteAllText("DynamicWaterCaptures/Result.txt",report.ToString());
            }
            finally
            {
                camera.targetTexture=oldTarget;RenderTexture.active=oldActive;aa.dithering=dither;
                foreach(var renderer in renderers)renderer.sharedMaterial=course.waterMaterial;
                UnityEngine.Object.DestroyImmediate(material);UnityEngine.Object.DestroyImmediate(image);
                target.Release();UnityEngine.Object.DestroyImmediate(target);
            }
            SessionState.SetBool(Running,false);EditorApplication.Exit(0);
            void Capture()
            {
                material.SetFloat("_WaterTimeOverride",renderTime);
                camera.Render();camera.Render();RenderTexture.active=target;
                image.ReadPixels(new Rect(0,0,1200,800),0,0);image.Apply();
            }
            bool[] Mask(float time)
            {
                renderTime=time;
                Color original=material.GetColor("_FoamColor");
                material.SetColor("_FoamColor",Color.black);Capture();var black=image.GetPixels32();
                material.SetColor("_FoamColor",Color.white);Capture();var white=image.GetPixels32();
                material.SetColor("_FoamColor",original);
                var result=new bool[black.Length];
                for(int i=0;i<result.Length;i++)result[i]=white[i].r-black[i].r>160;
                return result;
            }
        }
        catch(Exception error)
        {
            File.WriteAllText("DynamicWaterFailure.txt",error.ToString());
            Debug.LogException(error);SessionState.SetBool(Running,false);EditorApplication.Exit(1);
        }
    }
    private static int Changed(bool[] a,bool[] b)
    {
        int count=0;for(int i=0;i<a.Length;i++)if(a[i]!=b[i])count++;return count;
    }
}
