// SPDX-License-Identifier: MIT
using System.Globalization;

namespace Prlx.Simulation;

public static class Frames
{
    public const double Degrees = Math.PI / 180;
    public static Rotation Look(Vec3 forward, Vec3 up)
    {
        Vec3 nose = forward.Unit();
        if (Math.Abs(nose.Dot(up.Unit())) > 0.99999)
            up = Math.Abs(nose.Y) < 0.9 ? Vec3.Up : Vec3.Right;
        var target = new PortPose(default, default, -nose, (up - nose * nose.Dot(up)).Unit(), default);
        return DockingAutopilot.MatchPorts(new(default, -Vec3.Back, Vec3.Up), target).Unit();
    }

    public static Vec3 Equatorial(double ra, double dec)
    {
        var (s, c) = Math.SinCos(ra * Degrees);
        var (z, r) = Math.SinCos(dec * Degrees);
        return new(c * r, s * r, z);
    }

    public static bool Valid(Body body) => double.IsFinite(body.Position.Length) &&
        double.IsFinite(body.Velocity.Length) && double.IsFinite(body.Omega.Length) &&
        Math.Abs(body.Attitude.Norm - 1) < 1e-10;
}

public readonly record struct Star(Vec3 Direction, double Magnitude, double? ColorIndex, int Hd,
    double? Parsecs, string Name)
{
    public double Flux => Math.Pow(10, -0.4 * Magnitude);
    public static IReadOnlyList<Star> Catalog { get; } = Read();

    private static IReadOnlyList<Star> Read()
    {
        using var file = new StreamReader(typeof(Star).Assembly.GetManifestResourceStream("bright-stars.csv")!);
        var stars = new List<Star>();
        file.ReadLine();
        while (file.ReadLine() is { } line)
        {
            var a = line.Split(',');
            double Value(int i) => double.Parse(a[i], CultureInfo.InvariantCulture);
            stars.Add(new(Frames.Equatorial(Value(0), Value(1)), Value(2), a[3] == "" ? null : Value(3),
                a[4] == "" ? 0 : (int)Value(4), a[5] == "" ? null : Value(5), a[6]));
        }
        return stars.AsReadOnly();
    }

    // Work in parsecs only for the interstellar catalog. Omit the local primary.
    public static IEnumerable<Star> From(Vec3 offset)
    {
        foreach (Star star in Catalog)
        {
            if (star.Parsecs is not > 0 || offset == default) { yield return star; continue; }
            double d = star.Parsecs.Value;
            Vec3 delta = star.Direction * d - offset;
            if (delta.Length < 0.001) continue;
            yield return star with { Direction = delta.Unit(), Magnitude = star.Magnitude + 5 * Math.Log10(delta.Length / d) };
        }
        if (offset != default)
            yield return new(-offset.Unit(), 4.83 + 5 * Math.Log10(offset.Length / 10), .65, 0, offset.Length, "Sol");
    }
}

public readonly record struct Eclipse(Body Observer, Vec3 Sun, Vec3 Earth, double SunRadius, double EarthRadius, Vec3 Beta)
{
    public double Separation => Math.Acos(Math.Clamp(Earth.Dot(Sun), -1, 1));
    public double Visible => VisibleFraction(SunRadius, EarthRadius, Separation);
    public Vec3 Apparent(Vec3 n) => (n + Beta - n * n.Dot(Beta)).Unit();

    // Area of the intersection of two angular discs, normalized to the Sun.
    public static double VisibleFraction(double r, double R, double d)
    {
        if (d >= r + R) return 1;
        if (d <= Math.Abs(R - r)) return R >= r ? 0 : 1 - R * R / (r * r);
        double x = (d * d + r * r - R * R) / (2 * d);
        double covered = r * r * Math.Acos(Math.Clamp(x / r, -1, 1)) +
            R * R * Math.Acos(Math.Clamp((d - x) / R, -1, 1)) - d * Math.Sqrt(Math.Max(0, r * r - x * x));
        return Math.Clamp(1 - covered / (Math.PI * r * r), 0, 1);
    }
}

public sealed record Observation(int Version, string Instrument, long Tick, Body Observer, Rotation Pose,
    double FieldDegrees, double Exposure, double[] LightCurve)
{
    public void Save(string path) => FlightFile.Write(path, this);
    public static Observation Load(string path)
    {
        var data = FlightFile.Read<Observation>(path);
        if (data.Version != 1 || data.Instrument != "LEO-400/V" || data.Tick is < 0 or > Observatory.End ||
            data.Observer != Observatory.At(data.Tick).Observer || !(Math.Abs(data.Pose.Norm - 1) < 1e-10) ||
            data.FieldDegrees is < 1 or > 95 || data.Exposure is < -5 or > 5 ||
            !data.LightCurve.SequenceEqual(Observatory.Sample(data.Tick)))
            throw new InvalidDataException("Invalid telescope record.");
        return data;
    }
}

public static class Observatory
{
    public const long End = 120 * 5400;
    private const double Epoch = 1200;
    private const double LightSpeed = 299792458;
    private static readonly double Radius = LunarSystem.EarthRadius + 400000;
    private static readonly double Rate = Math.Sqrt(LunarSystem.EarthGM / Math.Pow(Radius, 3));
    private static readonly Vec3 Axis = LunarSystem.At(Epoch).Sun.Unit();
    private static readonly Vec3 Side = Axis.Cross(Vec3.Back).Unit();

    public static Eclipse At(long tick)
    {
        double seconds = tick / 120.0;
        double angle = Math.Asin(LunarSystem.EarthRadius / Radius) + (30 - seconds) * Rate;
        var (s, c) = Math.SinCos(angle);
        Vec3 earth = Axis * c + Side * s;
        var body = new Body(-earth * Radius, (Side * c - Axis * s) * (Radius * Rate), Rotation.Identity, default);
        var sky = LunarSystem.At(Epoch + seconds);
        Vec3 beta = (body.Velocity - sky.SunVelocity) / LightSpeed;
        // The heliocentric source is stationary to first order during light travel.
        Vec3 ray = sky.Sun - body.Position;
        Vec3 sun = (ray.Unit() + beta).Unit();
        return new(body, sun, earth, Math.Asin(695700000 / ray.Length), Math.Asin(LunarSystem.EarthRadius / Radius), beta);
    }

    public static double[] Sample(long tick) =>
        Enumerable.Range(-600, 1201).Select(offset => At(tick + offset).Visible).ToArray();

    public static Observation Record(long tick, Rotation pose, double field, double exposure) =>
        new(1, "LEO-400/V", tick, At(tick).Observer, pose, field, exposure, Sample(tick));
}
