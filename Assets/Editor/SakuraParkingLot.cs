using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static ParkingMesh;
using Object = UnityEngine.Object;

// All construction happens in the editor. The saved scene uses ordinary
// MeshFilters, shared mesh sub-assets, lights and a panoramic sky.
public sealed partial class SakuraParkingLot
{
    const string ScenePath = "Assets/Scenes/Main menu.unity";
    const string Folder = "Assets/UI/MainMenu/";
    const string Name = "Sakura Parking Lot";
    const string MeshPath = Folder + Name + ".asset";
    const string MaterialPath = Folder + Name + ".mat";
    readonly System.Random random = new(3509);
    readonly Dictionary<string, Mesh> meshes = new();
    readonly HashSet<string> built = new();
    Transform root;
    Material finish;

    [MenuItem("Tools/Chasing Horizon/Build Sakura Parking Lot")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(ScenePath);
        Apply(Object.FindAnyObjectByType<MainMenuController>());
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + ScenePath);
    }

    internal static void Apply(MainMenuController menu) => new SakuraParkingLot().Construct(menu);

    float Range(float a, float b) => Lerp(a,b,(float)random.NextDouble());
    static Color RGB(int c) => new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);

    void Construct(MainMenuController menu)
    {
        var roots = menu.gameObject.scene.GetRootGameObjects();
        foreach (var go in roots)
        {
            if (go.name == Name) Object.DestroyImmediate(go);
            else if (go.name == "Countryside - Blossom Bend" || go.name == "Global Volume") go.SetActive(false);
            else if (go.name == "Ground") go.GetComponent<MeshRenderer>().enabled = false;
        }
        root = new GameObject(Name).transform;
        // Level site frame. No camera transform, aspect or lens is set by this builder.
        root.rotation = Quaternion.Euler(0,180 + menu.showcaseYaw,0);
        root.position = menu.showcaseCenter - root.rotation * new Vector3(.668f,0,3.2832844f);
        var baseMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (!baseMesh)
        {
            baseMesh = new Mesh();
            AssetDatabase.CreateAsset(baseMesh,MeshPath);
        }
        baseMesh.name = "Asphalt";
        foreach (var mesh in AssetDatabase.LoadAllAssetsAtPath(MeshPath).OfType<Mesh>())
            meshes[mesh.name] = mesh;
        finish = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (!finish)
        {
            finish = new Material(Shader.Find("Chasing Horizon/Sakura Parking"));
            AssetDatabase.CreateAsset(finish, MaterialPath);
        }
        const string panorama = Folder + "Fuji horizon.jpg";
        var importer = (TextureImporter)AssetImporter.GetAtPath(panorama);
        if (importer.maxTextureSize != 8192 || importer.npotScale != TextureImporterNPOTScale.None ||
            importer.wrapModeV != TextureWrapMode.Clamp || importer.wrapModeU != TextureWrapMode.Repeat)
        {
            importer.maxTextureSize = 8192;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapModeU = TextureWrapMode.Repeat;
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }
        var shader = Shader.Find("Chasing Horizon/Fuji Horizon");
        var sky = AssetDatabase.LoadAssetAtPath<Material>(Folder + "Parking sky.mat");
        if (!sky)
        {
            sky = new Material(shader);
            AssetDatabase.CreateAsset(sky,Folder + "Parking sky.mat");
        }
        sky.shader = shader;
        sky.SetTexture("_Panorama",AssetDatabase.LoadAssetAtPath<Texture2D>(panorama));
        sky.SetFloat("_Heading",root.eulerAngles.y);
        EditorUtility.SetDirty(sky);
        RenderSettings.skybox = sky;
        RenderSettings.fog = false;

        var bays = Group(root,"Parking bays",root.InverseTransformPoint(menu.showcaseCenter),-menu.showcaseYaw);
        Paving(bays);
        Perimeter(bays);
        Streetscape();
        Landscape(bays);
        foreach (var pair in meshes)
            if (!built.Contains(pair.Key) && pair.Value != baseMesh)
                Object.DestroyImmediate(pair.Value,true);
    }

    static Transform Group(Transform parent, string name, Vector3 position = default, float yaw = 0)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent,false);
        t.localPosition = position;
        t.localRotation = Quaternion.Euler(0,yaw,0);
        return t;
    }

    // Repeated props share the same asset. Keep local file IDs across rebuilds.
    Transform Prop(Transform parent, string name, Vector3 position, Action<ParkingMesh> draw,
        float yaw = 0, bool shadows = true)
    {
        if (!meshes.TryGetValue(name,out var mesh))
        {
            mesh = new Mesh { name = name };
            AssetDatabase.AddObjectToAsset(mesh,MeshPath);
            meshes.Add(name,mesh);
        }
        if (built.Add(name))
        {
            var shape = new ParkingMesh();
            draw(shape);
            shape.Write(mesh);
            EditorUtility.SetDirty(mesh);
        }
        var t = Group(parent,name,position,yaw);
        t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = t.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = finish;
        if (!shadows) renderer.shadowCastingMode = ShadowCastingMode.Off;
        return t;
    }

    const float Back = 3.33f, Front = -3.36f, Right = 3.96f, Left = -5.74f, Stop = 2.09f;
    static readonly Vector3 Dispenser = new(Right-.307f,0,.588f);
    static readonly Vector3 Recycling = new(Right-.284f,0,1.085f);
    static readonly Vector3 Compressor = new(-.77f,0,Back-.338f);

    void Asphalt(ParkingMesh m)
    {
        m.Box((Left+Right)/2,-.079f,(Back+Front)/2,Right-Left,.152f,Back-Front,0x514555);
        // Refine only around the feet of the props. The showcase cars share
        // the same centre and wheelbase envelope, independent of selection.
        var xs = new SortedSet<float>{Left,Right};
        var zs = new SortedSet<float>{Front,Back};
        var footprints = new List<(Vector2 center,Vector2 radius,float penumbra)>();
        void Contact(Vector3 p,float w,float d,float blur)
        {
            footprints.Add((new Vector2(p.x,p.z),new Vector2(w,d),blur));
            foreach(int sign in new[]{-1,1})
            foreach(float offset in new[]{0,blur*.45f,blur})
            {
                xs.Add(Clamp(p.x+sign*(w+offset),Left,Right));
                zs.Add(Clamp(p.z+sign*(d+offset),Front,Back));
            }
        }
        Contact(Vector3.zero,.485f,1.081f,.315f);
        Contact(Dispenser,.205f,.265f,.154f);
        Contact(Recycling,.132f,.144f,.124f);
        Contact(Compressor,.315f,.103f,.181f);
        Contact(new Vector3(0,0,Back),6,.087f,.276f);
        Contact(new Vector3(Right,0,.36f),.087f,2.97f,.276f);
        for (int i=-1;i<=1;i++)
        for (int side=-1;side<=1;side+=2)
            Contact(new Vector3(i*2.11f+side*.665f,0,Stop),.284f,.071f,.065f);
        m.Surface(xs.ToArray(),zs.ToArray(),(x,z) =>
        {
            float shade = 1;
            foreach(var (center,radius,blur) in footprints)
            {
                Vector2 delta = new Vector2(Abs(x-center.x),Abs(z-center.y))-radius;
                shade = Min(shade,Vector2.Max(Vector2.zero,delta).magnitude/blur);
            }
            Color32 color = Color.Lerp(RGB(0x30263f),RGB(0x766479),shade);
            return (color.r<<16) | (color.g<<8) | color.b | Aggregate;
        });
    }

    void Paving(Transform bays)
    {
        var asphalt = Prop(root,"Asphalt",bays.localPosition,Asphalt);
        asphalt.rotation = bays.rotation;
        for (int i=-1; i<=2; i++)
        {
            float x = 2.11f*i;
            float start = i == -1 ? -.14f : -1.136f;
            Prop(bays,"Ivory stripe",new Vector3(x-1.055f,0,start),
                m => m.Box(0,.0015f,.5f,.082f,.003f,1,0xffefe6),0,false).localScale = new Vector3(1,1,2.344f-start);
            if (i==2) break; // Closing line at the vending machine aisle.
            for (int side=-1; side<=1; side+=2)
                Prop(bays,"Wheel stop",new Vector3(x+side*.665f,0,Stop),WheelStop);
        }

        // A shallow raised pavement along the entrance, with a recessed drain.
        var walk = Group(bays,"Entrance walk");
        walk.position = root.TransformPoint(new Vector3(-.23f,0,1.24f));
        walk.rotation = root.rotation*Quaternion.Euler(0,19,0);
        Prop(walk,"Curb stones",Vector3.zero,m =>
        {
            for (int i=-9;i<=2;i++)
            {
                float x = i*.38f;
                m.Box(x,.019f,0,.376f,.038f,.085f,i%3==0 ? 0xb6a6ac : 0xd1bdbe);
                m.Box(x,.038f,0,.374f,.007f,.078f,0xe8d3c9);
                m.Box(x,.005f,.093f,.377f,.01f,.096f,0x998b98);
                m.Box(x,.01f,.145f,.377f,.01f,.012f,0xcbb9bc);
            }
        });
        Prop(walk,"Brick sidewalk",Vector3.zero,m =>
        {
            m.Box(-1.33f,.012f,-.38f,4.56f,.024f,.675f,0x473649);
            m.Box(-1.33f,.02f,-.721f,4.56f,.042f,.032f,0x998493);
            m.Box(.956f,.02f,-.341f,.018f,.041f,.756f,0xd3bbaf);
            int[] colors = {0xb47f79,0xc28c7c,0xc28c83,0xaa7775,0xbf8a83};
            for (int j=0;j<5;j++)
            for (int i=0;i<20;i++)
            {
                int color = colors[random.Next(colors.Length)];
                if (j==0 && (i==13 || i==14)) continue;
                m.Box(-3.496f+i*.228f,.031f,-.11f-j*.135f,.224f,.015f,.131f,color);
            }
            m.Box(-.418f,.026f,-.11f,.454f,.006f,.134f,0x141327);
            for (int j=0;j<=18;j++) m.Box(-.635f+j*.0241f,.034f,-.11f,.007f,.011f,.132f,0x898296);
            m.Box(-.418f,.034f,-.11f,.45f,.013f,.007f,0x978492);
            for(int i=-1;i<=1;i+=2)
                m.Box(-.418f,.035f,-.11f+i*.063f,.45f,.012f,.007f,0x978492);
            // Return the walk towards the road beside the entry lane.
            Vector3 Join(float x, float t)
            {
                var end = root.TransformPoint(new Vector3(x-1.15f,0,-3));
                return Vector3.Lerp(new Vector3(x,0,-.737f),walk.InverseTransformPoint(end),t);
            }
            for(int i=0;i<15;i++)
            {
                void Paver(float x,float w,int color)
                {
                    var a=Join(x,i/15f);
                    var b=Join(x+w,i/15f);
                    var c=Join(x+w,(i+.984f)/15);
                    var d=Join(x,(i+.984f)/15);
                    var up=Vector3.up*.04f;
                    m.Quad(a+up,b+up,c+up,d+up,color);
                    m.Quad(a,b,b+up,a+up,0x625565);
                    m.Quad(c,d,d+up,c+up,0x625565);
                    m.Quad(d,a,a+up,d+up,0x928088);
                    m.Quad(b,c,c+up,b+up,0x928088);
                }
                Paver(.078f,.08f,0xc8b6b8);
                Paver(.881f,.08f,0xc8b6b8);
                for(int j=0;j<5;j++) Paver(.161f+j*.144f,.141f,colors[(i*3+j*7)%colors.Length]);
            }
        });
        Prop(walk,"Curb grass",Vector3.zero,m =>
        {
            for (int i=-9;i<2;i++)
            for (int j=0;j<8;j++)
            {
                float x = i*.38f+.19f + Range(-.012f,.012f);
                if (i%3==1 || i==-5 || i == -2) continue;
                m.Tri(new Vector3(x-.007f,.023f,0),new Vector3(x+Range(-.04f,.04f),Range(.05f,.094f),Range(-.045f,.045f)),
                    new Vector3(x+.007f,.023f,0), j%2==0 ? 0x8ea72b : 0xc3c738);
            }
        });
    }

    static void WheelStop(ParkingMesh m)
    {
        m.Block(Vector3.zero,Vector3.right*.298f,Vector3.forward*.078f,
            Vector3.up*.118f,Vector3.right*.271f,Vector3.forward*.044f,0xffb321);
        m.Box(0,.119f,0,.54f,.005f,.088f,0xffd658);
        for (int i=-1;i<=1;i+=2)
            m.Rod(new Vector3(.207f*i,.12f,0),new Vector3(.207f*i,.124f,0),.009f,0x735445);
    }

    void Perimeter(Transform bays)
    {
        // The entire L shares the bay datum. Local +Z is the back of the car,
        // and +X is the vending aisle. Place fittings in their wall's space.
        var perimeter = Group(root,"Perimeter",bays.localPosition);
        perimeter.rotation = bays.rotation;
        Transform Wall(string name, float width, Vector3 center, float angle)
        {
            return Prop(perimeter,name,center,m =>
            {
                m.Box(0,.715f,0,width,1.43f,.132f,0x594d69);
                int count = CeilToInt(width/1.72f);
                float pitch = width/count;
                for (int i=0;i<count;i++)
                {
                    float x = (i+.5f)*pitch - width*.5f;
                    m.Box(x,.768f,0,pitch-.006f,1.15f,.151f,(i%2==0?0x99869a:0x97859a) | Stucco);
                    m.Box(x,.096f,0,pitch-.006f,.192f,.175f,0x736682 | Stucco);
                    m.Box(x,.199f,0,pitch-.004f,.012f,.18f,0xbba6aa);
                    m.Box(x,1.35f,0,pitch-.003f,.045f,.173f,0x56485f);
                    m.Box(x,1.407f,0,pitch-.004f,.084f,.21f,0xb7a8ad);
                    m.Box(x,1.454f,0,pitch-.003f,.018f,.215f,0xe0cabe);
                    m.Box(x,.024f,0,pitch-.003f,.048f,.202f,0x554865);
                    for (int side=-1;side<=1;side+=2)
                    for (int k=0;k<3;k++)
                    {
                        float px=x+side*(pitch*.5f-.097f), y=.35f+k*.43f;
                        m.Rod(new Vector3(px,y,-.074f),new Vector3(px,y,-.079f),.012f,0x76697e);
                    }
                }
            },angle);
        }
        float mid = (Left+Right)*.5f;
        var rear = Wall("North wall",Right-Left-.22f,new Vector3(mid,0,Back),0);
        var east = Wall("East wall",Back+2.39f,new Vector3(Right,0,(Back-2.61f)*.5f),90);
        foreach (var end in new[]{new Vector3(Left,0,Back),new Vector3(Right,0,Back),new Vector3(Right,0,-2.61f)})
        {
            Prop(perimeter,"Corner pier",end,m =>
            {
                m.Box(0,.698f,0,.22f,1.396f,.22f,0x897b90 | Stucco);
                m.Box(0,.095f,0,.244f,.19f,.244f,0x695e76);
                m.Box(0,1.401f,0,.244f,.092f,.244f,0xab9ba6);
                m.Box(0,1.457f,0,.25f,.026f,.25f,0xd8c2bd);
            });
        }
        void Pipe(Transform wall,float x)
        {
            Prop(wall,"Downpipe",new Vector3(x,0,-.119f),m =>
            {
                m.Rod(new Vector3(0,.06f,0),new Vector3(0,1.47f,0),.024f,0x655870);
                for (int i=0;i<4;i++)
                {
                    float y=.18f+i*.37f;
                    m.Box(0,y,.032f,.082f,.019f,.03f,0x504a5f);
                    m.Rod(new Vector3(0,y-.011f,0),new Vector3(0,y+.011f,0),.03f,0x95818b);
                }
                m.Rod(new Vector3(0,1.467f,0),new Vector3(0,1.467f,.237f),.027f,0x9b8991);
                m.Rod(new Vector3(0,.065f,0),new Vector3(0,.031f,-.065f),.026f,0x51485f);
            });
        }
        Pipe(rear,-3.76f-mid);
        Pipe(rear,3.13f-mid);
        Pipe(east,-.831f);
        void Sconce(Transform wall,float x)
        {
            var sconce = Prop(wall,"Wall light",new Vector3(x,1.263f,-.11f),m =>
            {
                m.Box(0,0,0,.51f,.093f,.073f,0x584759);
                m.Box(0,0,-.04f,.46f,.067f,.054f,0xffad4d | Luminous);
                m.Box(0,0,-.071f,.435f,.051f,.012f,0xfff5cf | Luminous);
                m.Box(0,.053f,-.02f,.534f,.019f,.134f,0xa68b80);
                for(int s=-1;s<=1;s+=2)
                    m.Box(.238f*s,0,-.052f,.032f,.082f,.057f,0x624956);
            });
            var light = Group(sconce,"Warm spill",new Vector3(0,-.068f,-.145f)).gameObject.AddComponent<Light>();
            light.type=LightType.Point;
            light.range=.72f;
            light.intensity=.205f;
            light.color=RGB(0xffae59);
        }
        Sconce(rear,-3.95f-mid);
        Sconce(rear,.41f-mid);
        Sconce(east,-2.51f);
        Sconce(east,1.73f);
        Prop(rear,"Parking sign",new Vector3(-.58f-mid,.887f,-.101f),Sign);
        Prop(perimeter,"Condenser",Compressor,Condenser);
        Prop(perimeter,"Drinks machine",Dispenser,Vending,90).localScale=new Vector3(.827f,.876f,.73f);
        Prop(perimeter,"Recycling bin",Recycling,Bin,90);
        Prop(perimeter,"Wall grasses",Vector3.zero,m =>
        {
            for (int i=0;i<155;i++)
            {
                float x=Range(Left+.17f,Right-.17f);
                if (x> -1.17f && x<-.35f) continue;
                Grass(m,new Vector3(x,0,Back-Range(.102f,.21f)),Range(.044f,.105f));
            }
            for (int i=0;i<81;i++)
            {
                float z=Range(-2.42f,Back-.16f);
                if (z<1.3f && z>.275f) continue;
                Grass(m,new Vector3(Right-Range(.102f,.23f),0,z),Range(.03f,.081f));
            }
        });
    }
}
