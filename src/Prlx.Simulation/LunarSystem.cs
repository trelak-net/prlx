// SPDX-License-Identifier: MIT
using System.Text.Json;

namespace Prlx.Simulation;

/// <summary>Geometric SI vectors from Earth in J2000 axes. Orientations map J2000 to body axes.</summary>
public readonly record struct LunarSky(Vec3 Moon, Vec3 MoonVelocity, Vec3 Sun, Vec3 SunVelocity,
    Rotation EarthFixed, Rotation MoonFixed);

/// <summary>Local DE440s samples. Time is TDB seconds since 2027-01-01 00:00:00 TDB.</summary>
public static class LunarSystem
{
    public const int Duration = 4 * 86400;
    private const int Interval = 1800;
    private static readonly LunarSky[] Nodes;
    public static readonly double EarthGM, MoonGM, SunGM, EarthRadius, MoonRadius;

    static LunarSystem()
    {
        using var stream = typeof(LunarSystem).Assembly.GetManifestResourceStream("m3-sky.json")!;
        using var json = JsonDocument.Parse(stream);
        var root = json.RootElement;
        if (root.GetProperty("et_s").GetDouble() != 852033600 || root.GetProperty("frame").GetString() != "J2000"
            || root.GetProperty("center").GetInt32() != 399 || root.GetProperty("step_s").GetInt32() != Interval)
            throw new InvalidDataException("Incorrect M3 epoch or frame.");
        var gm = root.GetProperty("gm_m3_s2");
        EarthGM = gm[0].GetDouble();
        MoonGM = gm[1].GetDouble();
        SunGM = gm[2].GetDouble();
        EarthRadius = root.GetProperty("radius_m")[0].GetDouble();
        MoonRadius = root.GetProperty("radius_m")[1].GetDouble();
        Nodes = root.GetProperty("samples").EnumerateArray().Select(row =>
        {
            double[] v = row.EnumerateArray().Select(n => n.GetDouble()).ToArray();
            if (v.Length != 20 || !v.All(double.IsFinite)) throw new InvalidDataException("Invalid M3 row.");
            Vec3 Vector(int i) => new(v[i], v[i + 1], v[i + 2]);
            Rotation Attitude(int i) => new(v[i], v[i + 1], v[i + 2], v[i + 3]);
            return new LunarSky(Vector(0), Vector(3), Vector(6), Vector(9), Attitude(12), Attitude(16));
        }).ToArray();
        if (Nodes.Length != Duration / Interval + 1) throw new InvalidDataException("Incomplete M3 coverage.");
    }

    private static double Segment(double time, out int index)
    {
        if (!(time >= 0 && time <= Duration)) throw new ArgumentOutOfRangeException(nameof(time));
        index = Math.Min((int)(time / Interval), Nodes.Length - 2);
        return (time - index * Interval) / Interval;
    }

    // Cubic Hermite interpolation in elapsed seconds. Differentiate the same polynomial for velocity.
    internal static Vec3 Sample(double t, Vec3 a, Vec3 va, Vec3 b, Vec3 vb, out Vec3 velocity, double interval = Interval)
    {
        Vec3 slope = (b - a) / interval;
        Vec3 quadratic = slope * 3 - va * 2 - vb;
        Vec3 cubic = va + vb - slope * 2;
        velocity = va + (quadratic * 2 + cubic * (3 * t)) * t;
        return a + (va + (quadratic + cubic * t) * t) * (t * interval);
    }

    public static LunarSky At(double seconds)
    {
        double f = Segment(seconds, out int i);
        ref readonly var a = ref Nodes[i];
        ref readonly var b = ref Nodes[i + 1];
        var moon = Sample(f, a.Moon, a.MoonVelocity, b.Moon, b.MoonVelocity, out var vm);
        var sun = Sample(f, a.Sun, a.SunVelocity, b.Sun, b.SunVelocity, out var vs);
        return new(moon, vm, sun, vs, a.EarthFixed.Interpolate(b.EarthFixed, f), a.MoonFixed.Interpolate(b.MoonFixed, f));
    }

    private static Vec3 Attraction(Vec3 offset, double gm) => offset * (gm / (offset.Dot(offset) * offset.Length));

    public static Vec3 Acceleration(double seconds, Vec3 position)
    {
        double f = Segment(seconds, out int i);
        ref readonly var a = ref Nodes[i];
        ref readonly var b = ref Nodes[i + 1];
        var moon = Sample(f, a.Moon, a.MoonVelocity, b.Moon, b.MoonVelocity, out _);
        var sun = Sample(f, a.Sun, a.SunVelocity, b.Sun, b.SunVelocity, out _);
        // Subtract the acceleration of the translating origin due to each external mass.
        return Attraction(-position, EarthGM)
            + (Attraction(moon - position, MoonGM) - Attraction(moon, MoonGM))
            + (Attraction(sun - position, SunGM) - Attraction(sun, SunGM));
    }
}
