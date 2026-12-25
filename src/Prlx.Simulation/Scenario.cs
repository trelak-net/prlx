// SPDX-License-Identifier: MIT
using System.Text.Json;

namespace Prlx.Simulation;

/// <summary>Half-open tick interval with a constant command in body axes.</summary>
public readonly record struct Pulse(long From, long Until, Command Command);

/// <summary>Initial inertial states at the synthetic epoch. Earth radius in m and GM in m³/s².</summary>
public sealed record Scenario(string Id, int Version, int Rate, double Radius, double Mu,
    Body Station, Body Ship, Port StationPort, Port ShipPort, Craft Craft, Limits Limits)
{
    public const string Frame = "Earth-centered inertial, right-handed XYZ, SI, t=0 synthetic";
    public double StepSeconds => 1.0 / Rate;

    public Body StationAt(double seconds)
    {
        double radius = Station.Position.X;
        double speed = Station.Velocity.Y;
        var (sin, cos) = Math.SinCos(seconds * speed / radius);
        return Station with
        {
            Position = new(radius * cos, radius * sin, 0),
            Velocity = new(-speed * sin, speed * cos, 0)
        };
    }

    private static void Require(bool valid, string field)
    {
        if (!valid) throw new InvalidDataException($"Invalid M1 field {field}.");
    }

    private static double Number(JsonElement obj, string key)
    {
        double n = obj.GetProperty(key).GetDouble();
        Require(double.IsFinite(n) && n > 0, key);
        return n;
    }

    private static double[] Components(JsonElement obj, string key, int count)
    {
        var items = obj.GetProperty(key);
        Require(items.GetArrayLength() == count, key);
        double[] a = items.EnumerateArray().Select(x => x.GetDouble()).ToArray();
        Require(a.All(double.IsFinite), key);
        return a;
    }

    private static Vec3 Vector(JsonElement obj, string key, bool positive = false)
    {
        double[] v = Components(obj, key, 3);
        if (positive) Require(v.All(x => x > 0), key);
        return new(v[0], v[1], v[2]);
    }

    private static Body ReadBody(JsonElement obj)
    {
        double[] q = Components(obj, "orientation_xyzw", 4);
        var attitude = new Rotation(q[0], q[1], q[2], q[3]);
        Require(Math.Abs(attitude.Norm - 1) < 1e-10, "orientation_xyzw");
        return new(Vector(obj, "position_m"), Vector(obj, "velocity_m_s"), attitude.Unit(),
            Vector(obj, "body_omega_rad_s"));
    }

    private static Port ReadPort(JsonElement obj)
    {
        Vec3 n = Vector(obj, "port_normal_local"), up = Vector(obj, "port_up_local");
        Require(Math.Abs(n.Length - 1) < 1e-10 && Math.Abs(up.Length - 1) < 1e-10
            && Math.Abs(n.Dot(up)) < 1e-10, "port basis");
        return new(Vector(obj, "port_local_m"), n.Unit(), up.Unit());
    }

    public static Scenario Read(JsonElement root)
    {
        string? id = root.GetProperty("id").GetString();
        int version = root.GetProperty("version").GetInt32();
        int rate = root.GetProperty("ticks_per_second").GetInt32();
        Require(!string.IsNullOrWhiteSpace(id) && version == 1, "id or version");
        Require(root.GetProperty("frame").GetString() == Frame, "frame");
        Require(rate == 120, "ticks_per_second");

        var earth = root.GetProperty("earth");
        var station = root.GetProperty("station");
        var ship = root.GetProperty("ship");
        var capture = root.GetProperty("capture");
        double radius = Number(earth, "radius_m"), mu = Number(earth, "mu_m3_s2");
        Body target = ReadBody(station);
        double r = radius + Number(station, "altitude_m");
        Require((target.Position - Vec3.Right * r).Length < 1e-6 &&
            (target.Velocity - Vec3.Up * Math.Sqrt(mu / r)).Length < 1e-9 &&
            target.Omega == default, "station orbit");

        Craft craft = new(Number(ship, "mass_kg"), Vector(ship, "principal_inertia_kg_m2", true),
            Vector(ship, "force_limit_body_n", true), Vector(ship, "torque_limit_body_nm", true),
            Number(ship, "fine_control"));
        Require(craft.Fine <= 1, "fine_control");
        Require(capture.GetProperty("min_closing_m_s").GetDouble() == 0, "min_closing_m_s");
        Limits limits = new(Number(capture, "max_lateral_m"), Number(capture, "max_closing_m_s"),
            Number(capture, "max_lateral_m_s"), Number(capture, "max_axis_deg"),
            Number(capture, "max_roll_deg"), Number(capture, "max_relative_omega_deg_s"),
            Number(capture, "undock_out_m_s"));
        Require(limits.Axis <= 180 && limits.Roll <= 180, "capture angles");
        return new(id!, version, rate, radius, mu, target, ReadBody(ship), ReadPort(station),
            ReadPort(ship), craft, limits);
    }

    public static Dictionary<string, Pulse[]> ReadReplays(JsonElement root, out long horizon)
    {
        horizon = root.GetProperty("replay_horizon_ticks").GetInt64();
        Require(horizon > 0, "replay_horizon_ticks");
        var replays = new Dictionary<string, Pulse[]>();
        foreach (var replay in root.GetProperty("replays").EnumerateObject())
        {
            var pulses = new List<Pulse>();
            long previousEnd = 0;
            foreach (var item in replay.Value.EnumerateArray())
            {
                long from = item.GetProperty("from_tick").GetInt64();
                long until = item.GetProperty("until_tick").GetInt64();
                Require(previousEnd <= from && from < until && until <= horizon, replay.Name);
                previousEnd = until;
                Vec3 torque = item.TryGetProperty("torque_body_nm", out _) ? Vector(item, "torque_body_nm") : default;
                pulses.Add(new(from, until, new(Vector(item, "force_body_n"), torque)));
            }
            replays.Add(replay.Name, pulses.ToArray());
        }
        return replays;
    }
}
