// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public enum HullType { Legacy, Kepler, Polaris, Manta, Gemini }
public enum StationClass { Hestia, Vulcan, Argus, Nereus }

/// <summary>Model axes in metres. The receiver includes the 2.281 m passive adapter.</summary>
public sealed record HullProfile(Port Receiver, Vec3 Eye, Vec3 Hatch, Vec3 Nozzle, Vec3 Min, Vec3 Max, double Mass)
{
    public static HullProfile For(HullType hull) => hull switch
    {
        HullType.Kepler => new(Nose(.09, 21.041), new(0, 4.72, -13.2), new(-5.28, -.01, 5.36), new(-2, -1.79, 19.74),
            new(-9.30, -6.4, -18.76), new(6.01, 8.68, 19.74), 42000),
        HullType.Polaris => new(new(new(0, 17.321, 0), Vec3.Up, Vec3.Back), new(0, 10.7, -6.2), new(-8.7, 3.02, 0), new(-5.63, -13.19, -5.63),
            new(-12.505, -13.6, -11.559), new(10.692, 15.04, 10.711), 68000),
        HullType.Manta => new(Nose(.08, 19.571), new(0, 2.94, -9.81), new(-9.984, -.061, -2.851), new(-10.64, .1, 16.765),
            new(-14.823, -4.12, -17.29), new(14.823, 6.145, 16.766), 36000),
        HullType.Gemini => new(Nose(4.65, 21.251), new(0, 6.32, -14.61), new(-12.94, -1.07, -7.51), new(-9.86, -1.17, 19.202),
            new(-16.412, -6.55, -18.97), new(13.64, 7.782, 19.202), 82000),
        _ => throw new ArgumentOutOfRangeException(nameof(hull))
    };

    private static Port Nose(double height, double length) => new(new(0, height, -length), -Vec3.Back, Vec3.Up);

    internal Scenario Fit(Scenario basis)
    {
        // Generated mass estimates and uniform box moments about the model origin.
        var size = Max - Min;
        var square = size * size;
        var inertia = new Vec3(square.Y + square.Z, square.X + square.Z, square.X + square.Y) * (Mass / 12);
        return basis with
        {
            Craft = new(Mass, inertia, new Vec3(.5, .5, .5) * Mass, inertia * .05, basis.Craft.Fine),
            ShipPort = Receiver,
            Limits = basis.Limits with { Lateral = .01, Axis = .35 }
        };
    }
}

public static class Fleet
{
    public static StationClass Layout(string id) => id switch
    {
        EarthStations.A => StationClass.Hestia,
        EarthStations.B or World.Phobos or "ceres" or "vesta" => StationClass.Vulcan,
        World.Moon or "jupiter" or "saturn" or "uranus" or "neptune" => StationClass.Nereus,
        _ => StationClass.Argus
    };

    private static Port Axial(double x, double y, double z) => new(new(x, y, z), Vec3.Back * Math.Sign(z), Vec3.Up);
    private static Port Vertical(double x, double y) => new(new(x, y, 0), Vec3.Up * Math.Sign(y), Vec3.Back);
    private static Port Side(double x) => new(new(x, 0, 0), Vec3.Right * Math.Sign(x), Vec3.Up);
    // Last two entries are the extended X01 and X02. Positions refer to Mate in the assembled scenes.
    private static readonly Port[][] Ports = [
        [Axial(57.15768,33,55.52),Axial(0,66,55.52),Axial(-57.15768,33,55.52),
         Axial(-57.15768,-33,55.52),Axial(0,-66,55.52),Axial(57.15768,-33,55.52),
         Axial(-57.15768,33,-55.52),Axial(0,66,-55.52),Axial(57.15768,33,-55.52),
         Axial(57.15768,-33,-55.52),Axial(0,-66,-55.52),Axial(-57.15768,-33,-55.52),
         Axial(0,0,115.25),Axial(0,0,-115.25)],
        [Axial(-50,0,44),Axial(50,0,44),Axial(-50,0,-44),Axial(50,0,-44),Vertical(0,100.5),Vertical(0,-100.5)],
        [Side(60),Vertical(48,16),Axial(10,0,78.4),Axial(10,0,-78.4)],
        [Side(50),Side(-50),Vertical(0,81.7),Vertical(0,-81.7)]
    ];
    internal static int Count(string id) => Ports[(int)Layout(id)].Length - 2;
    internal static Port Socket(Berth b) => Ports[(int)Layout(b.StationId)][b.Number < 0 ? Count(b.StationId) - b.Number - 1 : b.Number - 1];

    // Sweep the hull centre against station boxes expanded by the hull's projected half extents.
    internal static bool Obstructed(string id, HullProfile hull, Body a, Body b, Body from, Body to)
    {
        Vec3 middle = (hull.Max + hull.Min) * .5, half = (hull.Max - hull.Min) * .5;
        Vec3 Center(Body station, Body ship) => station.Attitude.Inverse.Apply(ship.Position - station.Position + ship.Attitude.Apply(middle));
        var p = Center(a, from);
        var delta = Center(b, to) - p;
        static Vec3 Abs(Vec3 q) => new(Math.Abs(q.X), Math.Abs(q.Y), Math.Abs(q.Z));
        Vec3 Extent(Rotation basis) => Abs(basis.Apply(Vec3.Right)) * half.X + Abs(basis.Apply(Vec3.Up)) * half.Y + Abs(basis.Apply(Vec3.Back)) * half.Z;
        var first = Extent(a.Attitude.Inverse * from.Attitude);
        var last = Extent(b.Attitude.Inverse * to.Attitude);
        var extent = (first + last + Abs(first - last)) * .5;
        bool Hit(Vec3 center, Vec3 radius)
        {
            var v = p - center;
            var r = extent + radius;
            double lo = 0, hi = 1;
            return EarthStations.Clip(v.Z, delta.Z, -r.Z, r.Z, ref lo, ref hi) &&
                EarthStations.Clip(v.X, delta.X, -r.X, r.X, ref lo, ref hi) &&
                EarthStations.Clip(v.Y, delta.Y, -r.Y, r.Y, ref lo, ref hi);
        }
        var layout = Layout(id);
        bool structure = layout switch
        {
            StationClass.Hestia => Hit(default, new(64, 73, 51.52)) || Hit(default, new(201, 201, 15.5)),
            StationClass.Vulcan => Hit(default, new(91, 32.5, 40)),
            StationClass.Argus => Hit(new(8, 0, 0), new(48, 15.8, 11.1)) || Hit(new(-47, 0, 0), new(15, 27, 27)) || Hit(new(10, 0, 0), new(14, 44, 14)),
            _ => Hit(default, new(46.2, 13.86, 37.74))
        };
        if (structure) return true;
        var ports = Ports[(int)layout];
        for (int i = 0; i < ports.Length; i++)
        {
            var port = ports[i];
            double depth = i >= ports.Length - 2 ? 34 : 2;
            if (Hit(port.Offset - port.Normal * depth, new Vec3(3, 3, 3) + Abs(port.Normal) * (depth - 3))) return true;
        }
        return false;
    }
}

public sealed partial class FlightSession
{
    public HullType Hull { get; }
    public HullProfile? Profile { get; }
    public Port Receiver => _basis.ShipPort;
    public bool ValidBerth(Berth b) => Profile == null ? b.Valid :
        Array.IndexOf(World.Destinations, b.StationId) >= 0 && (b.Number is -1 or -2 || b.Number > 0 && b.Number <= Fleet.Count(b.StationId));
    public Berth[] Berths(string id)
    {
        int count = Profile == null ? id == EarthStations.A ? EarthStations.Towers : 1 : Fleet.Count(id);
        return Enumerable.Range(1, count).Concat(Profile == null ? [] : new[] { -1, -2 }).Select(n => new Berth(id, n)).ToArray();
    }
    public Port Socket(Berth b) => Profile == null ? b.Port : ValidBerth(b) ? Fleet.Socket(b) : throw new ArgumentOutOfRangeException(nameof(b));
    public PortPose PortAt(Berth b, double time) => Socket(b).At(b.StationAt(time));

    private bool Swept(string id, double time, Body from, Body to)
    {
        if (Profile == null && EarthStations.Swept(id, Seconds, time, from.Position, to.Position)) return true;
        if (Profile == null && _occupied.Length == 0) return false;
        var station = World.Station(id, time);
        if ((station.Position - to.Position).Length > 350 + (to.Position - from.Position).Length) return false;
        var previous = World.Station(id, Seconds);
        return Profile != null && Fleet.Obstructed(id, Profile, previous, station, from, to) ||
            TrafficConflict(id, previous, station, from, to, Tick, Tick + 1);
    }
}
