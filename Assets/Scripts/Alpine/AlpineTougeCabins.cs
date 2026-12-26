using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    [Header("Touge hillside")]
    public Material chimneySmokeMaterial;
    public Material campfireMaterial;
    public Material billboardMaterial;
    public Texture2D festivalPoster, driftQueenPoster, worldTourPoster;
    private Mesh[] woodsmokePuffs;
    private readonly List<Renderer> woodsmokeRenderers = new List<Renderer>();

    private enum District { HighMeadow, CedarHollow, PineCamp, PassParking, SunFarm, LakeLookout, LowerMeadow, Sponsors, WildMeadows }
    private enum Clearing { Chalet, Lodge, TeaHouse, Green, RidgeTent, Dome, FireCircle, Fly, Parking, Tower, Deck,
        Flowers, Solar, Billboard, Pokhara }
    private enum Paint { Rowan, Spruce, Blueberry, Honey }

    private struct Site
    {
        public Vector3 centre;
        public Quaternion rotation;
        public District district;
        public Clearing style;
        public Paint paint;
        public Texture2D poster;
        public float radius;
        public bool Cabin => style == Clearing.Chalet || style == Clearing.Lodge || style == Clearing.TeaHouse;
        public float PlanDistanceSquared(Vector3 p)
        {
            float x = p.x - centre.x, z = p.z - centre.z;
            return x*x + z*z;
        }
    }

    private readonly List<Site> hillside = new List<Site>();
#if UNITY_EDITOR
    // Bottom edge samples for the independent physics check in the art validation.
    public readonly List<Vector3> HillsideFootings = new List<Vector3>();
#endif

    private void PrepareHillsideSites()
    {
        hillside.Clear();
#if UNITY_EDITOR
        HillsideFootings.Clear();
#endif
        // Authored XZ plans on the fixed pass. The fire circle and village green
        // are gathering places; the surrounding doors face them, not the camera.
        District area = District.HighMeadow;
        Add(Clearing.Flowers,83,40,185,8,15);

        area = District.CedarHollow;
        Add(Clearing.Green,-81,104,166.4f,-90,5);
        Add(Clearing.Chalet,-73,92,168.3f,217,7,Paint.Rowan);
        Add(Clearing.Lodge,-90,87,170,210,7.8f,Paint.Blueberry);
        Add(Clearing.Chalet,-99,103,166.8f,260,7,Paint.Spruce);
        Add(Clearing.TeaHouse,-84,118,164,330,7.3f,Paint.Honey);
        Add(Clearing.Chalet,-68,129,162.6f,315,7,Paint.Blueberry);

        area = District.PineCamp;
        Add(Clearing.FireCircle,79,177,147.1f,80,4);
        Add(Clearing.RidgeTent,84,184,146.7f,44,4.4f,Paint.Honey);
        Add(Clearing.Dome,78,185,146.5f,-8,4,Paint.Spruce);
        Add(Clearing.Fly,86,171,148,131,5,Paint.Blueberry);
        Add(Clearing.Dome,77,168,148.1f,193,3.8f,Paint.Rowan);

        area = District.PassParking;
        float parkingSurface = SampleAtDistance((TurnoutBegin+TurnoutEnd)*.5f).position.y+AsphaltHeight;
        Add(Clearing.Parking,-75,224,parkingSurface-LotHeight,60,16);
        // The open slope inside the bend, looking down the valley toward +Z.
        Add(Clearing.Pokhara,-19.5f,251,126,184,22);

        area = District.SunFarm;
        Add(Clearing.Solar,54,281,110,144,15);

        area = District.LakeLookout;
        Add(Clearing.Tower,-75,391,85.6f,-57,8.5f,Paint.Spruce);
        Add(Clearing.Deck,-65,405,83.5f,-25,7,Paint.Blueberry);

        area = District.LowerMeadow;
        Add(Clearing.Flowers,86,450,68,24,15,Paint.Honey);

        // Smaller drifts on gently sloping shelves between landmarks.
        area = District.WildMeadows;
        Add(Clearing.Flowers,-34,65,173.6f,100,12,Paint.Blueberry);
        Add(Clearing.Flowers,17,144,156.7f,-15,10,Paint.Spruce);
        Add(Clearing.Flowers,-39,195,135.2f,108,11,Paint.Rowan);
        Add(Clearing.Flowers,-39,334,94.8f,112,11,Paint.Honey);
        Add(Clearing.Flowers,21,415,77.4f,-90,11,Paint.Blueberry);

        area = District.Sponsors;
        Add(Clearing.Billboard,13,98,175,-69,5,poster:festivalPoster);
        Add(Clearing.Billboard,-20,279,118,51,5,poster:driftQueenPoster);
        Add(Clearing.Billboard,38,501,58,-9,5,poster:worldTourPoster);

        void Add(Clearing style, float x, float z, float elevation, float yaw, float radius,
            Paint paint = Paint.Rowan, Texture2D poster = null)
        {
            hillside.Add(new Site { centre = new Vector3(x,elevation,z), rotation = Quaternion.Euler(0,yaw,0), poster = poster,
                district = area, style = style, paint = paint, radius = radius });
        }
    }

    private IEnumerator BuildHillsideSteps()
    {
        Transform district = null;
        var night = Application.isPlaying ? GetComponent<WeatherManager>() : null;
        Mesh dome = null;
        foreach (var site in hillside)
        {
            if (!district || district.name != site.district.ToString())
            {
                district = new GameObject(site.district.ToString()).transform;
                district.SetParent(generated, false);
                if (!sakuraPass && site.style != Clearing.Flowers && site.style != Clearing.Billboard && site.style != Clearing.Solar)
                {
                    PlantDistrict(district, site.district);
                    if (site.style != Clearing.Parking) BuildPaths(district, site.district);
                }
            }
            var root = new GameObject($"Hillside {site.style}").transform;
            root.SetParent(district, false);
            root.SetPositionAndRotation(site.centre, site.rotation);
            if (night)
            {
                if (site.Cabin)
                    night.RegisterLamp(root, WeatherManager.LampKind.Porch, new Vector3(.83f,2.24f,-3.22f),
                        Vector3.down + Vector3.back * .5f);
                if (site.style == Clearing.Parking)
                    for (int side = -1; side <= 1; side += 2)
                        night.RegisterLamp(root, WeatherManager.LampKind.Road,
                            new Vector3(side * 10.7f, LotHeight, -4.9f), new Vector3(-side,0,1));
                if (site.style == Clearing.Green || site.style == Clearing.RidgeTent)
                    night.RegisterLamp(root, WeatherManager.LampKind.Porch, site.style == Clearing.RidgeTent
                        ? new Vector3(0,1.9f,-2.24f) : new Vector3(-2.7f,2.3f,2.38f), Vector3.down);
                if (site.style == Clearing.Fly || site.style == Clearing.FireCircle)
                    night.RegisterLamp(root, WeatherManager.LampKind.Porch, site.style == Clearing.Fly
                        ? new Vector3(0,2.1f,-2) : new Vector3(0,1.05f,0), Vector3.down);
            }
            if (site.style == Clearing.Flowers)
            {
                foreach (var step in Steps(FlowerField(root,site))) yield return step;
                continue;
            }
            var mesh = RentMesh();
            try
            {
                mesh.UsePanelUVs = true;
                var builder = new HillsideBuilder(this, mesh, site);
                if (site.style == Clearing.Dome)
                {
                    if (!dome)
                    {
                        builder.Dome();
                        mesh.PreparePropInk();
                        dome = mesh.ToMesh("Dome tent");
                    }
                    var tent = HillsideInstance(root,"Cedar timberwork",dome,Vector3.zero);
                    tent.localScale = Vector3.one * (site.paint == Paint.Spruce ? 2.17f : 1.75f) / 2;
                    InkHillside(tent,builder.CanvasTint);
                    continue;
                }
                if (site.Cabin)
                {
                    Vector3 mouth = builder.Cabin(root);
                    if (site.paint != Paint.Honey) Woodsmoke(root,mouth);
                }
                else builder.Wayside(root);
                if (site.style == Clearing.Parking)
                    foreach (var step in Steps(PassAsphaltSteps(root))) yield return step;
                mesh.PreparePropInk();
                yield return null;
                bool sign = site.style == Clearing.Pokhara;
                string name = sign ? "POKHARA" : "Cedar timberwork";
                foreach (var step in Steps(mesh.BakeSteps(name, root, tougeMapleMaterial,
                    maximumUploadVertices: 16380))) yield return step;
                var painted = root.Find(name);
                InkHillside(painted);
                if (site.Cabin || site.style == Clearing.Tower || site.style == Clearing.Deck || sign)
                {
                    // The ink hulls are siblings of the timber batches. Switch
                    // them together, leaving particle systems and physics live.
                    var close = root.GetComponentsInChildren<MeshRenderer>();
                    mesh.Reuse(default);
                    mesh.UsePanelUVs = true;
                    var distant = new HillsideBuilder(this,mesh,site,true);
                    if (site.Cabin) distant.Cabin(root);
                    else distant.Wayside(root);
                    var proxy = mesh.Bake(sign ? "Distant POKHARA" : "Distant timberwork",root,tougeMapleMaterial,false,false);
                    SetFlag(proxy.transform,"_PassWeather",1);
                    SetFlag(proxy.transform,"_PaddockInk",1.12f);
                    var group = root.gameObject.AddComponent<LODGroup>();
                    group.SetLODs(new[] {
                        new LOD(sign ? .66f : .20f,close),
                        new LOD(0,new Renderer[] {proxy.GetComponent<MeshRenderer>()})
                    });
                    group.RecalculateBounds();
                }
            }
            finally { ReturnMesh(mesh); }
        }
    }

    private Transform HillsideInstance(Transform parent, string name, Mesh shared, Vector3 position)
    {
        var instance = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
        instance.transform.SetParent(parent,false);
        instance.transform.localPosition = position;
        instance.GetComponent<MeshFilter>().sharedMesh = shared;
        instance.GetComponent<MeshRenderer>().sharedMaterial = tougeMapleMaterial;
        return instance.transform;
    }

    private void InkHillside(Transform painted, Color? canvas = null)
    {
        var paint = new MaterialPropertyBlock();
        paint.SetFloat("_PaddockInk",1.12f);
        paint.SetFloat("_PassWeather",1);
        if (canvas.HasValue) paint.SetVector("_CanvasTint",canvas.Value);
        foreach (var source in painted.GetComponentsInChildren<MeshFilter>(true))
        {
            source.GetComponent<MeshRenderer>().SetPropertyBlock(paint);
            var hull = CreatePropInk(painted.parent, source.sharedMesh, 1.55f);
            hull.SetLocalPositionAndRotation(painted.localPosition,painted.localRotation);
            hull.localScale = painted.localScale;
        }
    }

    internal Transform CreatePropInk(Transform parent, Mesh mesh, float pixels, bool vergeLamp = false)
    {
        var hull = new GameObject("Prop silhouette ink",typeof(MeshFilter),typeof(MeshRenderer));
        hull.transform.SetParent(parent,false);
        hull.GetComponent<MeshFilter>().sharedMesh = mesh;
        if (tougeTreeInkLayer >= 0) hull.layer = tougeTreeInkLayer;
        var renderer = hull.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = tougeMapleInk;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        var style = new MaterialPropertyBlock();
        style.SetFloat("_TreeInkReach",TougeTreeInkReach);
        style.SetFloat("_PropHull",1);
        style.SetFloat("_PropPixels",pixels);
        if (vergeLamp) style.SetFloat("_VergeLamp",1);
        renderer.SetPropertyBlock(style);
        return hull.transform;
    }

    // Level a small shelf in the same height field used for the meadow mesh,
    // collision and foliage roots. Protect both legs of every switchback.
    private float HillsideShelf(Vector3 point, float height, float clearance)
    {
        float sum = 0, weight = 0, coverage = 0;
        foreach (var site in hillside)
        {
            float r = site.radius, d2 = site.PlanDistanceSquared(point);
            if (d2 >= (r+14)*(r+14)) continue;
            if (site.style == Clearing.Billboard || site.style == Clearing.Pokhara) continue;
            if (site.style == Clearing.Parking)
            {
                // Keep all grid corners under the entry below the pavement,
                // including the ones that also support the outer verge.
                Vector3 p = Quaternion.Inverse(site.rotation)*(point-site.centre);
                float edge = Mathf.Max(Mathf.Abs(p.x)-16,Mathf.Abs(p.z)-11);
                float cut = Mathf.SmoothStep(1,0,edge/10) *
                    Mathf.SmoothStep(0,1,(clearance-roadHalfWidth-VergeWidth)/3);
                float entry = Mathf.Max(Mathf.Abs(p.x-7.5f)-8,Mathf.Abs(p.z-11)-9);
                return Mathf.Lerp(height,site.centre.y,Mathf.Max(cut,Mathf.SmoothStep(1,0,entry/4)));
            }
            float edgeDistance = Mathf.Max(0,Mathf.Sqrt(d2)-r);
            float blend = Mathf.SmoothStep(1,0,edgeDistance/12);
            float influence = blend/(.1f+edgeDistance*edgeDistance);
            float y = site.centre.y;
            if (site.style == Clearing.Flowers || site.style == Clearing.Solar)
            {
                // Leave the crops on a gentle hillside, rising away from the road.
                Vector3 local = Quaternion.Inverse(site.rotation)*(point-site.centre);
                y += site.style == Clearing.Flowers ? local.x*.17f-local.z*.13f : local.z*.26f;
            }
            sum += y*influence;
            weight += influence;
            coverage = Mathf.Max(coverage,blend);
        }
        if (weight == 0) return height;
        float verge = Mathf.SmoothStep(0, 1, (clearance-roadHalfWidth-VergeWidth)/3);
        return Mathf.Lerp(height, sum/weight, coverage*verge);
    }

    private bool InHillsideClearing(Vector3 point, float padding = 0)
    {
        foreach (var site in hillside)
        {
            float r = site.radius + padding;
            if (site.style == Clearing.Pokhara)
            {
                // Reserve the narrow line of letters, not a 44 m circular lawn.
                Vector3 p = Quaternion.Inverse(site.rotation)*(point-site.centre);
                if (Mathf.Abs(p.x) < r && Mathf.Abs(p.z) < 4+padding) return true;
                continue;
            }
            if (site.PlanDistanceSquared(point) < r*r) return true;
        }
        return false;
    }

    private void Woodsmoke(Transform parent, Vector3 mouth)
    {
        if (!chimneySmokeMaterial) return;
        woodsmokePuffs ??= new[] {ToonSmokeMesh.Create(0),ToonSmokeMesh.Create(1),ToonSmokeMesh.Create(2)};
        var go = new GameObject("Woodsmoke");
        go.transform.SetParent(parent,false);
        go.transform.localPosition = mouth;
        var puffs = go.AddComponent<ParticleSystem>();
        puffs.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
        puffs.randomSeed = (uint)(431+woodsmokeRenderers.Count*37);
        var main = puffs.main;
        main.startSpeed = 0;
        const float lifetime = 3.6f;
        main.startLifetime = lifetime;
        main.startSize = new ParticleSystem.MinMaxCurve(.32f,.5f);
        main.startRotation = new ParticleSystem.MinMaxCurve(-1.5f,1.5f);
        main.maxParticles = 13;
        main.loop = true;
        main.prewarm = true;
        main.cullingMode = ParticleSystemCullingMode.Pause;
        var shape = puffs.shape;
        shape.enabled = false;
        var emission = puffs.emission;
        emission.rateOverTime = 3.4f;
        var wind = puffs.velocityOverLifetime;
        wind.enabled = true;
        wind.space = ParticleSystemSimulationSpace.World;
        wind.x = new ParticleSystem.MinMaxCurve(.28f,.42f);
        wind.y = new ParticleSystem.MinMaxCurve(.85f,.95f);
        wind.z = new ParticleSystem.MinMaxCurve(-.17f,-.07f);
        var size = puffs.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1,new AnimationCurve(new Keyframe(0,.48f),
            new Keyframe(.35f,.9f),new Keyframe(.63f,1.1f),new Keyframe(1,0)));
        var tint = puffs.colorOverLifetime;
        tint.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] {new GradientColorKey(Color.white,0),new GradientColorKey(new Color(.9f,.92f,.95f),1)},
            new[] {new GradientAlphaKey(0,0),new GradientAlphaKey(.88f,.08f),
                new GradientAlphaKey(.7f,.64f),new GradientAlphaKey(0,1)});
        tint.color = new ParticleSystem.MinMaxGradient(fade);
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.sharedMaterial = chimneySmokeMaterial;
        renderer.SetMeshes(woodsmokePuffs);
        renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream> {ParticleSystemVertexStream.Position,
            ParticleSystemVertexStream.Normal,ParticleSystemVertexStream.Color});
        renderer.sortMode = ParticleSystemSortMode.YoungestInFront;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        woodsmokeRenderers.Add(renderer);
        TireSmokeOutlineFeature.Scenery.Add(renderer);
        puffs.Simulate(lifetime,true,true,false);
        if (Application.isPlaying) puffs.Play();
    }

    private void ClearWoodsmoke()
    {
        foreach (var renderer in woodsmokeRenderers) TireSmokeOutlineFeature.Scenery.Remove(renderer);
        woodsmokeRenderers.Clear();
        if (woodsmokePuffs == null) return;
        foreach (var mesh in woodsmokePuffs)
            if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
        woodsmokePuffs = null;
    }

    private void Campfire(Transform parent, Vector3 mouth)
    {
        Woodsmoke(parent,mouth+Vector3.up*.48f);
        if (!campfireMaterial) return;
        var flame = RentMesh();
        try
        {
            flame.Quad(new Vector3(-1,-1,0),new Vector3(-1,1,0),
                new Vector3(1,1,0),new Vector3(1,-1,0),Color.white);
            var fire = flame.Bake("Campfire flame",parent,campfireMaterial,false,false);
            fire.transform.localPosition = mouth;
            // The flame turns to face the camera.
            fire.GetComponent<MeshFilter>().sharedMesh.bounds = new Bounds(Vector3.zero,Vector3.one*2.2f);
        }
        finally { ReturnMesh(flame); }
    }
}
