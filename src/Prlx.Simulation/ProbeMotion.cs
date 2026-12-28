// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public sealed partial class FlightSession
{
    private static bool BoundOrbit(Vec3 p, Vec3 v, CatalogBody host, out double a, out Vec3 eccentricity)
    {
        a = 1 / (2 / p.Length - v.Dot(v) / host.GM);
        eccentricity = v.Cross(p.Cross(v)) / host.GM - p.Unit();
        return a > 0 && double.IsFinite(a) && a * (1 - eccentricity.Length) > host.Radius + 1;
    }

    private bool SafeOrbit(FieldDevice d)
    {
        if (BodyCatalog.Find(d.HostId) is not { } host) return false;
        var center = host.Center(d.ReleasedTick / (double)Rate);
        return BoundOrbit(d.Anchor.Position - center.Position, d.Anchor.Velocity - center.Velocity, host, out _, out _);
    }

    // Propagate from the release state, without accumulating per-frame drift at high time scales.
    private Body FreeProbeAt(FieldDevice device, double seconds)
    {
        double dt = Elapsed(device, seconds);
        var body = device.Anchor;
        if (dt == 0) return body;
        var host = BodyCatalog.Get(device.HostId);
        var origin = host.Center(device.ReleasedTick / (double)Rate);
        Vec3 p = body.Position - origin.Position, v = body.Velocity - origin.Velocity;
        if (!BoundOrbit(p, v, host, out double a, out var eccentricity))
            throw new InvalidDataException("Unsafe instrument release orbit.");
        double e = eccentricity.Length;
        var x = e > 1e-12 ? eccentricity.Unit() : p.Unit();
        var y = p.Cross(v).Unit().Cross(x);
        double b = a * Math.Sqrt(1 - e * e);
        double epoch = Math.Atan2(p.Dot(y) / b, p.Dot(x) / a + e);
        double n = Math.Sqrt(host.GM / (a * a * a));
        double mean = Math.IEEERemainder(epoch - e * Math.Sin(epoch) + n * dt, Math.Tau);
        double anomaly = e < .8 ? mean : Math.CopySign(Math.PI, mean);
        for (int i = 0; i < 18; i++)
        {
            double change = (anomaly - e * Math.Sin(anomaly) - mean) / (1 - e * Math.Cos(anomaly));
            anomaly -= change;
            if (Math.Abs(change) < 1e-14) break;
        }
        var (s, c) = Math.SinCos(anomaly);
        return World.Add(host.Center(seconds), new(x * (a * (c - e)) + y * (b * s),
            (y * (b * c) - x * (a * s)) * (n / (1 - e * c)),
            (body.Attitude * Rotation.FromRadians(body.Omega * dt)).Unit(), body.Omega));
    }
}
