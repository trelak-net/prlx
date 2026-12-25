// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>Port numbers are local to the station. Both Earth stations have a D01.</summary>
public readonly record struct Berth(string StationId, int Number)
{
    public string Code => FormattableString.Invariant($"D{Number:00}");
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
    private static readonly double Lead = Separation / TransferPlan.EarthStation(0).Velocity.Length;
    private static readonly Rotation OutpostPose =
        (TransferPlan.EarthStation(0).Attitude * Rotation.FromRadians(Vec3.Up * Math.PI)).Unit();

    public static Body At(string id, double seconds) => id switch
    {
        A => TransferPlan.EarthStation(seconds),
        B => TransferPlan.EarthStation(seconds + Lead) with { Attitude = OutpostPose },
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };

    // Conservative local collision volumes for the first two terminal designs.
    internal static bool Obstructed(string id, Body station, Vec3 position)
    {
        Vec3 p = station.Attitude.Inverse.Apply(position - station.Position);
        double x = Math.Abs(p.X), y = Math.Abs(p.Y);
        if (id == B)
            return p.Z is > -11 and < 8 && (x * x + y * y < 81 || (x < 24 && y < 11 && Math.Abs(p.Z) < 5));

        if (x > 245 || y > 125 || p.Z is > 49 or < -60) return false;
        if (x < 245 && y < 42 && Math.Abs(p.Z + 17) < 8) return true;
        if (x * x + y * y < 125 * 125 && p.Z is > -24 and < 24) return true;
        if (x * x + y * y < 33 * 33 && p.Z is > -60 and < 40) return true;
        if (p.Z < 48)
        {
            for (int i = 1; i <= Towers; i++)
            {
                Vec3 d = p - new Berth(A, i).Port.Offset;
                if (d.X * d.X + d.Y * d.Y < 12 * 12) return true;
            }
        }
        return false;
    }
}
