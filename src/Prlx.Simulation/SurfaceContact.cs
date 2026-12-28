// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public sealed partial class FlightSession
{
    // Body pose in the rotating site frame. Keep the terrain origin fixed
    // when the pilot lands away from the planned point.
    private Body? _rest;

    private const int GroundRange = LandingSite.Range;
    private double GroundAt(double x, double z) => LandingSite.Height(SurfaceBody.Id, x, z);

    private Vec3 OnGround(Vec3 point)
    {
        if (_rest is { } rest) point = rest.Position + rest.Attitude.Apply(point);
        return point with { Y = GroundAt(point.X, point.Z) };
    }

    private Body RestingShip(double time)
    {
        if (_rest is not { } rest) return Pad(time, GroundHeight);
        var frame = SurfacePose(time);
        var radius = frame.Apply(rest.Position + Vec3.Up * SurfaceBody.Radius);
        var attitude = frame * rest.Attitude;
        var spin = TransferPlan.Pole * Spin;
        return World.Add(World.Center(SurfaceBody, time), new(radius, spin.Cross(radius),
            attitude, attitude.Inverse.Apply(spin)));
    }

    private Vec3 LocalPosition(Body ship, double time) =>
        SurfacePose(time).Inverse.Apply(ship.Position - World.Center(SurfaceBody, time).Position) - Vec3.Up * SurfaceBody.Radius;

    // Model four supports inside the hull bounds. Sample each foot against
    // the same triangles as the walker. Local Y already includes curvature.
    private double ClearanceAt(Body ship, double time, bool legacy = false)
    {
        var local = LocalPosition(ship, time);
        if (Math.Max(Math.Abs(local.X), Math.Abs(local.Z)) > GroundRange - 25 || Math.Abs(local.Y) > 10000)
            return (ship.Position - World.Center(SurfaceBody, time).Position).Length - SurfaceBody.Radius - GroundHeight;
        var attitude = SurfacePose(time).Inverse * ship.Attitude;
        var span = Profile is { } hull ? (hull.Max - hull.Min) * .28 : new Vec3(2, 0, 3);
        double Gap(double x, double z)
        {
            var foot = local + attitude.Apply(new(x, -GroundHeight, z));
            return foot.Y - (legacy ? LandingSite.Height(foot.X, foot.Z) : GroundAt(foot.X, foot.Z));
        }
        return Math.Min(Math.Min(Gap(-span.X, -span.Z), Gap(-span.X, span.Z)),
            Math.Min(Gap(span.X, -span.Z), Gap(span.X, span.Z)));
    }

    // Validate the previous surface before moving a saved landing onto the new mesh.
    // Keep the site, horizontal coordinates, attitude and simulation tick unchanged.
    private void RestoreGround(bool regional)
    {
        if (_rest is { } rest)
        {
            double limit = (regional ? GroundRange : LandingSite.Extent) - 25;
            if (!Landed || Target.StationId is not (World.Moon or World.Mars) ||
                !Frames.Valid(rest) || rest.Velocity != default || rest.Omega != default ||
                Math.Max(Math.Abs(rest.Position.X), Math.Abs(rest.Position.Z)) > limit ||
                Math.Abs(rest.Position.Y) > 10000 || RestingShip(Seconds) != Ship ||
                Math.Abs(ClearanceAt(Ship, Seconds, legacy: !regional)) > .001)
                throw new InvalidDataException("Invalid ground contact.");
            if (!regional)
            {
                _rest = rest with { Position = rest.Position - Vec3.Up * GearClearance };
                Ship = RestingShip(Seconds);
            }
        }
        if (Control == Activity.Walk)
        {
            var p = Pilot.Position;
            if (Target.StationId is not (World.Moon or World.Mars) ||
                Math.Max(Math.Abs(p.X), Math.Abs(p.Z)) > GroundRange)
                throw new InvalidDataException("Invalid walking position.");
            if (!regional) Pilot = Pilot with { Position = p with { Y = GroundAt(p.X, p.Z) } };
        }
    }

    public bool SafeLandingMotion
    {
        get
        {
            var motion = SurfaceMotion;
            return Math.Abs(motion.Vertical) <= 1.5 && motion.Drift.Length <= .65 &&
                motion.Tilt <= 5 * Frames.Degrees && motion.Spin <= 2 * Frames.Degrees;
        }
    }

    private void CheckGround(bool scheduled = false)
    {
        if (!scheduled && SurfaceHeight > 10000) return;
        var gap = GearClearance;
        if (!scheduled && gap > 0) return;
        var local = LocalPosition(Ship, Seconds);
        var attitude = SurfaceFrame.Inverse * Ship.Attitude;
        if (Math.Max(Math.Abs(local.X), Math.Abs(local.Z)) > GroundRange - 25 || Math.Abs(local.Y) > 10000 ||
            !SafeLandingMotion || scheduled && Math.Abs(gap) > .001)
        {
            Impact();
            return;
        }
        if (!scheduled)
        {
            _rest = new(local - Vec3.Up * gap, default, attitude, default);
            Ship = RestingShip(Seconds);
        }
        Automatic = false;
        ArcIndex = Route.Length;
        Leg = StationLeg.Landed;
        LastCommand = default;
        Visit("primary/" + Target.StationId);
        Record("LAND");
    }

    private bool RecoverDescent()
    {
        // Recover to a point moving with the surface. If a safe braking
        // segment cannot fit, keep the controls with the pilot.
        var position = LocalPosition(Ship, Seconds);
        double range = Math.Sqrt(position.X * position.X + position.Z * position.Z);
        double duration = Math.Max(5, Math.Sqrt(8 * (Math.Max(0, SurfaceHeight) + range) / DriveAcceleration));
        foreach (double factor in new[] { 1.0, 1.5, 2.0, 3.0 })
        {
            long end = Tick + (long)Math.Ceiling(duration * factor * Rate);
            if (end > World.Duration * (long)Rate) break;
            if (TryRejoin([new(StationLeg.Landing, Tick, end, Ship, Pad(end / (double)Rate, GroundHeight))])) return true;
        }
        return false;
    }
}
