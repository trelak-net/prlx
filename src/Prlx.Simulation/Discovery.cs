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

/// <summary>Fit two directions in the frame that rotates with the candidate circular orbit.</summary>
public static class SurveyOrbit
{
    public const double Radius = 44 * World.Au;
    public static readonly Rotation Plane = Rotation.FromRadians(Vec3.Right * (29.44 * Frames.Degrees));
    private static readonly double Rate = Math.Sqrt(LunarSystem.SunGM / (Radius * Radius * Radius));
    private static Rotation Frame(double seconds) => Plane * Rotation.FromRadians(Vec3.Back * (Rate * seconds));

    public static bool TryLocate(LogEntry first, LogEntry second, int frequency, out Vec3 position)
    {
        position = default;
        if (frequency <= 0 || second.Tick - first.Tick < 60L * frequency ||
            (second.Observer - first.Observer).Length < 100000) return false;
        double t1 = first.Tick / (double)frequency, t2 = second.Tick / (double)frequency;
        if (t1 < 0 || t2 > World.Duration) return false;
        var a = Frame(t1).Inverse;
        var b = Frame(t2).Inverse;
        Vec3 p = a.Apply(first.Observer - World.Sun(t1).Position);
        Vec3 q = b.Apply(second.Observer - World.Sun(t2).Position);
        Vec3 u = a.Apply(first.Bearing), v = b.Apply(second.Bearing);
        Vec3 cross = u.Cross(v);
        double square = cross.Dot(cross);
        if (square < 1e-20) return false;
        double left = (q - p).Cross(v).Dot(cross) / square;
        double right = (q - p).Cross(u).Dot(cross) / square;
        if (!(left > 0 && right > 0)) return false;
        Vec3 x = p + u * left, y = q + v * right;
        Vec3 mean = (x + y) * .5;
        if ((x - y).Length > 1e7 || Math.Abs(mean.Length - Radius) > .1 * World.Au || Math.Abs(mean.Z) > .05 * World.Au) return false;
        position = World.Sun(t2).Position + Frame(t2).Apply(mean);
        return true;
    }
}

public sealed partial class FlightSession
{
    private LogEntry[] _log = [];
    public IReadOnlyList<LogEntry> Log => Array.AsReadOnly(_log);
    public static IReadOnlyList<int> BulletinTimes { get; } = Array.AsReadOnly(new[] { 35, 140, 320, 600 });
    public int Reports => BulletinTimes.Count(t => Seconds >= t);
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
            _ when id.Contains('/') => BodyCatalog.Get(id).Center(Seconds).Position,
            World.Phobos => World.PhobosAt(Seconds).Position,
            _ => World.Center(World.Host(id), Seconds).Position
        };
        return p - Ship.Position;
    }

    public Vec3 Bearing(string id) => SightLine(id).Unit();

    // A docked ship starts with a suggested port. It is not an approved route.
    public bool HasFlightTarget => !FreeFlight && (Attached == null || DepartureTick != null) &&
        !(Leg == StationLeg.Unlocking && !Automatic && Target == Origin);

    public string? ScopeDestination => FarSide || !HasFlightTarget ? null :
        Orbit is { } goal ? goal.Body.CanPoint ? goal.Body.Instrument : null :
        Target.StationId switch
        {
            EarthStations.A or EarthStations.B => "earth",
            World.Relay or World.Far => null,
            _ => Target.StationId
        };

    public bool Visible(string id) => !FarSide && Occluder(id) == null;

    public string? Occluder(string id)
    {
        if (FarSide) return null;
        Vec3 sight = SightLine(id);
        Vec3 ray = sight.Unit();
        double range = id is "55CNC" or "S17" ? double.PositiveInfinity : sight.Length;
        double nearest = range;
        string? blocker = null;
        void Consider(string body, Vec3 d, double radius)
        {
            double along = d.Dot(ray);
            if (body == id || along <= 0 || along >= nearest || d.Cross(ray).Length >= radius) return;
            nearest = along;
            blocker = body;
        }
        Consider("sun", World.Sun(Seconds).Position - Ship.Position, 6.96e8);
        Consider(World.Phobos, World.PhobosAt(Seconds).Position - Ship.Position, MarsSystem.PhobosRadius);
        foreach (var body in World.Sites)
            if (body.Spk > 0) Consider(body.Id, World.Center(body, Seconds).Position - Ship.Position, body.Radius);
        return blocker;
    }

    public bool Observe(string id)
    {
        if (!Visible(id) || _log.Length >= 500) return false;
        Vec3 bearing = Bearing(id);
        if (id == "K27" && !Located)
        {
            // The telescope centers the search area. The measurement uses the source within that field.
            bearing = (World.Gate(false, Seconds).Position - Ship.Position).Unit();
            var previous = _log.LastOrDefault(e => e.Id == "K27");
            if (previous.Id != null)
            {
                if (Tick - previous.Tick < 60 * Rate || (Ship.Position - previous.Observer).Length < 100000) return false;
                if (!SurveyOrbit.TryLocate(previous, new(Tick, "K27", Ship.Position, bearing), Rate, out _))
                {
                    Record("K27", bearing);
                    return true;
                }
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
    private const double PassageEdge = 188;
    private Body GateApproach(Berth berth, double time)
    {
        if (Profile == null) return Ahead(berth, time, 3300);
        bool far = berth.StationId == World.Far;
        var gate = World.Gate(far, time);
        return gate with
        {
            Position = gate.Position + Vec3.Back * (far ? -PassageEdge : PassageEdge),
            Attitude = AtBerth(berth, time).Attitude
        };
    }
    public bool GateOccupied
    {
        get
        {
            if (!InTransit) return false;
            if (Profile == null) return new TransitHull(7, 9, 0, 0).Occupies(AxialPosition);
            var axis = Ship.Attitude.Inverse.Apply(Vec3.Back);
            var half = (Profile.Max - Profile.Min) * .5;
            double extent = half.Dot(new(Math.Abs(axis.X), Math.Abs(axis.Y), Math.Abs(axis.Z)));
            double center = (Profile.Max + Profile.Min).Dot(axis) * .5;
            double end = Receiver.Offset.Dot(axis);
            double z = AxialPosition;
            return z + Math.Min(center - extent, end) <= TransitHull.HalfDepth && z + Math.Max(center + extent, end) >= -TransitHull.HalfDepth;
        }
    }
    private long CrossGate(long requested, Arc arc)
    {
        long count = Math.Min(requested, 1);
        Tick += count;
        double t = Seconds;
        bool outbound = _origin.StationId == World.Relay;
        double sign = outbound ? 1 : -1;
        double duration = (arc.End - arc.Start) / (double)Rate;
        double u = (Tick - arc.Start) / (double)(arc.End - arc.Start);
        const double edge = PassageEdge;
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
