// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>Right-handed vector. The containing quantity specifies the frame and SI unit.</summary>
public readonly record struct Vec3(double X, double Y, double Z)
{
    public static readonly Vec3 Right = new(1, 0, 0);
    public static readonly Vec3 Up = new(0, 1, 0);
    public static readonly Vec3 Back = new(0, 0, 1);
    public double Length => Math.Sqrt(Dot(this));
    public double Dot(Vec3 b) => X * b.X + Y * b.Y + Z * b.Z;
    public Vec3 Cross(Vec3 b) => new(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X);
    public Vec3 Unit() => this / Length;
    public Vec3 Lerp(Vec3 b, double t) => this + (b - this) * t;
    public Vec3 Clamp(Vec3 limit) => new(Math.Clamp(X, -limit.X, limit.X),
        Math.Clamp(Y, -limit.Y, limit.Y), Math.Clamp(Z, -limit.Z, limit.Z));

    public static Vec3 operator +(Vec3 a, Vec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vec3 operator -(Vec3 a) => new(-a.X, -a.Y, -a.Z);
    public static Vec3 operator *(Vec3 a, double s) => new(a.X * s, a.Y * s, a.Z * s);
    public static Vec3 operator /(Vec3 a, double s) => a * (1 / s);
    public static Vec3 operator *(Vec3 a, Vec3 b) => new(a.X * b.X, a.Y * b.Y, a.Z * b.Z);
    public static Vec3 operator /(Vec3 a, Vec3 b) => new(a.X / b.X, a.Y / b.Y, a.Z / b.Z);
}

/// <summary>Active unit quaternion from local to parent axes, in XYZW order.</summary>
public readonly record struct Rotation(double X, double Y, double Z, double W)
{
    public static readonly Rotation Identity = new(0, 0, 0, 1);
    private Vec3 Vector => new(X, Y, Z);
    public double Norm => Math.Sqrt(X * X + Y * Y + Z * Z + W * W);
    public Rotation Inverse => new(-X, -Y, -Z, W);
    public Rotation Unit()
    {
        double n = Norm;
        return new(X / n, Y / n, Z / n, W / n);
    }

    public static Rotation FromRadians(Vec3 angle)
    {
        double half = angle.Length * 0.5;
        if (half == 0) return Identity;
        Vec3 xyz = angle * (Math.Sin(half) / (2 * half));
        return new(xyz.X, xyz.Y, xyz.Z, Math.Cos(half));
    }

    public Vec3 Apply(Vec3 v) => v + Vector.Cross(v * W + Vector.Cross(v)) * 2;

    public static Rotation operator *(Rotation a, Rotation b)
    {
        Vec3 v = a.Vector * b.W + b.Vector * a.W + a.Vector.Cross(b.Vector);
        return new(v.X, v.Y, v.Z, a.W * b.W - a.Vector.Dot(b.Vector));
    }

    public Rotation Interpolate(Rotation b, double t)
    {
        if (Vector.Dot(b.Vector) + W * b.W < 0) b = new(-b.X, -b.Y, -b.Z, -b.W);
        Vec3 v = Vector.Lerp(b.Vector, t);
        return new Rotation(v.X, v.Y, v.Z, W + (b.W - W) * t).Unit();
    }
}
