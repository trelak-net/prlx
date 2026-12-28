// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>Each request carries the parameters for its trajectory.</summary>
public abstract record TravelRequest(int Duration);
public sealed record OrbitRequest(CatalogOrbit Orbit, int Duration) : TravelRequest(Duration);
public sealed record LandingRequest(string BodyId, int Height, int Duration, bool Review = false) : TravelRequest(Duration);
public sealed record DockRequest(string Station, Berth? Manual, bool Hold, bool Return, bool Review,
    int Height, int Duration) : TravelRequest(Duration);

public sealed partial class FlightSession
{
    public bool CanNavigate => !Cycling && Cargo == null && Control == Activity.Cabin && !Landed;

    public bool CanRouteTo(string station) => CanNavigate && CanVisit(new(station, 1)) &&
        (CanPlan || CanDivert && (station == World.Far) == FarSide);

    public bool CanAssign(Berth berth) => CanRouteTo(berth.StationId) && ValidBerth(berth) &&
        !Blocked(berth) && berth != Attached && (!CanDivert || berth != Reserved);

    public Berth? SuggestedBerth(string station) => CanRouteTo(station)
        ? Berths(station).Where(CanAssign).Cast<Berth?>().FirstOrDefault() : null;

    private FlightSession? ConfigureTrip(TravelRequest request, Berth? assigned)
    {
        if (!CanNavigate || EndOfData) return null;
        var copy = CopyForPlanning();
        if (request is LandingRequest landing)
        {
            if (assigned != null || !CanPlan && !CanDivert || FarSide ||
                landing.BodyId is not (World.Moon or World.Mars)) return null;
            return copy.Configure(landing.Height, landing.Duration, landing.Review) ? copy : null;
        }
        if (request is OrbitRequest orbit)
        {
            if (assigned != null || !CanPlan && !CanDivert || FarSide || !orbit.Orbit.Valid || Orbit == orbit.Orbit) return null;
            return copy.Configure(120, orbit.Duration, false) ? copy : null;
        }
        if (request is not DockRequest dock) return null;
        if (assigned is not { } berth || berth.StationId != dock.Station ||
            dock.Manual != null && dock.Manual != berth || !CanAssign(berth)) return null;
        if (CanDivert)
        {
            if (dock.Return) return null;
        }
        else if (!copy.Select(berth) || dock.Return && !copy.LocalTrip) return null;
        return copy.Configure(dock.Height, dock.Duration, dock.Review) ? copy : null;
    }

    /// <summary>Test approaches in the station's port order. Never substitute a manual selection.</summary>
    public (StationPreview? Plan, RouteIssue Issue) PlanTravel(TravelRequest request, CancellationToken cancellation = default)
    {
        if (request is LandingRequest landing)
        {
            var copy = ConfigureTrip(request, null);
            if (copy == null) return (null, RouteIssue.Departure);
            if (!copy.StartLanding(landing.BodyId)) return (null, copy.Issue);
            return (copy.SurfacePreview(landing), RouteIssue.None);
        }
        if (request is OrbitRequest orbit)
        {
            var copy = ConfigureTrip(request, null);
            if (copy == null) return (null, RouteIssue.Departure);
            var plan = copy.PreviewOrbit(orbit.Orbit);
            return (plan == null ? null : plan with { Request = request }, copy.Issue);
        }
        if (request is not DockRequest dock || !CanRouteTo(dock.Station)) return (null, RouteIssue.Departure);
        Berth[] options = dock.Manual is { } manual ? [manual] : Berths(dock.Station);
        RouteIssue issue = RouteIssue.Closed;
        foreach (var berth in options)
        {
            cancellation.ThrowIfCancellationRequested();
            var copy = ConfigureTrip(dock, berth);
            if (copy == null) continue;
            var plan = CanDivert ? copy.Diversion(berth, dock.Hold) : copy.Preview(berth, dock.Hold);
            if (plan != null) return (plan with { Request = request }, RouteIssue.None);
            issue = copy.Issue == RouteIssue.None ? RouteIssue.Approach : copy.Issue;
        }
        return (null, issue);
    }

    /// <summary>Start only the endpoint shown to the pilot. On failure keep the current session intact.</summary>
    public FlightSession? StartTravel(TravelRequest request, StationPreview plan)
    {
        if (plan.Request != request || plan.DepartureTick != Tick || plan.Orbit != (request as OrbitRequest)?.Orbit ||
            ConfigureTrip(request, plan.Destination) is not { } copy) return null;
        bool started = request switch
        {
            LandingRequest landing => copy.StartLanding(landing.BodyId),
            OrbitRequest orbit => copy.StartOrbit(orbit.Orbit),
            DockRequest dock when CanDivert => copy.Divert(plan.Destination!.Value, dock.Hold),
            DockRequest dock => copy.StartTrip(dock.Hold, dock.Return),
            _ => false
        };
        if (!started) return null;
        copy._forecast = [.. plan.Events];
        copy.Trace();
        return copy;
    }
}
