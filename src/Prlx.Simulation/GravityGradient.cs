// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>First-order variation of a spherical body's gravity over a small region.</summary>
public readonly record struct GravityGradient
{
    private readonly Vec3 _radial;
    private readonly double _scale;

    public GravityGradient(Vec3 radius, double gm)
    {
        double r = radius.Length;
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(r);
        _radial = radius / r;
        _scale = gm / (r * r * r);
    }

    /// <summary>Acceleration in translating, inertially oriented axes for an offset in metres.</summary>
    public Vec3 RelativeAcceleration(Vec3 offset) =>
        (_radial * (3 * _radial.Dot(offset)) - offset) * _scale;

    /// <summary>Torque about the mass center in body axes, in N m. Inertia uses the same principal axes.</summary>
    public Vec3 Torque(Rotation attitude, Vec3 inertia)
    {
        Vec3 radial = attitude.Inverse.Apply(_radial);
        return radial.Cross(inertia * radial) * (3 * _scale);
    }
}
