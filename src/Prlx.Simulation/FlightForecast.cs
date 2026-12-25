// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>Time from the simulation epoch, center distance and relative speed in SI units.</summary>
public readonly record struct Encounter(double Seconds, double Distance, double Speed);

/// <summary>One sample per second plus the end of the last tick if an impact cuts the path short.</summary>
public sealed record FlightForecast(IReadOnlyList<Snapshot> Samples, Encounter Closest, FlightHazard Impact)
{
    public const int Horizon = 3600;

    public static FlightForecast Predict(FreeFlight source, Pulse? preview = null, int seconds = Horizon,
        CancellationToken cancellation = default)
    {
        if (seconds is < 1 or > Horizon) throw new ArgumentOutOfRangeException(nameof(seconds));
        var flight = source.Copy();
        if (preview is Pulse burn && !flight.Schedule(burn))
            throw new ArgumentException("Invalid or overlapping burn.", nameof(preview));
        int rate = flight.Scenario.Rate;
        var samples = new List<Snapshot>(seconds + 1) { flight.Current };
        var before = flight.Current;
        Vec3 r = before.Ship.Position - before.Station.Position;
        double best = r.Dot(r);
        var closest = new Encounter(before.Seconds, r.Length, (before.Ship.Velocity - before.Station.Velocity).Length);
        for (int i = 1; i <= seconds * rate && flight.Impact == FlightHazard.None; i++)
        {
            if (i % rate == 1) cancellation.ThrowIfCancellationRequested();
            flight.Step();
            var after = flight.Current;
            Vec3 end = after.Ship.Position - after.Station.Position;
            Vec3 step = end - r;
            double f = FreeFlight.Nearest(r, step);
            Vec3 point = r + step * f;
            double distance = point.Dot(point);
            if (distance < best)
            {
                best = distance;
                Vec3 velocity = (before.Ship.Velocity - before.Station.Velocity)
                    .Lerp(after.Ship.Velocity - after.Station.Velocity, f);
                closest = new(before.Seconds + f / rate, Math.Sqrt(distance), velocity.Length);
            }
            if (i % rate == 0 || flight.Impact != FlightHazard.None) samples.Add(after);
            r = end;
            before = after;
        }
        return new(samples.AsReadOnly(), closest, flight.Impact);
    }
}
