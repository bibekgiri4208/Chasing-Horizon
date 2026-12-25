using UnityEngine;
using Fascia = CarCockpit.Fascia;

// One mesh for the fixed cabin, one per moving instrument/control. Dimensions
// are in the compact cars' own units, relative to the driver's eye.
internal sealed class CockpitInterior
{
    private static readonly Color Ink = Paint(24, 21, 35), Rubber = Paint(42, 39, 57),
        Dash = Paint(64, 59, 77), Leather = Paint(79, 73, 93), Steel = Paint(112, 108, 128),
        Alloy = Paint(204, 198, 204), Paper = Paint(255, 250, 232) * 1.6f,
        Red = Paint(250, 51, 57) * 1.6f, Amber = Paint(255, 176, 42);
    private readonly Transform seat;
    private readonly Material material;
    private readonly Fascia fascia;
    private readonly Vector3 hub;
    private readonly float side, width, depth, face, centre;
    private readonly Color accent, upholstery;
    private readonly AlpineMesh mesh = new();

    internal CockpitInterior(Transform seat, Material material, Fascia fascia, Vector3 hub,
        float halfWidth, float windshieldDepth)
    {
        this.seat = seat;
        this.material = material;
        this.fascia = fascia;
        this.hub = hub;
        side = Mathf.Sign(seat.localPosition.x);
        width = halfWidth;
        depth = windshieldDepth;
        centre = -seat.localPosition.x;
        face = hub.z + .126f;
        accent = fascia switch
        {
            Fascia.Classic => Paint(222, 160, 80),
            Fascia.Sport => Red,
            Fascia.Utility => Paint(120, 192, 190),
            _ => Paint(95, 162, 230)
        };
        upholstery = fascia switch
        {
            Fascia.Classic => Paint(79, 66, 69),
            Fascia.Sport => Paint(56, 57, 72),
            Fascia.Utility => Paint(63, 75, 80),
            _ => Paint(80, 72, 93)
        };
    }

    private static Color Paint(byte r, byte g, byte b) => ((Color)new Color32(r, g, b, 255)).linear;
    private static Vector3 Radial(float degrees)
    {
        float a = degrees * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0);
    }

    private Transform Finish(string name, Vector3 position)
    {
        Transform part = mesh.Bake(name, seat, material, shadows: false).transform;
        part.localPosition = position;
        mesh.Reuse(Vector2.zero);
        return part;
    }

    private void Box(Vector3 centre, Vector3 size, Color color) =>
        mesh.Box(centre, Vector3.right, Vector3.forward, size, color);

    // Closed, chamfered moulding. Its visible face is at p, the return
    // runs back into the underlying surface, even at oblique view angles.
    private void Panel(Vector3 p, float w, float h, float thick, float bevel, Color color)
    {
        Vector3 r = Vector3.right * (w * .5f), u = Vector3.up * (h * .5f);
        Vector3 dx = Vector3.right * bevel, dy = Vector3.up * bevel;
        Vector3[] corners = { p-r-u+dy, p-r+u-dy, p-r+u+dx, p+r+u-dx,
            p+r+u-dy, p+r-u+dy, p+r-u-dx, p-r-u+dx };
        Vector3 z = Vector3.forward * thick;
        for (int i = 0; i < corners.Length; i++)
        {
            Vector3 a = corners[i], b = corners[(i + 1) % corners.Length];
            mesh.Triangle(p, a, b, color);
            mesh.Triangle(p + z, b + z, a + z, color);
            mesh.Quad(a, a + z, b + z, b, color);
        }
    }

    private void Rod(Vector3 a, Vector3 b, float r0, float r1, Color color, int steps = 10)
    {
        Vector3 axis = (b - a).normalized;
        var frame = Quaternion.LookRotation(axis, Mathf.Abs(axis.y) > .98f ? Vector3.forward : Vector3.up);
        Vector3 p = frame * Vector3.up;
        for (int i = 1; i <= steps; i++)
        {
            Vector3 q = frame * Radial(i * 360f / steps);
            mesh.Quad(a + p*r0, b + p*r1, b + q*r1, a + q*r0, color);
            mesh.Triangle(a, a + p*r0, a + q*r0, color);
            mesh.Triangle(b, b + q*r1, b + p*r1, color);
            p = q;
        }
    }

    private void Disc(Vector3 p, float radius, float thickness, Color color, int steps = 24) =>
        Rod(p, p + Vector3.forward * thickness, radius, radius, color, steps);

    private void Stripe(Vector3 a, Vector3 b, float start, float end, Color color)
    {
        Vector3 right = Vector3.Cross(b - a, Vector3.forward).normalized;
        mesh.Quad(a - right*start, b - right*end, b + right*end, a + right*start, color);
    }

    // Front-facing tapered bezel or trim ring, with a true recessed centre.
    private void Ring(Vector3 centre, float outer, float inner, float recess, Color color,
        float from = 0, float to = 360, int steps = 32)
    {
        Vector3 inset = centre + Vector3.forward * recess;
        Vector3 p = Radial(from);
        for (int i = 1; i <= steps; i++)
        {
            Vector3 q = Radial(Mathf.Lerp(from, to, (float)i / steps));
            mesh.Quad(centre + p*outer, centre + q*outer, inset + q*inner, inset + p*inner, color);
            p = q;
        }
    }

    internal Transform SteeringWheel(float radius)
    {
        // A faceted leather torus, including one contrasting centre stripe.
        const int segments = 44;
        Vector3 Point(int i, int j)
        {
            float a = j * Mathf.PI / 4;
            Vector3 n = Radial((i - .5f) * 360f / segments);
            if (fascia == Fascia.Sport) n.y = Mathf.Max(-.91f, n.y);
            return n * (radius + .012f * Mathf.Cos(a)) + Vector3.forward * (.013f * Mathf.Sin(a));
        }
        for (int i = 0; i < segments; i++)
        for (int j = 0; j < 8; j++)
        {
            Color leather = j == 6 || j == 7 ? upholstery : Rubber;
            if (i == 1 || i == segments - 1) leather = Dash;
            mesh.Quad(Point(i,j), Point(i,j+1), Point(i+1,j+1), Point(i+1,j),
                i == 0 ? (fascia == Fascia.Sport ? Red : Amber) : leather);
        }
        float[] spokes = fascia == Fascia.Utility ? new[] { -119f, -68f, 68f, 119f } : new[] { -81f, 81f, 180f };
        foreach (float angle in spokes)
        {
            Vector3 d = Radial(angle);
            Vector3 across = new(d.y, -d.x, 0);
            Vector3 start = d * .022f;
            Vector3 end = d * (angle == 180 && fascia == Fascia.Sport ? radius*.91f : radius);
            // Solid tapered spokes: hide the roots under the horn ring and
            // bury both ends of each beveled edge in the leather rim.
            float tip = fascia == Fascia.Utility ? .015f : .012f;
            Vector3 a = start - across*.021f, b = end - across*tip;
            Vector3 c = end + across*tip, e = start + across*.021f;
            Vector3 front = Vector3.back*.004f, back = Vector3.forward*.006f;
            mesh.Quad(a + back, b + back, b + front, a + front, Rubber);
            mesh.Quad(c + back, e + back, e + front, c + front, Rubber);
            mesh.Quad(e + back, c + back, b + back, a + back, Rubber);
            mesh.Quad(a + front, b + front, c + front, e + front, Steel);
            Stripe(start + front*1.3f, end + front*1.3f, .019f, tip-.0015f,
                fascia == Fascia.Classic ? Paint(150, 142, 135) : Leather);
            for (int hole = 0; hole < 2; hole++)
            {
                Vector3 p = d * (radius * (.49f + .17f * hole)) + Vector3.back*.007f;
                float r = .0052f - hole*.0006f;
                Ring(p, r+.001f, r, .0006f, Rubber, steps: 12);
                Disc(p + Vector3.forward*.0006f, r, .002f, Ink, 12);
            }
        }
        Disc(Vector3.back*.007f, .036f, .044f, Rubber, 32);
        Ring(Vector3.back*.007f, .036f, .032f, -.004f, Leather);
        Ring(Vector3.back*.011f, .032f, .029f, .002f, Steel);
        Disc(Vector3.back*.009f, .029f, .004f, Ink, 32);
        Ring(Vector3.back*.01f, .026f, .023f, -.004f, Dash);
        Disc(Vector3.back*.014f, .023f, .006f, Rubber, 32);
        // Slanted BG badge on the horn, matching the driver's cuffs.
        Vector3 Badge(float x, float y) => new((x + .23f * y) * .001f, y * .001f, -.015f);
        void Stroke(float x0, float y0, float x1, float y1) =>
            Stripe(Badge(x0, y0), Badge(x1, y1), .0017f, .0017f, Paper);
        for (int i = -1; i <= 1; i++) Stroke(-14, 6*i, -3, 6*i);
        Stroke(-13, -6, -13, 6);
        Stroke(-4, -6, -4, 6);
        Stroke(3, -6, 3, 6);
        Stroke(2, 6, 15, 6);
        Stroke(2, -6, 14, -6);
        Stroke(13, -6, 13, 0);
        Stroke(8, 0, 15, 0);
        return Finish("Steering wheel", hub);
    }

    private void Windscreen(Color color)
    {
        // The shells are one-sided. Bridge the gap from the dash to the
        // exterior hood with a curved scuttle in the fitted car's paint.
        Vector3 Sill(float t) => new(centre + t * (width - .026f), -.10f,
            Mathf.Lerp(depth, face + .028f, t*t));
        Vector3 Lip(float t) => Sill(t) + new Vector3(0, .034f - .014f*t*t, .092f * (1-t*t));
        for (int i = -6; i < 6; i++)
        {
            float a = i / 6f, b = (i + 1) / 6f;
            Vector3 start = Sill(a), end = Sill(b);
            mesh.Quad(start + Vector3.down*.024f, start, end, end + Vector3.down*.024f, Leather);
            mesh.Quad(start, Lip(a), Lip(b), end, color);
            Rod(start, end, .004f, .004f, Rubber, 6);
            Rod(Lip(a), Lip(b), .0017f, .0017f, Ink, 6);
        }
        for (int i = -1; i <= 1; i += 2)
        {
            float t = i * .43f;
            // Follow the curve of the glass; a straight blade at constant
            // depth disappears through the scuttle at the outer corners.
            Vector3 Blade(float u) => Sill(u) + new Vector3(0, .021f, -.046f);
            Vector3 hinge = Blade(t) + Vector3.back*.004f;
            Rod(Blade(t-.32f), Blade(t), .003f, .0045f, Rubber, 6);
            Rod(Blade(t), Blade(t+.32f), .0045f, .003f, Rubber, 6);
            Rod(Sill(t + side*.4f) + Vector3.back*.016f, hinge, .005f, .003f, Ink, 6);
            Disc(hinge, .005f, .009f, Dash, 8);
        }
    }

    internal void Dashboard(float columnTilt, Color bodyColor, out Transform speed, out Transform rpm)
    {
        Cabin(bodyColor);
        Windscreen(bodyColor);
        Footwell();
        // Fold a continuous dash pad from the windscreen down to the
        // lower valance. The doors overlap its ends, hiding the end cuts.
        Vector3 span = Vector3.right * (width - .018f);
        Vector3 edge = new(centre, -.097f, depth);
        void Fold(float y, float z, Color color)
        {
            Vector3 next = new(centre, y, face + z);
            mesh.Quad(edge - span, edge + span, next + span, next - span, color);
            edge = next;
        }
        Fold(-.101f, .019f, upholstery);
        Fold(-.112f, -.004f, Leather);
        Fold(-.169f, -.004f, upholstery);
        Fold(-.173f, -.006f, Rubber);
        Fold(-.176f, -.006f, fascia == Fascia.Classic ? accent : Steel);
        Fold(-.183f, .003f, Ink);
        Fold(-.254f, .003f, Dash);
        Fold(-.282f, .035f, Rubber);
        Fold(-.296f, depth - face, Ink);
        Panel(new(centre - side*.293f, -.218f, face), .258f, .069f, .01f, .01f, Rubber);
        Panel(new(centre - side*.293f, -.218f, face-.002f), .252f, .063f, .004f, .008f, Dash);
        Panel(new(centre - side*.293f, -.201f, face-.004f), .046f, .012f, .004f, .003f, Steel);
        ClusterHood();
        Vector3 column = Quaternion.Euler(columnTilt, 0, 0) * Vector3.forward;
        Rod(hub + column*.017f, hub + column*.073f, .026f, .035f, Ink);
        Rod(hub + column*.056f, hub + column*.148f, .034f, .051f, Rubber);

        Vector3 cluster = new(hub.x, -.124f, face - .024f);
        Vector3 speedPos = cluster + Vector3.left * .049f;
        Vector3 rpmPos = cluster + Vector3.right * .049f;
        Dial(speedPos, .046f, false);
        Dial(rpmPos, .046f, true);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector3 small = cluster + new Vector3(sign * .118f, -.012f, 0);
            Dial(small, .021f, false);
            Stripe(small + Vector3.back * .008f, small + new Vector3(sign*.01f, .01f, -.008f), .002f, .001f, Red);
            Vector3 stalk = hub + column*.075f + Vector3.right * (sign*.103f);
            Rod(hub + column*.085f, stalk, .005f, .006f, Rubber, 8);
            Rod(stalk, stalk + Vector3.right*(sign*.027f), .009f, .009f, Dash, 8);
        }
        CentreStack();
        Finish("Dashboard and cabin", Vector3.zero);
        speed = Needle("Speed", speedPos);
        rpm = Needle("Tachometer", rpmPos);
    }

    private void ClusterHood()
    {
        // The visor, lip and instrument well share one profile, so there is
        // no daylight between adjacent pieces on either driving side.
        Vector2[] arch = fascia switch
        {
            Fascia.Utility => new Vector2[] { new(0, .064f), new(.139f, .064f), new(.157f, .081f) },
            Fascia.Classic => new Vector2[] { new(0, .061f), new(.108f, .061f), new(.151f, .09f) },
            Fascia.Sport => new Vector2[] { new(0, .075f), new(.033f, .059f), new(.067f, .059f),
                new(.092f, .071f), new(.115f, .095f), new(.149f, .108f) },
            _ => new Vector2[] { new(0, .059f), new(.052f, .059f), new(.094f, .065f),
                new(.122f, .076f), new(.152f, .104f) }
        };
        Vector3 origin = new(hub.x, -.146f, face - .019f);
        Vector3 Profile(int index)
        {
            int i = Mathf.Abs(index);
            Vector2 p = i < arch.Length ? arch[i] : new(arch[^1].x, .222f);
            return new(hub.x + Mathf.Sign(index)*p.x, -p.y, origin.z);
        }
        Vector3 Rim(Vector3 p) => origin + (p - origin)*.92f + Vector3.back*.028f;
        Vector3 Well(Vector3 p) => origin + (p - origin)*.89f;
        for (int i = -arch.Length; i < arch.Length; i++)
        {
            Vector3 a = Profile(i), b = Profile(i+1);
            mesh.Quad(a, a + Vector3.forward*.09f, b + Vector3.forward*.09f, b, upholstery);
            mesh.Quad(a, b, Rim(b), Rim(a), Leather);
            mesh.Quad(Rim(a), Rim(b), Well(b), Well(a), Rubber);
            mesh.Triangle(origin, Well(a), Well(b), Ink);
        }
        Vector3 l = Profile(-arch.Length), r = Profile(arch.Length);
        mesh.Triangle(origin, Well(r), Well(l), Ink);
        mesh.Quad(Well(l), Well(r), Rim(r), Rim(l), Dash);
        mesh.Quad(Rim(l), Rim(r), r, l, Rubber);
    }

    private void Dial(Vector3 p, float radius, bool rpm)
    {
        Disc(p, radius, .006f, Ink, 32);
        Ring(p, radius, radius*.965f, -.002f, fascia == Fascia.Classic ? accent : Steel);
        Ring(p + Vector3.back*.002f, radius*.965f, radius*.91f, .001f, Dash);
        p.z -= .001f;
        Disc(p, radius*.91f, .002f, Rubber, 32);
        p.z -= .001f;
        if (rpm) Ring(p, radius*.88f, radius*.8f, 0, Red, 82, 125, 8);
        int ticks = radius < .03f ? 8 : 24;
        for (int i = 0; i <= ticks; i++)
        {
            Vector3 d = Radial(-125 + 250f * i / ticks) * radius;
            bool major = i % 3 == 0;
            float w = radius * (major ? .035f : .019f);
            Stripe(p + d * (major ? .68f : .79f), p + d * .88f, w, w,
                rpm && i >= 20 ? Red : major ? Paper : Alloy);
        }
        Box(p + new Vector3(0, -radius * .49f, 0), new(radius * .42f, .0025f, .001f), rpm ? Red : accent);
    }

    private Transform Needle(string name, Vector3 p)
    {
        Stripe(Vector3.down * .008f, Vector3.up * .037f, .0025f, .0007f, Red);
        Disc(Vector3.back * .001f, .005f, .002f, Steel, 12);
        return Finish(name, p + Vector3.back * .005f);
    }

    private void Footwell()
    {
        // Keep the boots and perforated pedals in the shadow of the dash.
        Color suit = Paint(160, 38, 46);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector3 pedal = new(hub.x + sign*.038f, -.324f, face - .01f);
            Panel(pedal, .03f, .043f, .005f, .004f, Steel);
            for (int row = -1; row <= 1; row++)
            for (int col = -1; col <= 1; col += 2)
                Disc(pedal + new Vector3(col*.006f, row*.011f, -.001f), .0035f, .001f, Ink, 6);

            Rod(pedal + Vector3.forward*.008f, pedal + new Vector3(0, .063f, .018f), .006f, .007f, Rubber, 6);
            Vector3 toe = new(hub.x + sign*.081f, -.261f, face - .041f);
            Rod(toe, toe + new Vector3(0, -.017f, .004f), .012f, .027f, suit);
            Rod(toe + new Vector3(0, -.017f, .004f), toe + new Vector3(0, -.09f, -.048f), .027f, .024f, suit);
            for (int i = 0; i < 3; i++)
            {
                Vector3 lace = toe + new Vector3(0, -.018f - i*.008f, -.03f - i*.006f);
                Vector3 tilt = new(.014f, (i == 1 ? -1 : 1)*sign*.003f, 0);
                Stripe(lace - tilt, lace + tilt, .0019f, .0019f, Alloy);
            }
            // Tuck the knees behind the bottom of the tilted rim, leaving
            // room for the near wrist to pass in front at full lock.
            Vector3 knee = new(hub.x + sign*.102f, -.336f, .314f);
            Rod(new(hub.x + sign*.088f, -.316f, .162f), knee, .062f, .05f, suit);
            Rod(knee, toe + new Vector3(0, -.094f, -.063f), .044f, .027f, suit);
        }
    }

    private void Vent(Vector3 p, float w)
    {
        bool round = fascia == Fascia.Sport;
        if (round)
        {
            Disc(p, .026f, .017f, Ink);
            Ring(p, .026f, .023f, -.002f, Steel);
        }
        else
        {
            Panel(p, w, .042f, .017f, .005f, Rubber);
            Panel(p + Vector3.back*.001f, w-.006f, .036f, .004f, .003f, Ink);
        }
        if (fascia == Fascia.Utility)
        {
            for (int l = -2; l <= 2; l++)
                Box(p + new Vector3(l*.011f, 0, -.003f), new(.004f, .032f, .004f), Leather);
        }
        else
        {
            for (int l = -1; l <= 1; l++)
                Box(p + new Vector3(0, l*.01f, -.003f), new(round ? .038f : w-.01f, .003f, .004f), Leather);
        }
        Box(p + Vector3.back*.006f, new(.016f, .005f, .004f), Steel);
    }

    private void CentreStack()
    {
        float z = face - .016f;
        float x = centre - side * .049f;
        // A shared surround ties the vents, heater and radio to the tunnel.
        Panel(new(x, -.217f, z + .005f), .214f, .202f, .06f, .009f, Rubber);
        Panel(new(x, -.144f, z), .208f, .052f, .009f, .006f, Dash);
        for (int i = -1; i <= 1; i += 2)
        {
            Vent(new(x + i*.059f, -.144f, z-.002f), .08f);
            Vent(new(centre + i*(width-.092f), -.144f, z), .069f);
        }
        Vector3 button = new(x, -.144f, z-.006f);
        Panel(button + Vector3.forward*.003f, .029f, .032f, .007f, .004f, Ink);
        Panel(button, .023f, .026f, .006f, .003f, Red);
        Ring(button + Vector3.back*.001f, .01f, .004f, 0, Paper, steps: 3);
        Panel(new(x, -.233f, z), .195f, .11f, .013f, .008f, Dash);
        Panel(new(x, -.259f, z-.002f), .167f, .032f, .004f, .004f, Ink);
        for (int i = -1; i <= 1; i += 2)
            Disc(new(x+i*.07f, -.259f, z-.009f), .009f, .01f, Steel, 12);
        Box(new(x, -.254f, z-.003f), new(.097f, .002f, .002f), Leather);
        for (int i = -2; i <= 2; i++)
            Box(new(x+i*.019f, -.265f, z-.004f), new(.016f, .006f, .004f), i == 0 ? accent : Dash);
        for (int i = -1; i <= 1; i++)
        {
            Vector3 p = new(x + .06f*i, -.21f, z-.004f);
            Disc(p, .024f, .006f, Ink);
            p.z -= .001f;
            Ring(p, .024f, .021f, 0, i == 0 ? Paint(67, 157, 235) : Steel, -128, -3, 12);
            Ring(p, .024f, .021f, 0, i == 0 ? Red : Steel, 3, 128, 12);
            Disc(p + Vector3.back*.007f, .018f, .01f, Rubber, 16);
            Ring(p + Vector3.back*.007f, .018f, .015f, -.003f, Leather, steps: 16);
            Disc(p + Vector3.back*.01f, .015f, .004f, Dash, 16);
            p.z -= .012f;
            Stripe(p, p + Radial(i * 36) * .015f, .0016f, .0016f, Alloy);
        }
    }

    internal DriverControls Console()
    {
        float x = centre - side * .062f;
        Vector3 stick = new(x, -.312f, hub.z + .003f);
        Vector3 lever = stick + new Vector3(-side * .088f, 0, -.091f);
        Box(stick + new Vector3(0, -.05f, -.07f), new(.248f, .098f, .39f), Dash);
        Box(stick, new(.134f, .012f, .137f), Leather);
        Box(stick + Vector3.up*.004f, new(.118f, .011f, .123f), Ink);
        Rod(stick + Vector3.up*.009f, stick + Vector3.up*.021f, .053f, .04f, Rubber, 8);
        Rod(stick + Vector3.up*.021f, stick + Vector3.up*.026f, .04f, .043f, Dash, 8);
        Rod(stick + Vector3.up*.026f, stick + Vector3.up*.049f, .043f, .019f, Rubber, 8);
        Box(lever, new(.053f, .012f, .173f), Ink);
        Finish("Transmission tunnel", Vector3.zero);

        Rod(Vector3.zero, Vector3.up * .087f, .011f, .009f, Steel);
        Rod(Vector3.up*.066f, Vector3.up*.074f, .014f, .014f, Steel);
        Rod(Vector3.up*.074f, Vector3.up*.084f, .014f, .023f, Rubber);
        Color knob = fascia == Fascia.Utility || fascia == Fascia.Sport ? Leather : Alloy;
        Rod(Vector3.up*.084f, Vector3.up*.1f, .023f, .024f, knob, 12);
        Rod(Vector3.up*.1f, Vector3.up*.111f, .024f, .017f, knob, 12);
        Rod(Vector3.up*.111f, Vector3.up*.112f, .014f, .013f, Rubber, 12);
        Box(Vector3.up*.112f, new(.017f, .0012f, .0013f), Paper);
        for (int i = -1; i <= 1; i++)
            Box(new(.008f*i, .112f, 0), new(.0013f, .0012f, .013f), Paper);
        var shifter = Finish("Gear lever", stick);
        Rod(Vector3.zero, Vector3.up * .111f, .009f, .009f, Steel);
        Rod(Vector3.up * .085f, Vector3.up * .093f, .012f, .016f, Steel);
        Rod(Vector3.up * .093f, Vector3.up * .167f, .016f, .014f, Dash);
        Rod(Vector3.up * .167f, Vector3.up * .174f, .014f, .011f, Rubber);
        Rod(Vector3.up * .174f, Vector3.up * .18f, .008f, .008f, Alloy);
        return new DriverControls(shifter, Finish("Handbrake", lever), -side);
    }

    private void Cabin(Color bodyColor)
    {
        Box(new(centre, -.429f, .3f), new(width*2, .05f, .68f), Ink);
        Box(new(centre, -.30f, depth), new(width*2, .32f, .024f), Ink);
        float top = fascia == Fascia.Utility ? .14f : .112f;
        float roof = top * 2.41f;
        Box(new(centre, top + .03f, roof*.5f), new(width*2, .06f, roof), Rubber);
        Box(new(centre, top + .002f, roof - .01f), new(width*2 - .13f, .014f, .028f), Dash);
        Box(new(centre, top - .004f, roof), new(width*2 - .13f, .009f, .008f), Ink);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            float x = centre + sign * width;
            Door(x, sign);
            Pillar(x, sign, top, roof);
            WingMirror(x, sign, bodyColor);
        }
        RearViewMirror(top, roof);
    }

    private void WingMirror(float x, int sign, Color bodyColor)
    {
        float z = face - .023f;
        Vector3 basePoint = new(x - sign*.011f, -.09f, z - .031f);
        Vector3 mirror = new(x + sign*.087f, -.057f, z);
        Rod(basePoint, basePoint + Vector3.up*.047f, .025f, .008f, Ink, 7);
        // Run around the inside edge to the back of the housing. A direct
        // diagonal from the door would pass through the face of the glass.
        Vector3 elbow = basePoint + new Vector3(0, .018f, .051f);
        Rod(basePoint, elbow, .017f, .012f, Rubber, 8);
        Rod(elbow, mirror + new Vector3(-sign*.044f, -.016f, .02f), .012f, .013f, Rubber, 8);
        float bevel = fascia == Fascia.Utility ? .007f : .018f;
        Panel(mirror, .145f, .083f, .032f, bevel, bodyColor);
        Panel(mirror + Vector3.back*.004f, .138f, .076f, .007f, bevel*.85f, Ink);
        Panel(mirror + Vector3.back*.006f, .126f, .065f, .005f, bevel*.65f, Paint(98, 127, 155));
        Stripe(mirror + new Vector3(-.061f, -.01f, -.007f),
            mirror + new Vector3(.061f, -.014f, -.007f), .013f, .011f, Paint(80, 99, 122));
        Stripe(mirror + new Vector3(-.042f, -.026f, -.008f),
            mirror + new Vector3(-.006f, .026f, -.008f), .005f, .005f, Paint(137, 160, 182));
    }

    private void Door(float x, int sign)
    {
        Box(new(x, -.25f, depth*.5f), new(.066f, .332f, depth), Rubber);
        Box(new(x - sign*.008f, -.10f, depth*.5f), new(.074f, .029f, depth), upholstery);
        Box(new(x - sign*.009f, -.084f, depth*.5f), new(.022f, .008f, depth), Ink);
        Box(new(x - sign*.014f, -.119f, depth*.5f), new(.055f, .009f, depth), Dash);
        Box(new(x - sign*.018f, -.18f, .238f), new(.041f, .11f, .456f), upholstery);
        Box(new(x - sign*.043f, -.251f, .22f), new(.07f, .036f, .4f), Dash);
        Box(new(x - sign*.046f, -.23f, .22f), new(.068f, .008f, .384f), Leather);
        Vector3 recess = new(x - sign*.043f, -.162f, .309f);
        Box(recess, new(.011f, .054f, .119f), Dash);
        Box(recess + Vector3.left*(sign*.005f), new(.007f, .045f, .108f), Ink);
        Vector3 pivot = recess + new Vector3(-sign*.014f, 0, .036f);
        Box(pivot, new(.026f, .035f, .017f), Steel);
        Box(pivot + new Vector3(-sign*.007f, -.009f, -.036f), new(.012f, .014f, .076f), Steel);
        Box(pivot + new Vector3(-sign*.008f, -.002f, -.036f), new(.011f, .002f, .076f), Alloy);
    }

    private void Pillar(float x, int sign, float top, float roof)
    {
        // One continuous, flared A-pillar from the door cap into the header.
        // A shared cross section avoids intersecting poles and exposed ends.
        Vector3[] Section(float inset, float y, float z, float w)
        {
            Vector3 p = new(x - sign*inset, y, z);
            Vector3 r = Vector3.right*w, f = Vector3.forward*.026f;
            return new[] { p - r, p - r*.84f - f*.68f, p - r*.6f - f, p + r*.6f - f,
                p + r*.84f - f*.68f, p + r, p + r*.82f + f, p - r*.82f + f };
        }
        void Join(Vector3[] a, Vector3[] b)
        {
            for (int i = 0; i < a.Length; i++)
            {
                int j = (i + 1) % a.Length;
                Color trim = i == 2 ? Dash : i == 1 || i == 3 ? Rubber : Ink;
                mesh.Quad(a[i], b[i], b[j], a[j], trim);
            }
        }
        var baseRing = Section(.037f, -.124f, face + .061f, .059f);
        var sill = Section(.036f, -.077f, face + .013f, .04f);
        var upper = Section(.069f, top - .024f, roof + .013f, .031f);
        var head = Section(.077f, top + .025f, roof - .024f, .049f);
        Join(baseRing, sill);
        Join(sill, upper);
        Join(upper, head);
    }

    private void RearViewMirror(float top, float roof)
    {
        Vector3 mirror = new(centre*.92f, .087f, .321f);
        Vector3 mount = new(mirror.x*.93f, top, roof - .014f);
        Box(mount, new(.034f, .012f, .044f), Dash);
        Vector3 hinge = mirror + new Vector3(0, .031f, .012f);
        Rod(mount, hinge, .009f, .008f, Rubber, 8);
        Rod(hinge, hinge - Vector3.up*.018f, .008f, .008f, Rubber, 8);
        Panel(mirror, .166f, .044f, .015f, .009f, Rubber);
        Panel(mirror + Vector3.back*.001f, .159f, .038f, .003f, .007f, Ink);
        Box(mirror + new Vector3(0, -.023f, .005f), new(.017f, .009f, .01f), Ink);
        // Painted glass. Keep the stalk behind the frame and the glints
        // entirely inside the gasket.
        mirror.z -= .002f;
        Panel(mirror, .154f, .034f, .003f, .006f, Paint(105, 133, 159));
        Stripe(mirror + new Vector3(-.076f, -.006f, -.001f),
            mirror + new Vector3(.076f, -.008f, -.001f), .006f, .005f, Paint(91, 111, 138));
        for (int i = 0; i < 2; i++)
        {
            float offset = -.058f + .016f*i, w = i == 0 ? .005f : .0015f;
            Stripe(mirror + new Vector3(offset, -.013f, -.002f),
                mirror + new Vector3(offset+.024f, .013f, -.002f), w, w, Paint(149, 173, 194));
        }
    }
}
