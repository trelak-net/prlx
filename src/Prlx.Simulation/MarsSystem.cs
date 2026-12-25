// SPDX-License-Identifier: MIT
using System.Text.Json;

namespace Prlx.Simulation;

/// <summary>Mars-centered ICRF, SI. The Phobos axes are radial, transverse and orbit normal.</summary>
public readonly record struct MarsSky(Body Phobos, Vec3 Sun)
{
    public Vec3 Acceleration(Vec3 p)
    {
        static Vec3 Pull(Vec3 q, double gm) => q * (gm / (q.Dot(q) * q.Length));
        var m = Phobos.Position;
        return Pull(-p, MarsSystem.GM) + (Pull(m - p, 708700) - Pull(m, 708700))
            + (Pull(Sun - p, LunarSystem.SunGM) - Pull(Sun, LunarSystem.SunGM));
    }
}

public static class MarsSystem
{
    public const int Duration = 172800;
    public const double GM = 4.282837362e13, Radius = 3389500, PhobosRadius = 11080;
    private readonly record struct Node(Vec3 P, Vec3 V);
    private static readonly Node[] Moon, Sun;
    private static readonly Rotation Plane;
    static MarsSystem()
    {
        using var stream = typeof(MarsSystem).Assembly.GetManifestResourceStream("phobos.json")!;
        using var doc = JsonDocument.Parse(stream);
        var root = doc.RootElement;
        if (root.GetProperty("epoch").GetString() != "2027-01-01 TDB" ||
            root.GetProperty("phobos").GetString() != "MAR099 / 499 / ICRF" ||
            root.GetProperty("sun").GetString() != "DE440s / 4 / J2000")
            throw new InvalidDataException("Invalid Mars ephemeris.");
        Node[] Read(string key, string step, int interval)
        {
            var nodes = root.GetProperty(key).EnumerateArray().Select(row =>
            {
                Vec3 Vector(int k) => new(row[k].GetDouble(), row[k + 1].GetDouble(), row[k + 2].GetDouble());
                return new Node(Vector(0), Vector(3));
            }).ToArray();
            if (root.GetProperty(step).GetInt32() != interval || nodes.Length != Duration / interval + 1 ||
                nodes.Any(n => !double.IsFinite(n.P.Length + n.V.Length)))
                throw new InvalidDataException("Invalid Mars vectors.");
            return nodes;
        }
        Moon = Read("satellite", "step_s", 240);
        Sun = Read("sunlight", "solar_step_s", 3600);
        Plane = At(0).Phobos.Attitude;
    }

    private static Node State(Node[] nodes, double t, int step)
    {
        double f = t / step;
        int i = Math.Min((int)f, nodes.Length - 2);
        var a = nodes[i];
        var b = nodes[i + 1];
        var p = LunarSystem.Sample(f - i, a.P, a.V, b.P, b.V, out var v, step);
        return new(p, v);
    }

    public static MarsSky At(double t)
    {
        if (!(t >= 0 && t <= Duration)) throw new ArgumentOutOfRangeException(nameof(t));
        var (p, v) = State(Moon, t, 240);
        Vec3 h = p.Cross(v);
        var pose = Frames.Look(-h, h.Cross(p));
        return new(new(p, v, pose, Vec3.Back * (h.Length / p.Dot(p))), State(Sun, t, 3600).P);
    }

    public static Body Station(double t) => Orbit(GM, 9450000, Plane, .011, t);

    internal static Body Orbit(double gm, double r, Rotation plane, double phase, double t)
    {
        double rate = Math.Sqrt(gm / (r * r * r));
        Rotation pose = plane * Rotation.FromRadians(Vec3.Back * (phase + rate * t));
        return new(pose.Apply(Vec3.Right * r), pose.Apply(Vec3.Up * (r * rate)), pose, Vec3.Back * rate);
    }

    internal static Body Attach(Body frame, Vec3 offset, Rotation axes)
    {
        var q = frame.Attitude;
        return new(frame.Position + q.Apply(offset), frame.Velocity + q.Apply(frame.Omega.Cross(offset)),
            q * axes, axes.Inverse.Apply(frame.Omega));
    }
}
