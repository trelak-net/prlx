// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>Absolute pose for the six station latches and the interlocked hatches.</summary>
public readonly record struct Coupling(double Grip, double Hatch, double Gap, double Speed)
{
    public const double Stroke = .12;
    public const int Duration = 6;
    public static Coupling Sample(double seconds, bool opening)
    {
        double t = Math.Clamp(opening ? Duration - seconds : seconds, 0, Duration);
        double draw = Math.Clamp(t - 3, 0, 1);
        static double Ease(double x) => x * x * (3 - 2 * x);
        return new(t < 3 ? .76 * t / 3 : .76 + .24 * draw, Ease(Math.Max(0, t - 4) / 2),
            Stroke * (1 - Ease(draw)), (opening ? 1 : -1) * Stroke * 6 * draw * (1 - draw));
    }
}

public sealed partial class FlightSession
{
    private long _couplingStart;
    private double _roll;
    public bool Cycling => Leg is StationLeg.Locking or StationLeg.Unlocking;
    private long CycleTicks => Coupling.Duration * (long)Rate;
    public Berth? Connected => Leg switch { StationLeg.Locking => Target, StationLeg.Unlocking => _origin, _ => Attached };
    public Coupling Mechanism => Cycling ? Coupling.Sample((Tick - _couplingStart) / (double)Rate, Leg == StationLeg.Unlocking) :
        Attached != null ? new(1, 1, 0, 0) : new(0, 0, Coupling.Stroke, 0);
    public double ContactGap => Profile == null ? 0 : Coupling.Stroke;

    // Plan from the actual release epoch. Restore the current pose even when the planner rejects the request.
    private bool AfterRelease(Func<bool> plan)
    {
        if (Profile == null || Attached is not { } berth) return plan();
        if (Tick + CycleTicks >= (long)World.Duration * Rate) return false;
        long start = Tick;
        var seated = Ship;
        try
        {
            Tick += CycleTicks;
            Ship = AtBerth(berth, Seconds, Coupling.Stroke, _roll);
            if (!plan()) return false;
            _couplingStart = start;
            Leg = StationLeg.Unlocking;
            LastCommand = default;
            return true;
        }
        finally { Tick = start; Ship = seated; }
    }

    private void ContactAt(Snapshot hit, Body station, double time)
    {
        var r = hit.Measure(_destination);
        if (r.Lateral > 2.5) return;
        var result = Limits.Check(r);
        if (Blocked(Target)) result |= ContactResult.Closed;
        if (FreeFlight) result |= ContactResult.NotCleared;
        RequestedDocking = false;
        LastContact = new(hit.Seconds, r, result);
        ResetManual();
        Automatic = false;
        LastCommand = default;
        if (result != ContactResult.Captured)
        {
            Leg = StationLeg.Rejected;
            Ship = _relative == null ? hit.Ship : World.Add(station, hit.Ship);
            return;
        }
        _relative = null;
        if (Profile == null)
        {
            Attached = Target;
            Ship = AtBerth(Target, time);
            Leg = StationLeg.Docked;
            return;
        }
        var port = Socket(Target).At(hit.Station);
        var up = Receiver.At(hit.Ship).Up;
        _roll = Math.Atan2(port.Normal.Dot(port.Up.Cross(up)), port.Up.Dot(up));
        Leg = StationLeg.Locking;
        _couplingStart = Tick + 1;
        Ship = AtBerth(Target, time, Coupling.Stroke, _roll);
    }

    private Body CoupledPose(Berth berth)
    {
        var pose = Mechanism;
        return AtBerth(berth, Seconds, pose.Gap, _roll, pose.Speed);
    }

    private long Cycle(long requested)
    {
        var berth = Connected!.Value;
        long count = Math.Min(requested, _couplingStart + CycleTicks - Tick);
        Tick += count;
        Ship = CoupledPose(berth);
        if (Tick == _couplingStart + CycleTicks)
        {
            _couplingStart = 0;
            if (Leg == StationLeg.Locking)
            {
                Attached = berth;
                Leg = StationLeg.Docked;
                OnArrival();
            }
            else
            {
                Leg = Powered ? Route[0].Phase : Automatic ? StationLeg.Depart : StationLeg.Coast;
                Ship = Powered ? Route[0].From : Ship with { Velocity = Ship.Velocity + PortAt(berth, Seconds).Normal * Limits.Release };
                if (FreeFlight && !IsEarth(berth)) BeginRelative();
                _roll = 0;
            }
        }
        return count;
    }
}
