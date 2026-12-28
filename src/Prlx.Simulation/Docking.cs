// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>Body-local offset (m), outward unit normal and unit up direction.</summary>
public readonly record struct Port(Vec3 Offset, Vec3 Normal, Vec3 Up)
{
    public PortPose At(Body body)
    {
        Vec3 arm = body.Attitude.Apply(Offset);
        Vec3 spin = body.Attitude.Apply(body.Omega);
        return new(body.Position + arm, body.Velocity + spin.Cross(arm),
            body.Attitude.Apply(Normal), body.Attitude.Apply(Up), spin);
    }
}

/// <summary>Inertial port point (m), velocity (m/s), unit directions and angular velocity (rad/s).</summary>
public readonly record struct PortPose(Vec3 Point, Vec3 Velocity, Vec3 Normal, Vec3 Up, Vec3 Spin)
{
    public Vec3 Right => Up.Cross(Normal);

    // Differentiate the displacement in the rotating port axes. Return components in world axes.
    internal Vec3 RelativeVelocity(Vec3 point, Vec3 velocity) =>
        velocity - Velocity - Spin.Cross(point - Point);

    public Readings Measure(PortPose ship)
    {
        Vec3 delta = ship.Point - Point;
        Vec3 velocity = RelativeVelocity(ship.Point, ship.Velocity);
        Vec3 projected = ship.Up - Normal * ship.Up.Dot(Normal);
        double roll = projected.Length < 1e-12 ? double.NaN : Angle(Up, projected.Unit());
        return new(delta.Dot(Normal), delta.Dot(Right), delta.Dot(Up), -velocity.Dot(Normal),
            velocity.Dot(Right), velocity.Dot(Up), Angle(-Normal, ship.Normal), roll,
            (ship.Spin - Spin).Length * (180 / Math.PI));
    }

    private static double Angle(Vec3 a, Vec3 b) =>
        Math.Atan2(a.Cross(b).Length, Math.Clamp(a.Dot(b), -1, 1)) * (180 / Math.PI);
}

/// <summary>Station port axes. Distances in m, speeds in m/s, angles in degrees and rate in deg/s.</summary>
public readonly record struct Readings(double Gap, double X, double Y, double Closing, double Vx,
    double Vy, double Axis, double Roll, double Spin)
{
    public double Lateral => Math.Sqrt(X * X + Y * Y);
    public double Drift => Math.Sqrt(Vx * Vx + Vy * Vy);
}

[Flags]
public enum ContactResult
{
    Captured = 0, Offset = 1, NotClosing = 2, TooFast = 4, LateralSpeed = 8,
    Axis = 16, Roll = 32, Spin = 64, Closed = 128, NotCleared = 256
}

/// <summary>Inclusive maxima in m, m/s, degrees and deg/s. Release speed in m/s.</summary>
public readonly record struct Limits(double Lateral, double Closing, double Drift,
    double Axis, double Roll, double Spin, double Release)
{
    public ContactResult Check(Readings r)
    {
        ContactResult result = CheckAlignment(r);
        if (r.Closing <= 0) result |= ContactResult.NotClosing;
        if (r.Closing > Closing) result |= ContactResult.TooFast;
        return result;
    }

    internal ContactResult CheckAlignment(Readings r)
    {
        ContactResult result = ContactResult.Captured;
        if (r.Lateral > Lateral) result |= ContactResult.Offset;
        if (r.Drift > Drift) result |= ContactResult.LateralSpeed;
        if (!WithinAngle(r.Axis, Axis)) result |= ContactResult.Axis;
        if (!WithinAngle(r.Roll, Roll)) result |= ContactResult.Roll;
        if (r.Spin > Spin) result |= ContactResult.Spin;
        return result;
    }

    // Compare directions on [0, pi]. Conversion to degrees can round an exact limit upwards.
    private static bool WithinAngle(double degrees, double maximum) =>
        degrees is >= 0 and <= 180 &&
        Math.Cos(degrees * (Math.PI / 180)) >= Math.Cos(maximum * (Math.PI / 180));
}

internal static class DockingContact
{
    // The standalone exercises use ports with fixed inertial attitudes.
    internal static Snapshot Joined(Scenario scenario, double time, Body station, Body ship)
    {
        PortPose port = scenario.StationPort.At(station);
        Vec3 position = port.Point - ship.Attitude.Apply(scenario.ShipPort.Offset);
        return new(time, station, new(position, port.Velocity, ship.Attitude, default));
    }

    internal static Snapshot Crossing(Scenario scenario, Func<double, Snapshot> sample, double before, double after, double captureGap = 0)
    {
        // Evaluate partial steps from the same initial pose. A rotating port follows an arc.
        double low = 0, high = 1, fraction = before / (before - after);
        for (int i = 0; i < 45; i++)
        {
            Snapshot point = sample(fraction);
            double gap = point.Measure(scenario).Gap - captureGap;
            if (Math.Abs(gap) < 1e-12) return point;
            if (gap > 0) low = fraction;
            else high = fraction;
            fraction = (low + high) / 2;
        }
        return sample(fraction);
    }
}
