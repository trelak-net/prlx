// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>Drift in m/s and angular rate in rad/s, both in ship axes. Forward is negative Z.</summary>
public readonly record struct ManualMotion(string? Station, Vec3 Velocity, Vec3 AngularRate);

public sealed partial class FlightSession
{
    private const double ReferenceRange = 20000;
    private Vec3 _freeDrift;
    private enum ReverseState { Ready, Holding, ReleasedAtZero, Reversing }
    private ReverseState _reverse;
    private long _reverseAllowedAt;

    public bool CanStabilize => CanDivert && !Powered && !Review;
    public bool Stabilizing { get; private set; }
    public bool FlightAssist { get; private set; }
    public bool ReverseHeld => _reverse == ReverseState.Holding;

    public void ReleaseReverse()
    {
        if (ReverseHeld) _reverse = ReverseState.ReleasedAtZero;
        else if (_reverse == ReverseState.Reversing) _reverse = ReverseState.Ready;
    }

    private void ResetManual()
    {
        Stabilizing = FlightAssist = false;
        _freeDrift = default;
        _reverse = ReverseState.Ready;
    }

    public bool Stabilize()
    {
        if (!CanStabilize) return false;
        TakeControl();
        _reverse = ReverseState.Ready;
        Stabilizing = true;
        return true;
    }

    public bool ToggleFlightAssist()
    {
        if (!CanStabilize) return false;
        TakeControl();
        Stabilizing = false;
        FlightAssist = !FlightAssist;
        return true;
    }

    // Use the nearest station center, independent of the reserved port and camera.
    // The local approach solver keeps the small offsets in double precision even at several au.
    private (string? Id, Vec3 Velocity, Vec3 Spin) ManualFrame()
    {
        if (_relative is { } local && local.Position.Length < ReferenceRange)
        {
            var station = Target.StationAt(Seconds);
            var spin = station.Attitude.Apply(station.Omega);
            return (Target.StationId, local.Velocity - spin.Cross(local.Position), spin);
        }
        double nearest = ReferenceRange;
        (string?, Vec3, Vec3) result = (null, _freeDrift, default);
        foreach (string id in World.Destinations)
        {
            if ((id == World.Far) != FarSide || id == World.Relay && !Located) continue;
            var station = World.Station(id, Seconds);
            var offset = Ship.Position - station.Position;
            double distance = offset.Length;
            if (distance >= nearest) continue;
            nearest = distance;
            var spin = station.Attitude.Apply(station.Omega);
            result = (id, Ship.Velocity - station.Velocity - spin.Cross(offset), spin);
            // The two Earth stations are 10 km apart. All other stations are farther apart.
            if (distance < EarthStations.Separation / 2) break;
        }
        return result;
    }

    public ManualMotion Motion
    {
        get
        {
            var (id, velocity, spin) = ManualFrame();
            var inverse = Ship.Attitude.Inverse;
            return new(id, inverse.Apply(velocity), Ship.Omega - inverse.Apply(spin));
        }
    }

    private static Vec3 BrakeIdle(Vec3 input, Vec3 brake) => new(
        input.X == 0 ? brake.X : input.X,
        input.Y == 0 ? brake.Y : input.Y,
        input.Z == 0 ? brake.Z : input.Z);

    // Predict the velocity at the end of a thrust-free tick in the same frame as the integrator.
    private Vec3 UnforcedDrift(string? id, Vec3 spin, double mu, Vec3 acceleration)
    {
        if (id == null) return _freeDrift;
        double dt = _basis.StepSeconds;
        var body = _relative ?? Ship;
        var coast = Flight.Coast(body, mu, dt);
        Vec3 position = coast.Position + acceleration * (.5 * dt * dt);
        Vec3 velocity = coast.Velocity + acceleration * dt;
        if (_relative == null)
        {
            var next = World.Station(id, (Tick + 1) / (double)Rate);
            position -= next.Position;
            velocity -= next.Velocity;
        }
        return velocity - spin.Cross(position);
    }

    private double ReverseForce(Vec3 force, Vec3 unforced, Rotation mid, Rotation end, double forward)
    {
        // Allow a second press while the HUD still reads zero, even after some tidal drift.
        if (_reverse == ReverseState.ReleasedAtZero)
            _reverse = forward < .005 ? ReverseState.Reversing : ReverseState.Ready;
        if (ReverseHeld && Tick >= _reverseAllowedAt || _reverse == ReverseState.Ready && forward <= 1e-6)
            _reverse = ReverseState.Reversing;
        if (_reverse == ReverseState.Reversing) return force.Z;

        // Include lateral input during a turn. Thrust acts at mid-step, speed is read at the end.
        var axis = end.Apply(Vec3.Back);
        double projection = mid.Apply(Vec3.Back).Dot(axis);
        if (projection <= 1e-6) return 0;
        var otherForce = unforced * (Craft.Mass * Rate) + mid.Apply(force with { Z = 0 });
        double stop = -otherForce.Dot(axis) / projection;
        if (!ReverseHeld && stop <= force.Z)
        {
            _reverse = ReverseState.Holding;
            _reverseAllowedAt = Tick + 1 + 2 * Rate;
        }
        return ReverseHeld ? Math.Clamp(stop, -force.Z, force.Z) : force.Z;
    }

    private Command ManualCommand(Command pilot, Vec3 externalTorque, double mu, Vec3 acceleration = default)
    {
        if (pilot != default) Stabilizing = false;
        if (pilot.Force.Z < 0) _reverse = ReverseState.Ready;
        else if (pilot.Force.Z == 0) ReleaseReverse();
        var (id, velocity, spin) = ManualFrame();
        bool damp = Stabilizing || FlightAssist;
        Vec3 torque = pilot.Torque;
        if (damp)
        {
            Vec3 rate = Ship.Omega - Ship.Attitude.Inverse.Apply(spin);
            var brake = Ship.Omega.Cross(Craft.Inertia * Ship.Omega) - externalTorque - Craft.Inertia * rate * Rate;
            torque = BrakeIdle(torque, brake);
            if (velocity.Length < 1e-5 && rate.Length < 1e-7) Stabilizing = false;
        }
        torque = torque.Clamp(Craft.TorqueLimit);
        Vec3 force = pilot.Force.Clamp(Craft.ForceLimit);
        if (!damp && force == default)
        {
            _freeDrift = velocity;
            return new(force, torque);
        }
        var rotated = Flight.Rotate(Ship, Craft, torque, _basis.StepSeconds, out var mid, externalTorque);
        if (damp || force.Z > 0)
        {
            var unforced = UnforcedDrift(id, spin, mu, acceleration);
            double scale = Craft.Mass * Rate;
            if (damp) force = BrakeIdle(force, mid.Inverse.Apply(-unforced) * scale).Clamp(Craft.ForceLimit);
            if (pilot.Force.Z > 0)
                force = force with { Z = ReverseForce(force, unforced, mid, rotated.Attitude, -Ship.Attitude.Inverse.Apply(velocity).Z) };
        }
        // Outside a station frame, integrate only thrust delta-v. Gravity carries the
        // reference along with the ship, so a stop never cancels the orbital velocity.
        _freeDrift = velocity + mid.Apply(force) / (Craft.Mass * Rate);
        return new(force, torque);
    }
}
