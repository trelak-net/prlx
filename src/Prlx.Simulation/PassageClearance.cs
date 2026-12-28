// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>Clearance in the local throat frame. Both end stations keep fixed axes in this frame.</summary>
public static class PassageClearance
{
    // Maximum transverse distance of the adapter and the eight hull corners.
    public static double Margin(HullProfile hull, Vec3 offset, Rotation attitude)
    {
        double Distance(Vec3 point)
        {
            Vec3 p = offset + attitude.Apply(point);
            return Math.Sqrt(p.X * p.X + p.Y * p.Y);
        }
        double radius = Distance(hull.Receiver.Offset);
        for (int i = 0; i < 8; i++)
            radius = Math.Max(radius, Distance(new((i & 1) == 0 ? hull.Min.X : hull.Max.X,
                (i & 2) == 0 ? hull.Min.Y : hull.Max.Y, (i & 4) == 0 ? hull.Min.Z : hull.Max.Z)));
        return TransitHull.Opening - radius;
    }

    // Conservative reservation of the full passage during a stop or reversal.
    public static bool Intersects(Vec3 from, Vec3 to, double radius, double halfLength)
    {
        double lo = 0, hi = 1;
        double limit = halfLength + radius;
        Vec3 delta = to - from;
        if (!EarthStations.Clip(from.Z, delta.Z, -limit, limit, ref lo, ref hi)) return false;
        double d2 = delta.X * delta.X + delta.Y * delta.Y;
        double u = d2 > 0 ? Math.Clamp(-(from.X * delta.X + from.Y * delta.Y) / d2, lo, hi) : lo;
        Vec3 p = from + delta * u;
        return p.X * p.X + p.Y * p.Y <= Math.Pow(TransitHull.Opening + radius, 2);
    }
}

public sealed partial class FlightSession
{
    private bool PassageAvailable(double reach)
    {
        foreach (bool far in new[] { false, true })
        {
            string id = far ? World.Far : World.Relay;
            var station = World.Station(id, Seconds);
            var basePoint = station.Position - World.Gate(far, Seconds).Position;
            if (PassageClearance.Intersects(basePoint, basePoint, 260, reach)) return false;
            foreach (var berth in _occupied)
            {
                if (berth.StationId != id || TrafficAt(berth) is not { } traffic) continue;
                var port = Socket(berth);
                Vec3 At(double gap) => basePoint + station.Attitude.Apply(port.Offset + port.Normal * (gap + ShuttlePose.Length / 2));
                double end = traffic.Phase == TrafficPhase.Leaving ? ShuttlePose.Corridor + Coupling.Stroke : 0;
                if (PassageClearance.Intersects(At(traffic.Coupling.Gap), At(end), 6, reach)) return false;
            }
        }
        return true;
    }
}
