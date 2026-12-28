// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public sealed partial class FlightSession
{
    private static bool CrossesBox(Vec3 from, Vec3 to, Vec3 low, Vec3 high)
    {
        Vec3 v = to - from;
        double first = 0, last = 1;
        return EarthStations.Clip(from.X, v.X, low.X, high.X, ref first, ref last) &&
            EarthStations.Clip(from.Y, v.Y, low.Y, high.Y, ref first, ref last) &&
            EarthStations.Clip(from.Z, v.Z, low.Z, high.Z, ref first, ref last);
    }

    /// <summary>Sweep a carrier over the last 80 m against neighboring berths with any of the four supplied hulls.</summary>
    public bool ApproachClear(Berth target, params Berth[] occupied)
    {
        if (!ValidBerth(target) || occupied.Contains(target)) return false;
        if (Profile == null) return true;
        var start = AtBerth(target, Seconds, 80);
        var end = AtBerth(target, Seconds);
        Vec3 middle = (Profile.Max + Profile.Min) * .5, half = (Profile.Max - Profile.Min) * .5;
        foreach (var other in occupied)
        {
            if (other.StationId != target.StationId) continue;
            if (!ValidBerth(other)) return false;
            var port = PortAt(other, Seconds);
            foreach (var type in new[] { HullType.Kepler, HullType.Polaris, HullType.Manta, HullType.Gemini })
            {
                var hull = HullProfile.For(type);
                var axes = DockingAutopilot.MatchPorts(hull.Receiver, port);
                Vec3 Local(Body b) => axes.Inverse.Apply(b.Position - port.Point + b.Attitude.Apply(middle)) + hull.Receiver.Offset;
                var rotation = axes.Inverse * start.Attitude;
                Vec3 Project(Vec3 axis)
                {
                    Vec3 v = rotation.Apply(axis);
                    return new(Math.Abs(v.X), Math.Abs(v.Y), Math.Abs(v.Z));
                }
                var extents = Project(Vec3.Right) * half.X + Project(Vec3.Up) * half.Y + Project(Vec3.Back) * half.Z;
                if (CrossesBox(Local(start), Local(end), hull.Min - extents, hull.Max + extents)) return false;
            }
        }
        return true;
    }

    public DeviceIssue DeviceClearance(Vec3 point, bool deploy)
    {
        if (Equipment is not { } d || Profile is not { } hull) return DeviceIssue.Outside;
        double radius = d.Spec.Deployed.Length * .5;
        var pad = new Vec3(radius, radius, radius);
        Vec3 Axes(Vec3 p) => Landed && _rest is { } site ? site.Attitude.Inverse.Apply(p - site.Position) : p;
        Vec3 to = Axes(point), from = Axes(RackPoint);
        var exhaust = Hull == HullType.Polaris ? -Vec3.Up : Vec3.Back;
        if (to.Dot(exhaust) >= hull.Nozzle.Dot(exhaust) - radius &&
            (to - hull.Nozzle).Cross(exhaust).Length < 3 + radius) return DeviceIssue.Exhaust;
        if (CrossesBox(from, to, hull.Min - pad, hull.Max + pad)) return DeviceIssue.Hull;
        if (StationHazard(from, to, radius)) return DeviceIssue.Station;
        if (!Landed && !deploy && (to - Pilot.Position).Length > 2) return DeviceIssue.Drift;
        foreach (var other in _devices)
        {
            if (other.Id == d.Id || other.Site == DeviceSite.Rack) continue;
            var offset = Axes(LocalDevice(other)) - from;
            var delta = to - from;
            double distance = (offset - delta * global::Prlx.Simulation.FreeFlight.Nearest(-offset, delta)).Length;
            if (distance <= radius + other.Spec.Deployed.Length * .5) return DeviceIssue.Occupied;
        }
        return DeviceIssue.None;
    }
}
