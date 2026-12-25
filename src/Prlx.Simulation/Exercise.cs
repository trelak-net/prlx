// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public enum Mode { Ready, Approach, Docked, Rejected }

public readonly record struct Contact(double Seconds, Readings Readings, ContactResult Result);

/// <summary>Inertial states sampled at one time in seconds from the scenario epoch.</summary>
public readonly record struct Snapshot(double Seconds, Body Station, Body Ship)
{
    public Readings Measure(Scenario scenario) =>
        scenario.StationPort.At(Station).Measure(scenario.ShipPort.At(Ship));

    public Snapshot Interpolate(Snapshot next, double t) =>
        new(Seconds + (next.Seconds - Seconds) * t, Station.Interpolate(next.Station, t),
            Ship.Interpolate(next.Ship, t));
}

public sealed class Exercise(Scenario scenario)
{
    public Scenario Scenario { get; } = scenario;
    public Snapshot Current { get; private set; } = new(0, scenario.Station, scenario.Ship);
    public long Tick { get; private set; }
    public Mode Mode { get; private set; }
    public bool Departing { get; private set; }
    public Contact? LastContact { get; private set; }
    public bool Running => Mode is Mode.Approach or Mode.Docked;
    public bool Autopilot { get; private set; }
    public Command LastCommand { get; private set; }
    public DockingPhase Guidance => Autopilot
        ? DockingAutopilot.Phase(Current.Measure(Scenario), Scenario.Limits, Departing)
        : DockingPhase.Manual;

    public void Start()
    {
        if (Mode == Mode.Ready) Mode = Mode.Approach;
    }

    /// <summary>Start an automatic approach from Ready or transfer control in flight.</summary>
    public void ToggleAutopilot()
    {
        Start();
        if (Mode == Mode.Approach) Autopilot = !Autopilot;
    }

    public void Reset()
    {
        Tick = 0;
        Mode = Mode.Ready;
        Departing = false;
        Autopilot = false;
        LastCommand = default;
        LastContact = null;
        Current = new(0, Scenario.Station, Scenario.Ship);
    }

    public void Release()
    {
        if (Mode != Mode.Docked) return;
        Vec3 normal = Scenario.StationPort.At(Current.Station).Normal;
        Body ship = Current.Ship;
        Current = Current with { Ship = ship with { Velocity = ship.Velocity + normal * Scenario.Limits.Release } };
        Mode = Mode.Approach;
        Departing = true;
        LastContact = null;
    }

    // M1 holds the station attitude fixed in inertial space. Lock the two points together.
    private Snapshot Joined(double time, Body station, Body ship)
    {
        PortPose port = Scenario.StationPort.At(station);
        Vec3 position = port.Point - ship.Attitude.Apply(Scenario.ShipPort.Offset);
        return new(time, station, new(position, port.Velocity, ship.Attitude, default));
    }

    private Snapshot Free(Command command, double fraction)
    {
        double seconds = (Tick + fraction) / Scenario.Rate;
        Body ship = Flight.Step(Current.Ship, Scenario.Craft, command, Scenario.Mu, Scenario.StepSeconds * fraction);
        return new(seconds, Scenario.StationAt(seconds), ship);
    }

    private Snapshot Crossing(Command command, double before, double after)
    {
        // Evaluate partial steps from the same initial pose. A rotating port follows an arc.
        double low = 0, high = 1, fraction = before / (before - after);
        for (int i = 0; i < 45; i++)
        {
            Snapshot point = Free(command, fraction);
            double gap = point.Measure(Scenario).Gap;
            if (Math.Abs(gap) < 1e-12) return point;
            if (gap > 0) low = fraction;
            else high = fraction;
            fraction = (low + high) / 2;
        }
        return Free(command, fraction);
    }

    /// <summary>Consume one tick. Return a contact only on the crossing tick, before the response.</summary>
    public Contact? Step(Command command)
    {
        if (!Running) return null;
        if (Mode == Mode.Docked)
        {
            double time = ++Tick / (double)Scenario.Rate;
            Current = Joined(time, Scenario.StationAt(time), Current.Ship);
            return null;
        }

        // Manual input takes priority on the same tick, including during departure.
        if (command != default) Autopilot = false;
        if (Autopilot) command = DockingAutopilot.Guide(Scenario, Current, Guidance);
        LastCommand = command;
        Snapshot next = Free(command, 1);
        double after = next.Measure(Scenario).Gap;
        double before = Current.Measure(Scenario).Gap;
        if (!Departing && before > 0 && after <= 0)
        {
            Snapshot contact = Crossing(command, before, after);
            Readings readings = contact.Measure(Scenario);
            ContactResult result = Scenario.Limits.Check(readings);
            LastContact = new(contact.Seconds, readings, result);
            Autopilot = false;
            LastCommand = default;
            Tick++;
            if (result == ContactResult.Captured)
            {
                Mode = Mode.Docked;
                Current = Joined(next.Seconds, next.Station, contact.Ship);
            }
            else
            {
                Mode = Mode.Rejected;
                Current = contact;
            }
            return LastContact;
        }

        if (after > 1) Departing = false;
        Tick++;
        Current = next;
        return null;
    }
}

/// <summary>Convert elapsed wall seconds to fixed simulation ticks and a display sample.</summary>
public sealed class FlightClock(Exercise exercise)
{
    private double _pending;
    private Snapshot _previous = exercise.Current;
    public bool Paused { get; private set; }
    public bool Slow { get; private set; }
    public Snapshot Display => exercise.Running ? _previous.Interpolate(exercise.Current, _pending) : exercise.Current;

    public void TogglePause()
    {
        if (exercise.Running) Paused = !Paused;
    }

    public void Reset()
    {
        exercise.Reset();
        _previous = exercise.Current;
        _pending = 0;
        Paused = Slow = false;
    }

    public void Advance(double seconds, Func<long, Command> input)
    {
        if (Paused || !exercise.Running) return;
        // Limit catch-up to 100 ms per frame. Never skip a tick or rescale the physics step.
        Slow = seconds > 0.1;
        _pending += Math.Min(0.1, seconds) * exercise.Scenario.Rate;
        while (_pending >= 1 && exercise.Running)
        {
            _previous = exercise.Current;
            if (exercise.Step(input(exercise.Tick)) != null) _previous = exercise.Current;
            _pending -= 1;
        }
    }
}
