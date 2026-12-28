// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public sealed partial record Arc
{
    // Use the convex hull of each relative Hermite segment. Subdivide only
    // ambiguous segments, refreshing both ephemeris and ship at each split.
    public bool Intersects(long first, long last, int rate, Func<double, Body> center, double radius)
    {
        Body Relative(long tick)
        {
            var p = Sample(tick, rate, out _);
            var q = center(tick / (double)rate);
            return p with { Position = p.Position - q.Position, Velocity = p.Velocity - q.Velocity };
        }

        bool Test(long begin, long end, Body a, Body b)
        {
            double dt = (end - begin) / (double)rate;
            if (a.Position.Length <= radius || b.Position.Length <= radius) return true;
            Vec3 delta = b.Position - a.Position;
            double u = delta.Length > 0 ? Math.Clamp(-a.Position.Dot(delta) / delta.Dot(delta), 0, 1) : 0;
            Vec3 closest = a.Position + delta * u;
            // Each inner control point differs from the straight chord by
            // one third of the difference between endpoint and mean travel.
            double margin = Math.Max((a.Velocity * dt - delta).Length, (b.Velocity * dt - delta).Length) / 3;
            if (closest.Length > radius + margin) return false;
            if (end - begin <= 1) return true;
            long mid = begin + (end - begin) / 2;
            Body m = Relative(mid);
            return Test(begin, mid, a, m) || Test(mid, end, m, b);
        }

        return Test(first, last, Relative(first), Relative(last));
    }
}
