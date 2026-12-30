using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

// The history lives in world space. Rasterize only the active crests into a
// moving, texel-snapped patch, so turns leave a curved wake without scrolling
// or repeatedly filtering the previous frame's texture.
internal sealed class WaterTrail
{
    private const int Capacity = 512;
    private struct Crest
    {
        internal Vector2 centre, drift, axis;
        internal float start, life, intensity, radius;
    }
    private readonly Crest[] history = new Crest[Capacity];
    private readonly Crest[] bow = new Crest[2];
    private readonly float[] nextWake = new float[2];
    private readonly VehicleWaterSettings s;
    private int count, bows;
    private bool published;
    private double renderedAt = -1;
    private RenderTexture field;
    private CommandBuffer commands;
    private Mesh mesh;
    private Material paint;
    private readonly List<Vector3> vertices = new((Capacity+2)*4);
    private readonly List<Vector4> attributes = new((Capacity+2)*4);
    private readonly List<int> indices = new((Capacity+2)*6);
    private static readonly int Map = Shader.PropertyToID("_VehicleWaterMap");
    private static readonly int Patch = Shader.PropertyToID("_VehicleWaterPatch");
    private static readonly int Gains = Shader.PropertyToID("_VehicleWaterGains");
    private static Vector2 XZ(Vector3 p) => new(p.x,p.z);
    private static Vector2 Right(Vector2 v) => new(v.y,-v.x);

    internal WaterTrail(VehicleWaterSettings settings) => s = settings;
    internal void BeginStep() => bows = 0;

    private void Add(Crest crest)
    {
        if (count == Capacity) history[0] = history[--count];
        history[count++] = crest;
    }

    internal void Ring(Vector3 point, Vector3 forward, float strength, float radius)
    {
        if (strength < .01f) return;
        Add(new Crest { centre=XZ(point), axis=XZ(forward), start=Time.fixedTime,
            life=s.rippleLife, intensity=strength, radius=radius });
    }

    internal void Wake(int index, Vector3 point, Vector3 velocity,
        float side, float strength, float dt)
    {
        if (Time.fixedTime < nextWake[index]) return;
        float speed = velocity.magnitude;
        Vector2 travel = XZ(velocity)/speed;
        Vector2 outward = Right(travel)*side;
        float spread = Min(5,speed*s.wakeSpread);
        nextWake[index] = Time.fixedTime + Min(.1f,.45f/speed);
        Add(new Crest { centre=XZ(point), drift=outward*spread,
            axis=(travel-outward*(spread/speed)).normalized, start=Time.fixedTime,
            life=s.wakeLife, intensity=strength, radius=-Max(.78f,speed*dt*.95f) });
    }

    internal void Bow(Vector3 point, Vector3 front, Vector3 side, float strength)
    {
        Vector2 axis=XZ(side-front*.72f).normalized;
        // Both halves bend back from the nose, including in reverse.
        if (Vector2.Dot(Right(axis),XZ(front))<0) axis=-axis;
        bow[bows++] = new Crest { centre=XZ(point+front*.38f+side*.32f),
            axis=axis, intensity=strength*s.bowStrength };
    }

    private void Create()
    {
        paint = new Material(Resources.Load<Shader>("Effects/WaterCrests"));
        mesh = new Mesh { name="Water crests" };
        mesh.MarkDynamic();
        commands = new CommandBuffer { name="Vehicle water patch" };
        field = new RenderTexture(s.resolution,s.resolution,0,RenderTextureFormat.ARGB32,
            RenderTextureReadWrite.Linear) { name="Local water height and foam",
            wrapMode=TextureWrapMode.Clamp, filterMode=FilterMode.Bilinear };
        field.Create();
    }

    internal void Render(Vector3 focus)
    {
        if ((count == 0 && bows == 0 && !published) || renderedAt == Time.fixedTimeAsDouble) return;
        renderedAt = Time.fixedTimeAsDouble;
        if (!field) Create();
        float texel = s.patchMetres/field.width;
        Vector2 centre = new(Round(focus.x/texel)*texel,Round(focus.z/texel)*texel);
        vertices.Clear(); attributes.Clear(); indices.Clear();
        for (int i=count-1; i>=0; i--)
        {
            var c = history[i];
            float age = Time.fixedTime-c.start, t = age/c.life;
            if (t >= 1) { history[i] = history[--count]; continue; }
            Vector2 pos = c.centre+c.drift*age-centre;
            float fade = c.intensity*(1-t)*(1-t*.45f);
            if (c.radius > 0)
            {
                float radius = c.radius+s.rippleSpeed*age;
                float width = .26f+.16f*t;
                float extent = radius+width;
                float breadth = extent - Max(0,c.radius-.73f);
                Quad(pos,c.axis,extent,breadth,breadth/width,fade);
            }
            else Quad(pos,c.axis,-c.radius+.6f*t,s.wakeWidth*(1+1.55f*t),0,fade);
        }
        for (int i=0; i<bows; i++)
            Quad(bow[i].centre-centre,bow[i].axis,1.65f,.78f,-1,bow[i].intensity);
        if (vertices.Count == 0) { Unpublish(); return; }
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0,attributes);
        mesh.SetTriangles(indices,0,false);
        commands.Clear();
        commands.SetRenderTarget(field);
        commands.ClearRenderTarget(false,true,Color.clear);
        commands.DrawMesh(mesh,Matrix4x4.identity,paint,0,0);
        Graphics.ExecuteCommandBuffer(commands);
        Shader.SetGlobalTexture(Map,field);
        Shader.SetGlobalVector(Patch,new Vector4(centre.x,centre.y,1/s.patchMetres,1f/field.width));
        Shader.SetGlobalVector(Gains,new Vector4(s.displacement,s.normalStrength/(2*texel),s.foam,s.foamBreakup));
        published = true;
    }

    private void Quad(Vector2 pos, Vector2 axis, float length, float width, float shape, float power)
    {
        if (power < .008f || Max(Abs(pos.x),Abs(pos.y)) > s.patchMetres*.5f+length+width) return;
        int first = vertices.Count;
        Vector2 across = Right(axis)*width;
        for (int i=0; i<4; i++)
        {
            float x = (i&1)==0 ? -1 : 1, y = i<2 ? -1 : 1;
            vertices.Add((pos+axis*(length*x)+across*y)*(2/s.patchMetres));
            attributes.Add(new Vector4(x,y,shape,power));
        }
        indices.Add(first); indices.Add(first+1); indices.Add(first+2);
        indices.Add(first+2); indices.Add(first+1); indices.Add(first+3);
    }

    private void Unpublish()
    {
        if (!published) return;
        Shader.SetGlobalVector(Patch,Vector4.zero);
        Shader.SetGlobalTexture(Map,null);
        published = false;
    }

    internal void Clear()
    {
        count = bows = 0;
        nextWake[0] = nextWake[1] = 0;
        renderedAt = -1;
        Unpublish();
    }

    internal void Dispose()
    {
        Clear();
        commands?.Release();
        if (field) { field.Release(); Object.Destroy(field); }
        if (mesh) Object.Destroy(mesh);
        if (paint) Object.Destroy(paint);
    }
}
