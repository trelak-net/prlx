// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>Inertial position (m), velocity (m/s), body-to-inertial attitude and body rate (rad/s).</summary>
public readonly record struct Body(Vec3 Position, Vec3 Velocity, Rotation Attitude, Vec3 Omega)
{
    public Body Interpolate(Body next, double t) => new(Position.Lerp(next.Position, t),
        Velocity.Lerp(next.Velocity, t), Attitude.Interpolate(next.Attitude, t), Omega.Lerp(next.Omega, t));
}

/// <summary>Body-axis force (N) and torque (N m) for one tick.</summary>
public readonly record struct Command(Vec3 Force, Vec3 Torque);

/// <summary>Mass (kg), body principal moments (kg m²), body-axis limits (N and N m) and fine scale.</summary>
public readonly record struct Craft(double Mass, Vec3 Inertia, Vec3 ForceLimit, Vec3 TorqueLimit, double Fine)
{
    public Command Input(Vec3 translation, Vec3 rotation, bool fine) =>
        new(translation * ForceLimit * (fine ? Fine : 1), rotation * TorqueLimit * (fine ? Fine : 1));
}

public static class Flight
{
    private static Vec3 Gravity(Vec3 p, double mu) =>
        mu == 0 ? default : p * (-mu / (p.Dot(p) * p.Length));

    /// <summary>One velocity Verlet step in seconds. Use inertial SI units and GM in m³/s².</summary>
    public static Body Coast(Body body, double mu, double seconds) =>
        Translate(body, mu, seconds, default);

    private static Body Translate(Body body, double mu, double dt, Vec3 thrust)
    {
        Vec3 half = body.Velocity + (Gravity(body.Position, mu) + thrust) * (dt * 0.5);
        Vec3 position = body.Position + half * dt;
        Vec3 velocity = half + (Gravity(position, mu) + thrust) * (dt * 0.5);
        return body with { Position = position, Velocity = velocity };
    }

    /// <summary>Integrate Euler's body equations and one inertial step with midpoint thrust.</summary>
    public static Body Step(Body body, Craft craft, Command input, double mu, double seconds) =>
        Step(body, craft, input, mu, seconds, default);

    internal static Body Step(Body body, Craft craft, Command input, double mu, double seconds,
        Vec3 externalTorque, Vec3 relativeAcceleration = default)
    {
        Body rotated = Rotate(body, craft, input.Torque, seconds, out Rotation attitude, externalTorque);
        Vec3 thrust = attitude.Apply(input.Force.Clamp(craft.ForceLimit)) / craft.Mass;
        return Translate(rotated, mu, seconds, thrust + relativeAcceleration);
    }

    internal static Body Rotate(Body body, Craft craft, Vec3 request, double seconds, out Rotation attitude,
        Vec3 externalTorque = default)
    {
        // Only the actuator command consumes torque authority.
        Vec3 torque = request.Clamp(craft.TorqueLimit) + externalTorque;
        Vec3 Alpha(Vec3 omega) => (torque - omega.Cross(craft.Inertia * omega)) / craft.Inertia;

        Vec3 mid = body.Omega + Alpha(body.Omega) * (seconds * 0.5);
        Rotation half = Rotation.FromRadians(mid * (seconds * 0.5));
        attitude = body.Attitude * half;
        return body with
        {
            Attitude = (attitude * half).Unit(),
            Omega = body.Omega + Alpha(mid) * seconds
        };
    }
}
