// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public enum FlightReference { Earth, Station }
public enum FlightHazard { None, Burn, Station, Earth }

/// <summary>Translated origin, inertially fixed XYZ axes. The nose and velocity are independent.</summary>
public readonly record struct Navigation(Vec3 Position, Vec3 Velocity, Vec3 Nose)
{
    public static Navigation Read(Snapshot frame, FlightReference reference)
    {
        Body origin = reference == FlightReference.Station ? frame.Station : default;
        return new(frame.Ship.Position - origin.Position, frame.Ship.Velocity - origin.Velocity,
            frame.Ship.Attitude.Apply(-Vec3.Back));
    }
}

/// <summary>Earth orbit with an analytic station and tick-addressed, body-fixed burns.</summary>
public sealed partial class FreeFlight
{
    public const double ProtectedRadius = 200;
    public const double StationRadius = 24;
    public const int WarningSeconds = 5;
    public Scenario Scenario { get; }
    public long Tick { get; private set; }
    public Snapshot Current { get; private set; }
    public Command LastCommand { get; private set; }
    public bool Assist { get; set; } = true;
    public FlightHazard Impact { get; private set; }
    private readonly List<Pulse> _burns = [];
    public IReadOnlyList<Pulse> Burns { get; }

    public FreeFlight(Scenario scenario)
    {
        Scenario = scenario;
        Current = new(0, scenario.Station, scenario.Ship);
        Burns = _burns.AsReadOnly();
    }

    /// <summary>Start 500 m below and 1,200 m behind the station, pointing prograde.</summary>
    public static Scenario Training(Scenario basis)
    {
        double radius = basis.Station.Position.Length - 500;
        double phase = -1200 / radius;
        var (s, c) = Math.SinCos(phase);
        Rotation attitude = Rotation.FromRadians(Vec3.Back * phase)
            * Rotation.FromRadians(Vec3.Right * (Math.PI / 2))
            * Rotation.FromRadians(Vec3.Back * (-Math.PI / 2));
        var ship = new Body(new Vec3(c, s, 0) * radius, new Vec3(-s, c, 0) * Math.Sqrt(basis.Mu / radius),
            attitude.Unit(), default);
        return basis with { Id = "M2-LEO-01", Ship = ship };
    }

    public FreeFlight Copy()
    {
        var copy = new FreeFlight(Scenario)
        {
            Tick = Tick,
            Current = Current,
            LastCommand = LastCommand,
            Assist = Assist,
            Impact = Impact
        };
        copy._burns.AddRange(_burns);
        return copy;
    }

    private bool ValidBurn(Pulse burn) =>
        burn.From >= 0 && burn.From < burn.Until && burn.Until > Tick &&
        burn.Command.Torque == default && burn.Command.Force != default && double.IsFinite(burn.Command.Force.Length) &&
        burn.Command.Force == burn.Command.Force.Clamp(Scenario.Craft.ForceLimit);

    public bool Schedule(Pulse burn)
    {
        if (Impact != FlightHazard.None || burn.From < Tick || !ValidBurn(burn)) return false;
        int i = _burns.FindIndex(p => p.Until > burn.From);
        if (i < 0) _burns.Add(burn);
        else if (_burns[i].From < burn.Until) return false;
        else _burns.Insert(i, burn);
        return true;
    }

    public void CancelNextBurn()
    {
        if (_burns.Count > 0) _burns.RemoveAt(0);
    }

    private Command Resolve(Command input)
    {
        Craft craft = Scenario.Craft;
        Vec3 force = input.Force, torque = input.Torque;
        if (_burns.Count > 0 && _burns[0].From <= Tick) force += _burns[0].Command.Force;
        if (Assist)
        {
            Vec3 spin = Current.Ship.Omega;
            // Request a stop in one tick on idle axes. Account for Euler coupling before clamping.
            Vec3 momentum = craft.Inertia * spin;
            Vec3 brake = spin.Cross(momentum) - momentum * Scenario.Rate;
            torque = new(torque.X == 0 ? brake.X : torque.X, torque.Y == 0 ? brake.Y : torque.Y,
                torque.Z == 0 ? brake.Z : torque.Z);
        }
        return new(force.Clamp(craft.ForceLimit), torque.Clamp(craft.TorqueLimit));
    }

    // Minimum of |position + fraction * displacement| on a closed segment.
    internal static double Nearest(Vec3 position, Vec3 displacement)
    {
        double square = displacement.Dot(displacement);
        return square == 0 ? 0 : Math.Clamp(-position.Dot(displacement) / square, 0, 1);
    }

    private static bool Crosses(Vec3 position, Vec3 displacement, double radius)
    {
        Vec3 closest = position + displacement * Nearest(position, displacement);
        return closest.Dot(closest) <= radius * radius;
    }

    public FlightHazard WarpLimit()
    {
        if (Impact != FlightHazard.None) return Impact;
        Body ship = Current.Ship, station = Current.Station;
        // Check a short tangent segment on every tick. Include a margin for curvature.
        if (Crosses(ship.Position - station.Position, (ship.Velocity - station.Velocity) * WarningSeconds,
            ProtectedRadius + 10)) return FlightHazard.Station;
        if (Crosses(ship.Position, ship.Velocity * WarningSeconds, Scenario.Radius + 50000))
            return FlightHazard.Earth;
        return _burns.Count > 0 && _burns[0].From - Tick <= WarningSeconds * Scenario.Rate
            ? FlightHazard.Burn : FlightHazard.None;
    }

    public void Step(Command pilot = default)
    {
        if (Impact != FlightHazard.None) return;
        LastCommand = Resolve(pilot);
        var before = Current;
        Body ship = before.Ship.Omega == default && LastCommand == default
            ? Flight.Coast(before.Ship, Scenario.Mu, Scenario.StepSeconds)
            : Flight.Step(before.Ship, Scenario.Craft, LastCommand, Scenario.Mu, Scenario.StepSeconds);
        double seconds = ++Tick / (double)Scenario.Rate;
        Current = new(seconds, Scenario.StationAt(seconds), ship);
        if (_burns.Count > 0 && _burns[0].Until == Tick) _burns.RemoveAt(0);

        Vec3 start = before.Ship.Position - before.Station.Position;
        if (Crosses(start, ship.Position - Current.Station.Position - start, StationRadius))
            Impact = FlightHazard.Station;
        else if (Crosses(before.Ship.Position, ship.Position - before.Ship.Position, Scenario.Radius))
            Impact = FlightHazard.Earth;
    }
}

/// <summary>Advance fixed ticks. A safety stop discards the unused accelerated frame budget.</summary>
public sealed class NavigationClock(FreeFlight flight)
{
    private double _pending;
    private Snapshot _previous = flight.Current;
    public bool Paused { get; set; } = true;
    public int Speed { get; private set; } = 1;
    public FlightHazard Limit { get; private set; }
    public bool Slow { get; private set; }
    public Snapshot Display => Paused ? flight.Current : _previous.Interpolate(flight.Current, _pending);

    public void SetSpeed(int speed)
    {
        if (speed is not (1 or 10 or 100)) throw new ArgumentOutOfRangeException(nameof(speed));
        Limit = speed == 1 ? FlightHazard.None : flight.WarpLimit();
        Speed = Limit == FlightHazard.None ? speed : 1;
    }

    public void Advance(double seconds, Command pilot = default)
    {
        if (Paused || flight.Impact != FlightHazard.None) return;
        if (pilot != default) SetSpeed(1);
        Slow = seconds > 0.1;
        _pending += Math.Min(0.1, seconds) * Speed * flight.Scenario.Rate;
        while (_pending >= 1)
        {
            var hazard = Speed > 1 ? flight.WarpLimit() : FlightHazard.None;
            if (hazard != FlightHazard.None)
            {
                Limit = hazard;
                Speed = 1;
                _pending = 0;
                _previous = flight.Current;
                break;
            }
            _previous = flight.Current;
            flight.Step(pilot);
            _pending--;
            if (flight.Impact != FlightHazard.None)
            {
                Speed = 1;
                Paused = true;
                _pending = 0;
                break;
            }
        }
    }
}
