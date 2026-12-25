using System.Collections;
using TMPro;
using UnityEngine;

public sealed partial class AlpineEndlessRoad
{
    [Header("Touge finish paddock")]
    public Material finishFlagMaterial;
    public Mesh finishWall, finishPier, finishDownpipe, finishSconce;
    public GameObject[] finishDisplayCars;
    private Vector3 tougePaddockOrigin;
    private Quaternion tougePaddockRotation;
    private int finishApproachIndex;
    private double FinishApproachStart => path.Samples[finishApproachIndex].distance;
    private const float GateHalfWidth = 8.8f;
    private const float PaddockPaintLift = .001f;
    private const float PaddockPaintHeight = AsphaltHeight + PaddockPaintLift;
    private float FinishApproachWidth(double distance) => Mathf.Lerp(roadHalfWidth, GateHalfWidth,
        (float)((distance-FinishApproachStart)/(FinishDistance-FinishApproachStart)));
    public Transform FinishPaddock { get; private set; }
    public Vector3 PaddockPoint(Vector3 local) => tougePaddockOrigin + tougePaddockRotation * local;
    public Quaternion PaddockRotation => tougePaddockRotation;
    private static readonly Color PaddockInk = new Color32(28, 34, 49, 255);
    private static readonly Color PaddockSteel = new Color32(155, 169, 183, 255);
    private static readonly Color PaddockPaper = new Color32(250, 246, 226, 255);
    private static readonly Color PaddockRed = new Color32(234, 34, 55, 255);
    private static readonly Color PaddockNavy = new Color32(49, 64, 86, 255);
    private static readonly Color PaddockGold = new Color32(255, 170, 55, 255);

    private void PrepareTougePaddockFrame()
    {
        // Share an exact spline knot with the final road chunk, including
        // the grade and bank at both ends of the join.
        finishApproachIndex = path.Samples.Count - 2;
        while (finishApproachIndex > 0 && path.Samples[finishApproachIndex-1].distance >= FinishDistance-14)
            finishApproachIndex--;
        var finish = SampleAtDistance(FinishDistance);
        tougePaddockOrigin = finish.position;
        tougePaddockRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(finish.forward, Vector3.up));
        FinishPaddock = null;
    }

    // The asphalt, shoulder and terrain cut share the same cross-sections.
    // Ease the last bit of descent and banking out before the front wheels
    // reach the checker, then keep the full gate and parking aisle level.
    private AlpineRoadPath.Sample FinishSection(AlpineRoadPath.Sample sample)
    {
        if (sample.distance >= FinishDistance)
        {
            sample.distance = FinishDistance;
            sample.position = tougePaddockOrigin;
            sample.forward = tougePaddockRotation * Vector3.forward;
            sample.crossfall = 0;
            return sample;
        }
        float remaining = (float)(FinishDistance - sample.distance);
        float t = Mathf.InverseLerp(2.5f, 8, remaining);
        float scale = Mathf.SmoothStep(0, 1, t);
        float height = sample.position.y - tougePaddockOrigin.y;
        sample.position.y = tougePaddockOrigin.y + height * scale;
        sample.forward.y = sample.forward.y * scale - height * (6 * t * (1 - t) / 5.5f);
        sample.forward.Normalize();
        sample.crossfall *= scale;
        return sample;
    }

    private void FinishApproach(AlpineMesh floor, AlpineMesh paint, Color asphalt)
    {
        Quaternion inverse = Quaternion.Inverse(tougePaddockRotation);
        Vector3 Point(AlpineRoadPath.Sample sample, float x) =>
            inverse * (sample.position - tougePaddockOrigin + sample.Right*x) + Vector3.up*AsphaltHeight;
        const int subdivisions = AlpineRoadPath.SurfaceSubdivisions;
        var a = path.SmoothSample(finishApproachIndex,0);
        Vector3 left = Point(a,-roadHalfWidth), right = Point(a,roadHalfWidth);
        Vector3 normal = inverse*a.Normal;
        for (int section=finishApproachIndex*subdivisions+1; a.distance < FinishDistance; section++)
        {
            var b = FinishSection(path.SmoothSample(section/subdivisions,(section%subdivisions)/(float)subdivisions));
            float width = FinishApproachWidth(b.distance);
            Vector3 nextLeft = Point(b,-width), nextRight = Point(b,width);
            Vector3 nextNormal = inverse*b.Normal;
            int begin = floor.VertexCount;
            floor.RoadQuad(left,nextLeft,nextRight,right,normal,nextNormal,asphalt,default,default,false);
            // Trim each edge line in gate space so neither overlaps the red border.
            const float stop = -1.055f;
            for (int side=-1;side<=1;side+=2)
            {
                float x = (roadHalfWidth-.17f)*side;
                Vector3 p=Point(a,x-.045f), q=Point(b,x-.045f);
                Vector3 r=Point(b,x+.045f), s=Point(a,x+.045f);
                if (p.z >= stop && s.z >= stop) continue;
                if (q.z > stop) q = Vector3.Lerp(p,q,Mathf.InverseLerp(p.z,q.z,stop));
                if (r.z > stop) r = Vector3.Lerp(s,r,Mathf.InverseLerp(s.z,r.z,stop));
                paint.OverlayTriangle(floor,begin,floor.VertexCount,p,q,r,PaddockPaper,PaddockPaintLift);
                paint.OverlayTriangle(floor,begin,floor.VertexCount,p,r,s,PaddockPaper,PaddockPaintLift);
            }
            left=nextLeft; right=nextRight; normal=nextNormal; a=b;
        }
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
        props.UsePanelUVs = true;
        var bright = RentMesh();
        try
        {
            Color asphalt = new Color(.46f, .465f, .48f);
            FinishApproach(floor,paint,asphalt);
            // Reach full width before the first bay and the feet of the pit tent.
            const float apronStart = 3.5f;
            floor.Quad(new Vector3(-GateHalfWidth, AsphaltHeight, 0), new Vector3(-22, AsphaltHeight, apronStart),
                new Vector3(22, AsphaltHeight, apronStart), new Vector3(GateHalfWidth, AsphaltHeight, 0), asphalt);
            floor.Quad(new Vector3(-22, AsphaltHeight, apronStart), new Vector3(-22, AsphaltHeight, 40),
                new Vector3(22, AsphaltHeight, 40), new Vector3(22, AsphaltHeight, apronStart), asphalt);
            FinishStripe(paint);
            FinishPortal(root, props, bright);
            yield return null;
            SpectatorStand(root, props, bright, -1);
            SpectatorStand(root, props, bright, 1);
            var crowd = new GameObject("Cheering rally spectators").AddComponent<TougeFinishCrowd>();
            crowd.transform.SetParent(root, false);
            crowd.Initialize(PropMaterial, this);

            yield return null;
            PaddockTent(props, new Vector3(-16, .14f, 8), 5.3f, 4.7f, PaddockRed);
            PaddockTent(props, new Vector3(-12, .14f, 20), 5.3f, 4.7f, PaddockNavy);
            PaddockShelter(root, props, bright);
            PaddockOffice(props, bright, root);
            ParkingMarkings(paint, props);
            yield return null;
            PaddockFlags(root, props);
            Floodlight(root, props, bright, new Vector3(-20, .134f, 12), 8, -32);
            Floodlight(root, props, bright, new Vector3(20, .134f, 28), 9, 42);
            Floodlight(root, props, bright, new Vector3(1, .134f, 38), 8, 0);
            foreach (var p in new[] { new Vector3(-6, .14f, 5), new Vector3(-18, .14f, 22),
                new Vector3(8, .14f, 22), new Vector3(19, .14f, 33) })
            {
                for (int tire = 0; tire < 3; tire++) PaddockTire(props, p + Vector3.up * tire * .26f);
            }
            foreach (var p in new[] { new Vector3(-5.5f, .14f, 5), new Vector3(5.5f, .14f, 5),
                new Vector3(-5, .14f, 24), new Vector3(7, .14f, 27), new Vector3(13, .14f, 15) })
                PaddockCone(props, p);
            yield return null;
#if UNITY_EDITOR
            if (!finishWall || !finishPier || !finishDownpipe || !finishSconce)
                BindFinishWallMeshes();
#endif
            ParkingWall(root, new Vector3(-22, .134f, apronStart), Vector3.forward, 40-apronStart, true);
            yield return null;
            ParkingWall(root, new Vector3(-22, .134f, 40), Vector3.right, 44, false);
            yield return null;
            ParkingWall(root, new Vector3(22, .134f, 40), Vector3.back, 40-apronStart, false, endPier:true);
            for (int side=-1; side<=1; side+=2)
            {
                float span = side<0 ? 9.7f : 10.7f;
                yield return null;
                ParkingWall(root, new Vector3(side<0 ? -22+span : 22, .134f, apronStart), Vector3.left, span, true,
                    startPier:side<0, endPier:side>0);
                PadCollider(root, "Paddock side wall", new Vector3(side*22, .65f, (40+apronStart)*.5f),
                    new Vector3(.3f, 1.3f, 40-apronStart));
                PadCollider(root, "Paddock return wall", new Vector3(side*(22-span*.5f), .53f, apronStart),
                    new Vector3(span, .8f, .3f));
            }
            PadCollider(root, "Paddock back perimeter", new Vector3(0, .8f, 40), new Vector3(44.3f, 1.4f, .3f));

            foreach (var step in Steps(floor.BakeSteps("Finish Paddock Asphalt", root, asphaltMaterial, true, true,
                background, tireSurface: TireEffectSurface.Kind.Road))) yield return step;
            foreach (var step in Steps(paint.BakeSteps("Finish checker and parking bays", root, paintMaterial, false, false))) yield return step;
            SetFlag(root.Find("Finish checker and parking bays"), "_FinishPaint", 1);
            foreach (var step in Steps(props.BakeSteps("Finish Rally Architecture", root, tougeMapleMaterial, false, true,
                maximumUploadVertices: 12288))) yield return step;
            SetFlag(root.Find("Finish Rally Architecture"), "_PaddockInk", 1.3f);
            foreach (var step in Steps(bright.BakeSteps("Finish lamps and graphics", root, InkMaterial, false, false))) yield return step;
            SetFlag(root.Find("Finish lamps and graphics"), "_SceneUnlit", 1);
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
            display.ConfigureDisplayRange();
            car.SetActive(true);
        }
    }

    private void PaddockLabel(Transform parent, string text, Vector3 position, Vector2 size, float fontSize, float yaw = 0)
    {
        var label = new GameObject(text + " sign").AddComponent<TextMeshPro>();
        label.transform.SetParent(parent, false);
        label.transform.localPosition = position;
        label.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        var run = GetComponent<TougeDownhillRun>();
        if (run && run.labelFont) label.font = run.labelFont;
        label.text = text; label.color = PaddockPaper;
        label.fontSize = fontSize; label.alignment = TextAlignmentOptions.Center;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.fontStyle = FontStyles.Normal; // The UI source face is already ExtraBold Italic.
        label.rectTransform.sizeDelta = size;
        label.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private static void PadBox(AlpineMesh mesh, Vector3 p, Vector3 size, Color color) =>
        mesh.Box(p, Vector3.right, Vector3.forward, size, color);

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
        Vector3 u = Vector3.Cross(f, r.normalized) * width * .5f;
        mesh.Quad(a-r-u, a+r-u, b+r-u, b-r-u, color);
        mesh.Quad(a+r-u, a+r+u, b+r+u, b+r-u, color * .9f);
        mesh.Quad(a+r+u, a-r+u, b-r+u, b+r+u, color);
        mesh.Quad(a-r+u, a-r-u, b-r-u, b-r+u, color * .85f);
        mesh.Quad(a-r-u, a-r+u, a+r+u, a+r-u, color);
        mesh.Quad(b-r-u, b+r-u, b+r+u, b-r+u, color);
    }

    private static void PaddockTent(AlpineMesh mesh, Vector3 p, float width, float depth, Color roof)
    {
        foreach (float x in new[] { -width*.5f, width*.5f })
            foreach (float z in new[] { -depth*.5f, depth*.5f })
                PadBox(mesh, p + new Vector3(x, 1.15f, z), new Vector3(.07f, 2.3f, .07f), PaddockInk);
        Vector3 peak = p + Vector3.up * 3.35f;
        Vector3[] corners = { p+new Vector3(-width*.56f,2.3f,-depth*.56f),
            p+new Vector3(width*.56f,2.3f,-depth*.56f), p+new Vector3(width*.56f,2.3f,depth*.56f),
            p+new Vector3(-width*.56f,2.3f,depth*.56f) };
        for (int i = 0; i < 4; i++)
        {
            Vector3 a = corners[i], b = corners[(i+1)%4];
            // Sakura Parking lights both sides of one sheet. The perimeter
            // edge is opposite the peak; separate beams describe the seams.
            mesh.Triangle(peak, b, a, roof);
            PadBeam(mesh, a, peak, .045f, PaddockPaper);
            PadBeam(mesh, a, b, .21f, roof);
            PadBeam(mesh, a - Vector3.up*.12f, b - Vector3.up*.12f, .06f, PaddockPaper);
        }
        PadBox(mesh, p + new Vector3(0,.75f,1), new Vector3(width*.7f,.15f,1), new Color(.48f,.33f,.25f));
        foreach (int side in new[]{-1,1})
            PadBox(mesh, p + new Vector3(side*width*.29f,.34f,1), new Vector3(.1f,.68f,.85f), PaddockNavy);
    }

    private void PaddockOffice(AlpineMesh mesh, AlpineMesh light, Transform root)
    {
        if (Application.isPlaying)
            GetComponent<WeatherManager>()?.RegisterLamp(root, WeatherManager.LampKind.Porch,
                new Vector3(15,2.8f,17), Vector3.down + Vector3.back * .45f);
        Color timber = new Color(.49f,.34f,.25f), glass = new Color(.37f,.50f,.60f);
        void Window(Vector3 position, Vector3 size)
        {
            int first = mesh.VertexCount;
            PadBox(mesh, position, size, glass);
            mesh.SetPanelFinish(first, 239);
        }
        PadBox(mesh, new Vector3(17,1.65f,20), new Vector3(7,3,5), timber);
        for (float y=.3f; y<3.1f; y+=.28f)
            PadBeam(mesh,new Vector3(13.5f,y,17.47f),new Vector3(20.5f,y,17.47f),.025f,timber*.7f);
        PadBox(mesh, new Vector3(15,1.4f,17.42f), new Vector3(1.1f,2.5f,.13f), PaddockInk);
        Window(new Vector3(15,1.7f,17.33f), new Vector3(.72f,1.5f,.05f));
        PadBox(mesh, new Vector3(15.45f,1.15f,17.31f), new Vector3(.045f,.32f,.09f), PaddockSteel);
        PadBox(mesh, new Vector3(17.9f,1.14f,17.29f), new Vector3(3,.08f,.42f), PaddockNavy);
        PadBox(mesh, new Vector3(13.46f,1.8f,20), new Vector3(.14f,1.25f,3.7f), PaddockPaper);
        for(int i=-1;i<=1;i++)
            Window(new Vector3(13.37f,1.8f,20+i*1.2f),new Vector3(.06f,1.08f,1.11f));
        foreach(float x in new[]{17.2f,18.6f})
        {
            PadBox(mesh,new Vector3(x,1.8f,17.38f),new Vector3(1.25f,1.25f,.14f),PaddockPaper);
            Window(new Vector3(x,1.8f,17.29f),new Vector3(1.08f,1.08f,.04f));
            PadBeam(mesh,new Vector3(x-.47f,1.3f,17.25f),new Vector3(x+.4f,2.3f,17.25f),.045f,new Color(.65f,.72f,.74f));
        }
        PadBox(mesh, new Vector3(17,3.25f,20), new Vector3(7.8f,.22f,6), new Color(.20f,.24f,.30f));
        PadBox(light,new Vector3(15,2.9f,17.2f),new Vector3(.65f,.13f,.1f),new Color(1,.87f,.59f));
        PadCollider(root,"Pit office collision",new Vector3(17,1.65f,20),new Vector3(7,3,5));
        foreach(float x in new[]{12.4f,21.2f})
        {
            PadBox(mesh,new Vector3(x,1.05f,18.1f),new Vector3(.9f,1.85f,.75f),
                x>20?PaddockRed:new Color(.47f,.58f,.65f));
            PadCollider(root,"Pit vending machine",new Vector3(x,1.05f,18.1f),new Vector3(.9f,1.85f,.75f));
            PadBox(mesh,new Vector3(x,1.42f,17.7f),new Vector3(.78f,.85f,.06f),PaddockNavy);
            PadBox(mesh,new Vector3(x,.5f,17.7f),new Vector3(.58f,.2f,.065f),PaddockInk);
            for(int row=0;row<3;row++)
            {
                float y=1.1f+row*.265f;
                PadBox(light,new Vector3(x,y,17.65f),new Vector3(.72f,.04f,.055f),PaddockPaper);
                for(int col=0;col<5;col++)
                    PadBox(mesh,new Vector3(x+(col-2)*.14f,y+.105f,17.65f),new Vector3(.09f,.15f,.07f),
                        (row+col)%3==0 ? PaddockRed : col%2==0 ? PaddockGold : PaddockSteel);
            }
        }
        PadBox(mesh,new Vector3(17,3.07f,17.11f),new Vector3(7.8f,.45f,.22f),PaddockNavy);
        PadBox(mesh,new Vector3(17,3.32f,17.08f),new Vector3(7.85f,.09f,.32f),PaddockRed);
        PaddockLabel(root,"RACE CONTROL",new Vector3(17,3.07f,16.98f),new Vector2(5,.44f),4.5f);
        PadBox(mesh,new Vector3(12.4f,2.64f,18.1f),new Vector3(.09f,1.4f,.09f),PaddockSteel);
        PadBox(mesh,new Vector3(12.4f,3.08f,18.03f),new Vector3(1,1,.12f),new Color(.12f,.34f,.65f));
        PaddockLabel(root,"P",new Vector3(12.4f,3.08f,17.95f),Vector2.one,10);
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
                mesh.Quad(p+v*r0+Vector3.up*band.x,p+v*r1+Vector3.up*band.y,
                    p+w*r1+Vector3.up*band.y,p+w*r0+Vector3.up*band.x,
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
            void Band(float bottom,float top,float r0,float r1,Color color)
            {
                mesh.Quad(p+v*r0+Vector3.up*bottom,p+v*r1+Vector3.up*top,
                    p+w*r1+Vector3.up*top,p+w*r0+Vector3.up*bottom,color);
            }
            Band(0,.035f,.38f,.43f,PaddockInk);
            Band(.035f,.215f,.43f,.43f,new Color(.16f,.17f,.19f));
            Band(.215f,.25f,.43f,.38f,PaddockInk);
            Band(.25f,.25f,.38f,.23f,new Color(.21f,.22f,.24f));
            Band(.25f,0,.23f,.23f,PaddockInk);
        }
    }
}
