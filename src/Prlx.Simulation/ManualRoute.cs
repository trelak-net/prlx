// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public sealed partial class FlightSession
{
    // Retain the approved destination. Only the pilot's inputs and the
    // external forces advance the ship while the route is suspended.
    public bool CanPilotRoute => Powered && !Failed && !Cycling && !InTransit &&
        Control == Activity.Cabin && !EndOfData && Leg != StationLeg.Ascent;
    public bool ManualRoute => Powered && !Automatic && !Failed;
    private bool Ascending => Powered && Route[0].Phase == StationLeg.Ascent;

    public Command PilotInput(Vec3 translation, Vec3 rotation, bool fine)
    {
        if (!ManualRoute) return Craft.Input(translation, rotation, fine);
        double acceleration = Landing && SurfaceHeight < 500 ? 8 : DriveAcceleration;
        var force = translation * (Craft.Mass * acceleration * (fine ? Craft.Fine : 1));
        return new(force, Craft.Input(default, rotation, fine).Torque);
    }

    private void FlyRoute(Command input)
    {
        double dt = _basis.StepSeconds;
        double time = Seconds + dt * .5;
        var mid = Ship with
        {
            Position = Ship.Position + Ship.Velocity * (dt * .5),
            Attitude = Ship.Attitude * Rotation.FromRadians(Ship.Omega * (dt * .5))
        };
        try
        {
            var gravity = World.Gravity(mid, Craft.Inertia, time, FarSide, out var torque, Landing ? SurfaceBody.Id : null);
            double pressure = 0, heat = 0;
            var drag = FarSide ? default : Atmosphere.Sample(mid, time, Craft.Mass, out pressure, out heat);
            double limit = Craft.Mass * DriveAcceleration;
            var drive = Craft with { ForceLimit = new(limit, limit, limit) };
            // Bound diagonal thrust by the total drive rating. Keep rounding
            // of a normalized vector inside the save validator's strict limit.
            var force = input.Force;
            if (force.Length > limit) force = force.Unit() * Math.BitDecrement(Math.BitDecrement(limit));
            LastCommand = new(force, input.Torque.Clamp(Craft.TorqueLimit));
            var previous = Ship;
            Ship = Flight.Step(Ship, drive, LastCommand, 0, dt, torque, gravity + drag);
            double end = (Tick + 1) / (double)Rate;
            bool Collision(string id) => (id == World.Far) == FarSide &&
                (Profile != null || id is EarthStations.A or EarthStations.B) && Swept(id, end, previous, Ship);
            bool hit = FarSide && Ship.Position.Length <= World.Host(World.Far).Radius ||
                Collision(_origin.StationId) || _origin.StationId != Target.StationId && Collision(Target.StationId);
            Tick++;
            if (hit || pressure > Atmosphere.PressureLimit || heat > Atmosphere.FluxLimit) { Impact(); return; }
            if (Landing) { CheckGround(); return; }
            if (SurfaceDestination || Orbit != null || Distance > 60 || Target == _origin && Leg == StationLeg.Depart) return;

            // Hand the last metres to the same moving-frame solver as auto docking.
            // Switching coordinates leaves the inertial state and the pilot in control.
            ArcIndex = Route.Length;
            Leg = StopBeforeDocking || Blocked(Target) ? StationLeg.Hold : StationLeg.Approach;
            _cleared = true;
            BeginRelative();
        }
        catch (InvalidDataException) { Impact(); }
    }

    private void Impact()
    {
        Leg = StationLeg.Impact;
        Automatic = false;
        LastCommand = default;
    }

    private bool RejoinRoute()
    {
        if (!CanPilotRoute) return false;
        // First try to keep the booked encounter time. Rebuild the remaining
        // burn from all four components of the current rigid-body state.
        var arcs = Route[ArcIndex..];
        if (arcs[0].End > Tick)
        {
            arcs[0] = arcs[0] with { Start = Tick, From = Ship };
            if (TryRejoin(arcs)) return true;
        }

        if (Landing) return RecoverDescent();
        if (Leg is StationLeg.Rendezvous or StationLeg.Descend && !SurfaceDestination && Orbit == null)
        {
            foreach (int duration in new[] { 60, 120, 240, 520 })
            {
                long end = Tick + duration * Rate;
                if (end > World.Duration * (long)Rate) break;
                if (TryRejoin([new(StationLeg.Rendezvous, Tick, end, Ship, Ahead(Target, end / (double)Rate, HoldingGap))])) return true;
            }
        }
        if (Route.Skip(ArcIndex).Any(a => a.Phase == StationLeg.Passage)) return false;
        // A missed waypoint can require a new transfer. The planner changes
        // the live route only after all clearance and drive checks pass.
        var site = (_site, _siteTime);
        if (BeginCatalogTransfer(Orbit, StopBeforeDocking, surface: SurfaceDestination)) return true;
        (_site, _siteTime) = site;
        return false;
    }

    private bool TryRejoin(Arc[] arcs)
    {
        try
        {
            var (checkedArcs, deltaV) = CheckApproachRoute(arcs, Orbit);
            Route = checkedArcs;
            _plannedDeltaV = deltaV;
            ArcIndex = 0;
            Leg = Route[0].Phase;
            Automatic = true;
            LastCommand = default;
            Issue = RouteIssue.None;
            return true;
        }
        catch (InvalidDataException ex) { Issue = Failure(ex); return false; }
    }
}
