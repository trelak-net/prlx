// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>A synthetic angular sweep in the rotating Phobos frame. Flux samples are 10 microradians apart.</summary>
public sealed record Sweep(long Tick, Vec3 Origin, Vec3 Direction, double[] Flux)
{
    public static Vec3 Fix(Sweep a, Sweep b)
    {
        var d = b.Origin - a.Origin;
        double c = a.Direction.Dot(b.Direction);
        if (Math.Abs(c) > .99999) throw new InvalidDataException("Insufficient survey baseline.");
        double u = (d.Dot(a.Direction) - c * d.Dot(b.Direction)) / (1 - c * c);
        double v = c * u - d.Dot(b.Direction);
        Vec3 first = a.Origin + a.Direction * u, second = b.Origin + b.Direction * v;
        if (u <= 0 || v <= 0 || (first - second).Length > .1) throw new InvalidDataException("Bearings do not intersect.");
        return (first + second) * .5;
    }
}

public sealed partial class Voyage
{
    public static readonly Craft ShipType = new(10000, new(62000, 64000, 38000),
        new(60000, 60000, 60000), new(12000, 12000, 10000), .05);
    private static readonly Rotation Facing = Frames.Look(-Vec3.Right, Vec3.Back);
    private readonly List<Sweep> _records = [];
    public IReadOnlyList<Sweep> Records => _records;
    public long Tick { get; private set; }
    public double Seconds => Tick / 120.0;
    public bool End => Tick >= MarsSystem.Duration * 120L;
    public Body Ship { get; private set; }
    public Command Last { get; private set; }
    public bool Guided { get; private set; }
    public bool Lost { get; private set; }
    public Vec3? Fix { get; private set; }
    public MarsSky Sky { get; private set; } = MarsSystem.At(0);
    private int GoalSide => Link is { Flying: true, Backing: false } ? -Side : Side;
    public Body Target => Fix.HasValue ? MarsSystem.Attach(Contact, Vec3.Back * (32 * GoalSide), Rotation.Identity)
        : MarsSystem.Attach(Sky.Phobos, _records.Count == 0 ? new(33000, 19000, 0) : new(29000, -19000, 0), Facing);
    public double Range => (Target.Position - Ship.Position).Length;
    public double Speed => (Target.Velocity - Ship.Velocity).Length;
    public bool Ready => !Lost && !End && Range < .25 && Speed < .08;

    public Voyage(RingSpec? ring = null, int seed = Network.DefaultSeed)
    {
        Seed = seed;
        Ring = ring ?? new();
        if (!(Ring.Mass > 0 && Ring.Radius >= 8 && Ring.Width > 0 && Ring.Width + Ring.Radius <= 17))
            throw new InvalidDataException("Invalid construction parameters.");
        Ship = MarsSystem.Attach(Sky.Phobos, new(171000, 70000, 0), Facing);
    }

    public bool Scan()
    {
        if (!Ready || Fix.HasValue) return false;
        Vec3 origin = Sky.Phobos.Attitude.Inverse.Apply(Ship.Position - Sky.Phobos.Position);
        Vec3 offset = new Vec3(19500, 2200, 8000) - origin;
        Vec3 bearing = offset.Unit();
        Vec3 tangent = Vec3.Right.Cross(bearing).Unit();
        var flux = new double[161];
        for (int i = 0; i < flux.Length; i++)
        {
            Vec3 ray = bearing + tangent * ((i - 80) * 1e-5);
            double distance = (ray * (offset.X / ray.X) - offset).Length;
            flux[i] = Math.Clamp(Math.Max(Ring.Radius - distance, distance - Ring.Radius - Ring.Width) + .5, 0, 1);
        }
        _records.Add(new(Tick, origin, bearing, flux));
        if (_records.Count == 2) Fix = Sweep.Fix(_records[0], _records[1]);
        Guided = false;
        return true;
    }

    public void Guide(bool active) => Guided = active || Open;

    private Command Approach(Body target, double limit)
    {
        Vec3 difference = target.Position - Ship.Position;
        double d = difference.Length;
        Vec3 aim = difference * Math.Min(.5, Math.Min(limit, Math.Sqrt(5 * d)) / Math.Max(d, 1e-8));
        Vec3 force = Ship.Attitude.Inverse.Apply(aim + (target.Velocity - Ship.Velocity)) * (ShipType.Mass * 2);
        double scale = Math.Max(1, force.Length / ShipType.ForceLimit.X);
        var torque = DockingAutopilot.AlignAttitude(Ship, ShipType, target.Attitude);
        return new(force / scale, torque.Clamp(ShipType.TorqueLimit));
    }

    public void Step(Command pilot = default)
    {
        if (End || Lost) return;
        const double dt = 1.0 / 120;
        Last = Guided ? Approach(Target, Open ? 2 : 250) : pilot;
        var body = Flight.Rotate(Ship, ShipType, Last.Torque, dt, out var mid);
        Vec3 thrust = mid.Apply(Last.Force.Clamp(ShipType.ForceLimit)) / ShipType.Mass;
        Vec3 half = body.Velocity + (Acceleration(CurrentId, body.Position) + thrust) * (dt * .5);
        var p = body.Position + half * dt;
        Body? probe = Link?.Probe;
        var probeHalf = probe is { } craft ? craft.Velocity +
            Acceleration(Link!.ProbeAcross ? Link.To : Link.From, craft.Position) * (dt * .5) : default;
        Tick++;
        Sky = MarsSystem.At(Seconds);
        Lost = p.Length <= Current.Radius || (CurrentId == 0 && (p - Sky.Phobos.Position).Length <= MarsSystem.PhobosRadius);
        Ship = body with { Position = p, Velocity = Lost ? half : half + (Acceleration(CurrentId, p) + thrust) * (dt * .5) };
        Transit(probe, probeHalf, dt);
    }

    private sealed record SaveData(int Version, long Tick, Body Ship, bool Guided, Sweep[] Records,
        RingSpec? Ring = null, int Current = 0, int Side = 1, Connection? Link = null, bool Lost = false, Archive? Archive = null);
    public void Save(string path) => FlightFile.Write(path, new SaveData(3, Tick, Ship, Guided, [.. _records], Ring, CurrentId, Side, Link, Lost, Journal()));

    public static Voyage Load(string path)
    {
        var data = FlightFile.Read<SaveData>(path);
        if (data.Version is not (1 or 2 or 3) || data.Tick is < 0 or > MarsSystem.Duration * 120L ||
            !Frames.Valid(data.Ship) || data.Records.Length > 2)
            throw new InvalidDataException("Invalid survey.");
        var f = new Voyage(data.Ring, data.Archive?.Seed ?? Network.DefaultSeed) { Link = data.Link, CurrentId = data.Current, Side = data.Side, Lost = data.Lost, Tick = data.Tick, Ship = data.Ship, Guided = data.Guided };
        f.Sky = MarsSystem.At(f.Seconds);
        long previous = -1;
        foreach (var s in data.Records)
        {
            if (s == null || s.Tick <= previous || s.Tick > f.Tick || !double.IsFinite(s.Origin.Length) ||
                !(Math.Abs(s.Direction.Length - 1) < 1e-10) || s.Flux.Length != 161 || s.Flux.Any(x => !(x >= 0 && x <= 1)))
                throw new InvalidDataException("Invalid observation.");
            previous = s.Tick;
            f._records.Add(s);
        }
        if (f._records.Count == 2) f.Fix = Sweep.Fix(f._records[0], f._records[1]);
        f.ValidateConnection();
        f.Restore(data.Archive, data.Version);
        return f;
    }
}
