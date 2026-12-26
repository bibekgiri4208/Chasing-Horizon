using System;
using System.Collections.Generic;
using UnityEngine;

// Original circular-bend layout. Landscape planning must not stretch these
// curves into bridge/lake connectors. Elevation and surface metadata are separate.
public sealed partial class AlpineRoadPath
{
    public const float Step = 1.25f;
    public const int SurfaceSubdivisions = 8;
    public const float TougeSummitHeight = 201;
    public const float TougeMeanGrade = .10f;
    // Horizontal station, before the path adds the vertical component to
    // travel distance. Allow for the six-knot smoothing kernel at each end.
    private const float TurnoutStation = 739f;
    private const float TurnoutHalfLength = 8.5f;
    // The 4 m terrain grid and 4.2 m graded ribbon must be completely
    // outside the carved bank before a collidable grass apron resumes.
    public const float BridgeShoreMargin = 12f;

    public struct Sample
    {
        public Vector3 position;
        public Vector3 forward;
        public float crossfall;
        // Immutable logical-world river query, shared by road/terrain streaming.
        public float riverShoreDistance;
        public bool bridge;
        public int region;
        public float shoulderHeight;
        public double distance;
        public Vector3 Right
        {
            get
            {
                Vector3 right = new Vector3(forward.z, 0, -forward.x).normalized;
                right.y = crossfall;
                return right.normalized;
            }
        }
        public Vector3 Normal => Vector3.Cross(forward, Right).normalized;
    }

    public readonly List<Sample> Samples = new List<Sample>();
    private readonly int seed;
    private int nextCell;
    private double nextCellZ;
    private double distance;
    private double originX, originZ;

    private readonly bool downhill;
    public bool IsFinite => downhill;
    public double Length => distance;

    public AlpineRoadPath(int seed, bool downhill = false, bool sakuraPass = false)
    {
        this.seed = seed; this.downhill = downhill || sakuraPass;
        if (sakuraPass) AppendSakuraPass();
        else if (downhill) AppendDownhill();
    }

    private void AppendDownhill()
    {
        var points = new List<Vector2>(2400) { new Vector2(-32, 0) };
        float heading = Mathf.PI * .5f;
        float[] hairpins = { 18, 20, 19, 21, 18, 20, 19, 21 };
        float[] driftRadii = { 13, 14, 13.5f, 15, 14, 12.5f, 14.5f, 13.5f };
        float[] driftSweeps = { 170, 166, 174, 168, 172, 166, 174, 168 };
        // The MIDDLE is the drift course, not a traverse between edge hairpins.
        // Each link contains two sustained, almost-returning 166–174° corners
        // at tighter radii than the outside switchback. No shallow 35° wiggles,
        // no straight connector, and no return to a long cross-hill racing line.
        for (int row = 0; row < hairpins.Length; row++)
        {
            float side = row % 2 == 0 ? 1 : -1;
            float sweep = driftSweeps[row], radius = driftRadii[row];
            Turn(-side * sweep * .5f, radius);
            Turn(side * sweep, radius);
            Turn(-side * sweep, radius);
            Turn(side * sweep * .5f, radius);
            Turn(-side * 180, hairpins[row]);
        }
        // Exit the eighth switchback facing east, bending toward the lake.
        Turn(-38, 30);
        Turn(38, 30);
        points = Resample(points);
        double planLength = 0;
        for (int i = 1; i < points.Count; i++) planLength += Vector2.Distance(points[i - 1], points[i]);
        double brakingStart = planLength - 48;
        float brakingHeight = DownhillHeight((float)brakingStart);
        float brakingGrade = TougeMeanGrade + .0112f * Mathf.Cos((float)brakingStart * .008f);
        double horizontal = 0;
        for (int i = 0; i < points.Count; i++)
        {
            if (i > 0) horizontal += Vector2.Distance(points[i - 1], points[i]);
            float station = (float)horizontal;
            float y = DownhillHeight(TurnoutGradeStation(station));
            if (horizontal > brakingStart)
            {
                float u = Mathf.Min(14, (float)(horizontal - brakingStart));
                y = brakingHeight - brakingGrade * (u - u * u / 28);
            }
            Vector3 p = new Vector3(points[i].x, y, points[i].y);
            if (Samples.Count > 0) distance += Vector3.Distance(Samples[Samples.Count - 1].position, p);
            float bank = Mathf.SmoothStep(0,1,(Mathf.Abs(station-TurnoutStation)-TurnoutHalfLength)/20);
            Samples.Add(new Sample { position = p, distance = distance, shoulderHeight = .09f, crossfall = bank,
                riverShoreDistance = float.MaxValue });
        }
        for (int i = 0; i < Samples.Count; i++)
        {
            int before = Mathf.Max(0, i - 1), after = Mathf.Min(Samples.Count - 1, i + 1);
            var sample = Samples[i];
            sample.forward = (Samples[after].position - Samples[before].position).normalized;
            int a = Mathf.Max(0, i - 2), b = Mathf.Min(Samples.Count - 1, i + 2);
            Vector3 incoming = sample.position - Samples[a].position;
            Vector3 outgoing = Samples[b].position - sample.position;
            sample.crossfall *= Mathf.Clamp(-Vector3.SignedAngle(incoming, outgoing, Vector3.up) *
                Mathf.Deg2Rad * .12f, -.035f, .035f);
            sample.crossfall *= 1 - Mathf.SmoothStep(0, 1,
                Mathf.InverseLerp((float)distance - 48, (float)distance - 34, (float)sample.distance));
            Samples[i] = sample;
        }
        void Turn(float degrees, float radius)
        {
            float angle = degrees * Mathf.Deg2Rad;
            AppendTurn(points, points[points.Count - 1], heading, angle, radius);
            heading += angle;
        }
        float DownhillHeight(float d) => TougeSummitHeight - d * TougeMeanGrade - 1.4f * Mathf.Sin(d * .008f);
    }

    // Integrate a trapezoidal grade profile on either side of the flat.
    // Both height and slope meet the original descent at the outer joins.
    private static float TurnoutGradeStation(float station)
    {
        const float run = 84, ramp = 20;
        const float peak = (run + TurnoutHalfLength - ramp*.5f) / (run-ramp);
        float delta = station-TurnoutStation;
        float x = Mathf.Abs(delta)-TurnoutHalfLength;
        if (x >= run) return station;
        if (x <= 0) return TurnoutStation;
        float offset = x < ramp ? peak*x*x/(2*ramp) : peak*(x-ramp*.5f);
        if (x > run-ramp)
        {
            float tail = run-x;
            offset = run+TurnoutHalfLength-tail-(peak-1)*tail*tail/(2*ramp);
        }
        return TurnoutStation+Mathf.Sign(delta)*offset;
    }

    public static float RoadHeight(double z)
    {
        return 42f * (float)Math.Sin(z * .0011) + 12f * (float)Math.Sin(z * .0022);
    }

    public static float RoadGrade(double z) =>
        .0462f * (float)Math.Cos(z * .0011) + .0264f * (float)Math.Cos(z * .0022);

    public void AppendCell()
    {
        if (downhill) return;
        double zBase = nextCellZ;
        var points = HorizontalCell(seed, nextCell, out float advance);
        nextCellZ += advance;
        AppendSamples(points, zBase);
        nextCell++;
    }

    // The lake fits around this same original layout, never a guessed +/-60 m
    // envelope. This builder has no elevation/water queries, so it cannot recurse.
    public static List<Vector2> HorizontalCell(int seed, int cell, out float advance)
    {
        var random = new System.Random(unchecked(seed * 397 ^ cell * 7919));
        float side = random.Next(2) == 0 ? -1f : 1f;
        float radius = 12f + (float)random.NextDouble() * 3f;
        float entryRadius = 12f + (float)random.NextDouble() * 2f;
        float entryAngle = (55f + (float)random.NextDouble() * 10f) * Mathf.Deg2Rad;
        var points = new List<Vector2>(512) { Vector2.zero };
        float heading = 0f;

        // Original sustained opposite-lock entry and paired 180-degree hairpins.
        Turn(side * entryAngle, entryRadius);
        Turn(-side * entryAngle * 2, entryRadius);
        Turn(side * entryAngle, entryRadius);
        Turn(side * Mathf.PI, radius);
        Turn(-side * Mathf.PI, radius);

        // Original two compact 80–87-degree S-links, with the same seeded RNG
        // order, radius search and endpoint alignment as the committed generator.
        float linkAngle = (80f + (float)random.NextDouble() * 7f) * Mathf.Deg2Rad;
        float shift = Mathf.Abs(points[points.Count - 1].x) * .5f;
        float low = 8f, high = 30f;
        var trial = new List<Vector2>(128);
        for (int iteration = 0; iteration < 16; iteration++)
        {
            float testRadius = (low + high) * .5f;
            trial.Clear();
            trial.Add(Vector2.zero);
            Vector2 p = AppendTurn(trial, Vector2.zero, 0f, linkAngle, testRadius);
            p = AppendTurn(trial, p, linkAngle, -linkAngle, testRadius);
            if (Mathf.Abs(p.x) < shift) low = testRadius; else high = testRadius;
        }
        float linkRadius = (low + high) * .5f;
        for (int link = 0; link < 2; link++)
        {
            Turn(-side * linkAngle, linkRadius);
            Turn(side * linkAngle, linkRadius);
        }
        Vector2 aligned = points[points.Count - 1];
        aligned.x = 0;
        points[points.Count - 1] = aligned;
        float exitAngle = (54f + (float)random.NextDouble() * 10f) * Mathf.Deg2Rad;
        Turn(-side * exitAngle, entryRadius);
        Turn(side * exitAngle * 2, entryRadius);
        Turn(-side * exitAngle, entryRadius);
        aligned = points[points.Count - 1];
        aligned.x = 0;
        points[points.Count - 1] = aligned;
        advance = aligned.y;
        return Resample(points);

        void Turn(float angle, float turnRadius)
        {
            AppendTurn(points, points[points.Count - 1], heading, angle, turnRadius);
            heading += angle;
        }
    }

    private void AppendSamples(List<Vector2> points, double zBase)
    {
        var positions = new Vector3[points.Count];
        for (int i = 0; i < points.Count; i++)
        {
            Vector2 p = points[i];
            double z = zBase + p.y;
            float y = Height(p.x, z);
            positions[i] = new Vector3((float)(p.x - originX), y, (float)(z - originZ));
        }
        int first = Samples.Count;
        for (int i = 0; i < points.Count; i++)
        {
            if (first > 0 && i == 0) continue; // Shared boundary has one sample.
            Vector2 p = points[i];
            double z = zBase + p.y;
            var position = positions[i];
            if (Samples.Count > 0) distance += Vector3.Distance(Samples[Samples.Count - 1].position, position);
            Vector3 tangent = i == 0 || i == points.Count - 1
                ? new Vector3(0, Height(p.x,z+.5) - Height(p.x,z-.5), 1).normalized
                : (positions[i + 1] - positions[i - 1]).normalized;
            float crossfall = 0f;
            if (i > 1 && i + 2 < points.Count)
            {
                Vector2 before = (points[i] - points[i - 2]).normalized;
                Vector2 after = (points[i + 2] - points[i]).normalized;
                float turn = -Vector2.SignedAngle(before, after) * Mathf.Deg2Rad;
                // Proportional banking over the existing 5 m curvature window,
                // rather than saturating almost immediately at +/-5.5%. Early
                // saturation made the edge heave sharply at opposite-lock joins.
                crossfall = Mathf.Clamp(-turn * .12f, -.045f, .045f);
            }
            var water = AlpineLandscape.SampleWater(p.x,z,seed);
            // The rendered span also includes the first adjacent land sample.
            // Flatten banking before that entire span, not just flagged samples.
            float approach = water.river ? 1-Ease(Mathf.InverseLerp(
                BridgeShoreMargin+4f,BridgeShoreMargin+16f,water.shoreDistance)) : 0;
            crossfall *= 1-approach;
            Samples.Add(new Sample
            {
                position = position,
                forward = tangent,
                crossfall = crossfall,
                bridge = water.river && water.shoreDistance <= BridgeShoreMargin,
                region = (int)Math.Floor(z/AlpineLandscape.WatershedLength),
                shoulderHeight = Mathf.Lerp(.09f, .13f, approach),
                riverShoreDistance = water.river ? water.shoreDistance : float.MaxValue,
                distance = distance
            });
        }
    }

    private float Height(double x, double z) => AlpineLandscape.RouteHeight(x, z, seed);

    private static float Ease(float t) => t * t * t * (t * (t * 6 - 15) + 10);

    // C4 centreline continuity also gives the OFFSET road edges continuous
    // curvature/curvature rate. Cubic C2 centreline smoothing only made the
    // offset edges C1; their changing curvature could still read as little kinks.
    // Six-control quintic blending keeps the original tight bends within cm.
    public Sample SmoothSample(int segment,float t)
    {
        Sample a=Samples[segment],b=Samples[segment+1];
        if(t<=0||t>=1)
        {
            Sample knot=SmoothKnot(segment+(t>=1?1:0));
            knot.bridge=a.bridge||b.bridge;
            return knot;
        }
        Sample p0=Neighbour(segment-2),p1=Neighbour(segment-1),p4=Neighbour(segment+2),p5=Neighbour(segment+3);
        Vector3 d0=p0.position-a.position,d1=p1.position-a.position,d3=b.position-a.position,
            d4=p4.position-a.position,d5=p5.position-a.position;
        t=Mathf.Clamp01(t);
        float t2=t*t,t3=t2*t,t4=t3*t,t5=t4*t,u=1-t,u2=u*u;
        float w0=u2*u2*u/120,w1=(26-50*t+20*t2+20*t3-20*t4+5*t5)/120,
            w2=(66-60*t2+30*t4-10*t5)/120,w3=(26+50*t+20*t2-20*t3-20*t4+10*t5)/120,
            w4=(1+5*t+10*t2+10*t3+5*t4-5*t5)/120,w5=t5/120;
        Sample result=a;
        result.position=a.position+d0*w0+d1*w1+d3*w3+d4*w4+d5*w5;
        result.forward=(d0*(-5*u2*u2)+d1*(-50+40*t+60*t2-80*t3+25*t4)+
            d3*(50+40*t-60*t2-80*t3+50*t4)+d4*(5+20*t+30*t2+20*t3-25*t4)+d5*(5*t4)).normalized;
        result.crossfall=p0.crossfall*w0+p1.crossfall*w1+a.crossfall*w2+b.crossfall*w3+p4.crossfall*w4+p5.crossfall*w5;
        result.shoulderHeight=p0.shoulderHeight*w0+p1.shoulderHeight*w1+a.shoulderHeight*w2+
            b.shoulderHeight*w3+p4.shoulderHeight*w4+p5.shoulderHeight*w5;
        result.distance=a.distance+(b.distance-a.distance)*t;
        result.bridge=a.bridge||b.bridge;
        return result;
    }

    private Sample SmoothKnot(int index)
    {
        Sample centre=Samples[index];
        Sample farBefore=Neighbour(index-2),before=Neighbour(index-1),after=Neighbour(index+1),farAfter=Neighbour(index+2);
        Vector3 back=before.position-centre.position,ahead=after.position-centre.position,
            farBack=farBefore.position-centre.position,farAhead=farAfter.position-centre.position;
        // Every adjoining span uses this SAME arithmetic. Algebraically
        // equivalent t=0/t=1 formulas can differ by a float ULP, opening
        // hairline cracks in the duplicated render/collision vertices.
        centre.position+=(farBack+26*back+26*ahead+farAhead)/120;
        centre.forward=(5*(farAhead-farBack)+50*(ahead-back)).normalized;
        centre.crossfall=(farBefore.crossfall+26*before.crossfall+66*centre.crossfall+26*after.crossfall+farAfter.crossfall)/120;
        centre.shoulderHeight=(farBefore.shoulderHeight+26*before.shoulderHeight+66*centre.shoulderHeight+
            26*after.shoulderHeight+farAfter.shoulderHeight)/120;
        return centre;
    }

    private Sample Neighbour(int index)
    {
        if(index>=0&&index<Samples.Count)return Samples[index];
        int edge=index<0?0:Samples.Count-1;
        Sample sample=Samples[edge];
        Vector3 delta=index<0?Samples[1].position-sample.position:sample.position-Samples[edge-1].position;
        sample.position+=delta*(index-edge);
        return sample;
    }

    private static List<Vector2> Resample(List<Vector2> source)
    {
        var result = new List<Vector2>(source.Count + 8) { source[0] };
        float carry = 0f;
        for (int i = 1; i < source.Count; i++)
        {
            Vector2 a = source[i - 1], delta = source[i] - a;
            float length = delta.magnitude;
            while (length > .00001f && carry + length >= Step)
            {
                a += delta * ((Step - carry) / length);
                result.Add(a);
                delta = source[i] - a;
                length = delta.magnitude;
                carry = 0f;
            }
            carry += length;
        }
        Vector2 end = source[source.Count - 1];
        float remainder = Vector2.Distance(result[result.Count - 1], end);
        if (remainder < .5f && result.Count > 1) result[result.Count - 1] = end;
        else if (remainder > .0001f) result.Add(end);
        return result;
    }

    private static Vector2 AppendTurn(List<Vector2> points, Vector2 start, float heading, float angle, float radius)
    {
        const float transfer = 3f;
        float sweep = Mathf.Abs(angle);
        float length = radius * sweep + transfer;
        int steps = Mathf.CeilToInt(length / Step);
        Vector2 p = start;
        for (int i = 1; i <= steps; i++)
        {
            float s = (i - .5f) * length / steps;
            float phase;
            if (s < transfer)
            {
                float u = s / transfer;
                phase = transfer / radius * (u * u * u - .5f * u * u * u * u);
            }
            else if (s > length - transfer)
            {
                float u = (length - s) / transfer;
                phase = sweep - transfer / radius * (u * u * u - .5f * u * u * u * u);
            }
            else phase = (s - transfer * .5f) / radius;
            float direction = heading + Mathf.Sign(angle) * phase;
            p += new Vector2(Mathf.Sin(direction), Mathf.Cos(direction)) * (length / steps);
            points.Add(p);
        }
        return p;
    }

    public void EnsureAhead(double distanceAhead)
    {
        if (downhill) return;
        while (Samples.Count == 0 || distance < distanceAhead) AppendCell();
    }

    public void TrimBefore(double keepFrom)
    {
        if (downhill) return; // Fixed route remains available for restart/grading.
        int count = 0;
        while (count + 1 < Samples.Count && Samples[count + 1].distance < keepFrom) count++;
        if (count > 0) Samples.RemoveRange(0, count);
    }

    public void Shift(Vector3 offset)
    {
        originX += offset.x;
        originZ += offset.z;
        for (int i = 0; i < Samples.Count; i++)
        {
            Sample sample = Samples[i];
            sample.position -= offset;
            Samples[i] = sample;
        }
    }
}
