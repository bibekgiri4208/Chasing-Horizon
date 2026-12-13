using System;
using System.Collections.Generic;
using UnityEngine;

// Independent of scene objects: a seeded, C1-continuous sequence of drift roads.
// Every section is a circular bend with a short curvature transfer; there are
// no straight primitives, sinusoidal straightaways, or straight return legs.
public sealed class AlpineRoadPath
{
    public const float Step = 1.25f;

    public struct Sample
    {
        public Vector3 position;
        public Vector3 forward;
        public float crossfall;
        public double distance;
        public Vector3 Right => new Vector3(forward.z, crossfall, -forward.x).normalized;
    }

    public readonly List<Sample> Samples = new List<Sample>();
    private readonly int seed;
    private int nextCell;
    private double nextCellZ;
    private double distance;
    private double originX, originZ;

    public AlpineRoadPath(int seed) { this.seed = seed; }

    public static float RoadHeight(double z)
    {
        return 4f * Mathf.Sin((float)(z % (Math.PI * 2 / .011)) * .011f)
            + 1.2f * Mathf.Sin((float)(z % (Math.PI * 2 / .033)) * .033f);
    }

    public void AppendCell()
    {
        var random = new System.Random(unchecked(seed * 397 ^ nextCell * 7919));
        float side = random.Next(2) == 0 ? -1f : 1f;
        float radius = 12f + (float)random.NextDouble() * 3f;
        float entryRadius = 12f + (float)random.NextDouble() * 2f;
        float entryAngle = (55f + (float)random.NextDouble() * 10f) * Mathf.Deg2Rad;
        double zBase = nextCellZ;
        var points = new List<Vector2>(512) { Vector2.zero };
        float heading = 0f;

        // Sustained opposite-lock entry: 55–65°, then 110–130°, then back.
        // Constant-radius cores mean the driver is always carrying steering.
        Turn(side * entryAngle, entryRadius);
        Turn(-side * entryAngle * 2, entryRadius);
        Turn(side * entryAngle, entryRadius);
        Turn(side * Mathf.PI, radius);
        Turn(-side * Mathf.PI, radius);

        // Two compact 80–87° S-links shift the road back across the valley.
        // A single broad S here would recreate the old, nearly-straight exit.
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
        nextCellZ += aligned.y;

        // Re-space the curved primitives by actual arc length, keeping regular
        // wall panels without introducing straight connector sections.
        points = Resample(points);
        int first = Samples.Count;
        for (int i = 0; i < points.Count; i++)
        {
            if (first > 0 && i == 0) continue; // Shared boundary has one sample.
            Vector2 p = points[i];
            double z = zBase + p.y;
            var position = new Vector3((float)(p.x - originX), RoadHeight(z), (float)(z - originZ));
            if (Samples.Count > 0) distance += Vector3.Distance(Samples[Samples.Count - 1].position, position);
            Vector2 tangent = i == 0 || i == points.Count - 1
                ? Vector2.up : (points[i + 1] - points[i - 1]).normalized;
            float crossfall = 0f;
            if (i > 1 && i + 2 < points.Count)
            {
                Vector2 before = (points[i] - points[i - 2]).normalized;
                Vector2 after = (points[i + 2] - points[i]).normalized;
                float turn = -Vector2.SignedAngle(before, after) * Mathf.Deg2Rad;
                crossfall = Mathf.Clamp(-turn * .65f, -.055f, .055f);
            }
            Samples.Add(new Sample
            {
                position = position,
                forward = new Vector3(tangent.x, 0f, tangent.y),
                crossfall = crossfall,
                distance = distance
            });
        }
        nextCell++;

        void Turn(float angle, float turnRadius)
        {
            AppendTurn(points, points[points.Count - 1], heading, angle, turnRadius);
            heading += angle;
        }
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
        while (Samples.Count == 0 || distance < distanceAhead) AppendCell();
    }

    public void TrimBefore(double keepFrom)
    {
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
