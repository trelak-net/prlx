// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>Port numbers are local to the station. Both Earth stations have a D01.</summary>
public readonly record struct Berth(string StationId, int Number)
{
    public string Code => Number < 0 ? FormattableString.Invariant($"X{-Number:00}") : FormattableString.Invariant($"D{Number:00}");
    public bool Valid => StationId switch
    {
        EarthStations.A => Number is >= 1 and <= EarthStations.Towers,
        EarthStations.B => Number == 1,
        _ => Number == 1 && Array.IndexOf(World.Destinations, StationId) >= 0
    };

    public Port Port
    {
        get
        {
            if (!Valid) throw new ArgumentOutOfRangeException(nameof(Number));
            var (sin, cos) = Math.SinCos((Number - 1) * Math.Tau / EarthStations.Towers);
            Vec3 offset = StationId == EarthStations.A
                ? new(96 * sin, 96 * cos, 48)
                : new(0, 0, 8);
            return new(offset, Vec3.Back, Vec3.Up);
        }
    }

    public Body StationAt(double seconds) => World.Station(StationId, seconds);
    public PortPose At(double seconds) => Port.At(StationAt(seconds));
}

/// <summary>Two circular 400 km orbits in Earth-centered J2000, seconds from the M3 epoch.</summary>
public static class EarthStations
{
    public const string A = "leo-01", B = "leo-02";
    public const int Towers = 12;
    public const double Separation = 10000;
    public static readonly Berth Home = new(A, 1), Outpost = new(B, 1);
    public static IReadOnlyList<Berth> Berths { get; } =
        Array.AsReadOnly(Enumerable.Range(1, Towers).Select(i => new Berth(A, i)).Append(Outpost).ToArray());

    // A time shift along the same circular orbit gives the prescribed arc separation.
    private static readonly Body Epoch = TransferPlan.EarthStation(0);
    private static readonly double Lead = Separation / Epoch.Velocity.Length;
    private static readonly double Rate = Epoch.Velocity.Length / Epoch.Position.Length;

    public static Body At(string id, double seconds)
    {
        if (id is not (A or B)) throw new ArgumentOutOfRangeException(nameof(id));
        var orbit = TransferPlan.EarthStation(id == A ? seconds : seconds + Lead);
        // Keep +Y at zenith and the two docking faces on opposite sides of the orbital plane.
        int sign = id == A ? 1 : -1;
        return orbit with
        {
            Attitude = Frames.Look(TransferPlan.Pole * -sign, orbit.Position),
            Omega = Vec3.Back * (sign * Rate)
        };
    }

    public readonly record struct Panel(Vec3 Center, Vec3 Size);
    public static IReadOnlyList<Panel> SolarWings { get; } = Array.AsReadOnly(
        (from side in new[] { -1, 1 }
         from i in Enumerable.Range(0, 7)
         from row in new[] { -1, 1 }
         select new Panel(new(side * (133 + 16 * i), 20 * row, -17), new(15.7, 36, 1.5))).ToArray());
    private static readonly Vec3[] TowerCenters = Berths.Take(Towers).Select(x => x.Port.Offset).ToArray();

    // Intersect a relative path with a closed slab. Intervals use fractions of a tick.
    internal static bool Clip(double start, double slope, double lo, double hi, ref double first, ref double last)
    {
        if (Math.Abs(slope) < 1e-14) return start >= lo && start <= hi;
        double a = (lo - start) / slope, b = (hi - start) / slope;
        first = Math.Max(first, Math.Min(a, b));
        last = Math.Min(last, Math.Max(a, b));
        return first <= last;
    }

    /// <summary>Test a swept ship center against padded structures in station axes.</summary>
    public static bool Obstructed(string id, Vec3 start, Vec3 end)
    {
        Vec3 v = end - start;
        bool Box(Vec3 center, Vec3 half)
        {
            Vec3 a = start - center;
            double first = 0, last = 1;
            return Clip(a.Z, v.Z, -half.Z, half.Z, ref first, ref last) &&
                Clip(a.X, v.X, -half.X, half.X, ref first, ref last) &&
                Clip(a.Y, v.Y, -half.Y, half.Y, ref first, ref last);
        }
        bool Cylinder(Vec3 axis, double radius, double lo, double hi, double inner = 0)
        {
            double first = 0, last = 1;
            if (!Clip(start.Z, v.Z, lo, hi, ref first, ref last)) return false;
            Vec3 d = start - axis;
            double speed = v.X * v.X + v.Y * v.Y;
            double t = speed == 0 ? first : Math.Clamp(-(d.X * v.X + d.Y * v.Y) / speed, first, last);
            double Squared(double u)
            {
                double x = d.X + v.X * u, y = d.Y + v.Y * u;
                return x * x + y * y;
            }
            return Squared(t) <= radius * radius && (inner == 0 || Math.Max(Squared(first), Squared(last)) >= inner * inner);
        }
        if (id == B) return Cylinder(default, 9, -14, 11.3) || Box(default, new(25, 12, 6));
        if (id != A) throw new ArgumentOutOfRangeException(nameof(id));
        if (!Box(default, new(246, 126, 60))) return false;
        if (Cylinder(default, 31, -55, 40) || Cylinder(default, 124, -14, 14, 82) ||
            Box(new(0, 0, -17), new(244, 6, 7))) return true;
        if (Math.Min(start.Z, end.Z) <= -12 && Math.Max(start.Z, end.Z) >= -22)
            foreach (var wing in SolarWings)
                if (Box(wing.Center, wing.Size * .5 + new Vec3(4, 4, 4))) return true;
        foreach (Vec3 tower in TowerCenters)
        {
            if (Cylinder(tower, 13, 1, 44) || Cylinder(tower, 9, 44, 51.3)) return true;
            if (Math.Min(start.Z, end.Z) > 17 || Math.Max(start.Z, end.Z) < -8) continue;
            var along = tower with { Z = 0 };
            along = along.Unit();
            var across = Vec3.Back.Cross(along);
            double first = 0, last = 1;
            if (Clip(start.Z, v.Z, -8, 17, ref first, ref last) &&
                Clip(start.Dot(along), v.Dot(along), 18, 120, ref first, ref last) &&
                Clip(start.Dot(across), v.Dot(across), -9, 9, ref first, ref last)) return true;
        }
        return false;
    }

    internal static bool Swept(string id, double seconds, double next, Vec3 from, Vec3 to)
    {
        Body b = At(id, next);
        Vec3 relative = to - b.Position;
        double bound = (id == A ? 270 : 35) + (to - from).Length + 8000 * (next - seconds);
        if (relative.Dot(relative) > bound * bound) return false;
        Body a = At(id, seconds);
        return Obstructed(id, a.Attitude.Inverse.Apply(from - a.Position), b.Attitude.Inverse.Apply(relative));
    }
}
