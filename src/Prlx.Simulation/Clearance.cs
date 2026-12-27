// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public sealed partial class FlightSession
{
    public Berth? Closed { get; private set; }
    public Berth? Reserved => Orbit == null && Attached == null && !Landed && !Failed && Closed != Target ? Target : null;
    public Limits Limits => _basis.Limits;
    public ContactResult ApproachAlarm
    {
        get
        {
            if (Failed) return LastContact?.Result ?? ContactResult.Captured;
            if (Cycling || Orbit != null || Powered || Attached != null || Landed) return ContactResult.Captured;
            var r = Approach;
            if (r.Closing <= 0 || r.Gap <= ContactGap || (r.Gap - ContactGap) / r.Closing > 10 || r.Lateral > 3) return ContactResult.Captured;
            double time = (r.Gap - ContactGap) / r.Closing;
            return Limits.Check(r with { X = r.X + r.Vx * time, Y = r.Y + r.Vy * time });
        }
    }

    public bool CanChangeClearance(Berth port) => !Cycling && Orbit == null && !Failed && !Landed && !InTransit &&
        port != Attached && Control == Activity.Cabin && (port == Target || CanPlan && CanVisit(port));

    public bool ChangeClearance() => ChangeClearance(Target);

    public bool ChangeClearance(Berth port)
    {
        if (!CanChangeClearance(port)) return false;
        if (Closed == port) { Closed = null; return true; }
        Closed = port;
        if (port == Target && Leg == StationLeg.Approach)
        {
            Leg = StationLeg.Hold;
            Automatic = true;
        }
        return true;
    }

    public bool CanDivert => !Cycling && Orbit == null && !Powered && !Failed && !Landed && Attached == null && IsEarth(Target) &&
        _relative == null && !EndOfData;
    private bool Redirect(Berth b)
    {
        if (!CanDivert || !IsEarth(b) || !ValidBerth(b) || b == Closed || b == Target) return false;
        CancelReturn();
        var old = Target;
        bool atPort = Leg is StationLeg.Approach or StationLeg.Hold;
        Target = b;
        _destination = _basis with { StationPort = Socket(b) };
        if (atPort) _origin = old;
        Leg = atPort || Leg == StationLeg.Depart ? StationLeg.Depart : StationLeg.Climb;
        Automatic = true;
        return true;
    }

    public StationPreview? Diversion(Berth b, bool stop = false)
    {
        var copy = (FlightSession)MemberwiseClone();
        if (!copy.Redirect(b)) return null;
        copy.StopBeforeDocking = stop;
        return copy.LocalPreview();
    }

    public bool Divert(Berth b, bool stop = false)
    {
        if (Diversion(b, stop) == null || !Redirect(b)) return false;
        StopBeforeDocking = stop;
        return true;
    }
}
