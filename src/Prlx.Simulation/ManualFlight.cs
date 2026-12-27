// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>Drift in m/s and angular rate in rad/s, both in ship axes. Forward is negative Z.</summary>
public readonly record struct ManualMotion(string? Station, Vec3 Velocity, Vec3 AngularRate);

public sealed partial class FlightSession
{
    private const double ReferenceRange = 20000;
    private Vec3 _freeDrift;
    private enum ThrustState { Ready, Braking, Holding, ReleasedAtZero, Driving }
    private ThrustState _thrustState;
    private int _thrustSign;
    private long _thrustAllowedAt;

    public bool CanStabilize => CanDivert && !Powered && !Review;
    public bool Stabilizing { get; private set; }
    public bool FlightAssist { get; private set; }
    private bool HoldingZero => _thrustState == ThrustState.Holding;
    public bool ForwardHeld => HoldingZero && _thrustSign < 0;
    public bool ReverseHeld => HoldingZero && _thrustSign > 0;

    public void ReleaseForward()
    {
        if (_thrustSign < 0) ReleaseThrust();
    }

    public void ReleaseReverse()
    {
        if (_thrustSign > 0) ReleaseThrust();
    }

    public void ReleaseThrust()
    {
        if (HoldingZero) _thrustState = ThrustState.ReleasedAtZero;
        else if (_thrustState != ThrustState.ReleasedAtZero) _thrustState = ThrustState.Ready;
    }

    private void ResetManual()
    {
        Stabilizing = FlightAssist = false;
        _freeDrift = default;
        _thrustState = ThrustState.Ready;
    }

    public bool Stabilize()
    {
        if (!CanStabilize) return false;
        TakeControl();
        _thrustState = ThrustState.Ready;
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

    private double LongitudinalForce(Vec3 force, Vec3 unforced, Rotation mid, Rotation end, double velocityZ)
    {
        // A change of direction starts a new command even when both events arrive in one tick.
        int sign = Math.Sign(force.Z);
        if (sign != _thrustSign)
        {
            _thrustSign = sign;
            _thrustState = ThrustState.Ready;
        }
        // Check for a start from rest only on a fresh press. The last braking tick
        // can leave a tiny residual speed that still needs a zero-speed hold.
        if (_thrustState is ThrustState.Ready or ThrustState.ReleasedAtZero)
        {
            double threshold = _thrustState == ThrustState.ReleasedAtZero ? .005 : 1e-6;
            _thrustState = -sign * velocityZ < threshold ? ThrustState.Driving : ThrustState.Braking;
        }
        if (HoldingZero && Tick >= _thrustAllowedAt) _thrustState = ThrustState.Driving;
        if (_thrustState == ThrustState.Driving) return force.Z;

        // Include lateral input during a turn. Thrust acts at mid-step, speed is read at the end.
        var axis = end.Apply(Vec3.Back);
        double projection = mid.Apply(Vec3.Back).Dot(axis);
        if (projection <= 1e-6) return 0;
        var otherForce = unforced * (Craft.Mass * Rate) + mid.Apply(force with { Z = 0 });
        double stop = -otherForce.Dot(axis) / projection;
        double limit = Math.Abs(force.Z);
        if (!HoldingZero && sign * stop <= limit)
        {
            _thrustState = ThrustState.Holding;
            _thrustAllowedAt = Tick + 1 + 2 * Rate;
        }
        return HoldingZero ? Math.Clamp(stop, -limit, limit) : force.Z;
    }

    private Command ManualCommand(Command pilot, Vec3 externalTorque, double mu, Vec3 acceleration = default)
    {
        if (pilot != default) Stabilizing = false;
        if (pilot.Force.Z == 0) ReleaseThrust();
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
        if (damp || force.Z != 0)
        {
            var unforced = UnforcedDrift(id, spin, mu, acceleration);
            double scale = Craft.Mass * Rate;
            if (damp) force = BrakeIdle(force, mid.Inverse.Apply(-unforced) * scale).Clamp(Craft.ForceLimit);
            if (pilot.Force.Z != 0)
                force = force with { Z = LongitudinalForce(force, unforced, mid, rotated.Attitude, Ship.Attitude.Inverse.Apply(velocity).Z) };
        }
        // Outside a station frame, integrate only thrust delta-v. Gravity carries the
        // reference along with the ship, so a stop never cancels the orbital velocity.
        _freeDrift = velocity + mid.Apply(force) / (Craft.Mass * Rate);
        return new(force, torque);
    }
}
