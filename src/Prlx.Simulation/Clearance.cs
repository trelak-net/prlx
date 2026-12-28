// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public sealed partial class FlightSession
{
    public Berth? Closed { get; private set; }
    public Berth? Reserved => !SurfaceDestination && Orbit == null && Attached == null && !Landed && !Failed && !Blocked(Target) &&
        !FreeFlight && !(Leg == StationLeg.Unlocking && !Automatic) ? Target : null;
    public Limits Limits => _basis.Limits;
    public ContactResult ApproachAlarm
    {
        get
        {
            if (Failed) return LastContact?.Result ?? ContactResult.Captured;
            if (Cycling || FreeFlight && Distance > StationVicinity || Orbit != null || Powered || Attached != null || Landed) return ContactResult.Captured;
            var r = Approach;
            if (r.Closing <= 0 || r.Gap <= ContactGap || (r.Gap - ContactGap) / r.Closing > 10 || r.Lateral > 3) return ContactResult.Captured;
            double time = (r.Gap - ContactGap) / r.Closing;
            return Limits.Check(r with { X = r.X + r.Vx * time, Y = r.Y + r.Vy * time });
        }
    }

    public bool CanChangeClearance(Berth port) => !SurfaceDestination && !Cycling && Orbit == null && !Failed && !Landed && !InTransit &&
        port != Attached && !IsOccupied(port) && Control == Activity.Cabin && (port == Target || CanPlan && CanVisit(port) || CanRequestDocking && NearbyPorts().Contains(port));

    public bool ChangeClearance() => ChangeClearance(Target);

    public bool ChangeClearance(Berth port)
    {
        if (!CanChangeClearance(port)) return false;
        if (Closed == port) { Closed = null; return true; }
        Closed = port;
        Withdraw(port);
        return true;
    }

    public bool CanDivert => CanNavigate && Attached == null && !Orbiting && !OnSite &&
        !InTransit && !Failed && !EndOfData;

    public bool LocalGuidance => CanDivert && !Powered && _relative == null && IsEarth(Target) &&
        (!FreeFlight || Distance <= StationVicinity);

    private bool Redirect(Berth b, bool stop)
    {
        if (!CanDivert || !CanAssign(b)) return false;
        var old = Target;
        if (!LocalGuidance || !IsEarth(b) || ReviewCapture)
        {
            var reference = ReferenceBerth();
            SetTarget(b);
            if (BeginCatalogTransfer(null, stop, reference)) return true;
            SetTarget(old);
            return false;
        }
        CancelReturn();
        ClearEdits();
        RequestedDocking = false;
        _origin = ReferenceBerth();
        SetTarget(b);
        double gap = RangeTo(_origin);
        Leg = gap < 350 ? StationLeg.Depart : gap < StationVicinity ? StationLeg.Climb : StationLeg.Transfer;
        Automatic = true;
        StopBeforeDocking = stop;
        return true;
    }

    public StationPreview? Diversion(Berth b, bool stop = false)
    {
        var copy = (FlightSession)MemberwiseClone();
        if (!copy.Redirect(b, stop)) { Issue = copy.Issue; return null; }
        var preview = copy.Powered ? copy.LongPreview() : copy.LocalPreview();
        Issue = preview == null ? RouteIssue.Approach : RouteIssue.None;
        return preview;
    }

    public bool Divert(Berth b, bool stop = false)
    {
        return Diversion(b, stop) != null && Redirect(b, stop);
    }
}
