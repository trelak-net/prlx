// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public enum StationLeg { Docked, Depart, Climb, Transfer, Descend, Rendezvous, Hold, Approach, Rejected, Impact, Capture, Correction, Review, Passage, Landing, Ascent, Landed, Orbiting, Locking, Unlocking, Coast }

public readonly record struct RouteEvent(StationLeg Leg, long Tick);
public sealed record StationPreview(Berth? Destination, long DepartureTick, RouteEvent[] Events, double DeltaV)
{
    public CatalogOrbit? Orbit { get; init; }
    public TracePoint[] Boundaries { get; init; } = [];
    internal TravelRequest? Request { get; init; }
    public long ArrivalTick => Events[^1].Tick;
}

/// <summary>One ship and moving terminals on a single 120 Hz clock.</summary>
public sealed partial class FlightSession
{
    public const string VehicleId = "prlx-01";
    public const double HoldingGap = 20;
    private readonly Scenario _basis;
    private Scenario _destination;
    private Berth _origin;
    private bool _cleared;

    public long Tick { get; private set; }
    public double Seconds => Tick / (double)_basis.Rate;
    public static readonly DateTime StoryEpoch = new(2070, 12, 28);
    public DateTime StoryTime => StoryEpoch.AddSeconds(Seconds);
    public int Rate => _basis.Rate;
    public Body Ship { get; private set; }
    public Craft Craft => _basis.Craft;
    public Berth? Attached { get; private set; }
    public Berth Target { get; private set; }
    public Berth Origin => _origin;
    public StationLeg Leg { get; private set; }
    public bool Automatic
    {
        get;
        private set
        {
            if (value) ResetManual();
            field = value;
        }
    }
    public bool StopBeforeDocking { get; private set; }
    public Command LastCommand { get; private set; }
    public Contact? LastContact { get; private set; }
    public bool Failed => Leg is StationLeg.Rejected or StationLeg.Impact;
    public Snapshot Current => new(Seconds, Target.StationAt(Seconds), Ship);
    public Readings Approach => Current.Measure(_destination);
    // Express both ends of a range or rate measurement in the same frame.
    private Body InFrame(Berth berth) => (berth.StationId == World.Far) == FarSide ? Ship :
        Passage.Map(World.Gate(FarSide, Seconds), World.Gate(!FarSide, Seconds), Ship);
    public Body InTargetFrame => InFrame(Target);
    public double RangeTo(Berth berth) => (PortAt(berth, Seconds).Point - _basis.ShipPort.At(InFrame(berth)).Point).Length;
    public double Distance => RangeTo(Target);

    public FlightSession(Scenario basis) : this(basis, HullType.Legacy) { }

    public FlightSession(Scenario basis, HullType hull, int playthrough = 1, PlayerAffiliation affiliation = PlayerAffiliation.Legacy)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(playthrough);
        if (!Enum.IsDefined(affiliation)) throw new ArgumentOutOfRangeException(nameof(affiliation));
        Playthrough = playthrough;
        Affiliation = affiliation;
        Hull = hull;
        Profile = hull == HullType.Legacy ? null : HullProfile.For(hull);
        _basis = Profile?.Fit(basis) ?? basis;
        Attached = _origin = EarthStations.Home;
        Target = EarthStations.Outpost;
        _destination = _basis with { StationPort = Socket(Target) };
        Ship = AtBerth(_origin, 0);
    }

    private Body AtBerth(Berth berth, double seconds, double gap = 0, double roll = 0, double speed = 0) =>
        AtPort(PortAt(berth, seconds), gap, roll, speed);

    private Body AtPort(PortPose pose, double gap, double roll = 0, double speed = 0)
    {
        Rotation attitude = DockingAutopilot.MatchPorts(_basis.ShipPort, pose);
        if (roll != 0) attitude = Rotation.FromRadians(pose.Normal * roll) * attitude;
        var arm = attitude.Apply(_basis.ShipPort.Offset) - pose.Normal * gap;
        return new(pose.Point - arm, pose.Velocity - pose.Spin.Cross(arm) + pose.Normal * speed, attitude, attitude.Inverse.Apply(pose.Spin));
    }

    public bool Select(Berth destination)
    {
        if (!CanPlan || !CanVisit(destination)) return false;
        if (ReturnPort != destination) CancelReturn();
        SetTarget(destination);
        return true;
    }

    private void SetTarget(Berth destination)
    {
        Target = destination;
        _destination = _basis with { StationPort = Socket(Target) };
    }

    public bool CanUndock => Attached != null && Control == Activity.Cabin && Cargo == null &&
        !EndOfData && (Profile == null || Tick + CycleTicks < (long)World.Duration * Rate);

    public bool FreeFlight => Leg == StationLeg.Coast;

    public bool Release(bool automatic = false, bool stopBeforeDocking = false) =>
        (automatic || CanUndock) && AfterRelease(() => ReleaseCore(automatic, stopBeforeDocking));

    private bool ReleaseCore(bool automatic, bool stopBeforeDocking)
    {
        if (Orbiting) return automatic && BeginCatalogTransfer(null, stopBeforeDocking);
        if (Cargo != null || Control != Activity.Cabin || Attached is not { } berth || EndOfData ||
            automatic && (Blocked(Target) || berth == Target)) return false;
        var released = Ship with { Velocity = Ship.Velocity + PortAt(berth, Seconds).Normal * _basis.Limits.Release };
        Route = [];
        ArcIndex = 0;
        if (!automatic)
        {
            SetTarget(berth);
            ReviewCapture = false;
        }
        else if (LongRoute(Target))
        {
            if (!CanVisit(Target) || !Prepare(berth, released, out _plannedDeltaV)) return false;
        }
        CancelReturn();
        ClearEdits();
        _origin = berth;
        _cleared = false;
        Ship = released;
        Attached = null;
        Leg = automatic ? StationLeg.Depart : StationLeg.Coast;
        LastContact = null;
        Automatic = automatic;
        StopBeforeDocking = stopBeforeDocking;
        if (Profile == null && !automatic && !IsEarth(berth)) BeginRelative();
        return true;
    }

    public void TakeControl()
    {
        if (Cycling || Powered && !CanPilotRoute || Review && !LeaveReview(false)) return;
        ClearEdits();
        Automatic = false;
        LastCommand = default;
    }

    public bool ResumeGuidance()
    {
        if (Cycling || Failed || Landed || Orbiting || Attached != null) return false;
        if (Review) return LeaveReview(false);
        if (ManualRoute) return RejoinRoute();
        if (RequestedDocking) return GuideRequestedApproach();
        if (FreeFlight || Leg == StationLeg.Hold && Blocked(Target)) return false;
        if (Leg == StationLeg.Hold) Leg = StationLeg.Approach;
        Automatic = true;
        return true;
    }

    /// <summary>Isolate a proposed maneuver. Route and log arrays use copy-on-write.</summary>
    public FlightSession CopyForPlanning() => (FlightSession)MemberwiseClone();

    /// <summary>Freeze the request on the simulation thread. Preview work only replaces shared route and log arrays.</summary>
    public Task<(StationPreview? Plan, RouteIssue Issue)> PreviewAsync(Berth? diversion, CatalogOrbit? goal, bool hold)
    {
        var copy = (FlightSession)MemberwiseClone();
        return Task.Run(() =>
        {
            StationPreview? plan = goal != null ? copy.PreviewOrbit(goal) :
                diversion is { } port ? copy.Diversion(port, hold) : copy.Preview(copy.Target, hold);
            return (plan, copy.Issue);
        });
    }

    /// <summary>Fly a private copy to contact. All control and contact checks run at flight resolution.</summary>
    public StationPreview? Preview(Berth destination, bool stopBeforeDocking = false)
    {
        var copy = (FlightSession)MemberwiseClone();
        Issue = Blocked(destination) ? RouteIssue.Closed : RouteIssue.Departure;
        copy.Issue = Issue;
        if (!copy.Select(destination) || !copy.Release(true, stopBeforeDocking)) { Issue = copy.Issue; return null; }
        var preview = copy.Powered ? copy.LongPreview() : copy.LocalPreview();
        Issue = preview == null ? RouteIssue.Approach : RouteIssue.None;
        return preview;
    }

    private StationPreview? LocalPreview(CancellationToken cancellation = default)
    {
        long start = Tick;
        var copy = this;
        var events = new List<RouteEvent> { new(copy.Leg, Tick) };
        double deltaV = 0;
        long end = Tick + 1800L * Rate;
        while (!copy.Failed && !copy.EndOfData && copy.Tick < end)
        {
            if (copy.Tick % Rate == 0) cancellation.ThrowIfCancellationRequested();
            StationLeg phase = copy.Leg;
            copy.Step();
            deltaV += copy.LastCommand.Force.Length / (Craft.Mass * Rate);
            if (phase != copy.Leg) events.Add(new(copy.Leg, copy.Tick));
            if (copy.Leg is StationLeg.Docked or StationLeg.Hold)
                return new(Target, start, events.ToArray(), deltaV);
        }
        return null;
    }

    // Cross above both stations. Offset the climb from the nadir port to clear the Vulcan boom.
    private Command Guide(Vec3 externalTorque)
    {
        if (Leg == StationLeg.Approach)
            return DockingAutopilot.Guide(_destination, Current,
                DockingAutopilot.Phase(Approach, _basis.Limits, false), externalTorque);

        Berth berth = Leg is StationLeg.Depart or StationLeg.Climb ? _origin : Target;
        var station = berth.StationAt(Seconds);
        var socket = Socket(berth);
        var pose = socket.At(station);
        double gap = Leg is StationLeg.Rendezvous or StationLeg.Hold ? HoldingGap : 350;
        var aim = AtPort(pose, gap);
        Vec3 climb = default;
        if (Leg is StationLeg.Climb or StationLeg.Transfer)
        {
            var direction = socket.Normal == -Vec3.Up ? Vec3.Up + Vec3.Right : Vec3.Up;
            climb = station.Attitude.Apply(direction * 650);
        }
        Vec3 error = aim.Position + climb - Ship.Position;
        double distance = error.Length;
        // Measure the speed at the ship in the rotating frame. At 10 km the correction exceeds 11 m/s.
        Vec3 velocity = pose.RelativeVelocity(Ship.Position, Ship.Velocity);
        if (distance < .035 && velocity.Length < .025 &&
            (Leg != StationLeg.Rendezvous || (Approach.Axis < .5 && Approach.Roll < .5 && Approach.Spin < .2)))
        {
            Leg = Leg switch
            {
                StationLeg.Depart => StationLeg.Climb,
                StationLeg.Climb => StationLeg.Transfer,
                StationLeg.Transfer => StationLeg.Descend,
                StationLeg.Descend => StationLeg.Rendezvous,
                StationLeg.Rendezvous => StopBeforeDocking || Blocked(Target) ? StationLeg.Hold : StationLeg.Approach,
                _ => Leg
            };
        }

        // Bound relative speed by stopping distance at 0.22 m/s², leaving control authority
        // for orbital drift. Damp the final meters in the moving reference frame.
        double speed = Math.Min(42, Math.Min(distance * .6, Math.Sqrt(2 * .22 * distance)));
        Vec3 desired = distance > 0 ? error * (speed / distance) : default;
        Vec3 force = Ship.Attitude.Inverse.Apply(desired - velocity) * (2 * Craft.Mass);
        Vec3 torque = DockingAutopilot.AlignAttitude(Ship, Craft, aim.Attitude, pose.Spin) - externalTorque;
        return new(force.Clamp(Craft.ForceLimit), torque.Clamp(Craft.TorqueLimit));
    }

    private void CheckApproach(Body previous, Body next, double time, Vec3 externalTorque)
    {
        double seconds = Seconds;
        var target = Target.StationAt(time);
        double after = new Snapshot(time, target, next).Measure(_destination).Gap - ContactGap;
        if (!_cleared && PortAt(_origin, time).Measure(_basis.ShipPort.At(next)).Gap > 1)
            _cleared = true;
        if (after > 0 || (!_cleared && Target == _origin)) return;
        double before = new Snapshot(seconds, Target.StationAt(seconds), previous).Measure(_destination).Gap - ContactGap;
        if (before <= 0) return;

        Snapshot Sample(double fraction)
        {
            double at = (Tick + fraction) / Rate;
            return new(at, Target.StationAt(at),
                Flight.Step(previous, Craft, LastCommand, LunarSystem.EarthGM, fraction / Rate, externalTorque));
        }
        Snapshot hit = DockingContact.Crossing(_destination, Sample, before, after, ContactGap);
        ContactAt(hit, target, time);
    }

    public void Step(Command pilot = default)
    {
        var before = Leg;
        StepCore(pilot);
        CompleteTraffic();
        if (before != Leg) Trace();
    }

    private void StepCore(Command pilot)
    {
        if (Failed || EndOfData) return;
        if (Cycling) { Cycle(1); return; }
        if (Review) { Advance(1); return; }
        if (Control != Activity.Cabin)
        {
            var before = Ship;
            StepShip(default);
            if (!Failed) StepPilot(pilot, before);
            return;
        }
        StepShip(pilot);
    }

    private void StepShip(Command pilot)
    {
        if (Orbiting) { Tick++; Ship = Orbit!.At(Seconds); return; }
        if (ManualRoute) { FlyRoute(pilot); return; }
        if (Powered) { Follow(1); return; }
        if (Cargo != null) StepCargo();
        if (Landed) { Tick++; Ship = RestingShip(Seconds); return; }
        if (RequestedDocking && Distance > StationVicinity + 200) CancelRoute();
        if (FreeFlight && Distance > StationVicinity)
        {
            Coast(pilot);
            return;
        }
        if (_relative != null)
        {
            if (pilot != default) TakeControl();
            CloseIn(pilot);
            if (Attached != null) OnArrival();
            return;
        }
        bool moored = Attached != null;
        double time = (Tick + 1) / (double)Rate;
        if (Attached is { } seated) Ship = AtBerth(seated, time, 0, _roll);
        else
        {
            if (pilot != default) TakeControl();
            double half = _basis.StepSeconds * .5;
            var gradient = new GravityGradient(Ship.Position + Ship.Velocity * half, LunarSystem.EarthGM);
            var externalTorque = gradient.Torque(Ship.Attitude * Rotation.FromRadians(Ship.Omega * half), Craft.Inertia);
            LastCommand = Automatic ? EditedCommand(externalTorque) ?? Guide(externalTorque) : ManualCommand(pilot, externalTorque, LunarSystem.EarthGM);
            Body previous = Ship;
            Ship = Flight.Step(previous, Craft, LastCommand, LunarSystem.EarthGM, _basis.StepSeconds, externalTorque);
            CheckApproach(previous, Ship, time, externalTorque);
            if (!Cycling && !Failed && Attached == null && (Ship.Position.Length <= LunarSystem.EarthRadius ||
                Swept(EarthStations.A, time, previous, Ship) ||
                Swept(EarthStations.B, time, previous, Ship)))
            {
                Leg = StationLeg.Impact;
                Automatic = false;
                LastCommand = default;
            }
        }
        Tick++;
        FinishEdit();
        if (Attached != null)
        {
            if (!moored) OnArrival();
            else LeaveOnTime();
        }
    }
}
