// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public sealed partial class FlightSession
{
    private bool StartLanding(string id)
    {
        // Keep the host for surface physics and the later ascent. No berth is assigned to this trip.
        var departure = CanDivert ? ReferenceBerth() : (Berth?)null;
        SetTarget(new(id, 1));
        return AfterRelease(() => BeginCatalogTransfer(null, false, departure, surface: true));
    }

    private StationPreview SurfacePreview(LandingRequest request)
    {
        var events = Route.Select(a => new RouteEvent(a.Phase, a.Start)).ToList();
        if (Cycling) events.Insert(0, new(StationLeg.Unlocking, Tick));
        if (ReviewCapture) events.Insert(events.Count - 3, new(StationLeg.Review, Route[^3].Start));
        events.Add(new(StationLeg.Landed, Route[^1].End));
        return new(null, Tick, events.ToArray(), _plannedDeltaV) { Request = request };
    }

    private bool ContinueLanding(bool correction)
    {
        var draft = CopyForPlanning();
        var arcs = new List<Arc>();
        draft.AppendLanding(arcs, Ship, Tick, capture: false, correct: correction);
        draft.Check(arcs.ToArray());
        _site = draft._site;
        _siteTime = draft._siteTime;
        Route = arcs.ToArray();
        ArcIndex = 0;
        Leg = Route[0].Phase;
        Review = false;
        Issue = RouteIssue.None;
        return true;
    }

    // One regional site per body. Work backwards from its rotating meridian to
    // place the insertion and correction burns in the same equatorial plane.
    private void AppendLanding(List<Arc> arcs, Body current, long tick, bool capture, bool correct)
    {
        var body = SurfaceBody;
        int insertion = capture ? LiftTime(Target) : 0;
        int change = correct ? 600 : 0;
        const int lower = 520;
        int brake = body.Id == World.Mars ? 720 : 440;
        _siteTime = tick / (double)Rate + insertion + change + lower + brake + 60;
        if (_siteTime > World.Duration - 300) throw new InvalidDataException("End of ephemeris.");
        var normal = TransferPlan.Pole;
        var meridian = normal.Cross(Vec3.Right).Unit();
        var site = Rotation.FromRadians(normal * (Spin * _siteTime)).Apply(meridian);
        double speed = Math.Sqrt(body.GM / body.Orbit);
        double rate = speed / body.Orbit;
        double lead = rate * (body.Id == World.Mars ? 315 : 200);
        if (!capture)
        {
            // A review can last for any number of orbits. Aim from the current radial.
            var radial = (current.Position - World.Center(body, tick / (double)Rate).Position).Unit();
            site = Rotation.FromRadians(normal * (lead + rate * (lower + change))).Apply(radial);
        }
        _site = Frames.Look(-normal, site);
        if (RevisitSurface()) site = _site.Apply(Vec3.Up);

        void Add(StationLeg phase, int seconds, Func<double, Body> sample)
        {
            long end = tick + (long)seconds * Rate;
            var next = sample(end / (double)Rate);
            arcs.Add(new(phase, tick, end, current, next));
            current = next;
            tick = end;
        }

        // The last burn lowers periapsis before powered braking. Both target
        // periapsis altitudes are generated flight parameters in metres.
        Body OrbitPoint(double time, double extra, double ahead, bool deorbit = false)
        {
            double radius = body.Orbit + extra;
            var up = Rotation.FromRadians(-normal * ahead).Apply(site);
            double periapsis = body.Radius + (body.Id == World.Mars ? 90000 : 15000);
            double semiMajor = deorbit ? (radius + periapsis) / 2 : radius;
            return World.Add(World.Center(body, time), new(up * radius,
                normal.Cross(up) * Math.Sqrt(body.GM * (2 / radius - 1 / semiMajor)), Frames.Look(-normal, up), default));
        }

        if (capture) Add(StationLeg.Capture, insertion, t => OrbitPoint(t, (OrbitOffsetKm + 60) * 1000, lead + (lower + change) * rate));
        if (correct) Add(StationLeg.Correction, change, t => OrbitPoint(t, OrbitOffsetKm * 1000, lead + lower * rate));
        Add(StationLeg.Descend, lower, t => OrbitPoint(t, 0, lead, deorbit: true));
        Add(StationLeg.Landing, brake, t => Pad(t, 400));
        Add(StationLeg.Landing, 60, t => Pad(t, GroundHeight));
    }
}
