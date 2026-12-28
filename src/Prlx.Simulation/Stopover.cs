// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public sealed partial class FlightSession
{
    public Berth? ReturnPort { get; private set; }
    public long? DepartureTick { get; private set; }
    public const int StopoverSeconds = 600;
    public bool LocalTrip => Attached is { } at && IsEarth(at) && IsEarth(Target) && at != Target;

    public bool StartTrip(bool hold, bool roundTrip)
    {
        if (roundTrip && !LocalTrip) return false;
        var origin = Attached;
        if (!Release(true, hold)) return false;
        if (roundTrip) ReturnPort = origin;
        return true;
    }

    public void CancelReturn()
    {
        ReturnPort = null;
        DepartureTick = null;
    }

    private void OnArrival()
    {
        if (Attached is { } arrived) Visit(TravelPlace.Terminal(arrived.StationId));
        if (ReturnPort is not { } destination) return;
        long due = Tick + (long)Rate * StopoverSeconds;
        if (due >= World.Duration * (long)Rate || destination == Attached) { CancelReturn(); return; }
        DepartureTick = due;
        Target = destination;
        _destination = _basis with { StationPort = Socket(Target) };
        Configure(120, 100, false);
    }

    private void LeaveOnTime()
    {
        if (DepartureTick != Tick) return;
        var destination = ReturnPort;
        CancelReturn();
        if (Control != Activity.Cabin || destination is not { } port || Blocked(port) || Target != destination || Preview(Target) == null || !Release(true))
            Record("DELAYED");
        else Record("DEPARTED");
    }
}
