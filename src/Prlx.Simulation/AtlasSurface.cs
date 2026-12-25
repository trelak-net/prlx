// SPDX-License-Identifier: MIT
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Prlx.Simulation;

/// <summary>Atlas map coordinates are metres east and south of the crop center.
/// Heights are radial metres above the lunar datum. Positions use east, up, south.</summary>
public sealed class AtlasSurface
{
    public const double Radius = 1737400;
    public const double Degrees = 180 / Math.PI;
    public const int LocalBlendStart = 1536, LocalEdge = 2048;
    public static readonly double LongitudeScale = Radius * Math.Cos(47 / Degrees);
    /// <summary>Planetocentric latitude of the crop center in degrees north.</summary>
    public double Latitude { get; }
    /// <summary>Longitude of the crop center in degrees east.</summary>
    public double Longitude { get; }
    private readonly double _sin, _cos;
    private readonly float[] _local, _region;
    private readonly ushort[] _globe;

    public AtlasSurface(string directory)
    {
        if (!BitConverter.IsLittleEndian) throw new PlatformNotSupportedException("Atlas requires little-endian data.");
        using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "manifest.json")));
        var root = manifest.RootElement;
        if (root.GetProperty("version").GetInt32() != 1 || root.GetProperty("radius_m").GetDouble() != Radius)
            throw new InvalidDataException("Unsupported Atlas data pack.");
        Latitude = root.GetProperty("latitude_deg").GetDouble();
        Longitude = root.GetProperty("longitude_deg").GetDouble();
        if (Math.Abs(Latitude - 46.41561636) > 1e-6 || Math.Abs(Longitude - 44.34571911) > 1e-6)
            throw new InvalidDataException("Unexpected center for the Atlas v1 grid.");
        (_sin, _cos) = Math.SinCos(Latitude / Degrees);

        T[] Load<T>(string name, int count) where T : unmanaged
        {
            using var stream = File.OpenRead(Path.Combine(directory, name));
            var data = GC.AllocateUninitializedArray<T>(count);
            Span<byte> bytes = MemoryMarshal.AsBytes(data.AsSpan());
            if (stream.Length != bytes.Length)
                throw new InvalidDataException($"Incorrect size for {name}.");
            stream.ReadExactly(bytes);
            string hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
            if (hash != root.GetProperty("files").GetProperty(name).GetString())
                throw new InvalidDataException($"Checksum mismatch for {name}.");
            return data;
        }

        _local = Load<float>("local.f32", 64 * 257 * 257);
        _region = Load<float>("region.f32", 2049 * 1537);
        _globe = Load<ushort>("globe.u16", 5760 * 2880);
        foreach (var sample in root.GetProperty("source_checks").EnumerateArray())
        {
            double x = (sample.GetProperty("column").GetInt32() - 2496) * 2;
            double z = (sample.GetProperty("row").GetInt32() - 20480) * 2;
            if (Local(x, z) != sample.GetProperty("height_m").GetDouble())
                throw new InvalidDataException("Atlas source comparison failed.");
        }
    }

    private static double Mix(double a, double b, double t) => a + (b - a) * t;

    private static double Sample(float[] data, int start, int stride, int rows, double u, double v)
    {
        int i = Math.Min((int)u, stride - 2);
        int j = Math.Min((int)v, rows - 2);
        int p = start + j * stride + i;
        return Mix(Mix(data[p], data[p + 1], u - i), Mix(data[p + stride], data[p + stride + 1], u - i), v - j);
    }

    private double Local(double x, double z)
    {
        double u = 1024 + x / 2, v = 1024 + z / 2;
        int tx = Math.Min((int)u / 256, 7), ty = Math.Min((int)v / 256, 7);
        return Sample(_local, (ty * 8 + tx) * 257 * 257, 257, 257, u - 256 * tx, v - 256 * ty);
    }

    private double Global(double lat, double lon)
    {
        double u = (lon + 180) * 16 - 0.5;
        double v = Math.Clamp((90 - lat) * 16 - 0.5, 0, 2879);
        int i = (int)Math.Floor(u), j = Math.Min((int)v, 2878);
        int a = (i + 5760) % 5760 + j * 5760, b = (i + 5761) % 5760 + j * 5760;
        double value = Mix(Mix(_globe[a], _globe[b], u - i),
            Mix(_globe[a + 5760], _globe[b + 5760], u - i), v - j);
        return value * 0.5 - 10000;
    }

    /// <summary>Sample all layers in the NAC map plane, blending inside each finer raster.</summary>
    public double Height(double x, double z)
    {
        double distance = Math.Max(Math.Abs(x), Math.Abs(z));
        if (distance <= LocalBlendStart) return Local(x, z);
        double lat = Latitude - z / Radius * Degrees, lon = Longitude + x / LongitudeScale * Degrees;
        if (distance >= 80000) return Global(lat, lon);
        double region = Sample(_region, 0, 2049, 1537, lon * 256 - 10328.5, (60 - lat) * 256 - 2708.5);
        if (distance > 70000) return Mix(region, Global(lat, lon), Smooth((distance - 70000) / 10000));
        if (distance < LocalEdge)
            return Mix(Local(x, z), region, Smooth((distance - LocalBlendStart) / (LocalEdge - LocalBlendStart)));
        return region;
    }

    private static double Smooth(double t) => t * t * (3 - 2 * t);

    public Vec3 Radial(double x, double z)
    {
        var (s, c) = Math.SinCos(Latitude / Degrees - z / Radius);
        var (sinLon, cosLon) = Math.SinCos(x / LongitudeScale);
        return new(c * sinLon, s * _sin + c * cosLon * _cos, c * cosLon * _sin - s * _cos);
    }

    public Vec3 Point(double x, double z, double clearance = 0) =>
        Radial(x, z) * (Radius + Height(x, z) + clearance) - Vec3.Up * Radius;
}
