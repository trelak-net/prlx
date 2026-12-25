// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>Distances along the passage axis. The square rim extends 50 m to each side of the plane.</summary>
public readonly record struct TransitHull(double Diameter, double Length, double Offset, double Tilt)
{
    public const double OuterRadius = 1000, Opening = 900, HalfDepth = 50;
    // Maximize the radial projection of a circular end cap, including the transverse axis.
    public double Clearance
    {
        get
        {
            double sine = Math.Abs(Math.Sin(Tilt)), cosine = Math.Abs(Math.Cos(Tilt));
            double r = Diameter * .5, h = Length * .5;
            double radius = h * cosine >= r * sine ? h * sine + r * cosine : Math.Sqrt(h * h + r * r);
            return Opening - Math.Abs(Offset) - radius;
        }
    }
    public double Extent => Length * .5 * Math.Abs(Math.Cos(Tilt)) + Diameter * .5 * Math.Abs(Math.Sin(Tilt));
    public bool Fits => Diameter > 0 && Length > 0 && Clearance > 0;
    public bool Occupies(double center) => Math.Abs(center) <= Extent + HalfDepth;
    public double Across(double center) => Math.Clamp(.5 - center / (2 * Extent), 0, 1);
}

public readonly record struct LogEntry(long Tick, string Id, Vec3 Observer, Vec3 Bearing);

public sealed partial class FlightSession
{
    private LogEntry[] _log = [];
    public IReadOnlyList<LogEntry> Log => Array.AsReadOnly(_log);
    public int Reports => Seconds < 35 ? 0 : Seconds < 140 ? 1 : Seconds < 320 ? 2 : Seconds < 600 ? 3 : 4;
    public bool Located => _log.Any(x => x.Id == "FIX");
    public bool Identified => _log.Any(x => x.Id == "GATE");
    public bool Surveyed => _log.Any(x => x.Id == "PHOBOS");
    public bool HasSample => _log.Any(x => x.Id == "SAMPLE");
    public bool Inspected => _log.Any(x => x.Id == "NOZZLE");
    private void Record(string id, Vec3 bearing = default)
    {
        if (_log.Length >= 512) return;
        _log = [.. _log, new(Tick, id, Ship.Position, bearing)];
    }

    private Vec3 SightLine(string id)
    {
        if (id == "55CNC") return Star.Catalog.First(s => s.Hd == 75732).Direction;
        if (id == "S17") return Frames.Equatorial(137.22, -11.63);
        if (id == "K27")
        {
            if (Reports < 4 || FarSide) throw new InvalidOperationException("No survey report.");
            var d = World.Gate(false, Seconds).Position - Ship.Position;
            return d + (Located ? default : new Vec3(4e7, -8e7, 0));
        }
        var p = id switch
        {
            "sun" => World.Sun(Seconds).Position,
            _ when id.Contains('/') => World.Sun(Seconds).Position + BodyCatalog.Get(id).Heliocentric(Seconds).Position,
            World.Phobos => World.PhobosAt(Seconds).Position,
            _ => World.Center(World.Host(id), Seconds).Position
        };
        return p - Ship.Position;
    }

    public Vec3 Bearing(string id) => SightLine(id).Unit();

    public bool Visible(string id)
    {
        if (FarSide) return false;
        Vec3 sight = SightLine(id);
        Vec3 ray = sight.Unit();
        double range = id is "55CNC" or "S17" ? double.PositiveInfinity : sight.Length;
        bool Covered(Vec3 d, double radius) => d.Dot(ray) > 0 && d.Dot(ray) < range && d.Cross(ray).Length < radius;
        if (id != "sun" && Covered(World.Sun(Seconds).Position - Ship.Position, 6.96e8)) return false;
        if (id != World.Phobos && Covered(World.PhobosAt(Seconds).Position - Ship.Position, MarsSystem.PhobosRadius)) return false;
        foreach (var body in World.Sites)
        {
            if (body.Spk <= 0 || body.Id == id) continue;
            var d = World.Center(body, Seconds).Position - Ship.Position;
            if (Covered(d, body.Radius)) return false;
        }
        return true;
    }

    public bool Observe(string id)
    {
        if (!Visible(id) || _log.Length >= 500) return false;
        Vec3 bearing = Bearing(id);
        if (id == "K27" && !Located)
        {
            var previous = _log.FirstOrDefault(e => e.Id == "K27");
            if (previous.Id != null)
            {
                if (Tick - previous.Tick < 60 * Rate || (Ship.Position - previous.Observer).Length < 100000) return false;
                Record("FIX", bearing);
                return true;
            }
        }
        Record(id == World.Phobos && Attached?.StationId == World.Phobos ? "PHOBOS" : id, bearing);
        return true;
    }

    public bool InspectRelay()
    {
        if (Attached?.StationId != World.Relay || !Located || Identified) return false;
        Record("GATE");
        return true;
    }

    public double AxialPosition => Passage.Local(World.Gate(FarSide, Seconds), Ship.Position).Z;
    public bool GateOccupied => InTransit && new TransitHull(7, 9, 0, 0).Occupies(AxialPosition);
    private long CrossGate(long requested, Arc arc)
    {
        long count = Math.Min(requested, 1);
        Tick += count;
        double t = Seconds;
        bool outbound = _origin.StationId == World.Relay;
        double sign = outbound ? 1 : -1;
        double duration = (arc.End - arc.Start) / (double)Rate;
        double u = (Tick - arc.Start) / (double)(arc.End - arc.Start);
        const double edge = 188;
        double z = sign * edge * (1 - 2 * u * u * (3 - 2 * u));
        double speed = -sign * edge * 12 * u * (1 - u) / duration;
        var gate = World.Gate(FarSide, t);
        Body turn = arc.Sample(Tick, Rate, out _);
        Ship = new(gate.Position + Vec3.Back * z, gate.Velocity + Vec3.Back * speed, turn.Attitude, turn.Omega);
        if ((u >= .5) == (outbound != FarSide))
        {
            Ship = Passage.Map(gate, World.Gate(!FarSide, t), Ship);
            FarSide = !FarSide;
            Record(FarSide ? "CROSS" : "RETURN");
        }
        LastCommand = new(Ship.Attitude.Inverse.Apply(Vec3.Back * (-sign * edge * 12 * (1 - 2 * u) * Craft.Mass / (duration * duration))), default);
        if (Tick == arc.End) NextArc(arc);
        return count;
    }
}
