// SPDX-License-Identifier: MIT
using System.Globalization;
using System.IO.Compression;

namespace Prlx.Simulation;

/// <summary>JPL mean and osculating elements for the dated flight directory.</summary>
public sealed partial class CatalogBody
{
    private readonly string[] _data;
    public string Kind => _data[0];
    public string Id { get; }
    public string Name => _data[2];
    public string Group => _data[3];
    public string Designation => _data[4];
    public BodyType Category => Dwarf ? BodyType.Dwarf : Kind switch
    {
        "primary" when Instrument == "sun" => BodyType.Star,
        "primary" when Instrument == World.Moon => BodyType.Moon,
        "primary" => BodyType.Planet,
        "sat" => BodyType.Moon,
        "minor" => BodyType.Minor,
        "binary" => BodyType.Binary,
        _ => BodyType.Comet
    };
    public bool Satellite => Kind is "sat" or "binary";
    public string DiscoveryYear => Satellite ? _data[5] : "";
    public string SatelliteAxis => Satellite ? _data[6] : "";
    public string SatellitePeriod => Satellite ? _data[7] : "";
    public string? Destination => Kind switch
    {
        "primary" => _data[1] == "earth" ? EarthStations.A : _data[1] == "sun" ? null : _data[1],
        "sat" when _data[1] == "mars-I" => World.Phobos,
        "minor" when _data[1] is "20000001" or "20000002" or "20000004" or "20000010" => Name.ToLowerInvariant(),
        _ => null
    };
    public bool Dwarf => Id is "primary/pluto" or "minor/20000001" or "minor/20136108" or "minor/20136199" or "minor/20136472";
    public double? DiameterKm => Satellite ? Kind == "sat" ? Value(9) * 2 : null : Value(5);
    public double? DiameterSigma => Kind is "minor" or "comet" ? Value(6) : null;
    public string DiameterBounds => Kind is "minor" or "comet" && DiameterSigma == null ? _data[6] : "";
    public double? AxisAu => Kind is "minor" or "comet" ? Value(8) : null;
    public bool CanPoint => Kind == "primary" || Kind == "sat" && Value(6) > 0 && Value(7) > 0 || Elliptic;
    private bool Elliptic { get; }
    public string Instrument => Kind == "primary" ? _data[1] : Destination ?? Id;
    internal CatalogBody(string[] data)
    {
        _data = data;
        Id = Kind + "/" + _data[1];
        Elliptic = AxisAu > 0 && Value(9) is >= 0 and < 1 && _data.Skip(7).All(v => v.Length > 0);
    }
    private double? Value(int i) => double.TryParse(_data[i], NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : null;
    public bool Matches(string query) => Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        Group.Contains(query, StringComparison.OrdinalIgnoreCase) || Designation.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        _data[1].Equals(query, StringComparison.OrdinalIgnoreCase);

    // Elliptic two-body estimate in heliocentric J2000 equatorial coordinates.
    public Body Heliocentric(double seconds)
    {
        if (!Elliptic || AxisAu is not double major) throw new InvalidOperationException("No elliptic solution.");
        const double degree = Frames.Degrees;
        double Element(int index) => Value(index)!.Value;
        double elapsed = (2451545 - Element(7)) + (852033600 + seconds) / 86400;
        double mean = Math.IEEERemainder((Element(13) + elapsed * Element(14)) * degree, Math.Tau);
        double eccentricity = Element(9);
        double anomaly = eccentricity < .8 ? mean : Math.CopySign(Math.PI, mean);
        for (int i = 0; i < 45; i++)
        {
            double change = (anomaly - eccentricity * Math.Sin(anomaly) - mean) / (1 - eccentricity * Math.Cos(anomaly));
            anomaly -= change;
            if (Math.Abs(change) < 1e-14) break;
        }
        var (s, c) = Math.SinCos(anomaly);
        double a = major * World.Au, b = a * Math.Sqrt(1 - eccentricity * eccentricity);
        double speed = Element(14) * degree / 86400 / (1 - eccentricity * c);
        Rotation Turn(Vec3 axis, double degrees) => Rotation.FromRadians(axis * (degree * degrees));
        var frame = Turn(Vec3.Right, 23.439291111) * Turn(Vec3.Back, Element(11)) * Turn(Vec3.Right, Element(10)) * Turn(Vec3.Back, Element(12));
        return new(frame.Apply(new(a * (c - eccentricity), b * s, 0)), frame.Apply(new(-a * s * speed, b * c * speed, 0)), Rotation.Identity, default);
    }
}

public static class BodyCatalog
{
    private static readonly Dictionary<string, CatalogBody> Index = Read().ToDictionary(x => x.Id);
    public static IEnumerable<CatalogBody> All => Index.Values;
    public static CatalogBody Get(string id) => Index[id];
    public static CatalogBody? Find(string id) => Index.GetValueOrDefault(id);

    private static IEnumerable<CatalogBody> Read()
    {
        yield return new(["primary", "sun", "Sun", "", "", "1392000"]);
        foreach (var site in World.Sites.Where(x => x.Spk > 0 && x.Spk < 1000))
            yield return new(["primary",site.Id,site.Id==World.Moon ? "Moon" : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(site.Id),
                site.Id==World.Moon ? "Earth" : "Sun","",(site.Radius/500).ToString(CultureInfo.InvariantCulture)]);
        using var compressed = new GZipStream(typeof(BodyCatalog).Assembly.GetManifestResourceStream("catalog.tsv.gz")!, CompressionMode.Decompress);
        using var input = new StreamReader(compressed);
        while (input.ReadLine() is { } line)
        {
            var fields = line.Split('\t');
            if (fields.Length != (fields[0] == "sat" ? 19 : fields[0] == "binary" ? 8 : 15)) throw new InvalidDataException("Malformed catalog row.");
            yield return new(fields);
        }
    }
}
