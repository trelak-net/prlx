// SPDX-License-Identifier: MIT

namespace Prlx.Simulation;

public enum OrbitKind { Low, High, Polar, Retrograde }

/// <summary>Analytic circular orbit relative to the selected body, in SI and J2000 axes.</summary>
public sealed record CatalogOrbit(string BodyId, OrbitKind Kind)
{
    public LibrationTarget? Region { get; init; }
    internal CatalogBody Body => BodyCatalog.Get(BodyId);
    // A zero correction preserves the nominal orbit in existing saves. Use smaller increments at small bodies.
    public const int MaxRaise = 20;
    public int RaiseSteps { get; init; }
    public double StepMetres => Math.Min(25000, NominalAltitude / 10);
    public double Altitude => NominalAltitude + RaiseSteps * StepMetres;
    public bool Valid => RaiseSteps is >= 0 and <= MaxRaise && !string.IsNullOrEmpty(BodyId) && BodyCatalog.Find(BodyId) is { } b && b.OrbitKinds.Contains(Kind) &&
        (Region == null || Region.Valid && Region.System.Secondary == BodyId && RaiseSteps == 0 && Kind == OrbitKind.Low);
    private double NominalAltitude => Body.Category switch
    {
        BodyType.Star => (Kind == OrbitKind.High ? 1.6 : .6) * World.Au - Body.Radius,
        BodyType.Planet => Math.Max(400000, Body.Radius * (Kind == OrbitKind.High ? 1 : .12)),
        _ => Math.Max(250, Body.Radius * (Kind == OrbitKind.High ? 1 : .2))
    };
    public double Radius => Body.Radius + Altitude;
    public double Speed => Math.Sqrt(Body.GM / Radius);
    public double Period => Math.Tau * Radius / Speed;
    // Polar and retrograde refer to the reference plane of the simulated system.
    public Rotation Plane => Rotation.FromRadians(Vec3.Right * (Frames.Degrees * 23.439291111 +
        (Kind == OrbitKind.Polar ? Math.PI / 2 : Kind == OrbitKind.Retrograde ? Math.PI : 0)));

    public Body At(double seconds)
    {
        if (Region != null) return Region.At(seconds);
        var local = MarsSystem.Orbit(Body.GM, Radius, Plane, 0, seconds);
        return World.Add(Body.Center(seconds), local);
    }
}

public sealed partial class CatalogBody
{
    private static readonly OrbitKind[] Major = [OrbitKind.Low, OrbitKind.High, OrbitKind.Polar, OrbitKind.Retrograde];
    private static readonly OrbitKind[] Small = [OrbitKind.Low, OrbitKind.Retrograde];
    private static readonly OrbitKind[] Stellar = [OrbitKind.Low, OrbitKind.High, OrbitKind.Polar];
    public IReadOnlyList<OrbitKind> OrbitKinds => Category switch
    {
        BodyType.Star => Stellar,
        BodyType.Comet or BodyType.Binary => Small,
        _ when Radius < 10000 => Small,
        _ => Major
    };

    private World.Site? Site => Kind == "primary" && Instrument != "sun" ? World.Host(Instrument) :
        Kind == "minor" && Destination is { } destination ? World.Host(destination) : null;
    // NASA Science lists approximate equatorial diameters separately from SBDB.
    public double? NasaDiameterKm => Id switch
    {
        "minor/20136108" => 1740,
        "minor/20136199" => 2326,
        "minor/20136472" => 1434,
        _ => null
    };
    public double Radius => Site?.Radius ?? ((DiameterKm ?? NasaDiameterKm) is double km && km > 0 ? km * 500 :
        Kind switch { "binary" => 300, "sat" => 1500, "minor" => 50000, _ => 2000 });
    public double GM => Instrument == "sun" ? LunarSystem.SunGM : Site?.GM ??
        (Kind == "sat" && Value(8) is > 0 ? Value(8)!.Value * 1e9 :
        4 * Math.PI / 3 * 6.67430e-11 * (Kind == "comet" ? 550 : 1800) * Math.Pow(Radius, 3));
    public bool EstimatedMass => Site == null && Instrument != "sun" && !(Kind == "sat" && Value(8) is > 0);
    public bool EstimatedRadius => Site == null && (DiameterKm ?? NasaDiameterKm) is not > 0;
    public bool UsesCsoc => EstimatedRadius || EstimatedMass || GeneratedPath;
    public bool GeneratedPath => Kind == "binary" || !CanPoint;
    private static readonly Lazy<Dictionary<string, CatalogBody>> Primaries = new(() =>
        BodyCatalog.All.Where(x => x.Kind == "minor").ToDictionary(x => x.Designation));

    private static double Fraction(string id)
    {
        uint value = 0;
        foreach (char c in id) value = unchecked(31 * value + c);
        return (value % 100003) / 100003.0;
    }

    // A repeatable scenario for incomplete records. Keep it separate from JPL elements.
    private static Body ScenarioCenter(string id, double time)
    {
        double f = Fraction(id);
        var orbit = MarsSystem.Orbit(LunarSystem.SunGM, (2.5 + 44 * f) * World.Au,
            Rotation.FromRadians(Vec3.Right * .41), f * Math.Tau, time);
        return World.Add(World.Sun(time), orbit);
    }

    public Body Center(double seconds)
    {
        if (Instrument == "sun") return World.Sun(seconds);
        if (Site is { } site) return World.Center(site, seconds);
        if (Destination == World.Phobos) return World.PhobosAt(seconds);
        if (Elliptic) return World.Add(World.Sun(seconds), Heliocentric(seconds));
        if (!Satellite) return ScenarioCenter(Id, seconds);
        if (Kind == "binary")
        {
            string key = CatalogTree.ParentKey(this);
            CatalogBody? primary = key == "134340" ? BodyCatalog.Get("primary/pluto") : Primaries.Value.GetValueOrDefault(key);
            var center = primary?.Center(seconds) ?? ScenarioCenter(key, seconds);
            double distance = Math.Max((primary?.Radius ?? 50000) * 2 + Radius, (Value(6) ?? 250) * 1000);
            double gm = Value(7) is > 0 ? Math.Pow(Math.Tau / (Value(7)!.Value * 3600), 2) * Math.Pow(distance, 3) : primary?.GM ?? 1e7;
            return World.Add(center, MarsSystem.Orbit(gm, distance, Rotation.Identity, Fraction(Id) * Math.Tau, seconds));
        }
        var parent = World.Host(Group.ToLowerInvariant());
        double axis = (Value(6) ?? 1.17e5) * 1000;
        double period = Value(7) is > 0 ? Value(7)!.Value * 86400 : Math.Tau * Math.Sqrt(Math.Pow(axis, 3) / parent.GM);
        double Angle(int i) => (Value(i) ?? 0) * Frames.Degrees;
        Rotation reference = _data[10] switch
        {
            "Laplace" => Rotation.FromRadians(Vec3.Back * (Math.PI / 2 + Angle(17))) *
                Rotation.FromRadians(Vec3.Right * (Math.PI / 2 - Angle(18))),
            "equatorial" => Rotation.Identity,
            _ => Rotation.FromRadians(Vec3.Right * (23.439291111 * Frames.Degrees))
        };
        Rotation plane = reference * Rotation.FromRadians(Vec3.Back * Angle(16)) * Rotation.FromRadians(Vec3.Right * Angle(15));
        double phase = Angle(13) + Angle(14) - (Value(11) ?? 0) * 86400 * Math.Tau / period;
        var local = MarsSystem.Orbit(Math.Pow(Math.Tau / period, 2) * Math.Pow(axis, 3), axis, plane, phase, seconds);
        return World.Add(World.Center(parent, seconds), local);
    }
}
