using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// All scenery is authored once in the editor. Coordinates are in the camera's
// horizontal frame (x = screen right, z = distance along the road vista).
public static class CountrysideMenuBuilder
{
    const string ScenePath = "Assets/Scenes/Main menu.unity";
    const string Dir = "Assets/UI/MainMenu/Countryside";
    const string Pack = "Assets/Nature Pack/Art/";
    const string RootName = "Countryside - Blossom Bend";
    static Transform root;
    static System.Random rng;
    static float R(float a, float b) => Mathf.Lerp(a,b,(float)rng.NextDouble());
    static Color RGB(int hex) => new Color32((byte)(hex>>16),(byte)(hex>>8),(byte)hex,255);
    internal static float Far(float x) => 7.8f + 1.45f*Mathf.Sin(x*.20f);
    internal static float Near(float x) => 1.12f - .38f*x + .055f*Mathf.Sin(x*.7f);
    internal static float Meadow(float x,float z) {
        float d=Mathf.Max(0,z-Far(x));
        return .025f + Mathf.Min(d,26f)*.056f +
            Mathf.Min(d*.11f,1f)*(.19f*Mathf.Sin(x*.54f+z*.28f)+.14f*Mathf.Cos(z*.56f));
    }

    [MenuItem("Tools/Chasing Horizon/Build Countryside Menu Scenery")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene=SceneManager.GetActiveScene();
        if(scene.path!=ScenePath) scene=EditorSceneManager.OpenScene(ScenePath);
        var menu=Object.FindAnyObjectByType<MainMenuController>();
        if(!menu) throw new InvalidOperationException("Build the main menu first.");
        if(!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/UI/MainMenu","Countryside");
        var old=GameObject.Find(RootName);
        if(old) Object.DestroyImmediate(old);
        root=new GameObject(RootName).transform;
        rng=new System.Random(87215);
        var cam=menu.menuCamera;
        // Anchor to the reference framing rather than the editor Game-view size.
        float angle=menu.showcaseYaw*Mathf.Deg2Rad;
        var outward=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));
        root.rotation=Quaternion.LookRotation(-outward);
        float width=2*menu.showcaseDistance*Mathf.Tan(cam.fieldOfView*.5f*Mathf.Deg2Rad)*(1672f/941);
        root.position=menu.showcaseCenter+outward*menu.showcaseDistance-root.right*width*menu.showcaseHorizontalOffset;
        var ground=GameObject.Find("Ground");
        if(ground) ground.GetComponent<MeshRenderer>().enabled=false;
        var sky=AssetDatabase.LoadAssetAtPath<Material>("Assets/Sky/Track Sunny Sky.mat");
        var menuSky=Mat("Orchard sky",sky.shader.name);
        menuSky.CopyPropertiesFromMaterial(sky); menuSky.SetFloat("_Rotation",76);
        RenderSettings.skybox=menuSky;
        RenderSettings.fog=true;
        RenderSettings.fogMode=FogMode.ExponentialSquared;
        RenderSettings.fogDensity=.021f;
        RenderSettings.fogColor=RGB(0x99c8e4);
        var sun=RenderSettings.sun;
        sun.transform.rotation=Quaternion.LookRotation(root.TransformDirection(new Vector3(.50f,-.86f,.32f)));
        sun.color=RGB(0xfff0d9); sun.intensity=1.42f;
        sun.shadowStrength=.73f;
        RenderSettings.ambientSkyColor=RGB(0xafcbea);
        RenderSettings.ambientEquatorColor=RGB(0x9ea7ba);
        RenderSettings.ambientGroundColor=RGB(0x756d80);
        BuildRoad(); BuildMeadows(); BuildHills(); BuildTrees(); BuildFlora();
        BlossomBendLighting.Apply(root,menu);
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        if(!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save countryside menu.");
        Debug.Log("Blossom Bend scenery saved.");
    }

    static Material Mat(string name,string shader="Universal Render Pipeline/Lit")
    {
        var path=Dir+"/"+name+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Shader.Find(shader));AssetDatabase.CreateAsset(m,path);}
        EditorUtility.SetDirty(m); return m;
    }

    class Surface
    {
        public readonly List<Vector3> p=new(); public readonly List<int> idx=new();
        readonly List<Vector2> uv=new(); readonly List<Color> col=new();
        public void Tri(Vector3 a,Vector3 b,Vector3 c,Color tint,float repeat=1)
        {
            int k=p.Count;
            foreach(var v in new[]{a,b,c}){p.Add(v);uv.Add(new Vector2(v.x,v.z)*repeat);col.Add(tint.linear);}
            idx.Add(k);idx.Add(k+1);idx.Add(k+2);
        }
        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color tint,float repeat=1)
        { Tri(a,b,c,tint,repeat);Tri(a,c,d,tint,repeat); }
        public void Save(string name,Material mat)
        {
            var m=new Mesh{name=name,indexFormat=p.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
            m.SetVertices(p);m.SetTriangles(idx,0);m.SetUVs(0,uv);m.SetColors(col);
            m.RecalculateNormals();m.RecalculateTangents();SaveMesh(name,m,mat);
        }
    }
    static void SaveMesh(string name,Mesh mesh,Material mat)
    {
        MeshUtility.SetMeshCompression(mesh,ModelImporterMeshCompression.Medium);
        var path=Dir+"/"+name+".asset"; var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(existing){EditorUtility.CopySerialized(mesh,existing); Object.DestroyImmediate(mesh);mesh=existing;}
        else AssetDatabase.CreateAsset(mesh,path);
        var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
        go.transform.SetParent(root,false);go.GetComponent<MeshFilter>().sharedMesh=mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial=mat;
    }
    static uint Hash(int x,int y,int seed)
    {
        unchecked{uint h=(uint)(x*374761393+y*668265263+seed*1274126177);
            h=(h^(h>>13))*1274126177u;return h^(h>>16);}
    }
    static float TileNoise(float u,float v,int cells,int seed)
    {
        int x=(int)(u*cells),y=(int)(v*cells);
        float a=u*cells-x,b=v*cells-y;a=a*a*(3-2*a);b=b*b*(3-2*b);
        float H(int i,int j)=>(Hash(i%cells,j%cells,seed)&65535)/65535f;
        return Mathf.Lerp(Mathf.Lerp(H(x,y),H(x+1,y),a),Mathf.Lerp(H(x,y+1),H(x+1,y+1),a),b);
    }
    static Texture2D Map(string name,Color32[] pixels,int size,bool normal=false)
    {
        var t=new Texture2D(size,size,TextureFormat.RGBA32,false);
        t.SetPixels32(pixels);t.Apply();
        string path=Dir+"/"+name+".png";File.WriteAllBytes(path,t.EncodeToPNG());Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        var im=(TextureImporter)AssetImporter.GetAtPath(path);
        im.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
        im.wrapMode=TextureWrapMode.Repeat;im.filterMode=FilterMode.Trilinear;im.anisoLevel=8;
        im.textureCompression=TextureImporterCompression.Uncompressed; im.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
    static void BuildRoad()
    {
        const int n=512;
        var rgb=new Color32[n*n];var normals=new Color32[n*n];var paint=new Color32[n*n];
        var height=new float[n*n];
        for(int y=0;y<n;y++) for(int x=0;x<n;x++){
            float u=(float)x/n,v=(float)y/n;
            float fine=(Hash(x,y,29)&65535)/65535f,chip=TileNoise(u,v,115,5);
            float patch=TileNoise(u,v,5,31)*.65f+TileNoise(u,v,17,11)*.35f;
            float k=patch*.61f+chip*.29f+fine*.1f;
            Color asphalt=Color.Lerp(RGB(0x3e404d),RGB(0x82757b),k)+(fine-.5f)*new Color(.065f,.065f,.07f,0);
            if(chip>.78f && fine>.68f) asphalt+=new Color(.07f,.064f,.062f,0);
            asphalt.a=1;rgb[y*n+x]=asphalt;height[y*n+x]=chip*.75f+fine*.25f;
            Color stripe=Color.Lerp(RGB(0xcfc8c0),RGB(0xf7f1e6),patch);
            stripe.a=(chip>.71f && fine>.62f)||fine>.985f?0:1;paint[y*n+x]=stripe;
        }
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            Vector3 v=new Vector3((height[y*n+(x+n-1)%n]-height[y*n+(x+1)%n])*.45f,
                (height[((y+n-1)%n)*n+x]-height[((y+1)%n)*n+x])*.45f,1).normalized;
            normals[y*n+x]=new Color(v.x*.5f+.5f,v.y*.5f+.5f,v.z*.5f+.5f,1);
        }
        var asphaltMat=Mat("Sun-worn asphalt");asphaltMat.SetTexture("_BaseMap",Map("Asphalt aggregate",rgb,n));
        asphaltMat.SetTexture("_BumpMap",Map("Asphalt relief",normals,n,true));asphaltMat.EnableKeyword("_NORMALMAP");
        asphaltMat.SetFloat("_Smoothness",.16f);
        // A second, much larger UV scale breaks up the aggregate with soft
        // overlapping sun patches. Realtime car/tree shadows still fall on top.
        var dapples=new Color32[n*n];
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            float u=(float)x/n,v=(float)y/n;
            float canopy=TileNoise(u,v,4,193)*.52f+TileNoise(u,v,14,8)*.31f+TileNoise(u,v,41,72)*.17f;
            float light=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.47f,.62f,canopy));
            float q=Mathf.Lerp(.41f,.56f,light);
            dapples[y*n+x]=new Color(q+light*.026f,q,q+(1-light)*.026f);
        }
        var wear=Map("Road canopy dapples",dapples,n);
        var wi=(TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(wear));
        wi.sRGBTexture=false;wi.SaveAndReimport();
        asphaltMat.SetTexture("_DetailAlbedoMap",wear);
        asphaltMat.SetTextureScale("_DetailAlbedoMap",Vector2.one*.095f);
        asphaltMat.SetFloat("_DetailAlbedoMapScale",1f);asphaltMat.EnableKeyword("_DETAIL_MULX2");
        var marking=Mat("Weathered ivory paint");marking.SetTexture("_BaseMap",Map("Flecked road paint",paint,n));
        marking.SetFloat("_AlphaClip",1);marking.EnableKeyword("_ALPHATEST_ON");marking.renderQueue=2450;
        marking.SetFloat("_Smoothness",.12f);
        var road=new Surface();var line=new Surface();var curb=new Surface();
        var rim=Mat("Warm stone edging");rim.SetColor("_BaseColor",RGB(0xa29991));rim.SetFloat("_Smoothness",.08f);
        Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
        for(int i=-72;i<72;i++){
            float x=i*.28f,b=x+.28f;
            // Keep the approach open even far outside the menu camera.
            float lo=Mathf.Min(Near(x),Far(x)-2),hi=Mathf.Min(Near(b),Far(b)-2);
            road.Quad(P(x,0,lo),P(x,0,Far(x)),P(b,0,Far(b)),P(b,0,hi),Color.white,.67f);
            float end=b-.007f;
            curb.Quad(P(x,.012f,Far(x)-.04f),P(x,.031f,Far(x)+.052f),P(end,.031f,Far(end)+.052f),P(end,.012f,Far(end)-.04f),Color.white);
        }
        // An angled edge stripe and staggered starting-grid brackets cross the foreground.
        float Z(float x)=>1.47f+.34f*x;
        for(int i=-12;i<12;i++){
            float x=i*1.65f+.18f,b=x+1.38f;
            if(Z(b)<Near(b)) continue;
            if(Z(x)<Near(x))x=-.44f;
            line.Quad(P(x,.003f,Z(x)),P(x,.003f,Z(x)+.083f),P(b,.003f,Z(b)+.083f),P(b,.003f,Z(b)),Color.white,1.5f);
            line.Quad(P(x,.003f,Z(x)-.37f),P(x,.003f,Z(x)),P(x+.095f,.003f,Z(x+.095f)),P(x+.095f,.003f,Z(x+.095f)-.37f),Color.white,1.5f);
        }
        road.Save("Curved tarmac",asphaltMat);curb.Save("Segmented far kerb",rim);line.Save("Painted grid",marking);
        var debris=new Surface();
        for(int i=0;i<1250;i++){
            float x=R(-9,9),z=R(Mathf.Max(.7f,Near(x)+.03f),Far(x)-.04f);
            if(Mathf.PerlinNoise(x*1.6f+5,z*1.6f)<.54f)continue;
            var o=P(x,.005f,z);float h=R(.009f,.029f),a=R(0,6.28f);
            var along=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*h;var side=new Vector3(-along.z,0,along.x)*.40f;
            Color tint=Color.Lerp(RGB(0xab783d),RGB(0xe9be65),R(0,1));
            if(i%5==0)tint=RGB(0xc88daf);
            debris.Quad(o-along,o+side,o+along,o-side,tint);
        }
        debris.Save("Fallen petals and leaves",Mat("Landscape brushwork","Chasing Horizon/Countryside Paint"));
    }

    static void BuildMeadows()
    {
        var g=new Surface();var mat=Mat("Spring meadow");
        mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Pack+"Textures/Grass_ground_Base_Color.png"));
        mat.SetColor("_BaseColor",RGB(0xdbe697));mat.SetFloat("_Smoothness",.03f);
        for(int i=-55;i<55;i++){
            float a=i*.55f,b=a+.55f;
            for(int j=0;j<38;j++){
                Vector3 V(float x,int k){float z=Far(x)+k*.82f;return new Vector3(x,Meadow(x,z),z);}
                g.Quad(V(a,j),V(a,j+1),V(b,j+1),V(b,j),Color.white,.38f);
            }
            // Overlap the field under the asphalt to close the grazing-angle seam.
            g.Quad(new Vector3(a,-.028f,-5),new Vector3(a,-.015f,Near(a)+.28f),new Vector3(b,-.015f,Near(b)+.28f),new Vector3(b,-.028f,-5),Color.white,.65f);
        }
        g.Save("Rolling flower verges",mat);
    }

    static void BuildHills()
    {
        var hills=new Surface();
        // Several folded slopes with irregular crests, individually brush-coloured facets.
        for(int band=0;band<2;band++){
            var v=new Vector3[77,6];float depth=band==0?44:31;
            for(int i=0;i<77;i++){
                float x=-80+i*2.15f;
                float peak=band==0?5.8f+6.2f*Mathf.Pow(.5f+.5f*Mathf.Cos((x-21)*.15f),2):2.3f+3.6f*Mathf.PerlinNoise(x*.13f+20,5);
                peak+= (band==0?2.8f:1.4f)*Mathf.PerlinNoise(x*.23f+27,12);
                for(int j=0;j<6;j++){
                    float f=j/5f;
                    v[i,j]=new Vector3(x+R(-.58f,.58f),Mathf.Lerp(-.7f,peak,f)+R(-.37f,.37f),depth+f*6+R(-.8f,.8f));
                }
            }
            for(int i=0;i<76;i++)for(int j=0;j<5;j++){
                Color low=RGB(band==0?0x639b9d:0x658b64),high=RGB(band==0?0x638bb3:0x589b89);
                Color c=Color.Lerp(low,high,(j+1)/5f);
                hills.Tri(v[i,j],v[i,j+1],v[i+1,j+1],c*R(.91f,1.08f));
                hills.Tri(v[i,j],v[i+1,j+1],v[i+1,j],c*R(.91f,1.08f));
            }
        }
        hills.Save("Blue foothills",Mat("Landscape brushwork","Chasing Horizon/Countryside Paint"));
    }
    static GameObject Prefab(string name) {
        var p=AssetDatabase.LoadAssetAtPath<GameObject>(Pack+"Prefabs/"+name+".prefab");
        return p?p:throw new InvalidOperationException("Missing Nature Pack prefab: "+name);
    }
    static Bounds BoundsOf(GameObject obj)
    {
        var rs=obj.GetComponentsInChildren<MeshRenderer>();var bounds=rs[0].bounds;
        foreach(var r in rs) bounds.Encapsulate(r.bounds);return bounds;
    }
    static Transform Group(string name){var t=new GameObject(name).transform;t.SetParent(root,false);return t;}
    static GameObject Plant(Transform group,string species,float x,float z,float h,float yaw)
    {
        var o=(GameObject)PrefabUtility.InstantiatePrefab(Prefab(species),group);
        o.transform.localPosition=new Vector3(x,Meadow(x,z),z);
        o.transform.localRotation=Quaternion.Euler(0,yaw,0);
        var b=BoundsOf(o);o.transform.localScale*=h/Mathf.Max(.001f,b.size.y);
        o.transform.position+=Vector3.up*(root.position.y+Meadow(x,z)-BoundsOf(o).min.y);
        foreach(var coll in o.GetComponentsInChildren<Collider>()) coll.enabled=false;
        PrefabUtility.RecordPrefabInstancePropertyModifications(o.transform);
        return o;
    }
    static void BuildTrees()
    {
        var trees=Group("Orchard and distant groves");
        var blossom=Plant(trees,"Big Tree",-2.9f,12.3f,10.3f,83);
        LeafPalette(blossom,"Blossom",0xd78bda,0x905caa);
        LeafPalette(Plant(trees,"Tree_04",-7.8f,7.3f,6.6f,160),"Sunlit lime",0x9fbf4c,0x949756);
        Plant(trees,"Tree_03",9.4f,11.6f,3.65f,102);
        for(int j=0;j<2;j++)
            for(float x=-29;x<30;x+=R(1.5f,3.3f)){
                float z=R(18,21)+j*6;
                var tree=Plant(trees,"Tree_0"+rng.Next(1,6),x,z,R(1.8f,3.4f)+j*.3f,R(0,360));
                if ((int)Mathf.Abs(x)%3!=0)LeafPalette(tree,"Spring gold",0x94b858,0x79974d);
            }
        var fence=Group("Split rail fences");
        Plant(fence,"Sign",-1.55f,11.7f,1.45f,168);
        foreach(float x in new[]{-7.3f,-5.6f,-3.9f,5.3f,7.0f,8.7f}){
            float z=Far(x)+2.45f;
            var o=Plant(fence,"Fence_01",x,z,.48f,0);
            // Align the longest horizontal axis across the view.
            var test=BoundsOf(o);
        if(test.size.z>test.size.x)o.transform.Rotate(0,90,0);
            PrefabUtility.RecordPrefabInstancePropertyModifications(o.transform);
        }
        for(int i=0;i<28;i++){
            float x=R(-17,17),z=R(13,21);
            Plant(trees,"Shrubs_0"+rng.Next(1,4),x,z,R(.25f,.64f),R(0,360));
        }
    }
    static void LeafPalette(GameObject tree,string palette,int tint,int glow)
    {
        foreach(var r in tree.GetComponentsInChildren<MeshRenderer>()){
            var mm=r.sharedMaterials;bool changed=false;
            for(int i=0;i<mm.Length;i++){
                var original=mm[i];
                if(!original || original.name.IndexOf("leaves",StringComparison.OrdinalIgnoreCase)<0)continue;
                var m=Mat(palette+" "+original.name,original.shader.name);
                m.CopyPropertiesFromMaterial(original);m.SetColor("_Color",RGB(tint));m.SetColor("_EmissionColor",RGB(glow));
                mm[i]=m;changed=true;
            }
            if(changed){r.sharedMaterials=mm;PrefabUtility.RecordPrefabInstancePropertyModifications(r);}
        }
    }
    static Material FlowerAtlas()
    {
        // Use the matching colour and silhouette atlases supplied with the pack,
        // on its original flower mesh UVs.
        Texture2D Read(string name){
            var t=new Texture2D(2,2);t.LoadImage(File.ReadAllBytes(Pack+"Textures/"+name+".png"));return t;
        }
        var albedo=Read("Flowers_Maps");var mask=Read("Flowers_Opacity");
        const int n=512;var px=new Color32[n*n];
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            float u=(x+.5f)/n,v=(y+.5f)/n;
            Color c=albedo.GetPixelBilinear(u,v);c.a=mask.GetPixelBilinear(u,v).r;px[y*n+x]=c;
        }
        Object.DestroyImmediate(albedo);Object.DestroyImmediate(mask);
        var m=Mat("Meadow wildflowers");m.SetTexture("_BaseMap",Map("Pack wildflower cutouts",px,n));
        m.SetFloat("_AlphaClip",1);m.SetFloat("_Cutoff",.38f);m.SetFloat("_Cull",0);
        m.EnableKeyword("_ALPHATEST_ON");m.renderQueue=2450;m.SetFloat("_Smoothness",.02f);return m;
    }
    static void BuildFlora()
    {
        string[] flowers={"Flower_01_1","Flower_02_2","Flower_04_1","Flower_05_3","Flower_07_1","Flower_09_2","Flower_12"};
        var parts=new Dictionary<string,List<CombineInstance>>();
        var cache=new Dictionary<string,(Mesh mesh,Material mat)>();
        var atlas=FlowerAtlas();var grassy=Mat("Landscape brushwork","Chasing Horizon/Countryside Paint");
        void Place(string type,float x,float z,float h,bool fore){
            if(!cache.TryGetValue(type,out var src)){
                var p=Prefab(type);var r=p.GetComponentInChildren<MeshRenderer>();
                src=(r.GetComponent<MeshFilter>().sharedMesh,r.sharedMaterial);cache.Add(type,src);
            }
            var b=src.mesh.bounds;float scale=Mathf.Min(h/Mathf.Max(.001f,b.size.y),
                (type.StartsWith("Flower")?h*1.15f:h*2.8f)/Mathf.Max(.001f,Mathf.Max(b.size.x,b.size.z)));
            Vector3 pos=new Vector3(x,(fore?-.018f:Meadow(x,z)) - b.min.y*scale,z);
            string key=(fore?"Front ":"Far ")+src.mat.name;
            if(!parts.TryGetValue(key,out var list))parts[key]=list=new List<CombineInstance>();
            list.Add(new CombineInstance{mesh=src.mesh,transform=Matrix4x4.TRS(pos,Quaternion.Euler(0,R(0,360),0),Vector3.one*scale)});
        }
        for(int i=0;i<2500;i++){
            float x=R(-14,14),z=Far(x)+R(.035f,8);
            if(i%4==0)Place(flowers[rng.Next(flowers.Length)],x,z,R(.09f,.23f),false);
            else Place("Gras_0"+rng.Next(1,4),x,z,R(.07f,.22f),false);
        }
        for(int i=0;i<990;i++){
            float x=R(-3.1f,2),z=Near(x)-R(.005f,.84f);
            if(z<.32f || Mathf.Abs(x)>z*1.13f)continue;
            bool flower=i%5==0;
            Place(flower?flowers[rng.Next(flowers.Length)]:"Gras_0"+rng.Next(1,4),x,z,
                flower?R(.075f,.15f):R(.046f,.112f),true);
        }
        foreach(var kv in parts){
            var mesh=new Mesh{name=kv.Key,indexFormat=IndexFormat.UInt32};mesh.CombineMeshes(kv.Value.ToArray(),true,true);
            string matName=kv.Key.Substring(kv.Key.IndexOf(' ')+1);
            Material mat=atlas;
            if(matName!="Flowers"){
                mat=grassy;
                // Preserve each authored blade cluster's geometry and shade from
                // its own roots to tips, rather than stretching the pack wind
                // deformation over the bounds of the entire merged patch.
                var colors=new Color32[mesh.vertexCount];int k=0;
                foreach(var ci in kv.Value){
                    var vs=ci.mesh.vertices;var bounds=ci.mesh.bounds;
                    Color top=Color.Lerp(RGB(0x99b64b),RGB(0xc7ce58),R(0,1)).linear;
                    Color bot=Color.Lerp(RGB(0x4d742e),RGB(0x718f36),R(0,1)).linear;
                    foreach(var v in vs)colors[k++]=Color.Lerp(bot,top,Mathf.InverseLerp(bounds.min.y,bounds.max.y,v.y));
                }
                mesh.colors32=colors;
                mesh.normals=null;mesh.tangents=null;mesh.uv=null;
            }
            SaveMesh(kv.Key,mesh,mat);
        }
    }
}
