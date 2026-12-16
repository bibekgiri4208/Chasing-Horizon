// Isolated editor diagnostic: fixed-time subpixel camera shifts at authored
// quality. Residuals are an aliasing proxy, NOT a blanket "no flicker" test.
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
public static class AlpineTemporalStabilityValidation
{
    private const string Running="AlpineTemporalStabilityValidation.Running";
    private static AlpineEndlessRoad course;
    private static Camera camera;
    private static int warmup=30,lastFrame=-1;
    static AlpineTemporalStabilityValidation(){EditorApplication.update+=Update;}
    public static void Begin(){Start("Baseline");}
    public static void BeginFiltered(){Start("Filtered");}
    public static void BeginMotion(){Start("VerifiedMotion");}
    private static void Start(string label)
    {
        SessionState.SetString(Running+".Label",label);
        EditorSceneManager.OpenScene(AlpineEndlessBuilder.ScenePath);
        SessionState.SetBool(Running,true);EditorApplication.isPlaying=true;
    }
    private static void Update()
    {
        if(!SessionState.GetBool(Running,false)||!EditorApplication.isPlaying||EditorApplication.isCompiling)return;
        try
        {
            if(!course)
            {
                course=UnityEngine.Object.FindAnyObjectByType<AlpineEndlessRoad>();
                if(!course||!course.StreamingReady||!course.driver){course=null;return;}
                const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
                course.driver.enabled=false;course.driver.Body.isKinematic=true;
                typeof(AlpineEndlessRoad).GetField("started",flags).SetValue(course,false);
                camera=Camera.main;camera.GetComponent<RacingChaseCamera>().enabled=false;camera.enabled=false;
                var path=(AlpineRoadPath)typeof(AlpineEndlessRoad).GetField("path",flags).GetValue(course);
                var point=path.Samples.First(p=>p.distance>=56);
                camera.transform.SetPositionAndRotation(point.position+Vector3.up*1.3f,Quaternion.LookRotation(point.forward));
            }
            if(lastFrame==Time.frameCount)return;lastFrame=Time.frameCount;
            if(warmup-->0)return;
            Measure();
            SessionState.SetBool(Running,false);EditorApplication.Exit(0);
        }
        catch(Exception error)
        {
            File.WriteAllText("TemporalStabilityFailure.txt",error.ToString());
            Debug.LogException(error);SessionState.SetBool(Running,false);EditorApplication.Exit(1);
        }
    }
    private static void FreezeTime(ScriptableRenderContext context,Camera value)
    {
        if(value!=camera)return;
        Shader.SetGlobalVector("_Time",new Vector4(1,20,40,60));
        Shader.SetGlobalVector("_TimeParameters",new Vector4(20,Mathf.Sin(20),Mathf.Cos(20),0));
    }
    private static void Measure()
    {
        const int width=1920,height=1080;
        var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        var aa=camera.GetUniversalAdditionalCameraData();
        if(!pipeline||Mathf.Abs(pipeline.renderScale-1.5f)>.0001f||pipeline.msaaSampleCount!=4||
            aa.antialiasing!=AntialiasingMode.SubpixelMorphologicalAntiAliasing||aa.antialiasingQuality!=AntialiasingQuality.High)
            throw new Exception("Diagnostic must use unchanged authored 1.5x / 4x MSAA / High SMAA.");
        string directory="AuthoredQualityTemporal/"+SessionState.GetString(Running+".Label","Baseline");
        Directory.CreateDirectory(directory);
        var target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        target.antiAliasing=4;
        var image=new Texture2D(width,height,TextureFormat.RGB24,false);
        var previousTarget=camera.targetTexture;var previousActive=RenderTexture.active;
        Matrix4x4 projection=camera.projectionMatrix;
        bool dither=aa.dithering;
        // URP uploads its own time globals after beginCameraRendering. A
        // material clock is necessary to freeze water during manual renders.
        float waterTime=course.waterMaterial.GetFloat("_WaterTimeOverride");
        course.waterMaterial.SetFloat("_WaterTimeOverride",20);
        RenderPipelineManager.beginCameraRendering+=FreezeTime;
        try
        {
            aa.dithering=false;camera.targetTexture=target;
            Color32[] reference=Capture(0,0,"Reference");
            Color32[] repeated=Capture(0,0,"SamePose");
            var report=new StringBuilder("Authored render scale 1.5; 4x MSAA; High SMAA; 1920x1080 output.\n"+
                "Diagnostic only: shader time fixed at 20 s; post dithering disabled; no scene geometry/palette/quality changes.\n");
            Append(report,"Same pose",reference,repeated,0,0);
            foreach(float shift in new[]{-.25f,.25f})
            {
                Color32[] pixels=Capture(shift,shift,shift<0?"JitterMinus":"JitterPlus");
                // Choose the GPU projection/texture-origin sign globally, not
                // independently per material ROI, then align the reference.
                float bestX=shift,bestY=shift;double best=double.MaxValue;
                foreach(int sx in new[]{-1,1})
                    foreach(int sy in new[]{-1,1})
                    {
                        double score=0;
                        for(int y=10;y<height-10;y+=12)
                            for(int x=10;x<width-10;x+=12)
                                score+=Math.Abs(Luma(pixels[y*width+x])-Sample(reference,x+shift*sx,y+shift*sy));
                        if(score<best){best=score;bestX=shift*sx;bestY=shift*sy;}
                    }
                Append(report,"Subpixel "+shift,reference,pixels,bestX,bestY);
                var residual=new Color32[reference.Length];
                for(int y=1;y<height-1;y++)
                    for(int x=1;x<width-1;x++)
                    {
                        float delta=Mathf.Abs(Luma(pixels[y*width+x])-Sample(reference,x+bestX,y+bestY));
                        residual[y*width+x]=new Color32((byte)Mathf.Min(255,delta*8),(byte)Mathf.Min(255,delta*2),0,255);
                    }
                image.SetPixels32(residual);image.Apply();
                File.WriteAllBytes(directory+"/Residual-"+shift+".png",image.EncodeToPNG());
            }
            if(SessionState.GetString(Running+".Label","")=="VerifiedMotion")
            {
                var frames=new List<byte[]>(48);
                var firstCycle=new Color32[16][];
                long repeatPixels=0;
                double repeatSquare=0;
                float repeatMaximum=0;
                for(int frame=0;frame<48;frame++)
                {
                    int phase=frame%16;
                    float dx=.75f*Mathf.Sin(phase*Mathf.PI/8);
                    float dy=.5f*Mathf.Sin(phase*Mathf.PI/4);
                    Color32[] pixels=Capture(dx,dy,null);
                    frames.Add(image.EncodeToJPG(92));
                    // Projection offsets shift the captured image by -dx,-dy.
                    // Align each frame to the stationary reference before
                    // reporting material-specific reconstruction residuals.
                    Append(report,"Motion frame "+frame,reference,pixels,dx,dy);
                    if(frame<16)firstCycle[phase]=pixels;
                    else
                    {
                        var prior=firstCycle[phase];
                        for(int i=0;i<pixels.Length;i++)
                        {
                            float difference=Mathf.Abs(Luma(pixels[i])-Luma(prior[i]));
                            repeatPixels++;repeatSquare+=difference*difference;
                            repeatMaximum=Mathf.Max(repeatMaximum,difference);
                        }
                    }
                    if(phase==4&&frame<16)
                        File.WriteAllBytes(directory+"/MotionPeak.png",image.EncodeToPNG());
                }
                report.AppendLine("48 rendered subpixel-motion frames, three identical 16-phase camera cycles; water time frozen.");
                report.AppendLine("Returned-pose repeat RMS "+Math.Sqrt(repeatSquare/Math.Max(1,repeatPixels)).ToString("F6")+
                    "/255; maximum "+repeatMaximum.ToString("F3")+"/255.");
                report.AppendLine("Nonzero aligned residuals measure camera-motion reconstruction error, including spatial aliasing. "+
                    "A repeated pose can be perfectly stable while moving edges still shimmer; do not equate repeat stability with shimmer elimination.");
                typeof(AlpineForestMotionValidation).GetMethod("WriteAvi",BindingFlags.Static|BindingFlags.NonPublic)
                    .Invoke(null,new object[]{directory+"/SubpixelMotion.avi",frames,width,height,24});
            }
            report.AppendLine("Residual includes nonlinear edge reconstruction; it is not itself a visual acceptance threshold.");
            File.WriteAllText(directory+"/Report.txt",report.ToString());
        }
        finally
        {
            RenderPipelineManager.beginCameraRendering-=FreezeTime;
            course.waterMaterial.SetFloat("_WaterTimeOverride",waterTime);
            aa.dithering=dither;camera.projectionMatrix=projection;camera.targetTexture=previousTarget;
            RenderTexture.active=previousActive;target.Release();
            UnityEngine.Object.DestroyImmediate(target);UnityEngine.Object.DestroyImmediate(image);
        }
        Color32[] Capture(float dx,float dy,string name)
        {
            Matrix4x4 value=projection;
            value.m02+=dx*2/width;value.m12+=dy*2/height;
            camera.projectionMatrix=value;camera.Render();camera.Render();
            RenderTexture.active=target;image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();
            if(name!=null)File.WriteAllBytes(directory+"/"+name+".png",image.EncodeToPNG());
            return image.GetPixels32();
        }
    }
    private static float Luma(Color32 c)=>c.r*.2126f+c.g*.7152f+c.b*.0722f;
    private static float Sample(Color32[] image,float x,float y)
    {
        int ix=Mathf.FloorToInt(x),iy=Mathf.FloorToInt(y);
        float fx=x-ix,fy=y-iy;
        return Mathf.Lerp(Mathf.Lerp(Luma(image[iy*1920+ix]),Luma(image[iy*1920+ix+1]),fx),
            Mathf.Lerp(Luma(image[(iy+1)*1920+ix]),Luma(image[(iy+1)*1920+ix+1]),fx),fy);
    }
    private static void Append(StringBuilder text,string label,Color32[] reference,Color32[] current,float dx,float dy)
    {
        text.AppendLine(label+" aligned reference offset "+dx+","+dy);
        Region("Road edge",new RectInt(1540,45,360,425),false);
        Region("White paint pixels",new RectInt(1540,45,360,425),true);
        Region("Lake surface",new RectInt(100,380,500,95),false);
        Region("Far hill trees",new RectInt(80,540,1100,100),false);
        void Region(string name,RectInt rectangle,bool paint)
        {
            double sum=0,square=0;int count=0,large=0;float maximum=0;
            for(int y=rectangle.yMin;y<rectangle.yMax;y++)
                for(int x=rectangle.xMin;x<rectangle.xMax;x++)
                {
                    Color32 c=reference[y*1920+x];
                    if(paint&&(c.r<170||c.g<170||c.b<170))continue;
                    float delta=Mathf.Abs(Luma(current[y*1920+x])-Sample(reference,x+dx,y+dy));
                    count++;sum+=delta;square+=delta*delta;maximum=Mathf.Max(maximum,delta);
                    if(delta>8)large++;
                }
            text.AppendLine("  "+name+": "+count+" pixels; mean "+(sum/Math.Max(1,count)).ToString("F4")+
                "/255; RMS "+Math.Sqrt(square/Math.Max(1,count)).ToString("F4")+
                "; max "+maximum.ToString("F2")+"; >8/255 "+large);
        }
    }
}
