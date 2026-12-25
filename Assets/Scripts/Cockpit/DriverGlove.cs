using UnityEngine;

// Grip space: Y runs along the handle, Z points through it. Draw the right
// glove in millimetres; reflect the finished panels for the left hand.
internal sealed class DriverGlove
{
    private static Color Cloth(byte r, byte g, byte b) => ((Color)new Color32(r,g,b,64)).linear;
    private static readonly Color Red = Cloth(222,42,46), Shadow = Cloth(171,29,36),
        Patch = Cloth(250,235,222), Seam = Cloth(90,19,29);
    private readonly AlpineMesh shape = new();
    private readonly int side;
    private readonly Mesh mesh;
    private Vector3 previous;
    internal Transform Hand { get; }
    internal Vector3 Wrist { get; private set; }

    internal DriverGlove(Transform seat, string name, int side, Material material)
    {
        this.side = side;
        Build(0,0,0);
        Hand = shape.Bake(name + "glove", seat, material, shadows:false).transform;
        mesh = Hand.GetComponent<MeshFilter>().sharedMesh;
        mesh.MarkDynamic();
    }

    internal void Grip(float open, float knob, float reach)
    {
        Vector3 pose = new(open, knob, reach-knob);
        if (pose == previous) return;
        previous = pose;
        shape.Reuse(Vector2.zero);
        Build(pose.x, pose.y, pose.z);
        shape.UpdateDynamicMesh(mesh);
    }

    private Vector3 Mirror(Vector3 p) => new Vector3(p.x * side, p.y, p.z) * .001f;

    private void Build(float open, float knob, float brake)
    {
        // One uninterrupted silhouette across the hand, from the cuff to
        // the knuckles. The white panel is painted into the back of the glove.
        float wheel = 1 - knob - brake;
        float pad = 7*knob + 2*brake;
        Vector3 wrist = new(7*wheel + 17*knob + 4*brake, -18*wheel + 6*knob - 7*brake, -48);
        Wrist = Mirror(wrist);
        Vector3 heel = wrist - new Vector3(0, 7*wheel, 11);
        Vector3 back = Vector3.Lerp(wrist, new(8+pad,3,-16), .45f);
        Vector3 knuckles = new(14+pad,3,-16);
        var cuff = new Section(wrist,21,21);
        var palm = new Section(back,21,26, -8*wheel);
        var ridge = new Section(knuckles,16,26);
        Join(new Section(heel,0,0), cuff, Red);
        Join(cuff, palm, Red);
        Join(palm, ridge, Red, patch:true);
        var web = new Section(knuckles + new Vector3(4,0,9), 9,25);
        Join(ridge, web, Red);
        Join(web, new Section(knuckles + new Vector3(4,0,10),0,0), Shadow);

        // Keep the first knuckles together. Only the part of each digit
        // beyond the webbing separates as the hand releases the rim.
        for (int i = 0; i < 4; i++)
        {
            float spread = open + (.13f - i*.085f)*4*open*(1-open);
            float outer = i == 0 || i == 3 ? 1 : 0;
            float y = 2 + (1.5f-i)*13.2f;
            float size = i == 3 ? .82f : i == 1 ? 1.04f : .97f;
            float extra = pad - outer*knob*5;
            Vector3 root = new(21+extra, y, -14);
            Vector3 first = root + new Vector3(2*spread, (1.5f-i)*spread*2, 21*size);
            Vector3 Link(float curl, float extend, float length) =>
                Quaternion.AngleAxis(Mathf.Lerp(curl,extend,spread),Vector3.up) * Vector3.forward * (length*size);
            Vector3 second = first + Link(-46 + extra*1.65f + i*2, -8-i*6, 18);
            Vector3 end = second + Link(-106 + extra*3.5f + i*3, -31-i*8, 17);
            Finger(root, first, second, end, i == 3 ? 6.3f : 7.1f);
        }

        // A broad thumb web, with a short folded tip against the inner
        // rim, under the gear ball or across the release button.
        Vector3 baseThumb = back + new Vector3(-7,1,2);
        Vector3 joint = new(-10 - 2*open, 9 + 12*brake + 9*knob, -21 - 5*knob + 2*brake);
        Vector3 tip = new Vector3(-20,22,-3)*wheel + new Vector3(-9,28,-8)*knob
            + new Vector3(-3,42,-5)*brake;
        tip = Vector3.Lerp(tip, new(-23,22,3),open);
        Vector3 axis = (tip-joint).normalized;
        Vector3 rootAxis = (joint-baseThumb).normalized;
        var thumbRoot = new Section(baseThumb, 15,14,0,rootAxis);
        var fold = new Section(joint, 11,11,0,rootAxis+axis);
        var seam = new Section(joint+axis*1.1f, 10.8f,11,0,rootAxis+axis);
        var nail = new Section(tip-axis*4,9,10,0,axis);
        var endThumb = new Section(tip,7,7,0,axis);
        Join(new Section(baseThumb-rootAxis*10,0,0), thumbRoot, Red);
        Join(thumbRoot, fold, Shadow);
        Join(fold, seam, Seam);
        Join(seam, nail, Red);
        Join(nail, endThumb, Red);
        Join(endThumb, new Section(tip+axis*2,0,0), Shadow);
    }

    private void Finger(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float r)
    {
        Vector3 start = (b-a).normalized, mid = (c-b).normalized, end = (d-c).normalized;
        var knuckle = new Section(a, r*1.25f,r*1.1f,0,start);
        var fold = new Section(b,r,r,0,start+mid);
        var crease = new Section(c,r*.93f,r*.9f,0,mid+end);
        var pad = new Section(d-end*3,r*.84f,r*.77f,0,end);
        Join(new Section(a-start*6,0,0), knuckle, Red);
        Join(knuckle, fold, Red);
        Join(fold, crease, Red);
        Join(crease, pad, Shadow);
        var tip = new Section(d,r*.55f,r*.5f,0,end);
        Join(pad, tip, Shadow);
        Join(tip, new Section(d+end,0,0), Seam);
    }

    // Squared-off fabric profiles with bevelled corners. The joint profiles
    // bisect the bend so the outer fabric stays continuous through a curl.
    private static readonly Vector2[] Profile =
    {
        new(-.41f,1), new(.41f,1), new(1,.55f), new(1,-.55f),
        new(.41f,-1), new(-.41f,-1), new(-1,-.55f), new(-1,.55f)
    };
    private readonly struct Section
    {
        private readonly Vector3 x, y;
        public readonly Vector3 centre;
        public readonly bool point;

        public Section(Vector3 centre, float width, float height, float tilt = 0, Vector3 axis = default)
        {
            this.centre = centre;
            point = width == 0;
            var frame = axis == default ? Quaternion.AngleAxis(tilt, Vector3.right) : Quaternion.LookRotation(axis);
            x = frame * Vector3.right * width;
            y = frame * Vector3.up * height;
        }

        public Vector3 At(int i) => centre + x * Profile[i].x + y * Profile[i].y;
        public Vector3 Normal(int i, int sign, Section other)
        {
            var n = point ? centre - other.centre : At(i) - centre;
            n.x *= sign;
            return n.normalized;
        }
    }

    private void Join(Section a, Section b, Color color, bool patch = false)
    {
        for (int i = 0; i < Profile.Length; i++)
        {
            int j = (i+1) % Profile.Length;
            int u = side > 0 ? i : j, v = side > 0 ? j : i;
            Vector3 p = Mirror(a.At(u)), q = Mirror(b.At(u)), s = Mirror(b.At(v)), t = Mirror(a.At(v));
            // The back slopes up from the wrist. Blend its actual panel
            // normal with the rolled edge so the crease follows that slope.
            Vector3 face = Vector3.Cross((s-p)*1000,(t-q)*1000).normalized;
            Vector3 Normal(Section ring, Section other, int lane) =>
                Vector3.Lerp(ring.Normal(lane,side,other),face,.58f).normalized;
            Vector3 np = Normal(a,b,u), nq = Normal(b,a,u);
            Vector3 ns = Normal(b,a,v), nt = Normal(a,b,v);
            if (patch && i == 0)
            {
                // Slant the reinforcement towards the outer knuckles.
                float du = side > 0 ? .09f : .31f, dv = .4f-du;
                Vector3 w = Vector3.Lerp(p,q,du), x = Vector3.Lerp(t,s,dv);
                Vector3 y = Vector3.Lerp(p,q,du+.59f), z = Vector3.Lerp(t,s,dv+.59f);
                shape.Quad(p,w,x,t,color);
                shape.Quad(w,y,z,x,Patch);
                shape.Quad(y,q,s,z,color);
            }
            else if (patch && i == 7)
            {
                // A tapered painted fold from the thumb into the knuckles.
                Vector3 crease = Vector3.Lerp(Vector3.Lerp(p,t,.5f),Vector3.Lerp(q,s,.5f),.6f);
                shape.Triangle(p,q,crease,color);
                shape.Triangle(q,s,crease,color);
                shape.Triangle(s,t,crease,color);
                shape.Triangle(t,p,crease,Shadow);
            }
            else
            {
                if (!b.point) shape.SmoothTriangle(p,q,s,np,nq,ns,color);
                if (!a.point) shape.SmoothTriangle(p,s,t,np,ns,nt,color);
            }
        }
    }
}
