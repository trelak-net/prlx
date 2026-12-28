// SPDX-License-Identifier: MIT
using System.Text.Json.Serialization;

namespace Prlx.Simulation;

/// <summary>Instantaneous circular restricted three-body reference, primary at x=0, secondary at x=1.</summary>
public sealed record LibrationPair(string Code, string Primary, string Secondary)
{
    public static IReadOnlyList<LibrationPair> All { get; } = Array.AsReadOnly<LibrationPair>([
        new("se", "primary/sun", "primary/earth"), new("em", "primary/earth", "primary/luna"),
        new("sm", "primary/sun", "primary/mars"), new("mp", "primary/mars", "sat/mars-I"),
        new("je", "primary/jupiter", "sat/jupiter-II"), new("st", "primary/saturn", "sat/saturn-VI")
    ]);

    private CatalogBody First => BodyCatalog.Get(Primary);
    private CatalogBody Second => BodyCatalog.Get(Secondary);
    public double MassFraction => Second.GM / (First.GM + Second.GM);
    public bool TriangularStable => 27 * MassFraction * (1 - MassFraction) < 1;
    public Vec3 Coordinates(int point)
    {
        if (point is 4 or 5) return new(.5, Math.CopySign(Math.Sqrt(.75), point == 4 ? 1 : -1), 0);
        (double lo, double hi) = point switch
        {
            1 => (0, 1),
            2 => (1, 2),
            3 => (-2, 0),
            _ => throw new ArgumentOutOfRangeException(nameof(point))
        };
        double mu = MassFraction;
        static double Pull(double x) => Math.CopySign(1 / (x * x), x);
        for (int i = 0; i < 56; i++)
        {
            double x = (lo + hi) / 2;
            if (x - mu - (1 - mu) * Pull(x) - mu * Pull(x - 1) < 0) lo = x;
            else hi = x;
        }
        return new((lo + hi) / 2, 0, 0);
    }

    private readonly Vec3[] _points = new Vec3[5];
    private readonly object _lock = new();
    public Vec3 Reference(int point, double seconds, bool maintained = false)
    {
        Vec3 unit;
        lock (_lock)
        {
            if (_points[point - 1] == default) _points[point - 1] = Coordinates(point);
            unit = _points[point - 1];
        }
        var a = First.Center(seconds);
        var b = Second.Center(seconds);
        var x = b.Position - a.Position;
        var z = x.Cross(b.Velocity - a.Velocity).Unit();
        var y = z.Cross(x);
        var barycenter = a.Position + x * MassFraction;
        var reference = barycenter + x * (unit.X - MassFraction) + y * unit.Y;
        if (!maintained) return reference;
        // A generated, actively maintained loop. Its amplitude stays small relative to the secondary's Hill radius.
        double phase = Math.Tau * seconds / (Code switch
        {
            "em" => 12 * 86400,
            "mp" => 18000,
            "je" => 172800,
            "st" => 604800,
            _ => 180 * 86400
        });
        double radius = Math.Min(1e8, x.Length * Math.Cbrt(MassFraction / 3) * .03);
        return reference + (x.Unit() * Math.Cos(phase) + y.Unit() * (2 * Math.Sin(phase)) + z * Math.Sin(phase * 1.15)) * radius;
    }

    public Body At(int point, double seconds)
    {
        double before = Math.Max(0, seconds - 1), after = Math.Min(World.Duration, seconds + 1);
        Vec3 velocity = (Reference(point, after, true) - Reference(point, before, true)) / (after - before);
        return new(Reference(point, seconds, true), velocity, Rotation.Identity, default);
    }
}

/// <summary>Frozen forecast for a rendezvous. Offsets and drift are relative to the maintained track, in J2000 axes.</summary>
public sealed record ProbeTrack(string Id, double Epoch, Vec3 Offset, Vec3 Drift, double? CorrectionTime, Vec3 Correction)
{
    [JsonIgnore]
    public bool Valid => !string.IsNullOrWhiteSpace(Id) && Epoch is >= 0 and <= World.Duration &&
        Offset.Length < 1e9 && Drift.Length < 1000 && Correction.Length <= .5 &&
        (CorrectionTime is double time ? time >= Epoch && time <= World.Duration : Correction == default);

    public Body Apply(Body origin, double seconds)
    {
        double dt = seconds - Epoch;
        double after = CorrectionTime is { } time ? Math.Max(0, seconds - time) : 0;
        return origin with
        {
            Position = origin.Position + Offset + Drift * dt + Correction * after,
            Velocity = origin.Velocity + Drift + (seconds >= CorrectionTime ? Correction : default)
        };
    }
}

public sealed record LibrationTarget(string Pair, int Point, ProbeTrack? Probe = null)
{
    [JsonIgnore] public LibrationPair System => LibrationPair.All.First(x => x.Code == Pair);
    [JsonIgnore] public string Id => $"{Pair}/L{Point}";
    [JsonIgnore]
    public bool Valid => Point is >= 1 and <= 5 && LibrationPair.All.Any(x => x.Code == Pair) &&
        Probe is not { Valid: false };
    public static LibrationTarget? Parse(string id)
    {
        if (id is not { Length: 5 } || id[2] != '/' || id[3] != 'L') return null;
        var target = new LibrationTarget(id[..2], id[4] - '0');
        return target.Valid ? target : null;
    }
    public CatalogOrbit Destination() => new(System.Secondary, OrbitKind.Low) { Region = this };

    public Body At(double seconds)
    {
        var track = System.At(Point, seconds);
        if (Probe == null) return track;
        var device = Probe.Apply(track, seconds);
        return device with { Position = device.Position + Vec3.Right * 35 };
    }
}
