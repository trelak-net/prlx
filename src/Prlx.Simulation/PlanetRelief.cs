// SPDX-License-Identifier: MIT
using System.Buffers.Binary;

namespace Prlx.Simulation;

/// <summary>Mean height in metres and tangent slopes on a north-first global grid.</summary>
public sealed class PlanetRelief
{
    public const int Width = 720, Height = 360;
    private readonly byte[] _values = new byte[Width * Height * 2];
    private readonly double _scale;
    private static readonly Lazy<PlanetRelief> Lunar = new(() => new(World.Moon));
    private static readonly Lazy<PlanetRelief> Martian = new(() => new(World.Mars));

    public static PlanetRelief? For(string id) => id switch
    {
        World.Moon => Lunar.Value,
        World.Mars => Martian.Value,
        _ => null
    };

    private PlanetRelief(string id)
    {
        using var stream = typeof(PlanetRelief).Assembly.GetManifestResourceStream($"global-{id}.dem")!;
        stream.ReadExactly(_values);
        _scale = Width / (2 * Math.Tau * World.Host(id).Radius);
    }

    public int Metres(int x, int y)
    {
        int i = Math.Clamp(y, 0, Height - 1) * Width + (x % Width + Width) % Width;
        return BinaryPrimitives.ReadInt16LittleEndian(_values.AsSpan(i * 2));
    }

    public (double East, double South) Slope(int x, int y)
    {
        double circumference = Math.Max(.04, Math.Sin(Math.PI * (y + .5) / Height));
        return ((Metres(x + 1, y) - Metres(x - 1, y)) * _scale / circumference,
            (Metres(x, y + 1) - Metres(x, y - 1)) * _scale);
    }
}
