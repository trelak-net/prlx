// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>Earth-centered J2000 in Sol. Remote coordinates use the destination planet as origin.</summary>
public static class World
{
    public const string Moon = "luna", Mars = "mars", Phobos = "phobos", Relay = "survey", Far = "centauri";
    public const int Duration = 730 * 86400;
    public const double Au = 149597870700;
    public sealed record Site(string Id, int Spk, double GM, double Radius, double Orbit, string Tint);
    public static readonly Site[] Sites = [
        new("earth", 399, LunarSystem.EarthGM, LunarSystem.EarthRadius, 6778136.6, "1a64cf"),
        new(Moon, 301, LunarSystem.MoonGM, LunarSystem.MoonRadius, LunarSystem.MoonRadius+100000, "b7b3b0"),
        new(Mars, 4, MarsSystem.GM, MarsSystem.Radius, MarsSystem.Radius+400000, "bd5830"),
        new("mercury",1,2.20318685514e13,2440530,3040530,"897971"),
        new("venus",2,3.24858592e14,6051800,7051800,"ffcd82"),
        new("jupiter",5,1.267127641e17,71492000,150000000,"dda277"),
        new("saturn",6,3.79405848418e16,60268000,165000000,"d5c485"),
        new("uranus",7,5.7945564e15,25559000,35559000,"70c9d9"),
        new("neptune",8,6.8365271e15,24764000,34764000,"486bca"),
        new("pluto",9,9.755e11,1188300,1888300,"b29482"),
        new("ceres",20000001,6.2628888644409933e10,469700,669700,"877a73"),
        new("pallas",20000002,1.3665878145967422e10,256500,456500,"8d8a85"),
        new("vesta",20000004,1.7288232879171513e10,261385,461385,"b89d8b"),
        new("hygiea",20000010,5.6251476453852289e9,203560,403560,"766c69"),
        new(Relay,0,0,0,0,"eeeedd"),
        new(Far,-1,2.45e14,5100000,12900000,"32becc")
    ];
    public static readonly string[] Destinations = [EarthStations.A, EarthStations.B, Moon, Mars, Phobos,
        "mercury","venus","jupiter","saturn","uranus","neptune","pluto","ceres","pallas","vesta","hygiea", Relay, Far];
    private sealed record Table(int Step, (Vec3 P, Vec3 V)[] Samples);
    private static readonly Dictionary<int, Table> Tables = Read();
    private static readonly Body PhobosSeed = MarsSystem.At(0).Phobos;
    private static readonly Rotation Plane = Frames.Look(-TransferPlan.Pole, Vec3.Up);

    private static Dictionary<int, Table> Read()
    {
        using var r = new BinaryReader(typeof(World).Assembly.GetManifestResourceStream("world.bin")!);
        int count = r.ReadInt32();
        if (count != 10 || r.ReadDouble() != 852033600 || r.ReadInt32() * 86400 != Duration)
            throw new InvalidDataException("Incorrect world epoch or duration.");
        var result = new Dictionary<int, Table>();
        Vec3 Vector() => new(r.ReadDouble(), r.ReadDouble(), r.ReadDouble());
        for (int j = 0; j < count; j++)
        {
            int id = r.ReadInt32(), center = r.ReadInt32(), step = r.ReadInt32() * 3600;
            if (center != (id is 10 or 301 ? 399 : 10)) throw new InvalidDataException("Incorrect frame.");
            var samples = new (Vec3, Vec3)[Duration / step + 1];
            for (int i = 0; i < samples.Length; i++) samples[i] = (Vector(), Vector());
            result.Add(id, new(step, samples));
        }
        return result;
    }

    private static Body Vector(int id, double time)
    {
        if (!(time >= 0 && time <= Duration)) throw new ArgumentOutOfRangeException(nameof(time));
        var table = Tables[id];
        double f = time / table.Step;
        int n = Math.Min((int)f, table.Samples.Length - 2);
        var a = table.Samples[n];
        var b = table.Samples[n + 1];
        var p = LunarSystem.Sample(f - n, a.P, a.V, b.P, b.V, out var v, table.Step);
        return new(p, v, Rotation.Identity, default);
    }

    public static Site Host(string id) => id switch
    {
        EarthStations.A or EarthStations.B => Sites[0],
        Phobos => Sites[2],
        _ => Array.Find(Sites, x => x.Id == id) ?? throw new ArgumentOutOfRangeException(nameof(id))
    };
    public static Body Sun(double t) => Vector(10, t);
    public static Body Add(Body origin, Body local) => local with
    {
        Position = origin.Position + local.Position,
        Velocity = origin.Velocity + local.Velocity
    };
    public static Body Center(Site site, double time) => site.Spk switch
    {
        399 or -1 => new(default, default, Rotation.Identity, default),
        301 => Vector(301, time),
        0 => Gate(false, time),
        >= 20000000 => Add(Sun(time), BodyCatalog.Get("minor/" + site.Spk).Heliocentric(time)),
        _ => Add(Sun(time), Vector(site.Spk, time))
    };

    // The survey orbit and the remote endpoint are fictional.
    public static Body Gate(bool far, double t)
    {
        if (far)
        {
            var g = SystemSite.First.Gate(t);
            return g with { Attitude = Rotation.Identity, Omega = default };
        }
        var orbit = MarsSystem.Orbit(LunarSystem.SunGM, SurveyOrbit.Radius, SurveyOrbit.Plane, 1.12, t);
        return Add(Sun(t), orbit) with { Attitude = Rotation.Identity, Omega = default };
    }

    public static Body Station(string id, double t)
    {
        if (id is EarthStations.A or EarthStations.B) return EarthStations.At(id, t);
        if (id is Relay or Far)
        {
            bool remote = id == Far;
            Body g = Gate(remote, t);
            double sign = remote ? -1 : 1;
            return g with { Position = g.Position + Vec3.Back * (sign * 3500), Attitude = Frames.Look(Vec3.Back * sign, Vec3.Up) };
        }
        Site host = Host(id);
        var orbit = id == Phobos
            ? MarsSystem.Orbit(host.GM, PhobosSeed.Position.Length, PhobosSeed.Attitude, .008, t)
            : MarsSystem.Orbit(host.GM, host.Orbit, Plane, .4, t);
        // Rotate the radial +X of the orbit to station +Y. The spin axis stays at +Z.
        return Add(Center(host, t), orbit) with
        {
            Attitude = orbit.Attitude * Rotation.FromRadians(Vec3.Back * (-Math.PI / 2))
        };
    }

    public static Body PhobosAt(double t) => Add(Center(Sites[2], t),
        MarsSystem.Orbit(MarsSystem.GM, PhobosSeed.Position.Length, PhobosSeed.Attitude, 0, t));

    public static Vec3 Gravity(Vec3 position, double time, bool far = false) =>
        Gravity(new(position, default, Rotation.Identity, default), default, time, far, out _);

    internal static Vec3 Gravity(Body ship, Vec3 inertia, double time, bool far, out Vec3 torque, string? terrainHost = null)
    {
        static Vec3 Pull(Vec3 d, double gm) => d * (gm / (d.Dot(d) * d.Length));
        Vec3 Moment(Vec3 d, double gm) => inertia == default ? default :
            new GravityGradient(d, gm).Torque(ship.Attitude, inertia);

        Vec3 position = ship.Position;
        if (far)
        {
            torque = Moment(-position, Host(Far).GM);
            return Pull(-position, Host(Far).GM);
        }
        var sun = Sun(time).Position;
        if ((sun - position).Length < 7e8 || (PhobosAt(time).Position - position).Length <= MarsSystem.PhobosRadius)
            throw new InvalidDataException("Trajectory intersects the Sun or Phobos.");
        // The acceleration of the geocentric origin is uniform across the hull.
        torque = Moment(sun - position, LunarSystem.SunGM);
        Vec3 a = Pull(sun - position, LunarSystem.SunGM) - Pull(sun, LunarSystem.SunGM);
        foreach (var site in Sites)
        {
            if (site.Spk <= 0) continue;
            var d = Center(site, time).Position - position;
            if (d.Length <= site.Radius && (terrainHost != site.Id || d.Length < site.Radius - 10000)) throw new InvalidDataException("Trajectory intersects " + site.Id);
            a += Pull(d, site.GM);
            torque += Moment(d, site.GM);
        }
        return a;
    }
}
