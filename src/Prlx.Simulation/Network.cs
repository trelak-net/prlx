// SPDX-License-Identifier: MIT
using System.Text.Json;

namespace Prlx.Simulation;

public static class Network
{
    public const int Generator = 1, DefaultSeed = 2741;
    public const string Catalog = "YBSC5-HIP-5080 / PS-20210205 / MAR099-DE440s";
    public static IReadOnlyList<int> Systems { get; } = Array.AsReadOnly(new[] { 0, 128620, 75732, 172167, 61421 });

    // Each draw depends only on the key. Adding a surface detail cannot move an orbit.
    private static double Sample(int seed, int system, int body, int layer, int index)
    {
        uint state = 2166136261;
        foreach (int n in new[] { Generator, seed, system, body, layer, index })
        {
            state = unchecked((state ^ (uint)n) * 16777619);
            state ^= state >> 16;
            state = unchecked(state * 2246822519);
        }
        return state / 4294967296.0;
    }

    public static SystemSite Generate(int id, int seed)
    {
        if (id == 0) return SystemSite.Mars;
        if (id == SystemSite.First.Id) return SystemSite.First;
        if (!Systems.Contains(id)) throw new ArgumentOutOfRangeException(nameof(id));
        var star = Star.Catalog.Single(s => s.Hd == id);
        double Planet(int index) => Sample(seed, id, 1, 0, index);
        double Orbit(int index) => Sample(seed, id, 2, 0, index);
        double radius = 3100000 + Planet(0) * 7300000;
        double gm = radius * radius * (4 + 16 * Planet(1));
        string tint = id == 172167 ? "758afa" : "9ece78";
        if (id == 75732)
        {
            using var stream = typeof(Network).Assembly.GetManifestResourceStream("55-cnc-e.json")!;
            using var doc = JsonDocument.Parse(stream);
            var row = doc.RootElement;
            if (row.GetProperty("mass_type").GetString() != "Mass" || row.GetProperty("name").GetString() != "55 Cnc e" ||
                row.GetProperty("revision").GetString() != "2021-02-05")
                throw new InvalidDataException("Unexpected planet solution.");
            radius = LunarSystem.EarthRadius * row.GetProperty("radius_earth")[0].GetDouble();
            gm = LunarSystem.EarthGM * row.GetProperty("mass_earth")[0].GetDouble();
            tint = "ff974c";
        }
        double r = radius * (id == 75732 ? 1.48 + .12 * Orbit(0) : 1.9 + Orbit(0));
        var plane = Rotation.FromRadians(new(Orbit(1) * 2 - 1, Orbit(2) * Math.PI, Orbit(3) * Math.PI));
        double phase = Orbit(4) * Math.Tau;
        Vec3 sun = (plane * Rotation.FromRadians(Vec3.Back * phase)).Apply(new(.4 + .45 * Planet(2), .64, -.4));
        return new(id, star.Name, star.Direction * star.Parsecs!.Value, gm, radius, r, plane, phase, sun, tint);
    }

    // Radial depth in micrometers. The three deep grooves share a template. Shallow wear varies by site.
    internal static double[] Surface(int id, int seed)
    {
        double[] depth = new double[48];
        for (int i = 0; i < depth.Length; i++)
        {
            int groove = 3 + (int)(Sample(seed, 0, 2, 2, i / 16) * 10);
            depth[i] = (i % 16 == groove ? 56 : 0) + 2 + 17 * Sample(seed, id, 2, 3, i);
        }
        return depth;
    }
}

public sealed record Arrival(int Site, long Tick);
public sealed record Inspection(int Site, long Tick, Body Observer, Rotation Pose, double FieldDegrees,
    double ExposureSeconds, string Instrument, double[] Depth)
{
    public int CommonGrooves(Inspection other) => Depth.Zip(other.Depth).Count(x => x.First > 40 && x.Second > 40);
}

public sealed partial class Voyage
{
    private sealed record Archive(int Generator, string Catalog, string Epoch, int Seed, SystemSite[] Sites,
        Arrival[] Visits, Inspection[] Profiles);
    private const string Epoch = "2027-01-01 TDB";
    private readonly Dictionary<int, SystemSite> _sites = [];
    private readonly List<Arrival> _visits = [new(0, 0)];
    private readonly List<Inspection> _profiles = [];
    public IReadOnlyList<Arrival> Visits => _visits;
    public IReadOnlyList<Inspection> Profiles => _profiles;
    public int Seed { get; }
    public bool NetworkKnown => _visits.Count > 1;

    public SystemSite Site(int id)
    {
        if (!_sites.TryGetValue(id, out var s)) _sites[id] = s = Network.Generate(id, Seed);
        return s;
    }

    public bool Select(int shift)
    {
        if (Link is not { Open: false } link || !NetworkKnown || shift is not (-1 or 1)) return false;
        int[] options = Network.Systems.Where(id => id != CurrentId).ToArray();
        int i = Array.IndexOf(options, link.To);
        Link = link with { To = options[(i + options.Length + shift) % options.Length] };
        return true;
    }

    private void InspectSurface()
    {
        var direction = Contact.Position - Ship.Position;
        var pose = Frames.Look(direction, Contact.Attitude.Apply(Vec3.Up));
        _profiles.Add(new(CurrentId, Tick, Ship, pose, 54, .02, "PR-48", Network.Surface(CurrentId, Seed)));
    }

    private Archive Journal() => new(Network.Generator, Network.Catalog, Epoch, Seed,
        _profiles.Count == 0 && !NetworkKnown && Link == null ? [] : Network.Systems.Select(Site).ToArray(),
        [.. _visits], [.. _profiles]);

    private void Restore(Archive? archive, int version)
    {
        if (version < 3)
        {
            int origin = Link?.From ?? CurrentId;
            if (origin != 0) _visits.Add(new(origin, Tick));
            return;
        }
        if (archive == null || archive.Generator != Network.Generator || archive.Catalog != Network.Catalog ||
            archive.Epoch != Epoch || archive.Visits.Length == 0 || archive.Visits[0] != new Arrival(0, 0) ||
            archive.Sites.Length != (archive.Profiles.Length == 0 && archive.Visits.Length == 1 && Link == null ? 0 : Network.Systems.Count))
            throw new InvalidDataException("Unsupported survey archive.");
        foreach (var s in archive.Sites)
        {
            if (s == null || !Network.Systems.Contains(s.Id) || !_sites.TryAdd(s.Id, s) ||
                string.IsNullOrWhiteSpace(s.Name) || s.Tint.Length != 6 || !s.Tint.All(Uri.IsHexDigit) ||
                !(s.GM > 0 && s.Radius > 0 && double.IsFinite(s.Radius + s.GM + s.Parsecs.Length + s.Phase + s.OrbitRadius + s.Sun.Length)) ||
                !(Math.Abs(s.Plane.Norm - 1) < 1e-10) || (s.Id == 0 ? s != SystemSite.Mars :
                    s.OrbitRadius <= s.Radius || s.Parsecs.Length == 0 || s.Sun.Length == 0))
                throw new InvalidDataException("Invalid stored site.");
        }
        _visits.Clear();
        foreach (var v in archive.Visits)
        {
            if (v == null || !Network.Systems.Contains(v.Site) || v.Tick < 0 || v.Tick > Tick ||
                (_visits.Count > 0 && (Fix == null || v.Tick < _visits[^1].Tick || v.Site == _visits[^1].Site)))
                throw new InvalidDataException("Invalid arrival.");
            _visits.Add(v);
        }
        if (_visits[^1].Site != (Link?.From ?? CurrentId))
            throw new InvalidDataException("Invalid flight origin.");
        foreach (var p in archive.Profiles)
        {
            if (p == null || Fix == null || p.Tick < 0 || p.Tick > Tick || !Frames.Valid(p.Observer) ||
                !(Math.Abs(p.Pose.Norm - 1) < 1e-10) || p.FieldDegrees != 54 || p.Instrument != "PR-48" ||
                p.ExposureSeconds != .02 || p.Depth.Length != 48 || p.Depth.Any(x => !(x >= 0 && x < 100)) ||
                !_visits.Any(v => v.Site == p.Site && v.Tick <= p.Tick))
                throw new InvalidDataException("Invalid surface profile.");
            _profiles.Add(p);
        }
    }
}
