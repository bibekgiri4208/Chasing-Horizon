using System.Collections.Generic;
using UnityEngine;

public sealed partial class AlpineRoadPath
{
    // Fixed survey in metres. Positive sweeps turn clockwise from north.
    private void AppendSakuraPass()
    {
        var plan = new List<Vector2> { Vector2.zero };
        float heading = 0;
        void Straight(float length) => plan.Add(plan[plan.Count - 1] +
            new Vector2(Mathf.Sin(heading), Mathf.Cos(heading)) * length);
        void Bend(float degrees, float radius)
        {
            float turn = degrees * Mathf.Deg2Rad;
            AppendTurn(plan, plan[plan.Count - 1], heading, turn, radius);
            heading += turn;
        }

        // Sakura Meadow: room for the grid, then two broad weight transfers.
        Straight(34); Bend(59, 34); Bend(-119, 27); Bend(120, 26); Bend(-60, 30); Straight(7);
        // Blossom Forest: the last left opens directly onto the skyline.
        Bend(-72, 23); Bend(144, 18); Bend(-147, 17); Bend(150, 19);
        Bend(-151, 16); Bend(152, 17); Bend(-148, 20); Bend(72, 24); Straight(6);
        // Mountain Ridge: traverse east, overlooking both return traverses.
        Bend(84, 37); Bend(54, 30); Bend(-100, 34); Bend(106, 31); Bend(-54, 36); Straight(6);
        // Valley Descent: two full switchbacks with offset S-links.
        Bend(-180, 33); Bend(52, 19); Bend(-104, 18); Bend(52, 19);
        Bend(180, 30); Bend(-58, 20); Bend(116, 18); Bend(-58, 20);
        // Spring Valley: accelerate out of the cut; last 105 m are runoff.
        Bend(-90, 37); Bend(-65, 34); Bend(130, 23); Bend(-127, 22); Bend(122, 24);
        Bend(-120, 24); Bend(119, 26); Bend(-59, 34); Straight(126);

        var knots = Resample(plan);
        float station = 0;
        for (int i = 0; i < knots.Count; i++)
        {
            if (i > 0) station += Vector2.Distance(knots[i - 1], knots[i]);
            // Integrate linear grade changes so the crests are tangent at both ends.
            float Ramp(float start, float end)
            {
                float u = Mathf.Clamp(station - start, 0, end - start);
                return u * u / (2 * (end - start)) + Mathf.Max(0, station - end);
            }
            float y = 94 + .049f * Ramp(54, 115) - .080f * Ramp(172, 224)
                + .105f * Ramp(245, 316) - .057f * Ramp(535, 640)
                - .098f * Ramp(742, 858) + .060f * Ramp(1300, 1400)
                + .055f * Ramp(1420, 1500) - .034f * Ramp(1530, 1590);
            var p = new Vector3(knots[i].x, y, knots[i].y);
            if (i > 0) distance += Vector3.Distance(Samples[i - 1].position, p);
            Samples.Add(new Sample { position = p, distance = distance, shoulderHeight = .09f,
                riverShoreDistance = float.MaxValue });
        }
        for (int i = 0; i < Samples.Count; i++)
        {
            Vector3 Point(int offset) => Samples[Mathf.Clamp(i + offset, 0, Samples.Count - 1)].position;
            var s = Samples[i];
            s.forward = (Point(1) - Point(-1)).normalized;
            float turn = Vector3.SignedAngle(s.position - Point(-7), Point(7) - s.position, Vector3.up);
            s.crossfall = Mathf.Clamp(-turn * .0022f, -.037f, .037f);
            Samples[i] = s;
        }
    }
}
