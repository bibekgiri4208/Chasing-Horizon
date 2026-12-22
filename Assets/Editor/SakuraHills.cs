using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static UnityEngine.Mathf;

public sealed partial class SakuraParkingLot
{
    const string NearHillName="Foothills - near";
    const string MiddleHillName="Foothills - middle";
    const string ValleyName="Open valley";
    const string GroveName="Valley woodland";
    static readonly Vector3 NearHillScale=new Vector3(5,4.2f,5);
    static readonly Vector3 MiddleHillScale=new Vector3(10,10,10);
    static readonly Vector3 FarHillScale=new Vector3(20,20,20);
    static readonly Vector3 VillageApronScale=new Vector3(1,.07f,1);

    // Broad, overlapping mountain regions establish the composition. Their
    // crests come from a continuous terrain field, not connected cone tips.
    static float Massif(Vector2 p,float x,float z,float width,float depth,float yaw,float height)
    {
        p-=new Vector2(x,z);
        float a=yaw*Deg2Rad;
        float u=(p.x*Cos(a)-p.y*Sin(a))/width;
        float v=(p.x*Sin(a)+p.y*Cos(a))/depth;
        return height*Exp(-1.65f*(u*u+v*v));
    }

    static float RoundedUnion(float a,float b,float blend)
    {
        float overlap=Max(0,blend-Abs(a-b))/blend;
        return Max(a,b)+overlap*overlap*blend*.25f;
    }

    static float Fold(Vector2 p)
    {
        // Round just the ridge edge; abs(noise) alone makes razor creases and
        // long black zigzags when sampled by a coarse background mesh.
        float n=2*Mathf.PerlinNoise(p.x,p.y)-1;
        float ridge=1-Sqrt(n*n+.025f);
        return ridge*ridge;
    }

    static float MountainRelief(Vector2 p)
    {
        var warp=new Vector2(Mathf.PerlinNoise(p.x*.026f+17,p.y*.026f+3),
            Mathf.PerlinNoise(p.x*.026f+41,p.y*.026f+29));
        p+=(warp-Vector2.one*.5f)*12;
        return .55f*Mathf.PerlinNoise(p.x*.036f+8,p.y*.036f+19)+
            .30f*Fold(p*.087f+new Vector2(37,6))+
            .15f*Mathf.PerlinNoise(p.x*.19f+13,p.y*.19f+43);
    }

    static float MountainHeight(float x,float z)
    {
        var p=new Vector2(x,z);
        float region=Massif(p,-27,58,31,23,-23,23);
        region=RoundedUnion(region,Massif(p,12,65,38,25,-10,24),3);
        region=RoundedUnion(region,Massif(p,48,53,30,22,28,19),3);
        region=RoundedUnion(region,Massif(p,62,10,25,34,35,22),3);
        region=RoundedUnion(region,Massif(p,43,-46,34,24,-27,23),3);
        region=RoundedUnion(region,Massif(p,-8,-63,33,25,12,22),3);
        region=RoundedUnion(region,Massif(p,-56,-26,26,36,30,25),3);
        region=RoundedUnion(region,Massif(p,-59,18,26,25,-10,20),3);
        float foot=SmoothStep(0,1,InverseLerp(25,35,p.magnitude));
        return -1.4f+region*(.54f+.58f*MountainRelief(p))*foot;
    }

    static void BlueRidges(ParkingMesh mesh)
    {
        const int columns=320, rows=37;
        // An open, inward-facing strip. Omit the hidden rear skirt, but keep
        // the valley between ridges covered for the elevated engine cameras.
        // Panoramic coverage also supports the rear-engine garage view.
        mesh.Landform(columns,rows,(i,j)=>
        {
            float a=i*2*PI/columns;
            float radius=Lerp(25,83,j/(float)(rows-1));
            float x=Sin(a)*radius,z=Cos(a)*radius;
            return new Vector3(x,MountainHeight(x,z),z);
        },p=>
        {
            float distance=new Vector2(p.x,p.z).magnitude;
            Color low=Color.Lerp(RGB(0x36544f),RGB(0x587582),InverseLerp(31,75,distance));
            Color high=Color.Lerp(RGB(0x496961),RGB(0x6b8492),InverseLerp(31,75,distance));
            Color32 c=Color.Lerp(low,high,InverseLerp(0,18,p.y));
            return (c.r<<16)|(c.g<<8)|c.b|ParkingMesh.Landscape;
        },true,(i,j)=>
        {
            float a=i*2*PI/columns,radius=Lerp(25,83,j/(float)(rows-1));
            return HeightNormal(Sin(a)*radius,Cos(a)*radius,MountainHeight);
        });
    }

    static float MiddleHillHeight(float x,float z)
    {
        var p=new Vector2(x,z);
        p+=new Vector2(Mathf.PerlinNoise(x*.075f+7,z*.075f+29)-.5f,
            Mathf.PerlinNoise(x*.075f+43,z*.075f+11)-.5f)*6;
        float hills=Massif(p,-31,37,23,13,-22,9.4f);
        hills=RoundedUnion(hills,Massif(p,13,44,25,13,18,12.2f),1.2f);
        hills=RoundedUnion(hills,Massif(p,37,28,20,14,-28,10.8f),1.2f);
        hills=RoundedUnion(hills,Massif(p,43,-13,16,25,17,11.4f),1.2f);
        hills=RoundedUnion(hills,Massif(p,15,-43,25,14,-16,10.6f),1.2f);
        hills=RoundedUnion(hills,Massif(p,-28,-37,24,15,31,12),1.2f);
        hills=RoundedUnion(hills,Massif(p,-43,4,16,25,-12,10),1.2f);
        float foot=SmoothStep(0,1,InverseLerp(30,37,p.magnitude));
        return -1.1f+hills*(.7f+.6f*MountainRelief(p+new Vector2(31,67)))*foot;
    }

    static float NearHillHeight(float x,float z)
    {
        var p=new Vector2(x,z);
        p+=new Vector2(Mathf.PerlinNoise(x*.09f+19,z*.09f+37)-.5f,
            Mathf.PerlinNoise(x*.09f+53,z*.09f+5)-.5f)*4.5f;
        float hills=Massif(p,-15,29,17,10,-24,8.5f);
        hills=RoundedUnion(hills,Massif(p,10,31,17,10,24,6.5f),.8f);
        hills=RoundedUnion(hills,Massif(p,29,15,13,14,-18,8.7f),.8f);
        hills=RoundedUnion(hills,Massif(p,27,-19,14,17,29,7.4f),.8f);
        hills=RoundedUnion(hills,Massif(p,-4,-32,20,11,-12,8.2f),.8f);
        hills=RoundedUnion(hills,Massif(p,-29,-14,13,18,22,7.8f),.8f);
        hills=RoundedUnion(hills,Massif(p,-29,15,13,16,-16,7.2f),.8f);
        float foot=SmoothStep(0,1,InverseLerp(22,28,p.magnitude));
        return -.55f+hills*(.68f+.64f*MountainRelief(p+new Vector2(73,11)))*foot;
    }

    static void LayeredHills(ParkingMesh mesh,bool near)
    {
        const int columns=256,rows=25;
        float inner=near?22:30,outer=near?49:67;
        Func<float,float,float> height=near?NearHillHeight:MiddleHillHeight;
        Vector3 Point(int i,int j)
        {
            float a=i*2*PI/columns,radius=Lerp(inner,outer,j/(float)(rows-1));
            float x=Sin(a)*radius,z=Cos(a)*radius;
            return new Vector3(x,height(x,z),z);
        }
        mesh.Landform(columns,rows,Point,p=>
        {
            // Separate colour families make the overlapping silhouettes read
            // even after the menu's distance haze softens their surface detail.
            Color low=RGB(near?0x254a3b:0x426758),high=RGB(near?0x4c6947:0x6a8370);
            float grove=Mathf.PerlinNoise(p.x*.19f+17,p.z*.19f+31);
            Color32 tone=Color.Lerp(low,high,InverseLerp(0,near?9:13,p.y))*Lerp(.94f,1.04f,grove);
            return (tone.r<<16)|(tone.g<<8)|tone.b|ParkingMesh.Landscape;
        },true,(i,j)=>
        {
            Vector3 p=Point(i,j);
            return HeightNormal(p.x,p.z,height);
        });
    }

    static void NearHills(ParkingMesh mesh)=>LayeredHills(mesh,true);
    static void MiddleHills(ParkingMesh mesh)=>LayeredHills(mesh,false);

    static float ValleyHeight(float x,float z)
    {
        float radius=new Vector2(x,z).magnitude;
        float country=SmoothStep(0,1,InverseLerp(40,95,radius));
        return -.015f+country*(-.5f+.18f*Mathf.PerlinNoise(x*.014f+23,z*.014f+41));
    }

    static void OpenValley(ParkingMesh mesh)
    {
        const int columns=192,rows=33;
        Vector3 Point(int i,int j)
        {
            // Dense at the village edge, coarse over the distant valley floor.
            float a=i*2*PI/columns,radius=24*Pow(1700f/24,j/(float)(rows-1));
            float x=Sin(a)*radius,z=Cos(a)*radius;
            return new Vector3(x,ValleyHeight(x,z),z);
        }
        mesh.Landform(columns,rows,Point,p=>
        {
            float fields=Mathf.PerlinNoise(p.x*.018f+31,p.z*.024f+17);
            Color country=Color.Lerp(RGB(0x536d45),RGB(0x81905a),fields);
            Color32 tone=Color.Lerp(RGB(0x627c44),country,
                SmoothStep(0,1,InverseLerp(45,130,new Vector2(p.x,p.z).magnitude)));
            return (tone.r<<16)|(tone.g<<8)|tone.b|ParkingMesh.Landscape;
        },true,(i,j)=>
        {
            Vector3 p=Point(i,j);
            return HeightNormal(p.x,p.z,ValleyHeight);
        });
        // A narrow, receding farm lane gives the open valley a readable scale.
        Vector3 Lane(float t)
        {
            float x=-15+18*t+9*Sin(t*2*PI+.4f),z=45+90*t;
            return new Vector3(x,ValleyHeight(x,z)+.035f,z);
        }
        for(int i=0;i<72;i++)
        {
            float a=i/72f,b=(i+1)/72f;
            Vector3 start=Lane(a),end=Lane(b),right=Vector3.Cross(Vector3.up,end-start).normalized;
            float w0=1.15f*SmoothStep(0,1,Clamp01(a*12)),w1=1.15f*SmoothStep(0,1,Clamp01(b*12));
            mesh.Quad(start-right*w0,end-right*w1,end+right*w1,start+right*w0,0x93917a);
        }
    }

    static float WoodlandGround(Vector2 point)
    {
        float ground=ValleyHeight(point.x,point.y);
        Vector2 p=point/NearHillScale.x;
        float radius=p.magnitude;
        if(radius<22 || radius>49)return ground;
        const int columns=256,rows=25;
        int column=FloorToInt(Repeat(Atan2(p.x,p.y),2*PI)*columns/(2*PI));
        int row=FloorToInt((radius-22)/(49-22)*(rows-1));
        Vector3 Vertex(int i,int j)
        {
            float a=i*2*PI/columns,r=Lerp(22,49,j/(float)(rows-1));
            float x=Sin(a)*r,z=Cos(a)*r;
            return new Vector3(x,NearHillHeight(x,z),z);
        }
        bool Sample(Vector3 a,Vector3 b,Vector3 c,out float height)
        {
            var ab=new Vector2(b.x-a.x,b.z-a.z);
            var ac=new Vector2(c.x-a.x,c.z-a.z);
            var ap=p-new Vector2(a.x,a.z);
            float det=ab.x*ac.y-ab.y*ac.x;
            float u=(ap.x*ac.y-ap.y*ac.x)/det,v=(ab.x*ap.y-ab.y*ap.x)/det;
            height=(a.y+(b.y-a.y)*u+(c.y-a.y)*v)*NearHillScale.y;
            return u>=-.0001f && v>=-.0001f && u+v<=1.0001f;
        }
        // Match the actual rendered grid triangles, not a smoother height
        // function that can leave tree trunks hovering over their hillside.
        for(int j=Max(0,row-1);j<=Min(rows-2,row+1);j++)
        {
            Vector3 a=Vertex(column,j),b=Vertex(column+1,j),
                c=Vertex(column+1,j+1),d=Vertex(column,j+1);
            if(Sample(a,d,c,out float h) || Sample(a,c,b,out h))return Max(ground,h);
        }
        return ground;
    }

    static void ValleyWoodland(ParkingMesh mesh)
    {
        // Actual metre-sized trees are scale cues, not giant canopy mounds.
        // Keep a clear gap behind the village before the first distant groves.
        var random=new System.Random(72841);
        float Range(float min,float max)=>Lerp(min,max,(float)random.NextDouble());
        for(int grove=0;grove<32;grove++)
        {
            float a=(grove*137.508f+17)*Deg2Rad,radius=Range(82,188);
            var center=new Vector2(Sin(a)*radius,Cos(a)*radius);
            int trees=random.Next(13,23);
            for(int tree=0;tree<trees;tree++)
            {
                var p=center+new Vector2(Range(-11,11),Range(-8,8));
                float ground=WoodlandGround(p);
                float height=Range(3.2f,5.8f),width=Range(1.15f,1.8f);
                var foot=new Vector3(p.x,ground,p.y);
                mesh.Rod(foot,foot+Vector3.up*(height*.54f),.085f,0x4d5341|ParkingMesh.Landscape,5);
                mesh.Clump(foot+Vector3.up*(height*.66f),new Vector3(width,height*.43f,width*.86f),
                    0x254b3a|ParkingMesh.LandscapeFoliage,0x416446|ParkingMesh.LandscapeFoliage,
                    0x6d8051|ParkingMesh.LandscapeFoliage);
            }
        }
    }

    static float FoothillHeight(float a,float t)
    {
        float radius=LerpUnclamped(14.3f,39,t);
        var p=new Vector2(Sin(a)*radius,Cos(a)*radius);
        float broad=Mathf.PerlinNoise(p.x*.046f+71,p.y*.046f+23);
        float secondary=Mathf.PerlinNoise(p.x*.12f+11,p.y*.12f+53);
        float relief=1.1f+4.4f*broad+1.35f*secondary+.8f*MountainRelief(p+new Vector2(47,31));
        float foot=SmoothStep(0,1,InverseLerp(14.3f,26,radius));
        return -.24f+relief*foot;
    }

    static Vector3 HeightNormal(float x,float z,Func<float,float,float> height)
    {
        const float step=.45f;
        return new Vector3(height(x-step,z)-height(x+step,z),2*step,
            height(x,z-step)-height(x,z+step)).normalized;
    }

    static void WoodedFoothills(ParkingMesh mesh,float yaw)
    {
        const int columns=25, rows=9;
        const float fullRows=12f;
        float rotation=yaw*Deg2Rad;
        Vector3 Point(float a,float t)
        {
            float radius=LerpUnclamped(14.3f,39,t);
            return new Vector3(Sin(a)*radius,FoothillHeight(a+rotation,t),Cos(a)*radius-19);
        }
        mesh.Landform(columns,rows,(i,j)=>
            Point(Lerp(-PI/14,PI/14,i/(float)(columns-1)),j/fullRows),p=>
        {
            float elevation=InverseLerp(0,6,p.y);
            Vector3 global=Quaternion.Euler(0,yaw,0)*(p+Vector3.forward*19);
            float grove=.5f+.5f*Sin(global.x*.41f+global.z*.29f)*Cos(global.z*.54f-global.x*.2f);
            Color c=Color.Lerp(RGB(0x304d3e),RGB(0x6d854a),elevation);
            Color32 tone=c*Lerp(.85f,1.09f,SmoothStep(0,1,InverseLerp(.2f,.8f,grove)));
            return (tone.r<<16)|(tone.g<<8)|tone.b;
        },false,(i,j)=>
        {
            float a=Lerp(-PI/14,PI/14,i/(float)(columns-1)),t=j/fullRows;
            Vector3 along=Point(a+.001f,t)-Point(a-.001f,t);
            Vector3 across=Point(a,t+.001f)-Point(a,t-.001f);
            return Vector3.Cross(across,along).normalized;
        });
    }

    static void ConfigureMenuAtmosphere(Transform lot)
    {
        if (!lot.TryGetComponent(out AlpineAtmosphere air)) air=lot.gameObject.AddComponent<AlpineAtmosphere>();
        air.hazeColor=RGB(0xb9d0db);
        air.hazeDensity=.00022f;
        air.hazeHeight=210;
        air.maximumDistance=2400;
        air.mistColor=new Color(.69f,.79f,.87f);
        air.mistDensity=.00075f;
        air.mistBaseHeight=14;
        air.mistHeight=62;
        air.mistDistance=1600;
        air.noiseRepeatDistance=1800;
        air.patchiness=.76f;
        air.wind=new Vector2(.65f,.18f);
        air.clearDistance=90;
        air.nearFadeDistance=120;
        air.sunScattering=.32f;
        air.lightweightMist=true;
        air.raySteps=12;
        air.downsample=3;
        air.sunShadows=false;
        air.farBlurStart=180;
        air.farBlurEnd=1400;
        air.farBlurRadius=.65f;
        EditorUtility.SetDirty(air);
        var terrain=AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if(terrain && terrain.HasProperty("_LandscapeDepth"))
        {
            terrain.SetFloat("_LandscapeDepth",.9f);
            EditorUtility.SetDirty(terrain);
        }
        var menu=UnityEngine.Object.FindAnyObjectByType<MainMenuController>();
        if(menu && menu.gameObject.scene==lot.gameObject.scene)
        {
            menu.menuCamera.farClipPlane=2400;
            if(!menu.menuCamera.GetComponent<MenuRenderBudget>())
                menu.menuCamera.gameObject.AddComponent<MenuRenderBudget>();
            EditorUtility.SetDirty(menu.menuCamera);
        }
    }

    [MenuItem("Tools/Chasing Horizon/Refresh Menu Hills and Atmosphere")]
    public static void RefreshMenuHills()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene=EditorSceneManager.OpenScene(ScenePath);
        var lot=scene.GetRootGameObjects().First(go=>go.name==Name).transform;
        Mesh UpdateMesh(string name,Action<ParkingMesh> draw)
        {
            var mesh=AssetDatabase.LoadAllAssetsAtPath(MeshPath).OfType<Mesh>().SingleOrDefault(m=>m.name==name);
            if(!mesh)
            {
                mesh=new Mesh{name=name};
                AssetDatabase.AddObjectToAsset(mesh,MeshPath);
            }
            var shape=new ParkingMesh();
            draw(shape);
            shape.Write(mesh);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }
        UpdateMesh("Blue ridges",BlueRidges);
        var highlands=lot.Find("Highlands");
        void UpdateLayer(string name,Action<ParkingMesh> draw,Vector3 scale)
        {
            var child=highlands.Find(name);
            if(!child)
            {
                child=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer)).transform;
                child.SetParent(highlands,false);
            }
            child.localScale=scale;
            child.GetComponent<MeshFilter>().sharedMesh=UpdateMesh(name,draw);
            var renderer=child.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        highlands.Find("Blue ridges").localScale=FarHillScale;
        UpdateLayer(MiddleHillName,MiddleHills,MiddleHillScale);
        UpdateLayer(NearHillName,NearHills,NearHillScale);
        UpdateLayer(ValleyName,OpenValley,Vector3.one);
        UpdateLayer(GroveName,ValleyWoodland,Vector3.one);
        foreach(var filter in lot.GetComponentsInChildren<MeshFilter>(true).Where(f=>f.name=="Coppice"))
        {
            float yaw=Atan2(filter.transform.localPosition.x,filter.transform.localPosition.z)*Rad2Deg;
            int sector=RoundToInt(Repeat(yaw,360)/(360f/14))%14;
            filter.sharedMesh=UpdateMesh(sector==0?"Coppice":$"Coppice {sector:00}",m=>WoodedFoothills(m,yaw));
            // Retain the old authoring objects/mesh IDs, but retire their
            // village-edge wall. The continuous valley replaces their surface.
            filter.transform.localScale=VillageApronScale;
            filter.GetComponent<MeshRenderer>().enabled=false;
        }
        ConfigureMenuAtmosphere(lot);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }
}
