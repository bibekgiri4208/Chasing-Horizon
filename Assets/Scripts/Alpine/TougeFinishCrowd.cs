using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// One bounded crowd mesh update, not an Animator/Update/physics actor per NPC.
public sealed class TougeFinishCrowd : MonoBehaviour
{
    private struct Spectator { public Vector3 root; public Quaternion facing; public Color shirt, skin; public float phase; }
    private readonly List<Spectator> people = new List<Spectator>();
    private readonly AlpineMesh arms = new AlpineMesh();
    private Mesh animatedMesh;
    private AlpineEndlessRoad course;
    private float nextUpdate;
    public int SpectatorCount => people.Count;
    public Mesh AnimatedMesh => animatedMesh;
    public float LastPoseTime { get; private set; }
    public Vector3 SpectatorFoot(int index) => transform.TransformPoint(people[index].root + Vector3.up*.10f);

    public void Initialize(Material material, AlpineEndlessRoad owner)
    {
        course = owner;
        var bodies = new AlpineMesh();
        Color[] shirts = { new Color(.95f,.67f,.12f), new Color(.26f,.43f,.32f),
            new Color(.24f,.35f,.48f), new Color(.42f,.60f,.57f), new Color(.75f,.34f,.25f) };
        for (int row = 0; row < 3; row++)
            for (int i = 0; i < (row < 2 ? 9 : 7); i++)
            {
                int index = people.Count;
                Vector3 root = row == 0 ? new Vector3(-8.65f,.26f,-7.7f+i*1.52f) :
                    row == 1 ? new Vector3(-11.1f,1.0f,-7.4f+i*1.51f) : new Vector3(8.9f,.30f,-7+i*1.65f);
                var person = new Spectator {
                    root = root, facing = Quaternion.LookRotation(new Vector3(-root.x,0,-12-root.z)),
                    shirt = shirts[index%shirts.Length], skin = Color.Lerp(new Color(.57f,.35f,.24f),
                        new Color(.94f,.76f,.58f),(index*7%11)/10f), phase = index*1.731f
                };
                people.Add(person);
                Vector3 Point(float x,float y,float z) => root + person.facing*new Vector3(x,y,z);
                void Box(Vector3 p,Vector3 size,Color color) =>
                    bodies.Box(p, person.facing*Vector3.right, person.facing*Vector3.forward,size,color,true);
                Color dark = new Color(.11f,.15f,.21f);
                foreach(float side in new[]{-1f,1f})
                {
                    Box(Point(side*.105f,.41f,0),new Vector3(.16f,.57f,.21f),dark);
                    Box(Point(side*.105f,.16f,.035f),new Vector3(.18f,.12f,.31f),dark*.7f);
                }
                Box(Point(0,.96f,0),new Vector3(.44f,.55f,.27f),person.shirt);
                Box(Point(0,.84f,.143f),new Vector3(.39f,.045f,.02f),new Color(.88f,.88f,.80f));
                Box(Point(0,1.28f,0),new Vector3(.13f,.16f,.13f),person.skin);
                Box(Point(0,1.49f,0),new Vector3(.29f,.34f,.26f),person.skin);
                Box(Point(0,1.67f,0),new Vector3(.33f,.095f,.29f),index%3==0?new Color(.75f,.14f,.16f):dark);
                Box(Point(0,1.635f,.10f),new Vector3(.39f,.04f,.30f),index%3==0?new Color(.75f,.14f,.16f):dark);
                foreach(float side in new[]{-1f,1f})
                    Box(Point(side*.067f,1.5f,.138f),new Vector3(.025f,.025f,.015f),dark);
                Box(Point(0,1.40f,.137f),new Vector3(.075f,.015f,.012f),dark);
            }
        bodies.Bake("Rally spectators - bodies and faces", transform, material, false, false);
        var go = new GameObject("Rally spectators - animated cheering arms");
        go.transform.SetParent(transform,false);
        animatedMesh = new Mesh { name = "Batched articulated cheering arms" };
        animatedMesh.MarkDynamic();
        go.AddComponent<MeshFilter>().sharedMesh = animatedMesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        SetPose(0);
    }

    public void SetPose(float time)
    {
        if (!animatedMesh) return;
        LastPoseTime = time;
        arms.Reuse(default);
        foreach (var person in people)
            for(int side=-1;side<=1;side+=2)
            {
                float wave = Mathf.Sin(time*3.8f+person.phase+side*.8f);
                Vector3 shoulder = new Vector3(side*.24f,1.16f,0);
                Vector3 elbow = new Vector3(side*(.36f+wave*.035f),1.44f+wave*.07f,.02f);
                Vector3 hand = new Vector3(side*(.43f+wave*.13f),1.76f+wave*.11f,.06f);
                if ((int)person.phase%3==1 && side<0)
                { elbow.y-=.34f; hand.y-=.58f; hand.x*=1.4f; }
                Vector3 Point(Vector3 p) => person.root+person.facing*p;
                Limb(arms,Point(shoulder),Point(elbow),.16f,person.shirt);
                Limb(arms,Point(elbow),Point(hand),.115f,person.skin);
                arms.Box(Point(hand),person.facing*Vector3.right,person.facing*Vector3.forward,
                    new Vector3(.13f,.16f,.12f),person.skin,true);
            }
        arms.UpdateDynamicMesh(animatedMesh);
    }

    private void LateUpdate()
    {
        if (!course || !course.driver || !course.StartupReady || Time.time < nextUpdate) return;
        if ((course.driver.transform.position-transform.position).sqrMagnitude>160*160) return;
        nextUpdate=Time.time+1f/24;
        SetPose(Time.time);
    }

    private static void Limb(AlpineMesh mesh,Vector3 a,Vector3 b,float width,Color color)
    {
        Vector3 f=(b-a).normalized,r=Vector3.Cross(f,Vector3.forward).normalized*width*.5f;
        Vector3 u=Vector3.Cross(r.normalized,f)*width*.5f;
        mesh.Quad(a-r-u,a+r-u,b+r-u,b-r-u,color*.8f);
        mesh.Quad(a+r-u,a+r+u,b+r+u,b+r-u,color);
        mesh.Quad(a+r+u,a-r+u,b-r+u,b+r+u,color);
        mesh.Quad(a-r+u,a-r-u,b-r-u,b-r+u,color*.9f);
    }
}
