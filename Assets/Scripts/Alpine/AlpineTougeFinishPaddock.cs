using System.Collections;
using TMPro;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    [Header("Touge finish paddock")]
    public GameObject[] finishDisplayCars;
    private Vector3 tougePaddockOrigin;
    private Quaternion tougePaddockRotation;
    public Transform FinishPaddock { get; private set; }
    public Vector3 PaddockPoint(Vector3 local) => tougePaddockOrigin + tougePaddockRotation * local;
    public Quaternion PaddockRotation => tougePaddockRotation;
    private static readonly Color PaddockInk = new Color(.055f, .065f, .085f);
    private static readonly Color PaddockSteel = new Color(.58f, .62f, .65f);
    private static readonly Color PaddockPaper = new Color(.94f, .92f, .83f);
    private static readonly Color PaddockRed = new Color(.72f, .12f, .16f);

    private void PrepareTougePaddockFrame()
    {
        var finish = SampleAtDistance(FinishDistance);
        tougePaddockOrigin = finish.position;
        tougePaddockRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(finish.forward, Vector3.up));
        FinishPaddock = null;
    }

    public bool InTougePaddock(Vector3 world, float padding = 0)
    {
        Vector3 p = Quaternion.Inverse(tougePaddockRotation) * (world - tougePaddockOrigin);
        float width = p.z < 0 ? 12 : 23;
        return p.z > -14 - padding && p.z < 41 + padding && Mathf.Abs(p.x) < width + padding;
    }

    private float TougePaddockGround(Vector3 point, float original, double nearestDistance, float clearance)
    {
        Vector3 p = Quaternion.Inverse(tougePaddockRotation) * (point - tougePaddockOrigin);
        float width = p.z < 0 ? 12 : 23;
        float outside = Mathf.Max(Mathf.Abs(p.x) - width, Mathf.Max(-14 - p.z, p.z - 41));
        // Taper the lake-facing edge before it reaches the waterline.
        float falloff = Mathf.Lerp(32, 10, Mathf.InverseLerp(0, 20, -p.x));
        float blend = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, falloff, outside));
        if (nearestDistance < FinishDistance - 60)
            blend *= Mathf.SmoothStep(0, 1, Mathf.InverseLerp(roadHalfWidth + VergeWidth, 22, clearance));
        float y = tougePaddockOrigin.y + .02f + Mathf.Pow(Mathf.Max(0, -p.z), 2) * .003f;
        return Mathf.Lerp(original, y, blend);
    }

    private IEnumerator BuildTougeFinishPaddockSteps(bool background)
    {
        var root = new GameObject("Touge Finish Paddock").transform;
        root.SetParent(generated, false);
        root.SetPositionAndRotation(tougePaddockOrigin, tougePaddockRotation);
        FinishPaddock = root;
        var floor = RentMesh();
        var paint = RentMesh();
        var props = RentMesh();
        var bright = RentMesh();
        try
        {
            Color asphalt = new Color(.46f, .465f, .48f);
            Quaternion inverse = Quaternion.Inverse(tougePaddockRotation);
            for (double d = FinishDistance - 14; d < FinishDistance; d += .5)
            {
                var a = SampleAtDistance(d);
                var b = SampleAtDistance(System.Math.Min(d + .5, FinishDistance));
                float wa = Mathf.Lerp(roadHalfWidth, 8.8f, Mathf.InverseLerp((float)FinishDistance - 14, (float)FinishDistance, (float)d));
                float wb = Mathf.Lerp(roadHalfWidth, 8.8f, Mathf.InverseLerp((float)FinishDistance - 14, (float)FinishDistance, (float)b.distance));
                Vector3 al = inverse * (a.position - a.Right * wa + Vector3.up * .134f - tougePaddockOrigin);
                Vector3 ar = inverse * (a.position + a.Right * wa + Vector3.up * .134f - tougePaddockOrigin);
                Vector3 bl = inverse * (b.position - b.Right * wb + Vector3.up * .134f - tougePaddockOrigin);
                Vector3 br = inverse * (b.position + b.Right * wb + Vector3.up * .134f - tougePaddockOrigin);
                floor.RoadQuad(al, bl, br, ar, Vector3.up, Vector3.up, asphalt, default, default, false);
            }
            floor.Quad(new Vector3(-8.8f, .134f, 0), new Vector3(-22, .134f, 8),
                new Vector3(22, .134f, 8), new Vector3(8.8f, .134f, 0), asphalt);
            floor.Quad(new Vector3(-22, .134f, 8), new Vector3(-22, .134f, 40),
                new Vector3(22, .134f, 40), new Vector3(22, .134f, 8), asphalt);
            for (int row = 0; row < 2; row++)
                for (int column = 0; column < 24; column++)
                    PadBox(paint, new Vector3(-6 + (column + .5f) * .5f, .143f, -.5f + row * .5f),
                        new Vector3(.5f, .008f, .5f), (row + column) % 2 == 0 ? PaddockPaper : PaddockInk);

            // Full-scale triangular truss, with a clear 12 m vehicle opening.
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 6.8f;
                PadCollider(root, "Finish gantry upright", new Vector3(x,2.9f,0),new Vector3(.9f,5.8f,.9f));
                PadBox(props, new Vector3(x, .4f, 0), new Vector3(1.25f, .8f, 1.3f), PaddockInk);
                for (int rail = -1; rail <= 1; rail += 2)
                    PadBeam(props, new Vector3(x + rail * .36f, .7f, 0),
                        new Vector3(x + rail * .36f, 5.8f, 0), .12f, PaddockSteel);
                for (float y = .8f; y < 5.7f; y += .7f)
                {
                    PadBeam(props, new Vector3(x - .36f, y, 0), new Vector3(x + .36f, y + .7f, 0), .075f, PaddockSteel);
                    PadBeam(props, new Vector3(x + .36f, y, 0), new Vector3(x - .36f, y + .7f, 0), .075f, PaddockSteel);
                }
                PadBox(props, new Vector3(x, 1.1f, -.25f), new Vector3(.72f, 1.5f, .5f), PaddockInk);
                foreach (float y in new[] { .72f, .95f, 1.18f, 1.41f })
                    PadBox(props, new Vector3(x, y, -.51f), new Vector3(.56f, .16f, .025f),
                        y < 1 ? new Color(.96f, .63f, .10f) : PaddockPaper);
            }
            for (int rail = 0; rail < 2; rail++)
                PadBeam(props, new Vector3(-7.15f, 5.2f + rail * .65f, 0), new Vector3(7.15f, 5.2f + rail * .65f, 0),
                    .13f, PaddockSteel);
            for (float x = -7; x < 7; x += .8f)
            {
                PadBeam(props, new Vector3(x, 5.2f, 0), new Vector3(x + .8f, 5.85f, 0), .07f, PaddockSteel);
                PadBeam(props, new Vector3(x, 5.85f, 0), new Vector3(x + .8f, 5.2f, 0), .07f, PaddockSteel);
            }
            PadBox(props, new Vector3(0, 4.83f, -.1f), new Vector3(12.4f, 1.45f, .18f), new Color(.21f,.23f,.28f));
            PaddockLabel(root, "FINISH", new Vector3(0, 4.83f, -.21f), new Vector2(8, 1.4f), 18);
            foreach (float x in new[] { -4.85f, 4.85f })
            {
                CheckerPanel(bright, new Vector3(x, 4.83f, -.205f), 3, .24f);
                props.Quad(new Vector3(x + 1.08f, 5.4f, -.22f), new Vector3(x + 1.55f, 5.4f, -.22f),
                    new Vector3(x + .92f, 4.25f, -.22f), new Vector3(x + .64f, 4.25f, -.22f), PaddockRed);
            }
            foreach (float x in new[] { -4.2f, 4.2f }) PaddockLamp(props, bright, new Vector3(x, 5.85f, .2f), 0);
            foreach (var p in new[] { new Vector3(-18, 0, 13), new Vector3(18, 0, 29), new Vector3(4, 0, 36) })
                PaddockLamp(props, bright, p, 6.3f);

            // Spectator terraces/fences: all crowd stays outside the approach.
            PadBox(props, new Vector3(-10, .18f, -1.5f), new Vector3(5.7f, .36f, 15), new Color(.56f, .56f, .51f));
            PadBox(props, new Vector3(-11, .55f, -1.5f), new Vector3(2.5f, 1.1f, 15), new Color(.48f, .49f, .46f));
            PadBox(props, new Vector3(9.35f,.1f,-2),new Vector3(3,.6f,12),new Color(.56f,.56f,.51f));
            PadCollider(root,"Left spectator terrace",new Vector3(-10,.18f,-1.5f),new Vector3(5.7f,.36f,15));
            PadCollider(root,"Upper spectator terrace",new Vector3(-11,.55f,-1.5f),new Vector3(2.5f,1.1f,15));
            PadCollider(root,"Right spectator terrace",new Vector3(9.35f,.1f,-2),new Vector3(3,.6f,12));
            PaddockFence(props, new Vector3(-7.6f, .35f, -9), new Vector3(-7.6f, .35f, 6), 1.05f);
            PaddockFence(props, new Vector3(-10, 1.1f, -9), new Vector3(-10, 1.1f, 6), .95f);
            PaddockFence(props, new Vector3(7.8f, .13f, -8), new Vector3(7.8f, .13f, 4), .95f);
            PadCollider(root, "Left crowd safety barrier", new Vector3(-7.75f, .85f, -1.5f), new Vector3(.32f, 1.4f, 15));
            PadCollider(root, "Right crowd safety barrier", new Vector3(7.95f, .7f, -2), new Vector3(.32f, 1.4f, 12));
            for (int i = 0; i < 5; i++)
                PadBox(props, new Vector3(-6.6f, .43f, -11 + i * 1.9f), new Vector3(.65f, .7f, 1.75f),
                    i % 2 == 0 ? PaddockRed : PaddockPaper);
            PadCollider(root,"Finish approach safety blocks",new Vector3(-6.6f,.43f,-7.2f),new Vector3(.65f,.7f,9.5f));
            var crowd = new GameObject("Cheering rally spectators").AddComponent<TougeFinishCrowd>();
            crowd.transform.SetParent(root, false);
            crowd.Initialize(PropMaterial, this);

            PaddockTent(props, new Vector3(-15, .14f, 7), 5.8f, 5.2f, PaddockRed);
            PaddockTent(props, new Vector3(-10, .14f, 19), 4.5f, 4.7f, new Color(.25f, .28f, .35f));
            PaddockShelter(props, new Vector3(-1, .14f, 33), 32, 8);
            PaddockOffice(props, bright, root);
            for (int i = 0; i < 7; i++)
            {
                float x = i < 3 ? -16 + i * 4.1f : -13 + (i - 3) * 8.5f;
                float z = i < 3 ? 14 : 33;
                ParkingBay(paint, x, z, i < 3 ? 3.8f : 4.5f);
            }
            ParkingBay(paint, 15, 7, 4.5f);
            for (int i = 0; i < 6; i++)
                PaddockFlag(props, bright, new Vector3(i % 2 == 0 ? -12.6f : 11.3f, .14f,
                    -8 + i * 7), i * .2f);
            foreach (var p in new[] { new Vector3(-6, .14f, 5), new Vector3(-18, .14f, 22),
                new Vector3(8, .14f, 22), new Vector3(19, .14f, 33) })
            {
                for (int tire = 0; tire < 3; tire++) PaddockTire(props, p + Vector3.up * tire * .26f);
            }
            foreach (var p in new[] { new Vector3(-5.5f, .14f, 5), new Vector3(5.5f, .14f, 5),
                new Vector3(-5, .14f, 24), new Vector3(7, .14f, 27), new Vector3(13, .14f, 15) })
                PaddockCone(props, p);
            PaddockFence(props, new Vector3(-22, .14f, 8), new Vector3(-22, .14f, 40), 1.1f);
            PaddockFence(props, new Vector3(-22, .14f, 40), new Vector3(22, .14f, 40), 1.1f);
            PaddockFence(props, new Vector3(22, .14f, 8), new Vector3(22, .14f, 40), 1.1f);
            PadCollider(root, "Paddock left perimeter", new Vector3(-22.2f, .65f, 24), new Vector3(.3f, 1.3f, 32));
            PadCollider(root, "Paddock right perimeter", new Vector3(22.2f, .65f, 24), new Vector3(.3f, 1.3f, 32));
            PadCollider(root, "Paddock back perimeter", new Vector3(0, .65f, 40.2f), new Vector3(44.5f, 1.3f, .3f));

            foreach (var step in Steps(floor.BakeSteps("Finish Paddock Asphalt", root, asphaltMaterial, true, true,
                background, tireSurface: TireEffectSurface.Kind.Road))) yield return step;
            foreach (var step in Steps(paint.BakeSteps("Finish checker and parking bays", root, paintMaterial, false, false))) yield return step;
            foreach (var step in Steps(props.BakeSteps("Finish Rally Architecture", root, PropMaterial, false, true,
                maximumUploadVertices: 12288))) yield return step;
            foreach (var step in Steps(bright.BakeSteps("Finish lamps and graphics", root, InkMaterial, false, false))) yield return step;
            SetFlag(root.Find("Finish lamps and graphics"), "_SceneUnlit", 1);
            SetFlag(root, "_OutlinePixels", 0);
            SetFlag(root, "_DetailedGround", 0);
            PlaceFinishDisplayCars(root);
            foreach (var step in Steps(RegisterSurfaceContactSteps(root.gameObject))) yield return step;
        }
        finally { ReturnMesh(bright); ReturnMesh(props); ReturnMesh(paint); ReturnMesh(floor); }
    }

    private void PlaceFinishDisplayCars(Transform root)
    {
        if (finishDisplayCars == null) return;
        Vector3[] bays = { new Vector3(-16, 0, 14), new Vector3(-11.9f, 0, 14), new Vector3(-7.8f, 0, 14),
            new Vector3(-13, 0, 33), new Vector3(-4.5f, 0, 33), new Vector3(15, 0, 7) };
        for (int i = 0; i < finishDisplayCars.Length && i < bays.Length; i++)
        {
            if (!finishDisplayCars[i]) continue;
            var car = Instantiate(finishDisplayCars[i], root, false);
            var display = car.GetComponent<TougeParkedCar>();
            Vector3 p = bays[i]; p.y = .15f + (display ? display.groundOffset : 0);
            car.transform.SetLocalPositionAndRotation(p, Quaternion.Euler(0, i == 5 ? -15 : 180, 0));
            car.name = "Parked widebody - " + finishDisplayCars[i].name;
            car.SetActive(true);
        }
    }

    private void PaddockLabel(Transform parent, string text, Vector3 position, Vector2 size, float fontSize)
    {
        var label = new GameObject(text + " sign").AddComponent<TextMeshPro>();
        label.transform.SetParent(parent, false);
        label.transform.localPosition = position;
        var run = GetComponent<TougeDownhillRun>();
        if (run && run.labelFont) label.font = run.labelFont;
        label.text = text; label.color = PaddockPaper;
        label.fontSize = fontSize; label.alignment = TextAlignmentOptions.Center;
        label.fontStyle = FontStyles.Normal; // The UI source face is already ExtraBold Italic.
        label.rectTransform.sizeDelta = size;
        label.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private static void PadBox(AlpineMesh mesh, Vector3 p, Vector3 size, Color color) =>
        mesh.Box(p, Vector3.right, Vector3.forward, size, color, true);

    private static void PadCollider(Transform parent, string name, Vector3 p, Vector3 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false); go.transform.localPosition = p;
        go.AddComponent<BoxCollider>().size = size;
    }

    private static void PadBeam(AlpineMesh mesh, Vector3 a, Vector3 b, float width, Color color)
    {
        Vector3 f = (b - a).normalized;
        Vector3 r = Vector3.Cross(f, Mathf.Abs(f.y) > .95f ? Vector3.forward : Vector3.up).normalized * width * .5f;
        Vector3 u = Vector3.Cross(r.normalized, f) * width * .5f;
        mesh.Quad(a-r-u, a+r-u, b+r-u, b-r-u, color);
        mesh.Quad(a+r-u, a+r+u, b+r+u, b+r-u, color * .9f);
        mesh.Quad(a+r+u, a-r+u, b-r+u, b+r+u, color);
        mesh.Quad(a-r+u, a-r-u, b-r-u, b-r+u, color * .85f);
    }

    private static void CheckerPanel(AlpineMesh mesh, Vector3 center, int count, float cell)
    {
        for (int x = 0; x < count; x++)
            for (int y = 0; y < count; y++)
                if ((x + y) % 2 == 0)
                    PadBox(mesh, center + new Vector3((x - (count-1)*.5f)*cell, (y-(count-1)*.5f)*cell, 0),
                        new Vector3(cell, cell, .025f), PaddockPaper);
    }

    private static void ParkingBay(AlpineMesh mesh, float x, float z, float width)
    {
        for (int side = -1; side <= 1; side += 2)
            PadBox(mesh, new Vector3(x + side * width * .5f, .144f, z), new Vector3(.07f, .008f, 5.6f), PaddockPaper);
        PadBox(mesh, new Vector3(x, .144f, z + 2.8f), new Vector3(width, .008f, .07f), PaddockPaper);
    }

    private static void PaddockFence(AlpineMesh mesh, Vector3 a, Vector3 b, float height)
    {
        float length = Vector3.Distance(a, b);
        Vector3 f = (b-a).normalized;
        for (float d = 0; d <= length; d += .5f)
            PadBeam(mesh, a + f*d, a + f*d + Vector3.up*height, d % 2 < .1f ? .065f : .035f, PaddockInk);
        foreach (float y in new[] { .12f, height })
            PadBeam(mesh, a + Vector3.up*y, b + Vector3.up*y, .075f, PaddockInk);
    }

    private static void PaddockLamp(AlpineMesh mesh, AlpineMesh light, Vector3 p, float height)
    {
        if (height > 0) PadBox(mesh, p + Vector3.up * height * .5f, new Vector3(.12f, height, .12f), PaddockInk);
        for (int side = -1; side <= 1; side += 2)
        {
            PadBox(mesh, p + new Vector3(side*.28f, height+.25f, 0), new Vector3(.53f, .5f, .18f), PaddockInk);
            PadBox(light, p + new Vector3(side*.28f, height+.25f, -.1f), new Vector3(.40f, .36f, .025f),
                new Color(1, .91f, .65f));
        }
    }

    private static void PaddockTent(AlpineMesh mesh, Vector3 p, float width, float depth, Color roof)
    {
        foreach (float x in new[] { -width*.5f, width*.5f })
            foreach (float z in new[] { -depth*.5f, depth*.5f })
                PadBox(mesh, p + new Vector3(x, 1.15f, z), new Vector3(.07f, 2.3f, .07f), PaddockInk);
        Vector3 peak = p + Vector3.up * 3.25f;
        Vector3[] corners = { p+new Vector3(-width*.56f,2.3f,-depth*.56f),
            p+new Vector3(width*.56f,2.3f,-depth*.56f), p+new Vector3(width*.56f,2.3f,depth*.56f),
            p+new Vector3(-width*.56f,2.3f,depth*.56f) };
        for (int i = 0; i < 4; i++)
        {
            mesh.Triangle(corners[i], peak, corners[(i+1)%4], roof * (i%2 == 0 ? 1 : .85f));
            PadBeam(mesh, corners[i], corners[(i+1)%4], .12f, roof * .75f);
        }
        PadBox(mesh, p + new Vector3(0,.75f,1), new Vector3(width*.7f,.15f,1), new Color(.48f,.33f,.25f));
    }

    private static void PaddockShelter(AlpineMesh mesh, Vector3 p, float width, float depth)
    {
        for (float x = -width*.5f; x <= width*.5f; x += width/6)
            foreach (float z in new[] { -depth*.5f, depth*.5f })
                PadBox(mesh, p + new Vector3(x,1.65f,z), new Vector3(.12f,3.3f,.12f), PaddockInk);
        PadBox(mesh, p+new Vector3(0,3.35f,0), new Vector3(width+.6f,.16f,depth+.7f), new Color(.21f,.25f,.32f));
        PadBox(mesh, p+new Vector3(0,3.05f,-depth*.5f), new Vector3(width,.28f,.10f), PaddockInk);
    }

    private void PaddockOffice(AlpineMesh mesh, AlpineMesh light, Transform root)
    {
        Color timber = new Color(.49f,.34f,.25f), glass = new Color(.37f,.50f,.60f);
        PadBox(mesh, new Vector3(17,1.65f,20), new Vector3(7,3,5), timber);
        for (float y=.3f; y<3.1f; y+=.28f)
            PadBeam(mesh,new Vector3(13.5f,y,17.47f),new Vector3(20.5f,y,17.47f),.025f,timber*.7f);
        PadBox(mesh, new Vector3(15,1.4f,17.42f), new Vector3(1.1f,2.5f,.13f), PaddockInk);
        PadBox(mesh, new Vector3(15,1.7f,17.33f), new Vector3(.72f,1.5f,.05f), glass);
        foreach(float x in new[]{17.2f,18.6f})
        {
            PadBox(mesh,new Vector3(x,1.8f,17.38f),new Vector3(1.25f,1.25f,.14f),PaddockPaper);
            PadBox(mesh,new Vector3(x,1.8f,17.29f),new Vector3(1.08f,1.08f,.04f),glass);
            PadBeam(mesh,new Vector3(x-.47f,1.3f,17.25f),new Vector3(x+.4f,2.3f,17.25f),.045f,new Color(.65f,.72f,.74f));
        }
        PadBox(mesh, new Vector3(17,3.25f,20), new Vector3(7.8f,.22f,6), new Color(.20f,.24f,.30f));
        PadBox(light,new Vector3(15,2.9f,17.2f),new Vector3(.65f,.13f,.1f),new Color(1,.87f,.59f));
        PadCollider(root,"Pit office collision",new Vector3(17,1.65f,20),new Vector3(7,3,5));
        foreach(float x in new[]{12.4f,21.2f})
        {
            PadBox(mesh,new Vector3(x,1.05f,18.1f),new Vector3(.9f,1.85f,.75f),
                x>20?PaddockRed:new Color(.47f,.58f,.65f));
            PadBox(mesh,new Vector3(x,1.3f,17.7f),new Vector3(.6f,1.05f,.05f),glass);
        }
        PadBox(mesh,new Vector3(10.6f,1.6f,-2),new Vector3(2.2f,1.25f,.15f),PaddockInk);
        PadBox(mesh,new Vector3(10.6f,.65f,-1.9f),new Vector3(.12f,1.3f,.12f),PaddockSteel);
        PaddockLabel(root,"P  →",new Vector3(10.6f,1.6f,-2.1f),new Vector2(2.1f,1.1f),6);
    }

    private static void PaddockFlag(AlpineMesh mesh, AlpineMesh bright, Vector3 p, float phase)
    {
        PadBox(mesh,p+Vector3.up*2.6f,new Vector3(.055f,5.2f,.055f),PaddockInk);
        Vector3 a=p+new Vector3(.02f,1.6f,0),b=p+new Vector3(.95f,2.1f,.05f),
            c=p+new Vector3(.8f,4.2f,.05f),d=p+new Vector3(.02f,5.2f,0);
        mesh.Quad(a,b,c,d,PaddockInk);mesh.Quad(d,c,b,a,PaddockInk);
        CheckerPanel(bright,p+new Vector3(.43f,3.65f,-.03f),3,.17f);
        mesh.Triangle(p+new Vector3(.15f,2,-.03f),p+new Vector3(.78f,2.35f,-.03f),
            p+new Vector3(.8f,2.8f,-.03f),PaddockRed);
    }

    private static void PaddockCone(AlpineMesh mesh, Vector3 p)
    {
        PadBox(mesh,p+Vector3.up*.035f,new Vector3(.46f,.07f,.46f),PaddockInk);
        for(int i=0;i<8;i++)
        {
            float a=i*Mathf.PI*.25f,b=(i+1)*Mathf.PI*.25f;
            Vector3 v=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)),w=new Vector3(Mathf.Cos(b),0,Mathf.Sin(b));
            foreach(var band in new[]{new Vector2(.06f,.26f),new Vector2(.26f,.38f),new Vector2(.38f,.58f)})
            {
                float r0=Mathf.Lerp(.2f,.035f,band.x/.58f),r1=Mathf.Lerp(.2f,.035f,band.y/.58f);
                mesh.Quad(p+v*r0+Vector3.up*band.x,p+w*r0+Vector3.up*band.x,
                    p+w*r1+Vector3.up*band.y,p+v*r1+Vector3.up*band.y,
                    band.x>.25f&&band.x<.3f?PaddockPaper:new Color(.92f,.25f,.1f));
            }
        }
    }

    private static void PaddockTire(AlpineMesh mesh, Vector3 p)
    {
        for(int i=0;i<12;i++)
        {
            float a=i*Mathf.PI/6,b=(i+1)*Mathf.PI/6;
            Vector3 v=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)),w=new Vector3(Mathf.Cos(b),0,Mathf.Sin(b));
            mesh.Quad(p+v*.43f,p+w*.43f,p+w*.43f+Vector3.up*.25f,p+v*.43f+Vector3.up*.25f,PaddockInk);
            mesh.Quad(p+v*.43f+Vector3.up*.25f,p+w*.43f+Vector3.up*.25f,
                p+w*.23f+Vector3.up*.25f,p+v*.23f+Vector3.up*.25f,new Color(.16f,.17f,.18f));
        }
    }
}
