// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public enum DockingPhase { Manual, Departing, Aligning, Braking, Closing }

/// <summary>Feedback guidance relative to a moving port.</summary>
internal static class DockingAutopilot
{
    public static DockingPhase Phase(Readings r, Limits limits, bool departing)
    {
        if (departing) return DockingPhase.Departing;
        if (r.Closing > limits.Closing) return DockingPhase.Braking;
        // Keep a margin for the remaining drift while we finish the approach.
        bool aligned = r.Lateral <= limits.Lateral * 0.5 && r.Drift <= limits.Drift * 0.5
            && r.Axis <= limits.Axis * 0.5 && r.Roll <= limits.Roll * 0.5 && r.Spin <= limits.Spin * 0.5;
        return aligned ? DockingPhase.Closing : DockingPhase.Aligning;
    }

    public static Command Guide(Scenario scenario, Snapshot state, DockingPhase phase, Vec3 externalTorque = default)
    {
        Craft craft = scenario.Craft;
        Body ship = state.Ship;
        PortPose target = scenario.StationPort.At(state.Station);
        Rotation attitude = MatchPorts(scenario.ShipPort, target);

        // Steer the center of mass to its final offset. A turn sweeps the port in an arc.
        Vec3 error = (ship.Position - target.Point) + attitude.Apply(scenario.ShipPort.Offset);
        double gap = error.Dot(target.Normal);
        Vec3 lateral = error - target.Normal * gap;
        double closing = scenario.Limits.Closing * 0.8;
        const double holdGap = 0.6; // m
        double normalSpeed = phase switch
        {
            DockingPhase.Departing => scenario.Limits.Release,
            DockingPhase.Closing => -closing,
            _ => Math.Clamp(holdGap - gap, -closing, scenario.Limits.Release)
        };

        Vec3 desired = target.Normal * normalSpeed - SpeedForError(lateral, 0.6);
        Vec3 relative = target.RelativeVelocity(ship.Position, ship.Velocity);
        Vec3 force = ship.Attitude.Inverse.Apply(desired - relative) * (4 * craft.Mass);
        Vec3 torque = AlignAttitude(ship, craft, attitude, target.Spin) - externalTorque;
        return new(force.Clamp(craft.ForceLimit), torque.Clamp(craft.TorqueLimit));
    }

    // Reduce the target velocity in proportion to the remaining distance (one second look-ahead).
    private static Vec3 SpeedForError(Vec3 error, double maximum) =>
        error.Length > maximum ? error.Unit() * maximum : error;

    internal static Rotation MatchPorts(Port local, PortPose target)
    {
        Vec3 normal = -target.Normal;
        Vec3 axis = local.Normal.Cross(normal);
        double angle = Math.Atan2(axis.Length, local.Normal.Dot(normal));
        // With opposite normals, either half-turn works. Preserve up for this first turn.
        Rotation turn = Rotation.FromRadians((axis.Length > 1e-12 ? axis.Unit() : local.Up) * angle);
        Vec3 up = turn.Apply(local.Up);
        double roll = Math.Atan2(normal.Dot(up.Cross(target.Up)), up.Dot(target.Up));
        return Rotation.FromRadians(normal * roll) * turn;
    }

    internal static Vec3 AlignAttitude(Body ship, Craft craft, Rotation target, Vec3 spin = default)
    {
        Rotation error = ship.Attitude.Inverse * target;
        Vec3 axis = new(error.X, error.Y, error.Z);
        if (error.W < 0) axis = -axis;
        double angle = 2 * Math.Atan2(axis.Length, Math.Abs(error.W));
        Vec3 authority = craft.TorqueLimit / craft.Inertia;
        double acceleration = Math.Min(authority.X, Math.Min(authority.Y, authority.Z));
        // Reserve half the available acceleration for braking and cross-axis coupling.
        double rate = Math.Min(0.2, Math.Sqrt(acceleration * angle));
        Vec3 desired = angle == 0 ? default : axis.Unit() * Math.Min(angle, rate);
        desired += ship.Attitude.Inverse.Apply(spin);
        Vec3 gyro = ship.Omega.Cross(craft.Inertia * ship.Omega);
        return craft.Inertia * (desired - ship.Omega) * 4 + gyro;
    }
}
