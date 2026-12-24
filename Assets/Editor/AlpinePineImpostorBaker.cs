using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Capture each course's actual trees under its authored sun, without
// baking distance haze into the atlas. Both use the forest shader's 8x4 layout.
public static class AlpinePineImpostorBaker
{
    public const string AtlasPath="Assets/Alpine/Alpine Pine Impostors.png";
    private const string MapleAtlasPath="Assets/Touge/Maple Views.png";
    [MenuItem("Tools/Chasing Horizon/Bake Alpine Pine Impostors")]
    public static void Bake() => BakeViews(AlpineEndlessBuilder.ScenePath);

    internal static void BakeViews(string scenePath, Mesh[] mapleMeshes = null)
    {
        bool maples=mapleMeshes!=null;
        string atlasPath=maples?MapleAtlasPath:AtlasPath;
        var previous=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var scene=UnityEngine.SceneManagement.SceneManager.GetSceneByPath(scenePath);
        bool opened=!scene.IsValid()||!scene.isLoaded;
        if(opened)scene=EditorSceneManager.OpenScene(scenePath,OpenSceneMode.Additive);
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
        GameObject cameraObject=null,body=null;
        Material farFoliage=null;
        RenderTexture target=null;
        Texture2D atlas=null,frame=null;
        var active=RenderTexture.active;
        try
        {
            var course=Object.FindAnyObjectByType<AlpineEndlessRoad>();
            foreach(var root in scene.GetRootGameObjects())
                if(root.TryGetComponent<AlpineEndlessRoad>(out var value)){course=value;break;}
            farFoliage=new Material(maples?course.tougeMapleMaterial:course.foliageMaterial) {
                name="Distant tree bake",hideFlags=HideFlags.HideAndDontSave
            };
            if(!maples)farFoliage.SetFloat("_OutlinePixels",0);
            int width=maples?240:160,height=maples?192:256;
            const int views=8,variants=4,layer=31;
            atlas=new Texture2D(width*views,height*variants,TextureFormat.RGBA32,false);
            frame=new Texture2D(width,height,TextureFormat.RGBA32,false);
            target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            target.antiAliasing=4;
            cameraObject=new GameObject("Tree impostor capture");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraObject,scene);
            var camera=cameraObject.AddComponent<Camera>();
            camera.enabled=false;camera.orthographic=true;camera.orthographicSize=5;
            camera.nearClipPlane=.1f;camera.farClipPlane=60;
            camera.cullingMask=1<<layer;camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=Color.clear;camera.targetTexture=target;
            var cameraData=camera.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing=false;cameraData.antialiasing=AntialiasingMode.None;
            for(int variant=0;variant<variants;variant++)
            {
                if(maples)
                {
                    Mesh maple=mapleMeshes[variant%2];
                    body=new GameObject("Maple view",typeof(MeshFilter),typeof(MeshRenderer));
                    body.GetComponent<MeshFilter>().sharedMesh=maple;
                    var canopy=body.GetComponent<MeshRenderer>();
                    canopy.sharedMaterial=farFoliage;
                    course.ApplyTougeMapleShading(canopy);
                    float widthScale=variant<2?.76f:.87f;
                    body.transform.localScale=new Vector3(widthScale,1,widthScale)*(8/maple.bounds.max.y);
                    body.transform.rotation=Quaternion.Euler(0,variant*137.5f,0);
                    var ink=new GameObject("Maple ink",typeof(MeshFilter),typeof(MeshRenderer));
                    ink.layer=layer;
                    ink.transform.SetParent(body.transform,false);
                    ink.GetComponent<MeshFilter>().sharedMesh=maple;
                    var renderer=ink.GetComponent<MeshRenderer>();
                    renderer.sharedMaterial=course.tougeMapleInk;
                    renderer.shadowCastingMode=ShadowCastingMode.Off;
                    var style=new MaterialPropertyBlock();
                    style.SetFloat("_PropPixels",1);
                    style.SetFloat("_TreeInkReach",150);
                    renderer.SetPropertyBlock(style);
                }
                else
                {
                    var tree=new AlpineMesh();
                    float[] widths={1.55f,1.8f,2.0f,1.7f};
                    tree.Pine(Vector3.zero,8,widths[variant],variant*.19f,new Color(.48f,.55f,.30f));
                    body=tree.Bake("Original pine variant without distant ink",null,farFoliage,false,true);
                    // Change crown fullness/lean gently without changing the
                    // original branch design, materials or roadside assets.
                    var mesh=body.GetComponent<MeshFilter>().sharedMesh;
                    var vertices=mesh.vertices;
                    for(int i=0;i<vertices.Length;i++)
                    {
                        float t=vertices[i].y/8;
                        float fullness=1+.09f*Mathf.Sin(t*8+variant*1.7f);
                        vertices[i].x*=fullness;vertices[i].z*=fullness;
                        vertices[i].x+=Mathf.Sin(t*4+variant)*.14f*t*t;
                    }
                    mesh.vertices=vertices;mesh.RecalculateBounds();
                }
                body.layer=layer;
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(body,scene);
                for(int view=0;view<views;view++)
                {
                    float angle=view*Mathf.PI*2/views;
                    Vector3 center=Vector3.up*4.16f;
                    camera.transform.SetPositionAndRotation(center+new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*20,
                        Quaternion.LookRotation(-new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))));
                    camera.backgroundColor=Color.black;camera.Render();
                    RenderTexture.active=target;
                    frame.ReadPixels(new Rect(0,0,width,height),0,0);frame.Apply();
                    var black=frame.GetPixels();
                    camera.backgroundColor=Color.white;camera.Render();
                    RenderTexture.active=target;
                    frame.ReadPixels(new Rect(0,0,width,height),0,0);frame.Apply();
                    var white=frame.GetPixels();
                    for(int i=0;i<black.Length;i++)
                    {
                        Color dark=black[i].linear,light=white[i].linear;
                        float alpha=Mathf.Clamp01(1-Mathf.Max(light.r-dark.r,Mathf.Max(light.g-dark.g,light.b-dark.b)));
                        Color pigment=alpha>.001f?(dark/alpha).gamma:Color.clear;
                        pigment.a=alpha;black[i]=pigment;
                    }
                    frame.SetPixels(black);frame.Apply();
                    int transparent=0,opaque=0;
                    foreach(var pixel in frame.GetPixels32()){if(pixel.a<10)transparent++;if(pixel.a>240)opaque++;}
                    if(transparent<width*height/4||opaque<width*height/30)
                        throw new System.Exception("Tree capture lost transparency or contains no tree.");
                    atlas.SetPixels(view*width,variant*height,width,height,frame.GetPixels());
                }
                ReleaseTree();body=null;
            }
            atlas.Apply();
            File.WriteAllBytes(atlasPath,atlas.EncodeToPNG());AssetDatabase.ImportAsset(atlasPath);
            var importer=(TextureImporter)AssetImporter.GetAtPath(atlasPath);
            importer.alphaSource=TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency=true;importer.mipmapEnabled=true;
            importer.mipMapsPreserveCoverage=true;importer.alphaTestReferenceValue=.5f;
            importer.npotScale=TextureImporterNPOTScale.None;importer.wrapMode=TextureWrapMode.Clamp;
            importer.filterMode=FilterMode.Trilinear;importer.anisoLevel=2;
            importer.userData=maples?"TougeMaples:v2":"AlpineFarPines:NoInkNoOutline:v1";
            importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
            if(maples)
            {
                var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/Touge/Maple Forest.mat");
                material.SetTexture("_TreeAtlas",AssetDatabase.LoadAssetAtPath<Texture2D>(atlasPath));
                EditorUtility.SetDirty(material);
                AssetDatabase.SaveAssetIfDirty(material);
            }
            else Bind();
        }
        finally
        {
            RenderTexture.active=active;
            if(body)ReleaseTree();
            if(farFoliage)Object.DestroyImmediate(farFoliage);
            if(cameraObject)Object.DestroyImmediate(cameraObject);
            if(target){target.Release();Object.DestroyImmediate(target);}
            if(atlas)Object.DestroyImmediate(atlas);
            if(frame)Object.DestroyImmediate(frame);
            if(opened)EditorSceneManager.CloseScene(scene,true);
            if(previous.IsValid())UnityEngine.SceneManagement.SceneManager.SetActiveScene(previous);
        }
        void ReleaseTree()
        {
            if(maples)Object.DestroyImmediate(body);
            else AlpineMesh.Release(body);
        }
    }

    public static void Bind()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        AssetDatabase.ImportAsset(AtlasPath,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
        var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath);
        var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/Alpine/Alpine Forest.mat");
        if(!texture||!material)throw new System.Exception("Imported pine atlas/material could not be loaded.");
        material.SetTexture("_TreeAtlas",texture);EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssetIfDirty(material);
        Debug.Log("Bound original pine impostors: "+AssetDatabase.GetAssetPath(texture));
    }
}
