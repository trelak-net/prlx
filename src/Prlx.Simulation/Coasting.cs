// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public sealed partial class FlightSession
{
    private const double StationVicinity = 2000;

    // Both endpoints can move during the flight. Use the closer one for port clearance.
    private Berth ReferenceBerth()
    {
        if ((_origin.StationId == World.Far) != FarSide) return Target;
        if ((Target.StationId == World.Far) != FarSide) return _origin;
        return RangeTo(_origin) <= RangeTo(Target) ? _origin : Target;
    }

    public bool CanCancelRoute => CanDivert && !FreeFlight;

    public bool CancelRoute()
    {
        if (!CanCancelRoute) return false;
        CancelReturn();
        ClearEdits();
        RequestedDocking = false;
        _origin = ReferenceBerth();
        SetTarget(_origin);
        Route = [];
        ArcIndex = 0;
        Orbit = null;
        _relative = null;
        Review = ReviewCapture = Automatic = StopBeforeDocking = false;
        ResetManual();
        LastCommand = default;
        LastContact = null;
        Leg = StationLeg.Coast;
        _cleared = Distance > 1;
        if (!IsEarth(Target) && Distance <= StationVicinity) BeginRelative();
        return true;
    }

    // Near a port, keep the fixed-step contact solver. Elsewhere integrate in the
    // same inertial frame and gravity field used by the powered trajectory.
    private void Coast(Command pilot)
    {
        _relative = null;
        double dt = _basis.StepSeconds;
        var mid = Ship with
        {
            Position = Ship.Position + Ship.Velocity * (dt * .5),
            Attitude = Ship.Attitude * Rotation.FromRadians(Ship.Omega * (dt * .5))
        };
        try
        {
            var gravity = World.Gravity(mid, Craft.Inertia, Seconds + dt * .5, FarSide, out var torque);
            if (!FarSide)
            {
                gravity += Atmosphere.Sample(mid, Seconds + dt * .5, Craft.Mass, out var pressure, out var heat);
                if (pressure > Atmosphere.PressureLimit || heat > Atmosphere.FluxLimit) { Impact(); return; }
            }
            LastCommand = ManualCommand(pilot, torque, 0, gravity);
            var next = Flight.Step(Ship, Craft, LastCommand, 0, dt, torque, gravity);
            if (FarSide && next.Position.Length <= World.Host(World.Far).Radius ||
                Swept(Target.StationId, Seconds + dt, Ship, next))
                Leg = StationLeg.Impact;
            Ship = next;
            Tick++;
            if (!IsEarth(Target) && Distance <= StationVicinity) BeginRelative();
        }
        catch (InvalidDataException)
        {
            Leg = StationLeg.Impact;
            LastCommand = default;
        }
    }
}
