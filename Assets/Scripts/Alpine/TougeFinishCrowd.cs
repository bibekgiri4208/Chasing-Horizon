using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// One bounded crowd mesh update, not an Animator/Update/physics actor per NPC.
public sealed class TougeFinishCrowd : MonoBehaviour
{
    [System.Serializable]
    private struct Spectator { public Vector3 root; public Quaternion facing; public Color shirt, skin; public float phase; }
    [SerializeField, HideInInspector] private List<Spectator> people = new List<Spectator>();
    [SerializeField, HideInInspector] private MeshFilter armFilter;
    private readonly AlpineMesh arms = new AlpineMesh();
    private Mesh animatedMesh;
    private AlpineEndlessRoad course;
    private float nextUpdate;
    public int SpectatorCount => people.Count;
    public Mesh AnimatedMesh => animatedMesh;
    public float LastPoseTime { get; private set; }
    public Vector3 SpectatorFoot(int index) => transform.TransformPoint(people[index].root + Vector3.up*.10f);

    public void Initialize(Material material, AlpineEndlessRoad owner, bool grid = false)
    {
        course = owner;
        var bodies = new AlpineMesh();
        Color[] shirts = { new Color(.95f,.67f,.12f), new Color(.26f,.43f,.32f),
            new Color(.24f,.35f,.48f), new Color(.42f,.60f,.57f), new Color(.75f,.34f,.25f) };
        for (int row = 0; row < (grid ? 2 : 3); row++)
            for (int i = 0; i < (grid ? 6 : row < 2 ? 12 : 10); i++)
            {
                int index = people.Count;
                Vector3 root = row == 0 ? new Vector3(-8.53f,.26f,-8.25f+i*1.2f) :
                    row == 1 ? new Vector3(-10.79f,1.0f,-7.84f+i*1.18f) : new Vector3(8.9f,.30f,-7.3f+i*1.15f);
                if (grid) root = new Vector3(row == 0 ? -7.85f : 7.85f, .03f, 1.6f + i * 1.13f);
                root.x += .13f*Mathf.Sin(index*2.41f);
                var person = new Spectator {
                    root = root, facing = Quaternion.LookRotation(new Vector3(-root.x,0,-8-root.z+3*Mathf.Sin(index))),
                    shirt = shirts[index%shirts.Length], skin = Color.Lerp(new Color(.57f,.35f,.24f),
                        new Color(.94f,.76f,.58f),(index*7%11)/10f), phase = index*1.731f
                };
                people.Add(person);
                Vector3 Point(float x,float y,float z) => root + person.facing*new Vector3(x,y,z);
                void Box(Vector3 p,Vector3 size,Color color) =>
                    bodies.Box(p, person.facing*Vector3.right, person.facing*Vector3.forward,size,color);
                // Octagonal sections taper from jacket to shoulders and chin to hair.
                void Section(float y, float top, float w, float d, float w2, float d2, Color pigment)
                {
                    for (int k=0;k<8;k++)
                    {
                        float a=(k+.5f)*Mathf.PI*.25f, b=a+Mathf.PI*.25f;
                        Vector3 lo=Point(Mathf.Cos(a)*w,y,Mathf.Sin(a)*d);
                        Vector3 hi=Point(Mathf.Cos(a)*w2,top,Mathf.Sin(a)*d2);
                        Vector3 next=Point(Mathf.Cos(b)*w2,top,Mathf.Sin(b)*d2);
                        bodies.Quad(lo,hi,next,Point(Mathf.Cos(b)*w,y,Mathf.Sin(b)*d),pigment);
                        bodies.Triangle(Point(0,top,0),next,hi,pigment);
                    }
                }
                Color dark = new Color(.11f,.15f,.21f);
                Color hair = index%4==1 ? new Color(.42f,.24f,.13f) : new Color(.15f,.1f,.13f);
                Color trim = index%2==0 ? new Color(.96f,.91f,.78f) : dark;
                foreach(float side in new[]{-1f,1f})
                {
                    Box(Point(side*.105f,.41f,0),new Vector3(.16f,.57f,.21f),dark);
                    Box(Point(side*.105f,.18f,.035f),new Vector3(.18f,.12f,.31f),dark*.7f);
                    Box(Point(side*.105f,.12f,.035f),new Vector3(.19f,.04f,.32f),trim);
                }
                Section(.68f,1.14f,.226f,.165f,.27f,.17f,person.shirt);
                Section(1.14f,1.25f,.27f,.17f,.14f,.13f,person.shirt);
                Section(1.25f,1.3f,.15f,.13f,.13f,.11f,trim);
                Box(Point(0,.96f,.156f),new Vector3(.018f,.47f,.01f),dark);
                Box(Point(.093f,1.09f,.159f),new Vector3(.092f,.05f,.01f),trim);
                Box(Point(0,1.28f,0),new Vector3(.13f,.16f,.13f),person.skin);
                Section(1.335f,1.45f,.096f,.11f,.16f,.155f,person.skin);
                Section(1.45f,1.61f,.16f,.155f,.16f,.154f,person.skin);
                Box(Point(0,1.51f,-.105f),new Vector3(.255f,.235f,.11f),hair);
                Color cap=index%3==0 ? new Color(.86f,.12f,.13f) : dark;
                bool hat=index%3!=2;
                Section(1.58f,1.68f,.184f,.183f,.157f,.156f,hat?cap:hair);
                Section(1.68f,1.72f,.157f,.156f,.086f,.083f,hat?cap:hair);
                if(hat)
                {
                    Box(Point(0,1.59f,.176f),new Vector3(.31f,.025f,.16f),cap);
                    Box(Point(0,1.631f,.165f),new Vector3(.069f,.046f,.01f),Color.white);
                }
                if(index%4==1) Box(Point(0,1.5f,.146f),new Vector3(.275f,.066f,.025f),dark);
                foreach(float side in new[]{-1f,1f})
                    Box(Point(side*.061f,1.5f,.143f),new Vector3(.022f,.034f,.013f),dark);
                if(index%3==0)
                    Box(Point(0,1.415f,.134f),new Vector3(.056f,.052f,.018f),dark);
                else
                {
                    Box(Point(0,1.41f,.134f),new Vector3(.074f,.022f,.014f),dark);
                    for(int side=-1;side<=1;side+=2)
                        Box(Point(side*.042f,1.424f,.136f),new Vector3(.018f,.023f,.014f),dark);
                }
            }
        bodies.Bake("Rally spectators - bodies and faces", transform, material, false, false);
        var go = new GameObject("Rally spectators - animated cheering arms");
        go.transform.SetParent(transform,false);
        animatedMesh = new Mesh { name = "Batched articulated cheering arms" };
        animatedMesh.MarkDynamic();
        armFilter = go.AddComponent<MeshFilter>();
        armFilter.sharedMesh = animatedMesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        SetPose(0);
    }

    internal Mesh RestoreAnimation(AlpineEndlessRoad owner)
    {
        course = owner;
        animatedMesh = armFilter.mesh;
        animatedMesh.MarkDynamic();
        return animatedMesh;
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
                // Mix two-handed cheering with fist pumps and low, forward claps.
                int gesture=(int)person.phase%5;
                if (gesture==1)
                {
                    float clap=Mathf.Abs(Mathf.Sin(time*5+person.phase));
                    elbow=new Vector3(side*.32f,1.01f,.19f);
                    hand=new Vector3(side*(.067f+.145f*clap),1.26f,.36f);
                }
                else if (gesture==2 || gesture==3)
                {
                    if ((gesture==2)==(side<0))
                    {
                        elbow=new Vector3(side*.31f,.91f,.14f);
                        hand=new Vector3(side*.18f,1.06f,.37f);
                    }
                    else
                    {
                        elbow.y+=wave*.09f;
                        hand.y+=wave*.12f;
                        hand.x=side*.3f;
                    }
                }
                Vector3 Point(Vector3 p) => person.root+person.facing*p;
                Limb(arms,Point(shoulder),Point(elbow),.16f,person.shirt);
                Limb(arms,Point(elbow),Point(hand),.115f,person.skin);
                arms.Box(Point(hand),person.facing*Vector3.right,person.facing*Vector3.forward,
                    new Vector3(.13f,.16f,.12f),person.skin);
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
        Vector3 u=Vector3.Cross(f,r.normalized)*width*.5f;
        mesh.Quad(a-r-u,a+r-u,b+r-u,b-r-u,color*.8f);
        mesh.Quad(a+r-u,a+r+u,b+r+u,b+r-u,color);
        mesh.Quad(a+r+u,a-r+u,b-r+u,b+r+u,color);
        mesh.Quad(a-r+u,a-r-u,b-r-u,b-r+u,color*.9f);
    }
}
