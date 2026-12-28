// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public enum RouteIssue { None, Departure, Closed, TimeLimit, Clearance, Drive, Approach }

public sealed partial class FlightSession
{
    /// <summary>Active orbital destination, retained as the host after insertion.</summary>
    public CatalogOrbit? Orbit { get; private set; }
    public bool Orbiting => Leg == StationLeg.Orbiting;
    public bool CanPlan => (Attached != null || Orbiting) && Control == Activity.Cabin && !EndOfData && Cargo == null;
    public RouteIssue Issue { get; private set; }

    public StationPreview? PreviewOrbit(CatalogOrbit goal)
    {
        var copy = (FlightSession)MemberwiseClone();
        if (!copy.StartOrbit(goal)) { Issue = copy.Issue; return null; }
        Issue = RouteIssue.None;
        var events = copy.Route.Select(a => new RouteEvent(a.Phase, a.Start)).Append(
            new(StationLeg.Orbiting, copy.Route[^1].End)).ToArray();
        if (copy.Cycling) events = [new(StationLeg.Unlocking, Tick), .. events];
        return new(null, Tick, events, copy._plannedDeltaV) { Orbit = goal };
    }

    public bool StartOrbit(CatalogOrbit goal) => AfterRelease(() => BeginCatalogTransfer(goal, false));

    private bool BeginCatalogTransfer(CatalogOrbit? goal, bool hold, Berth? reference = null, bool surface = false)
    {
        Issue = RouteIssue.Departure;
        if (!CanPlan && !CanDivert || FarSide && goal != null || goal is { Valid: false } ||
            goal == null && !surface && (!Orbiting && !CanDivert || Blocked(Target) || !CanVisit(Target))) return false;
        if (CanDivert) reference ??= ReferenceBerth();

        // Vary the duration to avoid obstructed arrival geometries. Check each whole candidate before release.
        foreach (double factor in new[] { 1.0, 1.12, 1.35, 1.62, 2.0, 2.7 })
        {
            try
            {
                var (arcs, dv) = CheckApproachRoute(CatalogTransfer(goal, factor, reference, surface), goal, Orbit, reference);
                if ((Attached ?? reference) is { } departure) _origin = departure;
                CancelReturn();
                ClearEdits();
                RequestedDocking = false;
                Attached = null;
                LastContact = null;
                LastCommand = default;
                _relative = null;
                Review = false;
                Orbit = goal;
                ReviewCapture = goal == null && ReviewCapture;
                StopBeforeDocking = hold;
                Automatic = true;
                _plannedDeltaV = dv;
                Route = arcs;
                ArcIndex = 0;
                Leg = arcs[0].Phase;
                Ship = arcs[0].From;
                Issue = RouteIssue.None;
                return true;
            }
            catch (InvalidDataException ex)
            {
                var issue = Failure(ex);
                Issue = issue;
                if (issue == RouteIssue.TimeLimit) break;
            }
        }
        return false;
    }

    private static RouteIssue Failure(InvalidDataException ex) => ex.Message switch
    {
        "End of ephemeris." => RouteIssue.TimeLimit,
        _ when ex.Message.StartsWith("Trajectory intersects", StringComparison.Ordinal) => RouteIssue.Clearance,
        _ => RouteIssue.Drive
    };

    private Arc[] CatalogTransfer(CatalogOrbit? goal, double factor, Berth? reference, bool surface)
    {
        long tick = Tick;
        Body current = Ship;
        var arcs = new List<Arc>();
        void Add(StationLeg phase, double duration, Func<double, Body> sample)
        {
            if (!double.IsFinite(duration) || tick / (double)Rate + duration > World.Duration - 300)
                throw new InvalidDataException("End of ephemeris.");
            long next = tick + (long)Math.Ceiling(duration) * Rate;
            var end = sample(next / (double)Rate);
            arcs.Add(new(phase, tick, next, current, end));
            tick = next;
            current = end;
        }

        Body Destination(double t) => goal?.Region?.At(t) ?? goal?.Body.Center(t) ?? (surface ? World.Center(SurfaceBody, t) : Target.StationAt(t));
        var delta = Destination(Seconds).Position - Ship.Position;
        double distance = delta.Length;
        var direction = distance > 1 ? delta.Unit() : Vec3.Right;
        var face = Frames.Look(direction, TransferPlan.Pole);
        static double Lift(CatalogOrbit orbit) => Math.Max(520, Math.Min(.5 * orbit.Period, Math.Sqrt(orbit.Radius * 8)));
        Body Above(CatalogOrbit orbit, double t, Vec3 toward)
        {
            var pole = orbit.Plane.Apply(Vec3.Back);
            double h = Math.Max(orbit.Radius * 3, 500000);
            var host = orbit.Body.Center(t);
            return new(host.Position + pole * Math.CopySign(h, pole.Dot(toward)), host.Velocity, face, default);
        }
        if (Attached is { } start)
        {
            current = current with { Velocity = current.Velocity + PortAt(start, Seconds).Normal * _basis.Limits.Release };
            Add(StationLeg.Depart, 95, t => Ahead(start, t, 350));
            Add(StationLeg.Climb, LiftTime(start), t => Anchor(start, t, direction, face));
        }
        else if (Orbiting)
        {
            var origin = Orbit!;
            if (origin.Region == null) Add(StationLeg.Climb, Lift(origin), t => Above(origin, t, direction));
        }
        else if (reference is { } port)
        {
            // Start at the current state. Only clear a docking corridor if still inside it.
            if (RangeTo(port) < 350)
                Add(StationLeg.Depart, 95, t => Ahead(port, t, 350));
            var host = World.Host(port.StationId);
            if (host.GM > 0 && !FarSide && (Ship.Position - World.Center(host, Seconds).Position).Length < 2 * Radius(port))
                Add(StationLeg.Climb, LiftTime(port), t => Anchor(port, t, direction, face));
        }
        double cruise = Math.Max(3000, Math.Max(Math.Sqrt(2.2 * distance), distance / 1.8e6)) * factor * DurationPercent / 100;
        var destination = Destination(tick / (double)Rate);
        if (reference != null)
            cruise = Math.Max(cruise, 4.5 * (current.Velocity - destination.Velocity).Length / DriveAcceleration * factor);
        var separation = current.Position - destination.Position;
        Vec3 incoming = separation.Length > 1 ? separation.Unit() : -direction;
        if (goal?.Region != null)
        {
            // Fly to a standoff on the arrival side. Match the moving target at capture.
            Add(StationLeg.Transfer, cruise, t =>
            {
                var arrival = goal.At(t);
                return arrival with { Position = arrival.Position + incoming * 1000 };
            });
            Add(StationLeg.Capture, 180, goal.At);
        }
        else if (goal != null)
        {
            Add(StationLeg.Transfer, cruise, t => Above(goal, t, incoming));
            Add(StationLeg.Capture, Lift(goal), goal.At);
        }
        else
        {
            if (!FarSide)
            {
                Add(StationLeg.Transfer, cruise, t => Anchor(Target, t, incoming, face));
                if (surface)
                {
                    AppendLanding(arcs, current, tick, capture: true, correct: true);
                    return arcs.ToArray();
                }
                if (Target.StationId != World.Relay)
                    Add(StationLeg.Capture, LiftTime(Target), t => Parking(Target, t, OrbitOffsetKm * 1000));
            }
            Add(StationLeg.Descend, Target.StationId == World.Relay ? 3200 : FarSide ? 180 : 520, t => Ahead(Target, t, 350));
            Add(StationLeg.Rendezvous, 100, t => Ahead(Target, t, HoldingGap));
        }
        return arcs.ToArray();
    }
}
