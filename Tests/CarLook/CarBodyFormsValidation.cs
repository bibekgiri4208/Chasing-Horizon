// Run in an isolated, graphics-enabled Unity project.
using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class CarBodyFormsValidation
{
    private const string Output = "BodyForms";
    private static readonly string[] Cars = { "Red Coupe", "Tofu86", "BMW M3", "Roadster", "Lancer_Evo",
        "Skyline", "Syclone", "Peugeot", "Wrangler", "Porsche 911", "Dodge Viper" };
    private static readonly StringBuilder Report = new StringBuilder();
    public static void Preview() => Capture(false);
    public static void Run() => Capture(true);

    private static void Details(UniversalRendererData renderer, bool enabled)
    {
        var feature = renderer.rendererFeatures.OfType<CarOuterOutlineFeature>().Single();
        var settings = new SerializedObject(feature);
        settings.FindProperty("bodyDetailWidthPixels").floatValue = enabled ? 1.15f : 0;
        settings.FindProperty("bodyDetailStrength").floatValue = .78f;
        settings.FindProperty("bodyCreaseAngle").floatValue = 28;
        settings.FindProperty("bodyDetailShadeStrength").floatValue = enabled ? .14f : 0;
        settings.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Capture(bool full)
    {
        try
        {
            Require(Application.isBatchMode, "Use an isolated batch editor.");
            Directory.CreateDirectory(Output);
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var pc = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            GraphicsSettings.defaultRenderPipeline = QualitySettings.renderPipeline = pc;
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.4f;
            sun.transform.rotation = Quaternion.Euler(43,145,0);
            var camera = new GameObject("Body forms camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.39f,.47f,.52f);
            camera.fieldOfView = 36; camera.nearClipPlane = .1f;
            var cameraData=camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing=true;
            cameraData.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            int variants = 0;
            foreach (string name in full ? Cars : new[] { "Red Coupe", "BMW M3", "Lancer_Evo" })
            {
                var type = (GarageCar)Array.IndexOf(Cars,name);
                var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/"+name+".prefab"));
                try
                {
                    int count = full ? GarageBodyKit.CountFor(type) : 1;
                    for (int option=0;option<count;option++)
                    {
                        Require(GarageBodyKit.Apply(car.transform,type,option),name+" kit "+option+" fits.");
                        var surfaces = car.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name!="Toon Panel Lines").ToArray();
                        var bounds = surfaces[0].bounds;
                        foreach(var surface in surfaces) bounds.Encapsulate(surface.bounds);
                        int view=0,changed=0;
                        foreach(var direction in new[] { new Vector3(-1.1f,.75f,1.6f),new Vector3(1.1f,.65f,-1.6f) })
                        {
                            camera.transform.position=bounds.center+direction.normalized*Mathf.Max(bounds.size.x,bounds.size.z)*1.65f;
                            camera.transform.LookAt(bounds.center);
                            Details(renderer,false);
                            var before=Frame(camera,Output+"/Before-"+name+"-"+option+"-"+view+".png");
                            Details(renderer,true);
                            var after=Frame(camera,Output+"/After-"+name+"-"+option+"-"+view+".png");
                            changed+=Difference(before,after);
                            view++;
                        }
                        Require(changed>200,name+" kit "+option+": visible interior form accents ("+changed+" changed pixels).");
                        variants++;
                    }
                }
                finally { Object.DestroyImmediate(car); }
            }
            if(full)
            {
                ValidateFlatAndOcclusion(camera,renderer);
                GraphicsSettings.defaultRenderPipeline=QualitySettings.renderPipeline=
                    AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
                var mobile=AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/Mobile_Renderer.asset");
                var car=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/BMW M3.prefab"));
                Require(GarageBodyKit.Apply(car.transform,GarageCar.BmwM3,0),"Mobile factory kit fits.");
                var surfaces=car.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name!="Toon Panel Lines").ToArray();
                var bounds=surfaces[0].bounds;
                foreach(var surface in surfaces)bounds.Encapsulate(surface.bounds);
                camera.transform.position=bounds.center+new Vector3(-1.1f,.75f,1.6f).normalized*Mathf.Max(bounds.size.x,bounds.size.z)*1.65f;
                camera.transform.LookAt(bounds.center);
                Details(mobile,false);
                var before=Frame(camera,Output+"/Mobile-Before-Factory.png");
                Details(mobile,true);
                var after=Frame(camera,Output+"/Mobile-Factory.png");
                Require(Difference(before,after)>200,"Mobile renderer visibly accents the factory body.");
                Object.DestroyImmediate(car);
            }
            foreach(string name in new[] {"Chasing Horizon/Matte Facets Ink","Hidden/Chasing Horizon/Car Outer Outline"})
            {
                var shader=Shader.Find(name);
                Require(shader && shader.isSupported && !ShaderUtil.GetShaderMessages(shader).Any(m=>m.severity.ToString()=="Error"),
                    name+": shader compilation passes.");
            }
            File.WriteAllText(Output+"/Result.txt","PASS: "+variants+" factory/body-kit variants.\n"+Report);
            EditorApplication.Exit(0);
        }
        catch(Exception e)
        {
            Directory.CreateDirectory(Output);File.WriteAllText(Output+"/Result.txt","FAIL\n"+Report+e);
            Debug.LogException(e);EditorApplication.Exit(1);
        }
    }

    private static void ValidateFlatAndOcclusion(Camera camera,UniversalRendererData renderer)
    {
        var ao=renderer.rendererFeatures.FirstOrDefault(f=>f.GetType().Name=="ScreenSpaceAmbientOcclusion");
        bool hadAO=ao && ao.isActive;
        if(ao)ao.SetActive(false);
        var cube=GameObject.CreatePrimitive(PrimitiveType.Cube);
        var paint=new Material(Shader.Find("Chasing Horizon/Matte Facets Ink"));
        paint.SetFloat("_CarToon",1);paint.SetColor("_BaseColor",new Color(.7f,.28f,.1f));
        cube.GetComponent<Renderer>().sharedMaterial=paint;
        camera.transform.SetPositionAndRotation(new Vector3(0,0,-4),Quaternion.identity);
        Details(renderer,false);var before=Frame(camera);
        Details(renderer,true);var after=Frame(camera);
        Require(Difference(before,after)==0,"Flat paint plane gets no invented strokes or shading patches.");
        camera.transform.position=new Vector3(2,1.4f,-4);camera.transform.LookAt(Vector3.zero);
        Details(renderer,false);before=Frame(camera);
        Details(renderer,true);after=Frame(camera);
        Require(Difference(before,after)>100,"A real body fold receives an interior contour.");
        var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.position=new Vector3(.6f,.2f,-1);
        wall.transform.localScale=new Vector3(.4f,2,.3f);
        var wallMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        wallMaterial.SetColor("_BaseColor",new Color(.05f,.8f,.8f));wall.GetComponent<Renderer>().sharedMaterial=wallMaterial;
        Details(renderer,false);before=Frame(camera);
        Details(renderer,true);after=Frame(camera);
        int protectedPixels=0;
        var wallColor=before.Where(p=>p.g>100 && p.b>100 && p.r<40).GroupBy(p=>p).OrderByDescending(g=>g.Count()).First().Key;
        for(int i=0;i<before.Length;i++)
            if(before[i].Equals(wallColor))
            {
                protectedPixels++;
                if(!before[i].Equals(after[i]))throw new InvalidOperationException("Body accents crossed a foreground occluder.");
            }
        Require(protectedPixels>1000,"Foreground wall remains untouched.");
        Object.DestroyImmediate(wall);Object.DestroyImmediate(cube);
        Object.DestroyImmediate(paint);Object.DestroyImmediate(wallMaterial);
        if(ao)ao.SetActive(hadAO);
    }

    private static int Difference(Color32[] a,Color32[] b)
    {
        int changed=0;
        for(int i=0;i<a.Length;i++)if(Mathf.Abs(a[i].r-b[i].r)+Mathf.Abs(a[i].g-b[i].g)+Mathf.Abs(a[i].b-b[i].b)>9)changed++;
        return changed;
    }

    private static Color32[] Frame(Camera camera,string path=null)
    {
        var target=RenderTexture.GetTemporary(960,640,24,RenderTextureFormat.ARGB32);
        var previous=RenderTexture.active;var image=new Texture2D(960,640,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture=target;camera.Render();camera.Render();
            RenderTexture.active=target;image.ReadPixels(new Rect(0,0,960,640),0,0);image.Apply();
            if(path!=null)File.WriteAllBytes(path,image.EncodeToPNG());
            return image.GetPixels32();
        }
        finally {camera.targetTexture=null;RenderTexture.active=previous;RenderTexture.ReleaseTemporary(target);Object.DestroyImmediate(image);}
    }
    private static void Require(bool condition,string message)
    {if(!condition)throw new InvalidOperationException(message);Report.AppendLine(message);}
}
