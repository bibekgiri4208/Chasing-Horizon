using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Reuse the authored menu palette and silhouettes, laid out for a 190 m
// driving course rather than a single camera angle. All generation is offline.
public static class TrackOrchardStyle
{
    const string Track = "Assets/Scenes/Track.unity";
    const string Menu = "Assets/Scenes/Main menu.unity";
    const string Dir = "Assets/Track Test Area/Orchard";
    const string Art = "Assets/UI/MainMenu/Countryside/";
    const string RootName = "Orchard proving ground";
    static Transform root;
    static Terrain terrain;
    static System.Random random;
    static float R(float low,float high) => Mathf.Lerp(low,high,(float)random.NextDouble());
    static Color C(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);

    [MenuItem("Tools/Chasing Horizon/Apply Orchard Style to Track")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene=EditorSceneManager.OpenScene(Track);
        var course=GameObject.Find("Track Test Area").transform;
        var car=GameObject.Find("Drift car red").transform;
        terrain=Terrain.activeTerrain;
        var previous=GameObject.Find(RootName);
        if(previous)Object.DestroyImmediate(previous);
        root=new GameObject(RootName).transform;
        root.SetPositionAndRotation(course.position,course.rotation);
        if(!AssetDatabase.IsValidFolder(Dir))AssetDatabase.CreateFolder("Assets/Track Test Area","Orchard");
        random=new System.Random(35294);
        var cam=Camera.main;
        var volume=GameObject.Find("Global Volume").GetComponent<Volume>();
        var probe=GameObject.Find("Track Environment Reflection")?.GetComponent<ReflectionProbe>();
        if(probe)probe.enabled=false;
        var sun=RenderSettings.sun;
        // Read the same prefab-instance overrides as the menu, including future
        // palette changes. Keep scene references local; only assets are shared.
        var menu=EditorSceneManager.OpenScene(Menu,OpenSceneMode.Additive);
        try {
            SceneManager.SetActiveScene(scene);
            var showcase=menu.GetRootGameObjects().Select(g=>g.GetComponent<MainMenuController>()).First(c=>c);
            var country=menu.GetRootGameObjects().First(g=>g.name=="Countryside - Blossom Bend").transform;
            volume.sharedProfile=country.GetComponentInChildren<Volume>().sharedProfile;
            StyleCar(showcase.displayCar,car);
            var paving=course.Find("Proving Ground - Generated/Paved Surfaces/Paved Test Ground").GetComponent<MeshRenderer>();
            paving.sharedMaterial=A<Material>(Art+"Sun-worn asphalt.mat");
            PrefabUtility.RecordPrefabInstancePropertyModifications(paving);
            Landscape(country);
        }
        finally {EditorSceneManager.CloseScene(menu,true);}
        RenderSettings.skybox=A<Material>(Art+"Orchard sky.mat");
        RenderSettings.ambientMode=AmbientMode.Trilight;
        RenderSettings.ambientSkyColor=C(0x96b8e2);RenderSettings.ambientEquatorColor=C(0x808a9d);RenderSettings.ambientGroundColor=C(0x625255);
        RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;
        RenderSettings.fogColor=C(0xa9c5c9);RenderSettings.fogDensity=.0042f;
        sun.transform.rotation=Quaternion.LookRotation(new Vector3(.64f,-.81f,.86f));sun.color=C(0xffecd1);
        sun.intensity=1.78f;sun.shadows=LightShadows.Soft;sun.shadowStrength=.79f;
        sun.GetUniversalAdditionalLightData().softShadowQuality=SoftShadowQuality.High;
        cam.allowHDR=true;var data=cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing=true;data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        data.antialiasingQuality=AntialiasingQuality.High;data.dithering=true;data.requiresDepthTexture=true;
        AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);
        if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Failed to save Track.");
    }

    static T A<T>(string path) where T:Object
    {
        var result=AssetDatabase.LoadAssetAtPath<T>(path);
        return result?result:throw new InvalidOperationException("Missing scenery asset: "+path);
    }
    static void StyleCar(Transform display,Transform player)
    {
        foreach(var m in display.GetComponentsInChildren<MeshRenderer>()){
            // Brake lights use controller-owned material property blocks.
            if(m.name!="Car body" && m.name!="RR" && m.name!="RL" && m.name!="FR" && m.name!="FL" && !m.name.StartsWith("RIM_"))continue;
            var dst=player.Find(AnimationUtility.CalculateTransformPath(m.transform,display)).GetComponent<MeshRenderer>();
            dst.sharedMaterials=m.sharedMaterials;PrefabUtility.RecordPrefabInstancePropertyModifications(dst);
        }
        var source=display.Find("Inset rally lenses");
        if(source){
            var body=player.Find("Car body");var old=body.Find(source.name);
            if(old)Object.DestroyImmediate(old.gameObject);
            var lenses=new GameObject(source.name,typeof(MeshFilter),typeof(MeshRenderer));
            // Attach to the sprung body, using the original car-space placement.
            lenses.transform.SetPositionAndRotation(player.TransformPoint(source.localPosition),player.rotation*source.localRotation);
            lenses.transform.localScale=Vector3.Scale(player.lossyScale,source.localScale);
            lenses.transform.SetParent(body,true);
            lenses.GetComponent<MeshFilter>().sharedMesh=source.GetComponent<MeshFilter>().sharedMesh;
            var mr=lenses.GetComponent<MeshRenderer>();mr.sharedMaterial=source.GetComponent<MeshRenderer>().sharedMaterial;
            mr.shadowCastingMode=ShadowCastingMode.Off;
        }
    }

    // Layout matches the paving rectangles in TrackTestAreaBuilder, including
    // both crossings. The end of the straight has a wider clear runoff corridor.
    static readonly Rect[] paving={
        Rect.MinMaxRect(-27,-5,94,145),Rect.MinMaxRect(106,-5,124,190),
        Rect.MinMaxRect(94,-5,106,12),Rect.MinMaxRect(94,127,106,145)
    };
    static float Distance(float x,float z){
        float near=float.MaxValue;
        foreach(var a in paving){
            float dx=Mathf.Max(Mathf.Max(a.xMin-x,0),x-a.xMax);
            float dz=Mathf.Max(Mathf.Max(a.yMin-z,0),z-a.yMax);
            near=Mathf.Min(near,dx*dx+dz*dz);
        }
        return Mathf.Sqrt(near);
    }
    static bool Runoff(float x,float z)=>x>102 && x<129 && z>184 && z<219;
    static float Ground(float x,float z){
        var wp=root.TransformPoint(new Vector3(x,0,z));
        return terrain.SampleHeight(wp)+terrain.transform.position.y-root.position.y;
    }
    static Transform Group(string name,Transform parent){
        var t=new GameObject(name).transform;t.SetParent(parent,false);return t;
    }
    struct Species {
        public Mesh mesh;
        public Material[] materials;
    }
    static void Landscape(Transform menu){
        var species=new Dictionary<string,Species>();
        foreach(Transform tree in menu.Find("Orchard and distant groves")){
            string key=tree.name;
            if(species.ContainsKey(key))continue;
            var mr=tree.GetComponentInChildren<MeshRenderer>();
            species[key]=new Species{mesh=mr.GetComponent<MeshFilter>().sharedMesh,materials=mr.sharedMaterials};
        }
        GroundAndRidges();
        var orchard=Group("Shelter belts",root);var shrubs=Group("Hedgerows",root);
        // Bounds are in the original mesh frame. The Nature Pack's tree
        // renderers are upright children; using its meshes omits helper colliders.
        void Plant(string type,float x,float z,float h){
            var s=species[type];var b=s.mesh.bounds;
            var parent=type.StartsWith("Shrubs")?shrubs:orchard;
            var t=Group(type,parent);
            t.localScale=Vector3.one*(h/Mathf.Max(.01f,b.size.y));
            t.localRotation=Quaternion.Euler(0,R(0,360),0);
            t.localPosition=new Vector3(x,Ground(x,z)-b.min.y*t.localScale.y,z);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=s.mesh;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterials=s.materials;
        }
        // Mounded stands with deliberate breaks and isolated blossom landmarks.
        for(int i=0;i<630;i++){
            float x=R(-100,195),z=R(-76,248),dist=Distance(x,z);
            if(dist<6 || dist>79 || Runoff(x,z))continue;
            if(Mathf.PerlinNoise(x*.036f+45,z*.037f+83)<.43f)continue;
            Plant("Tree_0"+random.Next(1,6),x,z,R(4.2f,9.3f));
            if(i%2==0)Plant("Shrubs_0"+random.Next(1,4),x+R(-2,2),z+R(-2,2),R(.6f,1.4f));
        }
        foreach(var p in new[]{new Vector2(-32,15),new Vector2(-36,79),new Vector2(34,155),new Vector2(131,102),new Vector2(147,182),new Vector2(66,-17)})
            Plant("Big Tree",p.x,p.y,R(8,12));
        // A low hedge in the narrow strip separates the skidpad from the braking lane.
        for(float z=20;z<119;z+=R(1.4f,3.3f))Plant("Shrubs_0"+random.Next(1,4),R(98.7f,101.4f),z,R(.65f,1.1f));
        Grass();
    }
    class Geometry {
        public readonly List<Vector3> p=new();public readonly List<int> ix=new();
        public readonly List<Color32> colors=new();public readonly List<Vector2> uv=new();
        public void Tri(Vector3 a,Vector3 b,Vector3 c,Color color){
            int k=p.Count;foreach(var v in new[]{a,b,c}){p.Add(v);uv.Add(new Vector2(v.x,v.z)*.23f);colors.Add(color.linear);}
            ix.Add(k);ix.Add(k+1);ix.Add(k+2);
        }
        public Mesh Mesh(string name){
            var m=new Mesh{name=name,indexFormat=p.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            m.SetVertices(p);m.SetColors(colors);if(uv.Count>0)m.SetUVs(0,uv);m.SetTriangles(ix,0);m.RecalculateNormals();
            MeshUtility.SetMeshCompression(m,ModelImporterMeshCompression.Medium);return m;
        }
    }
    static void Save(Transform parent,string name,Geometry geo,Material mat,bool shadow=false){
        if(geo.p.Count==0)return;
        var m=geo.Mesh(name);string path=Dir+"/"+name+".asset";
        var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(saved){EditorUtility.CopySerialized(m,saved);Object.DestroyImmediate(m);EditorUtility.SetDirty(saved);}
        else{saved=m;AssetDatabase.CreateAsset(m,path);}
        var go=Group(name,parent).gameObject;go.AddComponent<MeshFilter>().sharedMesh=saved;
        var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=mat;r.shadowCastingMode=shadow?ShadowCastingMode.On:ShadowCastingMode.Off;
    }
    static void GroundAndRidges(){
        // Overlay only the lawn outside the test surfaces. Split at every road
        // edge so the original asphalt and painted guides never fight the turf.
        var g=new Geometry();
        float[] xx={-430,-27,94,106,124,510},zz={-400,-5,12,127,145,190,560};
        for(int a=0;a<xx.Length-1;a++)for(int b=0;b<zz.Length-1;b++){
            if(Distance((xx[a]+xx[a+1])*.5f,(zz[b]+zz[b+1])*.5f)==0)continue;
            int nx=Mathf.CeilToInt((xx[a+1]-xx[a])/9),nz=Mathf.CeilToInt((zz[b+1]-zz[b])/9);
            Vector3 Pt(int i,int j){float x=Mathf.Lerp(xx[a],xx[a+1],(float)i/nx),z=Mathf.Lerp(zz[b],zz[b+1],(float)j/nz);
                return new Vector3(x,Ground(x,z)+.022f,z);}
            for(int i=0;i<nx;i++)for(int j=0;j<nz;j++){
                var v=Pt(i,j);var w=Pt(i+1,j+1);
                g.Tri(v,Pt(i,j+1),w,Color.white);g.Tri(v,w,Pt(i+1,j),Color.white);
            }
        }
        Save(root,"Meadow floor",g,A<Material>(Art+"Spring meadow.mat"));
        var ridge=new Geometry();
        for(int row=0;row<2;row++){
            const int steps=89;var ring=new Vector3[steps,4];
            for(int i=0;i<steps;i++){
                float a=2*Mathf.PI*i/steps;float rad=(row==0?168:221)+R(-6,6);
                float peak=(row==0?21:38)+R(-4,4)+Mathf.Sin(a*5+row)*12+Mathf.Cos(a*9)*6;
                for(int j=0;j<4;j++){
                    float r=rad+j*(row==0?14:18);float ang=a+R(-.014f,.014f);
                    ring[i,j]=new Vector3(48+Mathf.Sin(ang)*r,j==0?-2:peak*(j/3f)+R(-3,3),87+Mathf.Cos(ang)*r*1.2f);
                }
            }
            for(int i=0;i<steps;i++)for(int j=0;j<3;j++){
                int k=(i+1)%steps;Color col=Color.Lerp(C(row==0?0x719476:0x7997a8),C(row==0?0x719c97:0x829db4),j/2f);
                ridge.Tri(ring[i,j],ring[i,j+1],ring[k,j+1],col*R(.91f,1.09f));
                ridge.Tri(ring[i,j],ring[k,j+1],ring[k,j],col*R(.91f,1.09f));
            }
        }
        Save(root,"Folded foothills",ridge,A<Material>(Art+"Landscape brushwork.mat"));
    }
    static void Grass(){
        var material=A<Material>(Art+"Faceted/Tussock breeze.mat");var grp=Group("Wind along the verges",root);
        // Spatial batches for frustum culling. Vertices share course-local coordinates
        // across batches so a gust crosses the seams at driving speed.
        for(int bx=-2;bx<5;bx++)for(int bz=-1;bz<7;bz++){
            var g=new Geometry();
            for(int i=0;i<3300;i++){
                float x=bx*32+R(0,32),z=bz*32+R(0,32),d=Distance(x,z);
                if(d<.35f||d>14||R(0,1)>Mathf.Lerp(1,.16f,d/14f))continue;
                float y=Ground(x,z)+.019f;
                for(int j=0;j<6;j++){
                    float h=R(.11f,.32f),a=R(0,Mathf.PI*2);
                    var dir=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));var side=new Vector3(dir.z,0,-dir.x)*R(.014f,.035f);
                    var o=new Vector3(x,y,z)+dir*R(.01f,.10f);
                    var tip=o+Vector3.up*h+dir*h*.46f+Vector3.right*h*.12f;
                    var mid=Vector3.Lerp(o,tip,.52f)-dir*h*.04f;int k=g.p.Count;
                    Color32 low=C(0x678145).linear,high=Color.Lerp(C(0x96ac60),C(0xc2ba68),R(0,1)).linear;
                    Color32 half=Color.Lerp(low,high,.52f);low.a=0;half.a=(byte)(h/.32f*.27f*255);high.a=(byte)(h/.32f*255);
                    g.p.Add(o-side);g.p.Add(mid-side*.60f);g.p.Add(o+side);g.p.Add(mid+side*.60f);g.p.Add(tip);
                    g.colors.Add(low);g.colors.Add(half);g.colors.Add(low);g.colors.Add(half);g.colors.Add(high);
                    foreach(int t in new[]{0,1,2,2,1,3,1,4,3})g.ix.Add(k+t);
                }
            }
            Save(grp,"Verge "+bx+" "+bz,g,material);
        }
    }
}
