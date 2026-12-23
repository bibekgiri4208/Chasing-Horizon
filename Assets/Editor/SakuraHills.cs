using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static UnityEngine.Mathf;

public sealed partial class SakuraParkingLot
{
    const string ValleyName="Open valley";
    const string GroveName="Valley woodland";
    static readonly Vector3 VillageApronScale=new Vector3(1,.07f,1);

    void PaintedHills(Transform highlands)
    {
        const string folder=Folder+"Annapurna/";
        var strip=AssetDatabase.LoadAssetAtPath<Mesh>(folder+"Panoramic ridge.asset");
        // Centre the cylindrical cards on the authored showcase lens in lot space.
        // Keep them fixed in the world for parallax and rear-facing garage views.
        var origin=new Vector3(-.995791f,.666f,-.73304f);
        void Layer(string name,string art,float radius)
        {
            var layer=Group(highlands,name,origin,11);
            layer.localScale=Vector3.one*radius;
            if(!layer.TryGetComponent(out MeshFilter filter)) filter=layer.gameObject.AddComponent<MeshFilter>();
            if(!layer.TryGetComponent(out MeshRenderer renderer)) renderer=layer.gameObject.AddComponent<MeshRenderer>();
            filter.sharedMesh=strip;
            renderer.sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>(folder+art+".mat");
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        Layer("Blue ridges","Cedar heights",720);
        Layer("Foothills - middle","Terraced forest",315);
        Layer("Foothills - near","Woodland spurs",105);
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
                float ground=ValleyHeight(p.x,p.y);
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
        // Local fog and sun shafts are intentionally disabled in this menu.
        // Rebuilding the scenery must not turn them back on.
        air.localFogDensity=0;
        air.shaftStrength=0;
        air.shaftColor=new Color(1,.84f,.61f);
        air.shaftSlope=new Vector2(.483f,-1.56253f);
        air.sunOpenings=new[]
        {
            new Vector4(25.2007f,7.6301f,.067f,1.15f),
            new Vector4(25.02f,7.7433f,.082f,1.4f),
            new Vector4(25.1362f,7.5575f,.036f,.25f),
            new Vector4(23.9006f,7.2514f,.38f,.84f),
            new Vector4(23.5853f,7.4183f,.145f,.75f),
            new Vector4(23.3467f,7.7799f,.095f,.21f),
            new Vector4(22.4744f,8.1714f,.125f,.19f),
            new Vector4(23.4551f,6.8428f,.12f,.46f)
        };
        air.lightweightMist=true;
        air.raySteps=12;
        air.downsample=3;
        air.sunShadows=false;
        air.protectForegroundEdges=true;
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
        new SakuraParkingLot().PaintedHills(highlands);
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
