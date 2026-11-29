using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Offline geometry and palette authoring for the menu diorama.
public static class BlossomLowPoly
{
    const string Parent = "Assets/UI/MainMenu/Countryside";
    const string Dir = Parent + "/Faceted";
    static readonly Dictionary<Mesh, Mesh> crowns = new();
    static Color Hex(int n) => new Color32((byte)(n>>16),(byte)(n>>8),(byte)n,255);
    static float Range(System.Random r,float a,float b) => Mathf.Lerp(a,b,(float)r.NextDouble());

    public static void Dress(Transform landscape, MainMenuController menu)
    {
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder(Parent,"Faceted");
        crowns.Clear();
        DressCar(menu);
        var grove=landscape.Find("Orchard and distant groves");
        foreach(var r in grove.GetComponentsInChildren<MeshRenderer>()) DressCrown(r);
        DressUnderstory(landscape);
    }

    [MenuItem("Tools/Chasing Horizon/Refresh Bushes and Meadow Breeze")]
    public static void RefreshUnderstory()
    {
        if(!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if(scene.path!="Assets/Scenes/Main menu.unity")scene=EditorSceneManager.OpenScene("Assets/Scenes/Main menu.unity");
        var landscape=GameObject.Find("Countryside - Blossom Bend");
        if(!landscape)throw new InvalidOperationException("Build the countryside before refreshing its foliage.");
        DressUnderstory(landscape.transform);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static void DressUnderstory(Transform landscape)
    {
        var shapes=new Dictionary<Mesh,Mesh>();
        var sage=Pigment("Hedgerow sage",0x718e67);
        var olive=Pigment("Hedgerow olive",0x8d9d5f);
        foreach(var r in landscape.Find("Orchard and distant groves").GetComponentsInChildren<MeshRenderer>()){
            var source=PrefabUtility.GetCorrespondingObjectFromSource(r);
            if(!source || !source.name.StartsWith("Shrubs_",StringComparison.Ordinal))continue;
            var src=source.GetComponent<MeshFilter>().sharedMesh;
            if(!shapes.TryGetValue(src,out var shape)){
                // The pack shrubs use one leafy submesh. Fewer overlapping lobes
                // than a tree crown retain each small bush's spreading silhouette.
                shape=MakeCrown(src,0,source.name.EndsWith("03")?7:5," - hedgerow");
                shapes.Add(src,shape);
            }
            var filter=r.GetComponent<MeshFilter>();filter.sharedMesh=shape;
            r.sharedMaterial=source.name.EndsWith("02")?olive:sage;
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        }
        var painted=BreezeMaterial("Roadside grass breeze",false);
        foreach(bool fore in new[]{true,false})for(int i=1;i<=3;i++){
            var tf=landscape.Find((fore?"Front ":"Far ")+"Grass_0"+i);
            var mesh=tf.GetComponent<MeshFilter>().sharedMesh;
            WeightBlades(mesh);
            var mr=tf.GetComponent<MeshRenderer>();mr.sharedMaterial=painted;mr.shadowCastingMode=ShadowCastingMode.Off;
        }
        ThickenMeadow(landscape);
    }

    static Material BreezeMaterial(string name,bool faceted)
    {
        var path=Dir+"/"+name+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){
            m=new Material(Shader.Find("Chasing Horizon/Orchard Breeze"));
            m.SetFloat("_FaceLight",faceted?1:0);
            AssetDatabase.CreateAsset(m,path);
        }
        return m;
    }

    // Each connected blade/card in the combined pack meshes has its own base
    // height. Measuring from it works even up the rolling slope. Keep the RGB
    // palette intact; the otherwise unused alpha channel stores flex distance.
    static void WeightBlades(Mesh mesh)
    {
        var p=mesh.vertices;var ix=mesh.triangles;var c=mesh.colors32;var parent=new int[p.Length];
        for(int i=0;i<p.Length;i++)parent[i]=i;
        int Root(int i){while(i!=parent[i]){parent[i]=parent[parent[i]];i=parent[i];}return i;}
        for(int i=0;i<ix.Length;i+=3){
            int root=Root(ix[i]);parent[Root(ix[i+1])]=root;parent[Root(ix[i+2])]=root;
        }
        var min=new float[p.Length];var max=new float[p.Length];
        for(int i=0;i<p.Length;i++){min[i]=float.MaxValue;max[i]=float.MinValue;}
        for(int i=0;i<p.Length;i++){int j=Root(i);min[j]=Mathf.Min(min[j],p[i].y);max[j]=Mathf.Max(max[j],p[i].y);}
        for(int i=0;i<p.Length;i++){int j=parent[i];float h=p[i].y-min[j];
            c[i].a=Flex(h*Mathf.InverseLerp(min[j],max[j],p[i].y));}
        mesh.colors32=c;PadForWind(mesh);EditorUtility.SetDirty(mesh);
    }
    static byte Flex(float metres)=>(byte)Mathf.RoundToInt(255*Mathf.Clamp01(metres/.32f));
    static void PadForWind(Mesh mesh){mesh.RecalculateBounds();var b=mesh.bounds;b.Expand(.75f);mesh.bounds=b;}

    static Material Pigment(string name,int color,bool vertex=false,bool twoSided=false)
    {
        string path=Dir+"/"+name+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Shader.Find("Chasing Horizon/Matte Facets"));AssetDatabase.CreateAsset(m,path);}
        m.SetColor("_BaseColor",Hex(color));m.SetFloat("_VertexTint",vertex?1:0);m.SetFloat("_Cull",twoSided?0:2);
        EditorUtility.SetDirty(m);return m;
    }

    internal static Texture2D WriteCoachworkPalette()
    {
        // The original atlas paints continuous highlights into the pixels. Keep
        // the UV assignments but replace those ramps with restrained pigment.
        var src=new Texture2D(2,2);
        src.LoadImage(File.ReadAllBytes("Assets/3D Models/Cars/Drift car/textures/Car_WineRed.png"));
        var pixels=src.GetPixels32();
        for(int y=0;y<src.height;y++)for(int x=0;x<src.width;x++){
            int k=y*src.width+x;Color32 old=pixels[k];
            if(x<src.width*.75f && y>=src.height*.25f)
                pixels[k]=Color.Lerp(Hex(0x973036),Hex(0xc34238),Mathf.InverseLerp(35,166,old.r));
            // The windows are painted into the bottom-right glass tile of
            // the opaque body mesh. Use the same continuous tint as Tofu86
            // instead of posterizing the source gradient into visible bands.
            else if(x>=src.width*.75f && y<src.height*.25f){
                float l=old.r/255f;
                pixels[k]=Color.Lerp(Hex(0x202b2f),Hex(0x9baaaa),l*l);
            }
            else if(Mathf.Abs(old.r-old.b)<7){
                float l=old.r/255f;
                pixels[k]=l<.13f?Hex(0x20282b):l<.36f?Hex(0x364348):
                    l<.68f?Hex(0x516169):Hex(0x809198);
            }
        }
        src.SetPixels32(pixels);src.Apply();
        string path=Dir+"/Coachwork palette.png";
        File.WriteAllBytes(path,src.EncodeToPNG());Object.DestroyImmediate(src);
        AssetDatabase.ImportAsset(path);var im=(TextureImporter)AssetImporter.GetAtPath(path);
        im.textureCompression=TextureImporterCompression.Uncompressed;im.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void DressCar(MainMenuController menu)
    {
        var body=Pigment("Brick red coachwork",0xffffff);
        body.SetTexture("_BaseMap",WriteCoachworkPalette());
        var glass=Pigment("Smoked blue glass",0x384952);
        var tire=Pigment("Charcoal rubber",0x292e32);var rim=Pigment("Cast alloy",0x9da4a2);
        var alloySource=AssetDatabase.LoadAssetAtPath<Material>("Assets/3D Models/madbul-wheels/Materials/rim_ao.mat");
        rim.SetTexture("_BaseMap",alloySource.GetTexture("_BaseMap"));
        foreach(var r in menu.displayCar.GetComponentsInChildren<MeshRenderer>()){
            var mats=r.sharedMaterials;
            if(r.name=="Car body"){mats[0]=body;if(mats.Length>1)mats[1]=glass;}
            else if(r.name.StartsWith("RIM_",StringComparison.Ordinal))mats[0]=rim;
            else if(r.name=="FL"||r.name=="FR"||r.name=="RL"||r.name=="RR")mats[0]=tire;
            else continue;
            r.sharedMaterials=mats;PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        }
        LampInserts(menu.displayCar);
    }

    static void LampInserts(Transform car)
    {
        // Six inset, unlit-by-default lens faces sized to the existing lamp housings
        // in the display car's local frame. The tint reads at menu scale without bloom.
        var p=new List<Vector3>();var colors=new List<Color32>();var idx=new List<int>();
        foreach(int side in new[]{-1,1})for(int lamp=0;lamp<3;lamp++){
            bool fog=lamp==2;
            var o=new Vector3(side*(lamp==0?.3993f:lamp==1?.2749f:.3349f),fog?-.0558f:.1504f,
                (lamp==0?1.1445f:lamp==1?1.1691f:1.1697f)+.0285f);
            int start=p.Count;p.Add(o+Vector3.forward*.002f);colors.Add((fog?Hex(0xb19162):Hex(0xa7b3ae)).linear);
            for(int j=0;j<12;j++){
                float a=Mathf.PI*j/6;float x=Mathf.Cos(a)*.045f;
                p.Add(o+new Vector3(x,Mathf.Sin(a)*.041f,-side*x*.19f));
                colors.Add((Mathf.Sin(a)>.2f?(fog?Hex(0xc8a76c):Hex(0xc6cec0)):(fog?Hex(0x85704f):Hex(0x72878b))).linear);
                idx.Add(start);idx.Add(start+j+1);idx.Add(start+(j+1)%12+1);
            }
        }
        var m=new Mesh();m.SetVertices(p);m.SetColors(colors);m.SetTriangles(idx,0);m.RecalculateNormals();
        var body=car.Find("Car body");
        var old=body.Find("Inset rally lenses");var go=old?old.gameObject:new GameObject("Inset rally lenses",typeof(MeshFilter),typeof(MeshRenderer));
        if(!old)go.transform.SetParent(body,false);
        go.GetComponent<MeshFilter>().sharedMesh=Store("Faceted lamp inserts",m);
        var mr=go.GetComponent<MeshRenderer>();mr.sharedMaterial=Pigment("Lens enamel",0xffffff,true,true);mr.shadowCastingMode=ShadowCastingMode.Off;
    }

    static Mesh Store(string name,Mesh m)
    {
        m.name=name;MeshUtility.SetMeshCompression(m,ModelImporterMeshCompression.Medium);
        string path=Dir+"/"+name+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(!old){AssetDatabase.CreateAsset(m,path);return m;}
        EditorUtility.CopySerialized(m,old);Object.DestroyImmediate(m);EditorUtility.SetDirty(old);return old;
    }

    static void DressCrown(MeshRenderer r)
    {
        // Always start from the original prefab so rebuilding is idempotent.
        var source=PrefabUtility.GetCorrespondingObjectFromSource(r);
        if(!source)return;
        var sm=source.sharedMaterials;
        int leaf=Array.FindIndex(sm,m=>m && m.name.IndexOf("leaves",StringComparison.OrdinalIgnoreCase)>=0);
        if(leaf<0)return;
        var src=source.GetComponent<MeshFilter>().sharedMesh;
        if(!crowns.TryGetValue(src,out var replacement)){
            replacement=MakeCrown(src,leaf);crowns.Add(src,replacement);
        }
        var mf=r.GetComponent<MeshFilter>();mf.sharedMesh=replacement;
        var mm=r.sharedMaterials;
        bool purple=sm[leaf].name.IndexOf("big",StringComparison.OrdinalIgnoreCase)>=0;
        bool lime=mm[leaf].name.Contains("gold")||mm[leaf].name.Contains("lime")||mm[leaf].name=="Birch leaves";
        mm[leaf]=purple?Pigment("Plum blossom",0xbd87af):lime?Pigment("Birch leaves",0x9caf65):Pigment("Orchard green",0x73a381);
        r.sharedMaterials=mm;
        PrefabUtility.RecordPrefabInstancePropertyModifications(mf);PrefabUtility.RecordPrefabInstancePropertyModifications(r);
    }

    static Mesh MakeCrown(Mesh src,int leaf,int lobes=19,string suffix=" - orchard crown")
    {
        var original=src.vertices;var normals=src.normals;var uv=src.uv;
        var p=new List<Vector3>();var n=new List<Vector3>();var tex=new List<Vector2>();
        var sub=new List<int>[src.subMeshCount];
        var remap=new Dictionary<int,int>();
        for(int i=0;i<sub.Length;i++){
            sub[i]=new List<int>();if(i==leaf)continue;
            foreach(int id in src.GetTriangles(i)){
                if(!remap.TryGetValue(id,out int ix)){ix=p.Count;remap[id]=ix;p.Add(original[id]);n.Add(normals[id]);tex.Add(uv[id]);}
                sub[i].Add(ix);
            }
        }
        // Cluster the actual leaf positions, keeping asymmetric branches and
        // individual species silhouettes instead of putting a sphere on each trunk.
        var points=src.GetTriangles(leaf).Distinct().Select(i=>original[i]).ToArray();
        int count=Mathf.Min(lobes,points.Length);
        var centers=new Vector3[count];centers[0]=points[0];var ids=new int[points.Length];
        for(int j=1;j<count;j++){
            float best=-1;int pick=0;
            for(int i=0;i<points.Length;i++){float d=float.MaxValue;
                for(int t=0;t<j;t++)d=Mathf.Min(d,(points[i]-centers[t]).sqrMagnitude);
                if(d>best){best=d;pick=i;}}
            centers[j]=points[pick];
        }
        for(int pass=0;pass<7;pass++){
            var sums=new Vector3[count];var nums=new int[count];
            for(int i=0;i<points.Length;i++){
                float best=float.MaxValue;int id=0;
                for(int j=0;j<count;j++){float d=(centers[j]-points[i]).sqrMagnitude;if(d<best){best=d;id=j;}}
                ids[i]=id;sums[id]+=points[i];nums[id]++;
            }
            for(int j=0;j<count;j++)if(nums[j]>0)centers[j]=sums[j]/nums[j];
        }
        var rand=new System.Random(437);
        for(int j=0;j<count;j++){
            Bounds b=new Bounds(centers[j],Vector3.zero);for(int i=0;i<points.Length;i++)if(ids[i]==j)b.Encapsulate(points[i]);
            Vector3 ext=b.extents*1.22f,ctr=b.center;
            var rings=new Vector3[3,7];
            for(int k=0;k<3;k++)for(int t=0;t<7;t++){
                float a=(t+k*.48f)*Mathf.PI*2/7;float wid=(k==1?1:.74f)*Range(rand,.9f,1.11f);
                rings[k,t]=ctr+Vector3.Scale(ext,new Vector3(Mathf.Cos(a)*wid,(k-1)*.64f+Range(rand,-.1f,.1f),Mathf.Sin(a)*wid));
            }
            void Face(Vector3 a,Vector3 b1,Vector3 c){
                var normal=Vector3.Cross(b1-a,c-a);
                if(Vector3.Dot(normal,a-ctr)<0){(b1,c)=(c,b1);normal=-normal;}normal.Normalize();
                foreach(var v in new[]{a,b1,c}){sub[leaf].Add(p.Count);p.Add(v);n.Add(normal);tex.Add(Vector2.zero);}
            }
            for(int t=0;t<7;t++){int next=(t+1)%7;
                Face(ctr-Vector3.up*ext.y,rings[0,t],rings[0,next]);
                for(int k=0;k<2;k++){Face(rings[k,t],rings[k+1,t],rings[k,next]);Face(rings[k,next],rings[k+1,t],rings[k+1,next]);}
                Face(ctr+Vector3.up*ext.y,rings[2,next],rings[2,t]);
            }
        }
        var mesh=new Mesh{indexFormat=IndexFormat.UInt32};mesh.SetVertices(p);mesh.SetNormals(n);mesh.SetUVs(0,tex);mesh.subMeshCount=sub.Length;
        for(int i=0;i<sub.Length;i++)mesh.SetTriangles(sub[i],i);
        mesh.RecalculateTangents();
        return Store(src.name+suffix,mesh);
    }

    static void ThickenMeadow(Transform landscape)
    {
        var r=new System.Random(8143);var p=new List<Vector3>();var colors=new List<Color32>();var tris=new List<int>();
        void Tuft(float x,float z,float ground,float h){
            Color baseCol=Color.Lerp(Hex(0x506d40),Hex(0x788c42),Mathf.PerlinNoise(x*1.7f+9,z*1.3f));
            Color tipCol=Color.Lerp(Hex(0x8da85b),Hex(0xc2ba68),Mathf.PerlinNoise(x*.8f+5,z*2));
            int blades=r.Next(6,11);float width=h*Range(r,.13f,.23f);
            for(int i=0;i<blades;i++){
                float a=Range(r,0,Mathf.PI*2);var along=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var side=new Vector3(-along.z,0,along.x)*width;
                Vector3 o=new Vector3(x,ground-.006f,z)+along*h*Range(r,0,.33f);
                var tip=o+Vector3.up*h*Range(r,.6f,1.14f)+along*h*Range(r,.22f,.70f)+Vector3.right*h*.18f;
                float len=tip.y-o.y;
                // A narrow second ring makes the blade bow instead of merely
                // pivoting a rigid triangle. It also leaves the tuft's base full.
                Vector3 mid=Vector3.Lerp(o,tip,.54f)-along*h*.047f;
                Color32 baseColor=baseCol.linear,tipColor=tipCol.linear;
                Color32 midColor=Color.Lerp(baseCol.linear,tipCol.linear,.54f);
                baseColor.a=0;midColor.a=Flex(len*.54f*.54f);tipColor.a=Flex(len);
                int k=p.Count;p.Add(o-side);p.Add(mid-side*.60f);p.Add(o+side);p.Add(mid+side*.60f);p.Add(tip);
                colors.Add(baseColor);colors.Add(midColor);colors.Add(baseColor);colors.Add(midColor);colors.Add(tipColor);
                tris.Add(k);tris.Add(k+1);tris.Add(k+2);
                tris.Add(k+2);tris.Add(k+1);tris.Add(k+3);
                tris.Add(k+1);tris.Add(k+4);tris.Add(k+3);
            }
        }
        for(int i=0;i<1650;i++){
            float x=Range(r,-15,15),depth=Range(r,.1f,7.8f);
            int size=r.Next(2,6);
            for(int j=0;j<size;j++){float px=x+Range(r,-.23f,.23f),d=Mathf.Max(.04f,depth+Range(r,-.18f,.18f));
                float z=CountrysideMenuBuilder.Far(px)+d;
                Tuft(px,z,CountrysideMenuBuilder.Meadow(px,z),Range(r,.085f,.245f));}
        }
        for(int i=0;i<1100;i++){
            float x=Range(r,-2.7f,.9f),z=CountrysideMenuBuilder.Near(x)-Range(r,.025f,.60f);
            if(z>.4f && Mathf.Abs(x)<z*1.12f)Tuft(x,z,-.016f,Range(r,.065f,.145f));
        }
        var mesh=new Mesh{indexFormat=IndexFormat.UInt32};mesh.SetVertices(p);mesh.SetColors(colors);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();
        PadForWind(mesh);
        var tf=landscape.Find("Meadow tussocks");var go=tf?tf.gameObject:new GameObject("Meadow tussocks",typeof(MeshFilter),typeof(MeshRenderer));
        go.transform.SetParent(landscape,false);go.GetComponent<MeshFilter>().sharedMesh=Store("Meadow tussocks",mesh);
        var mr=go.GetComponent<MeshRenderer>();mr.sharedMaterial=BreezeMaterial("Tussock breeze",true);
        mr.shadowCastingMode=ShadowCastingMode.Off;
    }
}
