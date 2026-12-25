// SPDX-License-Identifier: MIT
using System.Text.Json;

namespace Prlx.Simulation;

/// <summary>Generated finite-burn inputs. Vectors are integrated thrust per unit mass in J2000 m/s.</summary>
public readonly record struct TransferPlan(int Arrival, Vec3 Departure, Vec3 Correction, Vec3 Braking)
{
    public const int Injection = 120, InjectionDuration = 160;
    public const int Trim = 129600, TrimDuration = 40;
    public const int BrakeDuration = 90, TurnDuration = 90;
    public int BrakeStart => Arrival - BrakeDuration - TurnDuration;
    public double DeltaV => Departure.Length + Correction.Length + Braking.Length;

    public Vec3 Thrust(double t, bool skipTrim = false) =>
        t >= Injection && t < Injection + InjectionDuration ? Departure / InjectionDuration :
        !skipTrim && t >= Trim && t < Trim + TrimDuration ? Correction / TrimDuration :
        t >= BrakeStart && t < BrakeStart + BrakeDuration ? Braking / BrakeDuration : default;

    public static IReadOnlyList<TransferPlan> Windows { get; }
    public static Vec3 Pole { get; }
    private static readonly Vec3 EarthStart, MoonStart;
    private static readonly Rotation EarthPort, MoonPort;

    static TransferPlan()
    {
        using var stream = typeof(TransferPlan).Assembly.GetManifestResourceStream("m3-burns.json")!;
        using var doc = JsonDocument.Parse(stream);
        var root = doc.RootElement;
        static Vec3 Read(JsonElement v) => new(v[0].GetDouble(), v[1].GetDouble(), v[2].GetDouble());
        Pole = Read(root.GetProperty("pole"));
        EarthStart = Read(root.GetProperty("earth_radial"));
        MoonStart = Read(root.GetProperty("moon_radial_at_72h"));
        EarthPort = Aim(-Read(root.GetProperty("earth_normal")));
        MoonPort = Aim(-Read(root.GetProperty("moon_normal")));
        Windows = Array.AsReadOnly(root.GetProperty("windows").EnumerateArray().Select(row =>
            new TransferPlan(row.GetProperty("arrival_s").GetInt32(), Read(row.GetProperty("departure")),
                Read(row.GetProperty("correction")), Read(row.GetProperty("braking")))).ToArray());
    }

    internal static Rotation Aim(Vec3 direction)
    {
        var nose = direction.Unit();
        var up = Math.Abs(nose.Dot(Pole)) > 0.999 ? EarthStart : Pole;
        var target = new PortPose(default, default, -nose, (up - nose * up.Dot(nose)).Unit(), default);
        return DockingAutopilot.MatchPorts(new(default, -Vec3.Back, Vec3.Up), target).Unit();
    }

    private static Body Orbit(double time, double radius, double gm, Vec3 reference, Rotation attitude)
    {
        double rate = Math.Sqrt(gm / (radius * radius * radius));
        var (s, c) = Math.SinCos(rate * time);
        Vec3 position = (reference * c + Pole.Cross(reference) * s) * radius;
        return new(position, Pole.Cross(position) * rate, attitude, default);
    }

    public static Body EarthStation(double t) =>
        Orbit(t, LunarSystem.EarthRadius + 400000, LunarSystem.EarthGM, EarthStart, EarthPort);

    public static Body MoonStation(double t)
    {
        LunarSky sky = LunarSystem.At(t);
        var local = Orbit(t - 259200, LunarSystem.MoonRadius + 100000, LunarSystem.MoonGM, MoonStart, MoonPort);
        return local with { Position = sky.Moon + local.Position, Velocity = sky.MoonVelocity + local.Velocity };
    }

    // One fourth-order Runge-Kutta step. The caller splits the path at every change of thrust.
    internal static Body Propagate(Body ship, double t, double dt, Vec3 thrust)
    {
        Vec3 p = ship.Position, v = ship.Velocity;
        Vec3 a1 = LunarSystem.Acceleration(t, p) + thrust;
        Vec3 v2 = v + a1 * (dt / 2);
        Vec3 a2 = LunarSystem.Acceleration(t + dt / 2, p + v * (dt / 2)) + thrust;
        Vec3 v3 = v + a2 * (dt / 2);
        Vec3 a3 = LunarSystem.Acceleration(t + dt / 2, p + v2 * (dt / 2)) + thrust;
        Vec3 v4 = v + a3 * dt;
        Vec3 a4 = LunarSystem.Acceleration(t + dt, p + v3 * dt) + thrust;
        return ship with
        {
            Position = p + (v + (v2 + v3) * 2 + v4) * (dt / 6),
            Velocity = v + (a1 + (a2 + a3) * 2 + a4) * (dt / 6)
        };
    }
}
