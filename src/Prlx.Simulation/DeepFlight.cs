// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public sealed partial class FlightSession
{
    private Body? _relative;
    private double _plannedDeltaV;
    public bool CanVisit(Berth b) => ValidBerth(b) && !EndOfData && (FarSide ? b.StationId is World.Far or World.Relay :
        b.StationId switch
        {
            World.Relay => Located,
            World.Far => Attached?.StationId == World.Relay && Identified,
            _ => true
        });
    public IEnumerable<string> AvailableStations => World.Destinations.Where(id => CanVisit(new(id, 1)));

    private StationPreview? LongPreview()
    {
        var events = Route.Select(a => new RouteEvent(a.Phase, a.Start)).ToList();
        if (Cycling) events.Insert(0, new(StationLeg.Unlocking, Tick));
        if (ReviewCapture && Route.Any(a => a.Phase == StationLeg.Capture))
        {
            var capture = Route.Single(a => a.Phase == StationLeg.Capture);
            events.RemoveAll(e => e.Tick >= capture.End);
            events.Add(new(StationLeg.Review, capture.End));
        }
        else
        {
            long end = Route[^1].End;
            events.Add(new(StopBeforeDocking ? StationLeg.Hold : StationLeg.Approach, end));
            if (!StopBeforeDocking)
            {
                Tick = end;
                _roll = 0;
                _couplingStart = 0;
                Ship = Route[^1].To;
                ArcIndex = Route.Length;
                Leg = StationLeg.Approach;
                _cleared = true;
                BeginRelative();
                while (Attached == null && !Failed && Tick < end + 200 * Rate)
                {
                    Step();
                    if (Leg == StationLeg.Locking && Tick == _couplingStart) events.Add(new(Leg, Tick));
                    _plannedDeltaV += LastCommand.Force.Length / (Craft.Mass * Rate);
                }
                if (Attached != Target) return null;
                events.Add(new(StationLeg.Docked, Tick));
            }
        }
        return new(Target, events[0].Tick, events.ToArray(), _plannedDeltaV);
    }

    private void BeginRelative()
    {
        var station = Target.StationAt(Seconds);
        _relative = Ship with { Position = Ship.Position - station.Position, Velocity = Ship.Velocity - station.Velocity };
    }

    // Work in the translating station frame for the final 20 m. A round trip through
    // geocentric coordinates each tick would quantize slow motion at several au.
    private void CloseIn(Command pilot)
    {
        double time = (Tick + 1) / (double)Rate;
        var station = Target.StationAt(time);
        Body FrameAt(double t) => Target.StationAt(t) with { Position = default, Velocity = default };
        var origin = FrameAt(Seconds);
        var body = _relative!.Value;
        var sample = new Snapshot(Seconds, origin, body);
        var r = sample.Measure(_destination);
        var phase = DockingAutopilot.Phase(r, _basis.Limits, false);
        // The translating origin removes the common acceleration. The gradient acts
        // both across the ship and between the station and the ship's mass center.
        var host = World.Host(Target.StationId);
        double half = _basis.StepSeconds * .5;
        var gradient = host.GM == 0 ? default : new GravityGradient(
            Ship.Position + Ship.Velocity * half - World.Center(host, Seconds + half).Position, host.GM);
        var torque = gradient.Torque(body.Attitude * Rotation.FromRadians(body.Omega * half), Craft.Inertia);
        var tidal = gradient.RelativeAcceleration(body.Position + body.Velocity * half);
        LastCommand = Automatic && RequestedDocking && Leg != StationLeg.Approach ? Guide(torque) :
            Automatic ? DockingAutopilot.Guide(_destination, sample, phase, torque) :
            ManualCommand(pilot, torque, 0, tidal);
        if (Automatic && Leg == StationLeg.Hold)
        {
            var port = Socket(Target).At(origin);
            var position = port.Point + port.Normal * HoldingGap - body.Attitude.Apply(_basis.ShipPort.Offset);
            var velocity = port.RelativeVelocity(body.Position, body.Velocity);
            var force = body.Attitude.Inverse.Apply((position - body.Position) * .6 - velocity) * (2 * Craft.Mass);
            LastCommand = LastCommand with { Force = force.Clamp(Craft.ForceLimit) };
        }
        Snapshot Sample(double f) => new((Tick + f) / Rate, FrameAt((Tick + f) / Rate), Flight.Step(body, Craft, LastCommand, 0, f / Rate, torque, tidal));
        var after = Sample(1);
        _relative = after.Ship;
        Ship = World.Add(station, after.Ship);
        double gap = after.Measure(_destination).Gap;
        if (!_cleared && (_origin != Target || gap > 1)) _cleared = true;
        if (_cleared && r.Gap > ContactGap && gap <= ContactGap)
        {
            var hit = DockingContact.Crossing(_destination, Sample, r.Gap - ContactGap, gap - ContactGap, ContactGap);
            ContactAt(hit, station, time);
        }
        if (!Failed && !Cycling && (Profile != null && Fleet.Obstructed(Target.StationId, Profile, origin, after.Station, body, after.Ship) ||
            TrafficConflict(Target.StationId, origin, after.Station, body, after.Ship, Tick, Tick + 1)))
        {
            Leg = StationLeg.Impact;
            Automatic = false;
            LastCommand = default;
        }
        Tick++;
    }
}
