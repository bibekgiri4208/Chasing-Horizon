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
// MeshFilters, shared mesh sub-assets, lights and an untextured sky.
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
    readonly HashSet<Transform> used = new();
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
        var lot = menu.gameObject.scene.GetRootGameObjects().FirstOrDefault(go => go.name == Name);
        root = lot ? lot.transform : new GameObject(Name).transform;
        const float siteYaw = 16f;
        if (!lot)
        {
            root.rotation = Quaternion.Euler(0,180 + siteYaw,0);
            root.position = menu.showcaseCenter - root.rotation * new Vector3(.668f,0,3.2832844f);
        }
        var existing = root.GetComponentsInChildren<Transform>(true);
        used.Add(root);
        // Keep the original wide lens and stand inside the driving lane.
        menu.showcaseYaw = 27f;
        menu.showcaseDistance = 4.26f;
        menu.showcaseHeight = .666f;
        menu.showcaseFieldOfView = 55f;
        menu.menuCamera.orthographic = false;
        float aspect = menu.menuCamera.aspect;
        menu.menuCamera.aspect = 1672f/941f;
        menu.FrameShowcase();
        menu.menuCamera.aspect = aspect;
        EditorUtility.SetDirty(menu);
        var baseMesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        if (!baseMesh)
        {
            baseMesh = new Mesh { name = Name };
            AssetDatabase.CreateAsset(baseMesh,MeshPath);
        }
        baseMesh.name = Name;
        foreach (var mesh in AssetDatabase.LoadAllAssetsAtPath(MeshPath).OfType<Mesh>())
            meshes[mesh.name] = mesh;
        finish = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (!finish)
        {
            finish = new Material(Shader.Find("Chasing Horizon/Sakura Parking"));
            AssetDatabase.CreateAsset(finish, MaterialPath);
        }
        var asphalt=AssetDatabase.LoadAssetAtPath<Material>(Folder+"Countryside/Sun-worn asphalt.mat");
        finish.SetTexture("_Aggregate",asphalt.GetTexture("_BaseMap"));
        finish.SetTexture("_Relief",asphalt.GetTexture("_BumpMap"));
        finish.SetTexture("_CanopyLight",AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Countryside/Lighting/Canopy light.png"));
        if (!finish.GetTexture("_Aggregate") || !finish.GetTexture("_Relief"))
            throw new InvalidOperationException("Missing menu road textures");
        EditorUtility.SetDirty(finish);
        var shader = Shader.Find("Chasing Horizon/Alpine Sky");
        var sky = AssetDatabase.LoadAssetAtPath<Material>(Folder + "Parking sky.mat");
        if (!sky)
        {
            sky = new Material(shader);
            AssetDatabase.CreateAsset(sky,Folder + "Parking sky.mat");
        }
        sky.shader = shader;
        sky.CopyPropertiesFromMaterial(AssetDatabase.LoadAssetAtPath<Material>("Assets/Alpine/Alpine Day Sky.mat"));
        sky.SetColor("_Cloud",RGB(0x61adde));
        sky.SetColor("_Zenith",RGB(0x388bcf));
        sky.SetColor("_Horizon",RGB(0xcbe5ed));
        EditorUtility.SetDirty(sky);
        RenderSettings.skybox = sky;

        var bays = Group(root,"Parking bays",root.InverseTransformPoint(menu.showcaseCenter),-siteYaw);
        Paving(bays);
        Perimeter(bays);
        Streetscape(bays);
        Landscape(bays);
        Highlands();
        ConfigureMenuAtmosphere(root);
        // Retire only superseded generated props. Retain the scene IDs of
        // the village, gate, lights, signs and all other reused objects.
        foreach (var t in existing.Reverse())
        {
            if (used.Contains(t)) continue;
            var filter = t.GetComponent<MeshFilter>();
            if (filter && AssetDatabase.GetAssetPath(filter.sharedMesh)==MeshPath)
                Object.DestroyImmediate(t.gameObject);
        }
        foreach (var pair in meshes)
            if (!built.Contains(pair.Key) && pair.Value != baseMesh)
                Object.DestroyImmediate(pair.Value,true);
    }

    Transform Group(Transform parent, string name, Vector3 position = default, float yaw = 0)
    {
        Transform t = null;
        foreach(Transform child in parent)
            if (child.name==name && !used.Contains(child)) { t=child; break; }
        if (!t)
        {
            t = new GameObject(name).transform;
            t.SetParent(parent,false);
        }
        used.Add(t);
        t.localPosition = position;
        t.localRotation = Quaternion.Euler(0,yaw,0);
        t.localScale = Vector3.one;
        return t;
    }

    // Repeated props share the same asset. Keep local file IDs across rebuilds.
    Transform Prop(Transform parent, string name, Vector3 position, Action<ParkingMesh> draw,
        float yaw = 0, bool shadows = true, string meshName = null)
    {
        meshName ??= name;
        if (!meshes.TryGetValue(meshName,out var mesh))
        {
            mesh = new Mesh { name = meshName };
            AssetDatabase.AddObjectToAsset(mesh,MeshPath);
            meshes.Add(meshName,mesh);
        }
        if (built.Add(meshName))
        {
            var shape = new ParkingMesh();
            draw(shape);
            shape.Write(mesh);
            EditorUtility.SetDirty(mesh);
        }
        var t = Group(parent,name,position,yaw);
        if (!t.TryGetComponent(out MeshFilter filter)) filter=t.gameObject.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        if (!t.TryGetComponent(out MeshRenderer renderer)) renderer=t.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = finish;
        renderer.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        return t;
    }

    // All dimensions are in the existing, unscaled parking-bay frame:
    // +X runs along the north wall, +Z points from the aisle to the wall.
    const int First = -1, Last = 4;
    const float Pitch = 2.1f, Back = 3.33f, Stop = 1.94f, BayEnd = 2.29f;
    const float Mouth = -1.53f, LaneWidth = 3.57f, Front = Mouth-LaneWidth, NearEdge = Front+.48f;
    const float Left = -5.65f, Right = (Last+.5f)*Pitch+.65f, Paint = .072f;
    const int LaneColor = 0x42464c, WhitePaint = 0xcac9bf | RoadPaint;
    static readonly Vector3 Dispenser = new(-4.77f,0,Back-.345f);
    static readonly Vector3 Recycling = new(-4.21f,0,Back-.28f);
    static readonly Vector3 Compressor = new(-.576f,0,Back-.352f);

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
        Contact(Vector3.zero,.504f,1.078f,.398f);
        Contact(Dispenser,.29f,.212f,.154f);
        Contact(Recycling,.132f,.144f,.124f);
        Contact(Compressor,.315f,.103f,.181f);
        zs.Add(Mouth);
        zs.Add(Mouth-.012f);
        Contact(new Vector3(0,0,Back),Right,.105f,.614f);
        for (int i=First;i<=Last;i++)
        {
            Contact(new Vector3(i*Pitch,0,Stop),.484f,.081f,.158f);
            Contact(new Vector3(i*Pitch,0,Back-.475f),.81f,.275f,.244f);
        }
        m.Surface(xs.ToArray(),zs.ToArray(),(x,z) =>
        {
            float shade = 1;
            foreach(var (center,radius,blur) in footprints)
            {
                Vector2 delta = new Vector2(Abs(x-center.x),Abs(z-center.y))-radius;
                shade = Min(shade,Vector2.Max(Vector2.zero,delta).magnitude/blur);
            }
            Color32 color = Color.Lerp(RGB(0x171d25),RGB(z<Mouth ? LaneColor : 0x505259),SmoothStep(0,1,shade));
            return (color.r<<16) | (color.g<<8) | color.b | Aggregate;
        });
    }

    void Paving(Transform bays)
    {
        var asphalt = Prop(root,"Asphalt",bays.localPosition,Asphalt,meshName: Name);
        asphalt.rotation = bays.rotation;
        const int white = WhitePaint;
        for (int i=First;i<=Last+1;i++)
        {
            float x=i*Pitch;
            Prop(bays,"Ivory stripe",new Vector3(x-Pitch*.5f,0,(BayEnd+Mouth)*.5f),
                m => m.Box(0,.0015f,0,Paint,.003f,BayEnd-Mouth,white),0,false);
            if (i<=Last) Prop(bays,"Wheel stop",new Vector3(x,0,Stop),WheelStop);
        }
        var lane=Group(bays,"Driving lane");
        foreach (float z in new[]{Mouth,NearEdge})
            Prop(lane,"Lane edge",new Vector3((Right+Left)*.5f,0,z),
                m => m.Box(0,.002f,0,Right-Left,.004f,Paint,white),0,false);
        foreach (float x in new[]{-.975f,5.325f})
            Prop(lane,"Turn arrow",new Vector3(x,0,Mouth-.693f),m =>
            {
                m.Box(-.182f,.002f,0,.494f,.004f,.152f,white);
                Vector3 a=new(.065f,0,-.22f), b=new(.065f,0,.22f), c=new(.438f,0,0);
                var lift=Vector3.up*.004f;
                m.Tri(a,c,b,white);
                m.Tri(a+lift,b+lift,c+lift,white);
                m.Quad(a,b,b+lift,a+lift,white);
                m.Quad(b,c,c+lift,b+lift,white);
                m.Quad(c,a,a+lift,c+lift,white);
            },0,false);

        var walk=Group(bays,"Entrance walk",new Vector3(0,0,Front));
        const float module=.48f;
        const int start=-12, end=22;
        Prop(walk,"Curb stones",Vector3.zero,m =>
        {
            for (int i=start;i<end;i++)
            {
                float x = (i+.5f)*module;
                m.Box(x,.024f,-.07f,.477f,.048f,.14f,0x948496);
                m.Box(x,.052f,-.07f,.475f,.011f,.132f,0xe4ccca);
                m.Box(x,.003f,.054f,.478f,.006f,.106f,0x68617c);
                m.Box(x,.03f,-1.06f,.475f,.06f,.111f,0xb29b9b);
            }
        },0,false);
        Prop(walk,"Brick sidewalk",Vector3.zero,m =>
        {
            m.Box((start+end)*module*.5f,.019f,-.572f,(end-start)*module,.038f,.864f,0x795d72);
            int[] colors = {0xd0907e,0xd99981,0xd89a90,0xbc807a,0xcb8b82};
            for (int j=0;j<6;j++)
            for (int i=start;i<end;i++)
            {
                if (j==0 && (i+6)%10==0) continue;
                for(int k=0;k<2;k++)
                    m.Box((i+.25f+.5f*k)*module,.046f,-.212f-j*.144f,.237f,.016f,.141f,
                        colors[random.Next(colors.Length)]);
            }
        },0,false);
        for(int i=-6;i<end;i+=10)
            Prop(walk,"Drainage grate",new Vector3((i+.5f)*module,0,-.212f),m =>
            {
                m.Box(0,.04f,0,.478f,.004f,.142f,0x19152b);
                for(int k=-9;k<=9;k++) m.Box(k*.0257f,.049f,0,.011f,.014f,.137f,0x6c6980);
                for(int k=-1;k<=1;k++) m.Box(0,.05f,k*.065f,.477f,.014f,.01f,0x88819a);
            },0,false);
    }

    static void WheelStop(ParkingMesh m)
    {
        m.Box(0,.009f,0,1.02f,.018f,.194f,0x473345);
        m.Block(Vector3.up*.016f,Vector3.right*.5f,Vector3.forward*.095f,
            Vector3.up*.139f,Vector3.right*.459f,Vector3.forward*.052f,0xe19624);
        m.Box(0,.14f,0,.914f,.005f,.103f,0xf6c65b);
        for (int i=-1;i<=1;i+=2)
            m.Rod(new Vector3(.36f*i,.142f,0),new Vector3(.36f*i,.146f,0),.012f,0x735445);
    }

    void Perimeter(Transform bays)
    {
        // Extend along the original wall's X axis. Posts cover panel joints.
        var perimeter = Group(root,"Perimeter",bays.localPosition);
        perimeter.rotation = bays.rotation;
        const int spans=7;
        const float width=Right-Left, mid=(Left+Right)*.5f, pitch=width/spans;
        var rear=Prop(perimeter,"North wall",new Vector3(mid,0,Back),m =>
        {
            m.Box(0,.652f,0,width,1.304f,.132f,0x444c54);
            for(int i=0;i<spans;i++)
            {
                float x=(i+.5f)*pitch-width*.5f;
                m.Box(x,.159f,0,pitch,.318f,.183f,0x717981);
                m.Box(x,.32f,0,pitch,.016f,.189f,0xadaeaa);
                for (int j=0;j<2;j++)
                for (int k=-1;k<=1;k+=2)
                {
                    float center=x+k*pitch*.25f, y=.552f+j*.455f;
                    m.Box(center,y,0,pitch*.5f-.006f,.45f,.156f,0x909396 | Stucco);
                    for(int s=-1;s<=1;s+=2)
                    for(int t=-1;t<=1;t+=2)
                    {
                        var tie=new Vector3(center+s*(pitch*.25f-.098f),y+t*.146f,-.078f);
                        m.Rod(tie,tie-Vector3.forward*.002f,.011f,0x515962,6);
                    }
                }
                m.Box(x,1.24f,0,pitch,.049f,.176f,0x424d53);
                m.Box(x,1.303f,0,pitch,.094f,.231f,0xa1a299);
                m.Box(x,1.358f,0,pitch,.018f,.239f,0xd4c7ad);
            }
        });
        for (int i=0;i<=spans;i++)
        {
            Prop(rear,"Concrete pier",new Vector3(i*pitch-width*.5f,0,0),m =>
            {
                m.Box(0,.654f,0,.213f,1.308f,.285f,0x555f64);
                m.Box(0,.652f,0,.18f,1.304f,.33f,0xa7a6a0 | Stucco);
                m.Box(0,.16f,0,.235f,.32f,.36f,0x717980);
                m.Box(0,1.335f,0,.226f,.161f,.37f,0xb3ae9e);
                m.Box(0,1.423f,0,.239f,.021f,.39f,0xdacdb6);
            });
        }
        foreach (int joint in new[]{1,3,6})
            Prop(rear,"Downpipe",new Vector3(joint*pitch-width*.5f+.182f,0,-.139f),m =>
            {
                m.Rod(new Vector3(0,.028f,0),new Vector3(0,1.396f,0),.028f,0x514760);
                m.Rod(new Vector3(0,1.394f,0),new Vector3(0,1.394f,.25f),.028f,0x796c7b);
                for(int k=0;k<4;k++)
                {
                    float y=.16f+k*.366f;
                    m.Box(0,y,.041f,.091f,.025f,.053f,0x534758);
                    m.Rod(new Vector3(0,y-.016f,0),new Vector3(0,y+.016f,0),.035f,0xab938f);
                }
            });
        for(int i=0;i<spans;i++)
        {
            float x=(i+.5f)*pitch-width*.5f+.35f;
            var sconce = Prop(rear,"Wall light",new Vector3(x,1.106f,-.111f),m =>
            {
                m.Box(0,0,0,.51f,.093f,.073f,0x584759);
                m.Box(0,0,-.04f,.46f,.067f,.054f,0xffad4d | Luminous);
                m.Box(0,0,-.071f,.435f,.051f,.012f,0xfff5cf | Luminous);
                m.Box(0,.053f,-.02f,.534f,.019f,.134f,0xa68b80);
                for(int s=-1;s<=1;s+=2)
                    m.Box(.238f*s,0,-.052f,.032f,.082f,.057f,0x624956);
            });
            var socket=Group(sconce,"Warm spill",new Vector3(0,-.04f,-.129f));
            if (!socket.TryGetComponent(out Light light)) light=socket.gameObject.AddComponent<Light>();
            light.type=LightType.Point;
            light.range=.72f;
            light.intensity=.205f;
            light.color=RGB(0xffae59);
        }
        Prop(rear,"Parking sign",new Vector3(-.432f-mid,.95f,-.101f),Sign).localScale=Vector3.one*.807f;
        Prop(perimeter,"Condenser",Compressor,Condenser);
        Prop(perimeter,"Drinks machine",Dispenser,Vending);
        Prop(perimeter,"Recycling bin",Recycling,Bin);
    }
}
