// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public enum LockStep { Cabin, Vent, Open, Exit, Outside, Enter, Close, Fill, Board }

public sealed partial class FlightSession
{
    private long? _lockStart;
    public bool CanExit => Control == Activity.Cabin && Cargo == null && !EndOfData && !Failed &&
        (Attached != null || Landed || (FreeFlight || Orbiting) && Profile != null && Ship.Omega.Length < .025);
    public Vec3 HatchPoint => Landed ? Ramp : Exit;
    public Body InertialPilot => MarsSystem.Attach(Ship, Pilot.Position, Pilot.Attitude) with
    {
        Velocity = Ship.Velocity + Ship.Attitude.Apply(Pilot.Velocity + Ship.Omega.Cross(Pilot.Position)),
        Omega = Pilot.Omega + Pilot.Attitude.Inverse.Apply(Ship.Omega)
    };

    // Four seconds in each direction. The suit stays attached to the rail during the cycle.
    private double Progress => _lockStart is long start ? (Tick - start) / (double)Rate : 4;
    private double Travel => Returning && _lockStart.HasValue ? 4 - Progress : Progress;
    public double OuterDoor => Control == Activity.Cabin ? 0 : Math.Clamp(Travel - 1, 0, 1);
    public LockStep Lock => Control == Activity.Cabin ? LockStep.Cabin :
        _lockStart == null ? LockStep.Outside : Returning ?
            Progress < 2 ? LockStep.Enter : Progress < 3 ? LockStep.Close : Progress < 4 ? LockStep.Fill : LockStep.Board :
            Progress < 1 ? LockStep.Vent : Progress < 2 ? LockStep.Open : LockStep.Exit;

    // The animation uses the supplied hatch marker. The suit is released only beyond the extended equipment.
    public Vec3 RailPosition => Control == Activity.Suit && Profile != null && _lockStart.HasValue ?
        Profile.Hatch.Lerp(Exit, Math.Clamp((Travel - 2) / 2, 0, 1)) : Pilot.Position;

    public bool ReturnToHatch()
    {
        if (Control == Activity.Cabin || Returning || _lockStart != null) return false;
        if (Carrying)
        {
            Work = FieldWork.Stow;
            Assist = true;
            return true;
        }
        Work = FieldWork.None;
        Assist = Returning = true;
        return true;
    }

    private bool CycleSuit()
    {
        if (_lockStart == null && Returning && AtWorkPoint) _lockStart = Tick;
        if (_lockStart == null) return false;
        PackCommand = default;
        Pilot = new(HatchPoint, default, Rotation.Identity, default);
        if (!Returning && Progress >= 4) _lockStart = null;
        return true;
    }

    private Vec3 SuitGoal(Vec3 p, Vec3 goal)
    {
        if (Profile == null)
            return (Returning ? p.X < Spacewalk.Hatch.X - .05 : p.Z < Spacewalk.Nozzle.Z - .08) ?
                new(Spacewalk.Hatch.X, 0, Spacewalk.Nozzle.Z) : goal;

        // Travel along the port side. Move around the stern if the pilot drifted behind the hull.
        bool below = Hull == HullType.Polaris;
        bool clear = below ? p.Y <= Service.Y + .25 : p.Z >= Service.Z - .25;
        if (goal == Service && !clear)
            return p.X <= Exit.X + .25 || p.X <= Profile.Min.X - .5 ?
                Service with { X = Exit.X } : below ? p with { Y = Service.Y } : p with { Z = Service.Z };
        if (goal.X <= Exit.X + .25 && p.X > Exit.X + .25)
        {
            if (clear || p.Y > Profile.Max.Y + 1 || p.Y < Profile.Min.Y - 1 || p.Z < Profile.Min.Z - .5 ||
                p.Z > Profile.Max.Z + .5 || p.X < Profile.Min.X - .5) return p with { X = Exit.X };
            return below ? p with { Y = Service.Y } : p with { Z = Service.Z };
        }
        return goal;
    }

    // Integrate in axes that translate with the ship but do not rotate during a tick.
    // Keep metre offsets separate from the planetary position even several au from Earth.
    private void FlySuit(Body previous)
    {
        var pack = Spacewalk.Pack;
        var q = previous.Attitude;
        var local = new Body(q.Apply(Pilot.Position), q.Apply(Pilot.Velocity + previous.Omega.Cross(Pilot.Position)),
            q * Pilot.Attitude, Pilot.Omega + Pilot.Attitude.Inverse.Apply(previous.Omega));
        double t = (Tick - 1) / (double)Rate;
        var host = World.Host((Attached ?? Target).StationId);
        var center = Orbiting ? Orbit!.Body.Center(t) : World.Center(host, t);
        double gm = Orbiting ? Orbit!.Body.GM : host.GM;
        var radius = previous.Position - center.Position;
        Vec3 tide = radius.Length > 0 && gm > 0 ? new GravityGradient(radius, gm).RelativeAcceleration(local.Position) : default;
        var step = Flight.Step(local, pack, PackCommand, 0, 1.0 / Rate, default, tide);
        var attitude = (Ship.Attitude.Inverse * step.Attitude).Unit();
        var pos = Ship.Attitude.Inverse.Apply(step.Position);
        var next = new Body(pos, Ship.Attitude.Inverse.Apply(step.Velocity) - Ship.Omega.Cross(pos), attitude,
            step.Omega - attitude.Inverse.Apply(Ship.Omega));
        bool inside = Math.Abs(pos.X) < 3.12 && Math.Abs(pos.Y) < 2.29 && Math.Abs(pos.Z + .18) < 4.32;
        bool blocked = Profile == null ? inside || pos.Z < -3.4 : InsideHull(pos) || StationHazard(Pilot.Position, pos, .95);
        Pilot = blocked ? next with { Position = Pilot.Position, Velocity = default } : next;
    }

    private bool StationHazard(Vec3 from, Vec3 to, double radius)
    {
        if (Landed || Orbiting || Profile == null) return false;
        var berth = Attached ?? Target;
        var station = berth.StationAt(Seconds);
        if ((station.Position - Ship.Position).Length > 320 + Math.Max(from.Length, to.Length)) return false;
        var half = new Vec3(radius, radius, radius);
        var volume = Profile with { Min = -half, Max = half };
        Body At(Vec3 p) => Ship with { Position = Ship.Position + Ship.Attitude.Apply(p), Attitude = station.Attitude };
        return Fleet.Obstructed(berth.StationId, volume, station, station, At(from), At(to));
    }
}
