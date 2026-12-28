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
        "Skyline", "Syclone", "Peugeot", "Porsche 911", "Dodge Viper" };
    private static readonly StringBuilder Report = new StringBuilder();
    public static void Preview() => Capture(false);
    public static void Run() => Capture(true);

    private static Color32[] WithoutDetails(Camera camera, UniversalRendererData renderer, string path = null)
    {
        var feature = renderer.rendererFeatures.OfType<CarOuterOutlineFeature>().Single();
        var settings = new SerializedObject(feature);
        var property = settings.FindProperty("bodyDetailWidthPixels");
        float previous = property.floatValue;
        property.floatValue = 0;
        settings.ApplyModifiedPropertiesWithoutUndo();
        try { return Frame(camera, path); }
        finally
        {
            property.floatValue = previous;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }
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
            foreach (string name in full ? Cars : new[] { "Skyline", "BMW M3", "Lancer_Evo" })
            {
                var type = ((GarageCar[])Enum.GetValues(typeof(GarageCar)))[Array.IndexOf(Cars,name)];
                var car = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Cars/"+name+".prefab"));
                try
                {
                    int count = GarageBodyKit.CountFor(type);
                    for (int option=0;option<count;option++)
                    {
                        Require(GarageBodyKit.Apply(car.transform,type,option),name+" kit "+option+" fits.");
                        GarageLivery.Apply(car.transform,type,GarageLivery.Factory);
                        var surfaces = car.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name!="Toon Panel Lines").ToArray();
                        var bounds = surfaces[0].bounds;
                        foreach(var surface in surfaces) bounds.Encapsulate(surface.bounds);
                        int view=0,changed=0;
                        foreach(var direction in new[] { new Vector3(-1.1f,.75f,1.6f),new Vector3(1.1f,.65f,-1.6f) })
                        {
                            camera.transform.position=bounds.center+direction.normalized*Mathf.Max(bounds.size.x,bounds.size.z)*1.65f;
                            camera.transform.LookAt(bounds.center);
                            var before=WithoutDetails(camera,renderer,Output+"/Before-"+name+"-"+option+"-"+view+".png");
                            var after=Frame(camera,Output+"/After-"+name+"-"+option+"-"+view+".png");
                            changed+=Difference(before,after);
                            view++;
                        }
                        Require(changed>200,name+" kit "+option+": visible interior form accents ("+changed+" changed pixels).");
                        camera.transform.position=bounds.center+new Vector3(0,.17f,-1)*bounds.size.z*1.33f;
                        camera.transform.LookAt(bounds.center);
                        var plain=WithoutDetails(camera,renderer);
                        var chase=Frame(camera,Output+"/Chase-"+name+"-"+option+".png");
                        Require(Difference(plain,chase)>100,name+" kit "+option+": rear contours visible in chase view.");
                        ValidateHood(car,type,option,camera,renderer);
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
                GarageLivery.Apply(car.transform,GarageCar.BmwM3,GarageLivery.Factory);
                var surfaces=car.GetComponentsInChildren<MeshRenderer>().Where(r=>r.name!="Toon Panel Lines").ToArray();
                var bounds=surfaces[0].bounds;
                foreach(var surface in surfaces)bounds.Encapsulate(surface.bounds);
                camera.transform.position=bounds.center+new Vector3(-1.1f,.75f,1.6f).normalized*Mathf.Max(bounds.size.x,bounds.size.z)*1.65f;
                camera.transform.LookAt(bounds.center);
                var before=WithoutDetails(camera,mobile,Output+"/Mobile-Before-Factory.png");
                var after=Frame(camera,Output+"/Mobile-Factory.png");
                Require(Difference(before,after)>200,"Mobile renderer visibly accents the factory body.");
                ValidateHood(car,GarageCar.BmwM3,0,camera,mobile);
                Object.DestroyImmediate(car);
            }
            foreach(string name in new[] {"Chasing Horizon/Matte Facets Ink","Hidden/Chasing Horizon/Car Outer Outline",
                "Chasing Horizon/Toon Brake Lens"})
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

    private static void ValidateHood(GameObject car, GarageCar type, int option, Camera camera, UniversalRendererData renderer)
    {
        string label=type+" kit "+option;
        var bay=Resources.Load<EngineBayDefinition>($"Garage/Engines/{type}-{option}");
        if(!bay)throw new InvalidOperationException("Missing engine bay: "+label);
        // Look straight down on the painted lid, away from the glass, lights
        // and side panels. On the 911 the wing overhangs the rear engine lid.
        var center=type==GarageCar.Porsche911 ? new Vector3(0,.42f,.75f) : bay.opening.center;
        camera.transform.SetPositionAndRotation(car.transform.TransformPoint(center+Vector3.up*1.5f),
            car.transform.rotation*Quaternion.Euler(90,0,0));
        var plain=WithoutDetails(camera,renderer);
        var ink=Frame(camera);
        for(int y=240;y<400;y++)
        for(int x=340;x<620;x++)
        {
            int i=y*960+x;
            if(Mathf.Abs(plain[i].r-ink[i].r)+Mathf.Abs(plain[i].g-ink[i].g)+Mathf.Abs(plain[i].b-ink[i].b)>9)
                throw new InvalidOperationException(label+": ink on closed hood at "+x+","+y);
        }

        // Isolate the real hinged meshes. Compare with the entire feature off
        // to catch an outer halo as well as strokes on the raised hood.
        var showcase=car.GetComponent<CarEngineShowcase>() ?? car.AddComponent<CarEngineShowcase>();
        var feature=renderer.rendererFeatures.OfType<CarOuterOutlineFeature>().Single();
        int mask=camera.cullingMask;
        try
        {
            showcase.Open(type,option,GarageEngines.Default);
            var rotation=Quaternion.Euler(bay.openAngle,0,0);
            var pivots=car.transform.Cast<Transform>().Where(t=>t.name=="Showroom hood hinge").ToArray();
            if(pivots.Length==0)throw new InvalidOperationException(label+": no raised hood.");
            foreach(var pivot in pivots)
            {
                pivot.localRotation=rotation;
                foreach(var part in pivot.GetComponentsInChildren<MeshRenderer>())part.gameObject.layer=31;
            }
            camera.cullingMask=1<<31;
            var focus=bay.hinge+rotation*(bay.opening.center-bay.hinge);
            camera.transform.position=car.transform.TransformPoint(focus+rotation*Vector3.up*1.9f);
            camera.transform.LookAt(car.transform.TransformPoint(focus),car.transform.TransformDirection(rotation*Vector3.forward));
            ink=Frame(camera);
            feature.SetActive(false);
            plain=Frame(camera);
            if(plain.Count(p=>!p.Equals(plain[0]))<1000)throw new InvalidOperationException(label+": empty hood capture.");
            Require(Difference(plain,ink)==0,label+": clean closed hood and no ink on raised lid.");
        }
        finally
        {
            camera.cullingMask=mask;
            feature.SetActive(true);
            showcase.Close();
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
        var before=WithoutDetails(camera,renderer);
        var after=Frame(camera);
        Require(Difference(before,after)==0,"Flat paint plane gets no invented strokes or shading patches.");
        ValidateInkDepth(camera,renderer);

        // A bumper may meet the shell at exactly the same angle and depth.
        // Sweep along the joint so a dashed or noisy result cannot pass on
        // total changed pixel count alone.
        cube.transform.position=Vector3.left*.5f;
        var panel=Object.Instantiate(cube,Vector3.right*.5f,Quaternion.identity);
        var block=new MaterialPropertyBlock();
        block.SetFloat("_FittedPanel",1);
        panel.GetComponent<Renderer>().SetPropertyBlock(block);
        before=WithoutDetails(camera,renderer);
        after=Frame(camera);
        for(int y=260;y<380;y++)
        {
            int contrast=0;
            for(int x=450;x<510;x++)
            {
                int i=y*960+x;
                int darkening=before[i].r-after[i].r;
                if(Mathf.Abs(x-480)>8 && Mathf.Abs(darkening)>2)
                    throw new InvalidOperationException("Noise on the flat paint beside the kit seam.");
                contrast=Mathf.Max(contrast,darkening);
            }
            if(contrast<20)throw new InvalidOperationException("Broken or faint flush kit seam at row "+y);
        }
        Report.AppendLine("Flush body/kit joint: 120 continuous rows of contrast, clean adjacent paint.");
        Object.DestroyImmediate(panel);
        cube.transform.position=Vector3.zero;
        camera.transform.position=new Vector3(2,1.4f,-4);camera.transform.LookAt(Vector3.zero);
        before=WithoutDetails(camera,renderer);
        after=Frame(camera);
        Require(Difference(before,after)>100,"A real body fold receives an interior contour.");
        paint.SetFloat("_CarToon",0);
        paint.SetFloat("_CarSilhouetteMask",1);
        Require(Difference(WithoutDetails(camera,renderer),Frame(camera))==0,"Silhouette-only trim gets no fine interior ink.");
        paint.SetFloat("_CarSilhouetteMask",0);
        paint.SetFloat("_CarToon",1);
        paint.SetFloat("_BodyDetailMask",0);
        Require(Difference(WithoutDetails(camera,renderer),Frame(camera))==0,"Opted-out hardware receives no contour.");
        paint.SetFloat("_BodyDetailMask",1);
        var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.position=new Vector3(.6f,.2f,-1);
        wall.transform.localScale=new Vector3(.4f,2,.3f);
        var wallMaterial=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        wallMaterial.SetColor("_BaseColor",new Color(.05f,.8f,.8f));wall.GetComponent<Renderer>().sharedMaterial=wallMaterial;
        before=WithoutDetails(camera,renderer);
        after=Frame(camera);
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

    // Track markings are drawn after the car. A background marking must
    // not erase its exterior ink, and a foreground object must still hide it.
    private static void ValidateInkDepth(Camera camera,UniversalRendererData renderer)
    {
        var feature=renderer.rendererFeatures.OfType<CarOuterOutlineFeature>().Single();
        var slab=GameObject.CreatePrimitive(PrimitiveType.Cube);
        var material=new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        material.SetColor("_BaseColor",Color.white);
        material.renderQueue=(int)RenderQueue.Transparent-50;
        material.SetFloat("_ZWrite",0);
        slab.GetComponent<Renderer>().sharedMaterial=material;
        slab.transform.localScale=new Vector3(6,4,.05f);
        try
        {
            int InkAt(float z)
            {
                slab.transform.position=new Vector3(0,0,z);
                feature.SetActive(false);
                var plain=Frame(camera);
                feature.SetActive(true);
                return Difference(plain,Frame(camera));
            }
            Require(InkAt(1)>800,"Exterior ink survives late road paint behind the car.");
            Require(InkAt(-1)==0,"Late foreground still covers exterior ink.");
            material.renderQueue=(int)RenderQueue.Geometry;
            material.SetFloat("_ZWrite",1);
            Require(InkAt(-1)==0,"Opaque foreground blocks exterior ink.");
        }
        finally
        {
            feature.SetActive(true);
            Object.DestroyImmediate(slab);
            Object.DestroyImmediate(material);
        }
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
