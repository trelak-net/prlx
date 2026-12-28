// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public enum TrafficPhase { Arriving, Docked, Leaving }
public readonly record struct ShuttlePose(TrafficPhase Phase, Coupling Coupling)
{
    public const double Length = 8;
    public const double Corridor = 120;
    public const int TravelSeconds = 60;
    public const int Duration = TravelSeconds + Prlx.Simulation.Coupling.Duration;
    public double Center => Coupling.Gap + Length / 2;
}

public sealed partial class FlightSession
{
    private readonly record struct Shuttle(Berth Port, long Start, bool Outbound)
    {
        public long End(int rate) => Start + (long)ShuttlePose.Duration * rate;

        public ShuttlePose? Sample(long tick, int rate)
        {
            double elapsed = (tick - Start) / (double)rate;
            if (elapsed >= ShuttlePose.Duration) return Outbound ? null : Seated;
            var phase = Outbound ? TrafficPhase.Leaving : TrafficPhase.Arriving;
            if (Outbound && elapsed < Coupling.Duration)
                return new(phase, Coupling.Sample(elapsed, true));
            if (!Outbound && elapsed >= ShuttlePose.TravelSeconds)
                return new(phase, Coupling.Sample(elapsed - ShuttlePose.TravelSeconds, false));

            // Cubic along the moving port normal. The terminal speed at the open latches
            // is 0.2 m/s on approach and 0.4 m/s at release. The other end is stationary.
            double u = (Outbound ? ShuttlePose.Duration - elapsed : elapsed) / ShuttlePose.TravelSeconds;
            double rest = 1 - u;
            double speed = Outbound ? .4 : .2;
            double gap = Coupling.Stroke + ShuttlePose.Corridor * rest * rest * (1 + 2 * u)
                + speed * ShuttlePose.TravelSeconds * u * u * rest;
            double velocity = -6 * ShuttlePose.Corridor * rest * u / ShuttlePose.TravelSeconds + speed * u * (2 - 3 * u);
            return new(phase, new(0, 0, gap, Outbound ? -velocity : velocity));
        }
    }

    private static readonly ShuttlePose Seated = new(TrafficPhase.Docked, new(1, 1, 0, 0));
    private Shuttle[] _shuttles = [];

    public ShuttlePose? TrafficAt(Berth port) => TrafficAt(port, Tick);

    private ShuttlePose? TrafficAt(Berth port, long tick)
    {
        if (Array.IndexOf(_occupied, port) < 0) return null;
        foreach (var shuttle in _shuttles)
            if (shuttle.Port == port) return shuttle.Sample(tick, Rate);
        return Seated;
    }

    public bool ToggleTraffic(Berth port)
    {
        if (!CanRequestDocking || !NearbyPorts().Contains(port) || Closed == port || port == Connected ||
            _shuttles.Any(s => s.Port == port) || Tick + (long)ShuttlePose.Duration * Rate >= (long)World.Duration * Rate) return false;
        // Never introduce a moving vehicle through a ship already in its corridor.
        var station = port.StationAt(Seconds);
        if (ShuttleConflict(Socket(port), station, station, Ship, Ship, 0, ShuttlePose.Corridor + Coupling.Stroke)) return false;
        bool outbound = IsOccupied(port);
        if (!outbound && !SetOccupied(port, true)) return false;
        _shuttles = [.. _shuttles, new(port, Tick, outbound)];
        return true;
    }

    private void CompleteTraffic()
    {
        foreach (var shuttle in _shuttles)
        {
            if (Tick < shuttle.End(Rate)) continue;
            if (shuttle.Outbound) _occupied = _occupied.Where(port => port != shuttle.Port).ToArray();
            _shuttles = _shuttles.Where(s => s != shuttle).ToArray();
        }
    }

    private void RestoreTraffic(Shuttle[]? traffic)
    {
        if (traffic == null) return;
        if (traffic.Select(s => s.Port).Distinct().Count() != traffic.Length ||
            traffic.Any(s => !_occupied.Contains(s.Port) || s.Start < 0 || s.Start > Tick ||
                s.End(Rate) <= Tick || s.End(Rate) >= (long)World.Duration * Rate))
            throw new InvalidDataException("Invalid shuttle movement.");
        _shuttles = traffic;
    }

    private bool TrafficConflict(string station, Body a, Body b, Body from, Body to, long start, long end)
    {
        foreach (var port in _occupied)
        {
            if (port.StationId != station || TrafficAt(port, start) is not { } first) continue;
            double gap = TrafficAt(port, end)?.Coupling.Gap ?? ShuttlePose.Corridor + Coupling.Stroke;
            if (ShuttleConflict(Socket(port), a, b, from, to, first.Coupling.Gap, gap)) return true;
        }
        return false;
    }

    // Sweep the player's projected hull against an 8 m service craft in port axes.
    private bool ShuttleConflict(Port socket, Body a, Body b, Body from, Body to, double gap0, double gap1)
    {
        var middle = Profile == null ? default : (Profile.Max + Profile.Min) * .5;
        var half = Profile == null ? new Vec3(3.2, 1.8, 4) : (Profile.Max - Profile.Min) * .5;
        Vec3 Offset(Body station, Body ship, double gap) =>
            station.Attitude.Inverse.Apply(ship.Position - station.Position + ship.Attitude.Apply(middle))
            - socket.Offset - socket.Normal * (gap + ShuttlePose.Length / 2);
        var p = Offset(a, from, gap0);
        var delta = Offset(b, to, gap1) - p;
        Rotation first = from.Attitude.Inverse * a.Attitude, last = to.Attitude.Inverse * b.Attitude;
        double Projection(Vec3 axis) => Math.Abs(axis.X) * half.X + Math.Abs(axis.Y) * half.Y + Math.Abs(axis.Z) * half.Z;
        double lo = 0, hi = 1;
        bool Slab(Vec3 axis, double size)
        {
            double bound = size + Math.Max(Projection(first.Apply(axis)), Projection(last.Apply(axis)));
            return EarthStations.Clip(p.Dot(axis), delta.Dot(axis), -bound, bound, ref lo, ref hi);
        }
        return Slab(socket.Normal, ShuttlePose.Length / 2) && Slab(socket.Up, 1.8) && Slab(socket.Up.Cross(socket.Normal), 3.2);
    }
}
