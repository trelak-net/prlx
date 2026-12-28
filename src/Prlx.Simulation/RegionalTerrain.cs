// SPDX-License-Identifier: MIT
using System.Buffers.Binary;

namespace Prlx.Simulation;

public static partial class LandingSite
{
    public const int Range = 64000, Outer = 96, Inner = Extent / Cell;
    private const int Half = Inner + Outer;
    private const int Width = 5760;

    private static class Strips
    {
        internal static readonly byte[] Moon = Load(World.Moon), Mars = Load(World.Mars);
        private static byte[] Load(string id)
        {
            using var stream = typeof(LandingSite).Assembly.GetManifestResourceStream(id + ".dem")!;
            var data = new byte[Width * 96 * 2];
            stream.ReadExactly(data);
            return data;
        }
    }

    private static double Radius(string id) => id switch
    {
        World.Moon => LunarSystem.MoonRadius,
        World.Mars => MarsSystem.Radius,
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };

    // Metres relative to the source datum. Both strips run north to south.
    public static double Elevation(string bodyId, double eastDegrees, double northDegrees)
    {
        _ = Radius(bodyId);
        if (!double.IsFinite(eastDegrees) || !(Math.Abs(northDegrees) <= 3))
            throw new ArgumentOutOfRangeException();
        bool mars = bodyId == World.Mars;
        byte[] data = mars ? Strips.Mars : Strips.Moon;
        double u = (eastDegrees % 360 + (mars ? 0 : 180)) * 16 - .5;
        double v = Math.Clamp(47.5 - northDegrees * 16, 0, 95);
        int i = (int)Math.Floor(u), j = Math.Min(94, (int)v);
        double Sample(int x, int y)
        {
            int p = 2 * (y * Width + (x % Width + Width) % Width);
            return mars ? BinaryPrimitives.ReadInt16BigEndian(data.AsSpan(p)) :
                BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(p)) * .5 - 10000;
        }
        double Row(int y) => Sample(i, y) * (1 - (u - i)) + Sample(i + 1, y) * (u - i);
        return Row(j) * (1 - (v - j)) + Row(j + 1) * (v - j);
    }

    private static double Spacing(int ring) => ring <= Inner ? Cell :
        Cell + (Range - Extent - Outer * Cell) * Math.Pow((ring - Inner) / (double)Outer, 3) / ring;

    public static (double X, double Z) Coordinates(int column, int row)
    {
        int ring = Math.Max(Math.Abs(column), Math.Abs(row));
        if (ring > Half) throw new ArgumentOutOfRangeException();
        double spacing = Spacing(ring);
        return (column * spacing, row * spacing);
    }

    private static double Smooth(double t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    // SurfaceFrame +Z is north, +X west. Reference the regional relief to the pad.
    public static double Vertex(string bodyId, double x, double z)
    {
        double radius = Radius(bodyId);
        double edge = Math.Max(Math.Abs(x), Math.Abs(z));
        if (!(edge <= Range)) throw new ArgumentOutOfRangeException();
        double y = Math.Sqrt(radius * radius - x * x - z * z);
        double center = bodyId == World.Mars ? -70 : 0;
        double east = center - Math.Atan2(x, y) / Frames.Degrees;
        double north = Math.Asin(z / radius) / Frames.Degrees;
        double relief = Elevation(bodyId, east, north) - Elevation(bodyId, center, 0);
        double fine = 1 - Smooth((edge - Extent) / 650);
        double phase = bodyId == World.Mars ? 2.7 : .6;
        double detail = 13 * Math.Sin(.004 * x + phase) * Math.Cos(.007 * z) +
            6 * Math.Sin(.013 * z + .008 * x);
        return fine * Node(x, z) + (1 - fine) * detail +
            Smooth((edge - 27) / 100) * (relief + (y - radius));
    }

    /// <summary>Local mesh Y in metres, including curvature. Square domain ±Range on each axis.</summary>
    public static double Height(string bodyId, double x, double z)
    {
        _ = Radius(bodyId);
        double edge = Math.Max(Math.Abs(x), Math.Abs(z));
        if (!(edge <= Range)) throw new ArgumentOutOfRangeException();
        if (edge <= Extent)
        {
            int i = Math.Min(Inner - 1, (int)Math.Floor(x / Cell));
            int j = Math.Min(Inner - 1, (int)Math.Floor(z / Cell));
            double a = i * Cell, b = j * Cell, u = (x - a) / Cell, v = (z - b) / Cell;
            double left = Vertex(bodyId, a, b + Cell), right = Vertex(bodyId, a + Cell, b);
            return u + v <= 1 ? Vertex(bodyId, a, b) * (1 - u - v) + left * v + right * u :
                Vertex(bodyId, a + Cell, b + Cell) * (u + v - 1) + left * (1 - u) + right * (1 - v);
        }

        // A square annulus spans one row of trapezoids and four corner cells.
        // Search the adjacent cells on the dominant axis, including either diagonal.
        int lo = Inner, hi = Half;
        while (hi - lo > 1)
        {
            int mid = (lo + hi) / 2;
            if (mid * Spacing(mid) < edge) lo = mid;
            else hi = mid;
        }
        bool swap = Math.Abs(z) > Math.Abs(x);
        int major = (swap ? z : x) < 0 ? -hi : lo;
        int minor = (int)Math.Floor((swap ? x : z) / edge * hi);
        for (int k = Math.Max(-hi, minor - 2); k <= Math.Min(lo, minor + 2); k++)
        {
            int i = swap ? k : major, j = swap ? major : k;
            var a = Coordinates(i, j);
            var b = Coordinates(i + 1, j);
            var c = Coordinates(i, j + 1);
            var d = Coordinates(i + 1, j + 1);
            if (Triangle(a, b, c, out double h) || Triangle(d, c, b, out h)) return h;
        }
        throw new InvalidOperationException("Point outside terrain triangles.");

        bool Triangle((double X, double Z) a, (double X, double Z) b, (double X, double Z) c, out double h)
        {
            double bx = b.X - a.X, bz = b.Z - a.Z, cx = c.X - a.X, cz = c.Z - a.Z;
            double det = bx * cz - bz * cx;
            double u = ((x - a.X) * cz - (z - a.Z) * cx) / det;
            double v = (bx * (z - a.Z) - bz * (x - a.X)) / det;
            h = 0;
            if (u < -1e-8 || v < -1e-8 || u + v > 1 + 1e-8) return false;
            h = (1 - u - v) * Vertex(bodyId, a.X, a.Z) + u * Vertex(bodyId, b.X, b.Z) + v * Vertex(bodyId, c.X, c.Z);
            return true;
        }
    }
}
