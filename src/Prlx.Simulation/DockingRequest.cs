// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public enum PortStatus { Available, Reserved, Occupied, Closed, Incompatible, OutOfRange, Busy }

public sealed partial class FlightSession
{
    private Berth[] _occupied = [];
    public bool RequestedDocking { get; private set; }
    public bool CanRequestDocking => (FreeFlight || RequestedDocking) && CanDivert && !Powered;
    public bool IsOccupied(Berth berth) => berth == Connected || Array.IndexOf(_occupied, berth) >= 0;
    public bool Blocked(Berth berth) => berth == Closed || _occupied.Length != 0 && !ApproachClear(berth, _occupied);

    // Station traffic and private forecasts replace the array independently.
    public bool SetOccupied(Berth berth, bool occupied)
    {
        if (!ValidBerth(berth) || berth == Connected || !CanVisit(berth) || occupied == IsOccupied(berth)) return false;
        if (_shuttles.Any(s => s.Port == berth)) return false;
        if (occupied && (berth.StationId == World.Far) == FarSide)
        {
            var station = berth.StationAt(Seconds);
            if (ShuttleConflict(Socket(berth), station, station, Ship, Ship, 0, 0)) return false;
        }
        _occupied = occupied ? [.. _occupied, berth] : _occupied.Where(b => b != berth).ToArray();
        if (occupied && Blocked(Target)) Withdraw(Target);
        return true;
    }

    private void Withdraw(Berth berth)
    {
        if (berth != Target) return;
        if (RequestedDocking) CancelRoute();
        else if (Leg == StationLeg.Approach)
        {
            Leg = StationLeg.Hold;
            Automatic = true;
        }
    }

    public Berth[] NearbyPorts() => !CanRequestDocking ? [] : AvailableStations
        .Where(id => (id == World.Far) == FarSide && (Ship.Position - World.Station(id, Seconds).Position).Length <= StationVicinity)
        .SelectMany(Berths).ToArray();

    public PortStatus CheckPort(Berth port)
    {
        if (!ValidBerth(port)) return PortStatus.Incompatible;
        if (!CanRequestDocking) return PortStatus.Busy;
        if (!CanVisit(port) || (port.StationId == World.Far) != FarSide ||
            (Ship.Position - port.StationAt(Seconds).Position).Length > StationVicinity) return PortStatus.OutOfRange;
        if (IsOccupied(port)) return PortStatus.Occupied;
        if (port == Closed) return PortStatus.Closed;
        if (!ApproachClear(port, _occupied)) return PortStatus.Incompatible;
        if (port == Reserved) return PortStatus.Reserved;
        // Test the actual adapter, receiver orientation and hull envelope at seated contact.
        if (Profile != null)
        {
            var station = port.StationAt(Seconds);
            var seated = AtBerth(port, Seconds);
            if (Fleet.Obstructed(port.StationId, Profile, station, station, seated, seated))
                return PortStatus.Incompatible;
        }
        return PortStatus.Available;
    }

    public PortStatus RequestDocking(Berth port)
    {
        var status = CheckPort(port);
        if (status != PortStatus.Available) return status;
        // Preserve the actual departure corridor when selecting the other side of a station.
        _origin = Berths(port.StationId).MinBy(RangeTo);
        _cleared = PortAt(_origin, Seconds).Measure(Receiver.At(Ship)).Gap > 1;
        SetTarget(port);
        if (!IsEarth(port) && _relative == null) BeginRelative();
        RequestedDocking = true;
        Leg = StationLeg.Approach;
        StopBeforeDocking = false;
        TakeControl();
        return PortStatus.Reserved;
    }

    private bool GuideRequestedApproach()
    {
        Issue = RouteIssue.Approach;
        if (Blocked(Target)) { Issue = RouteIssue.Closed; return false; }
        var copy = CopyForPlanning();
        var r = Approach;
        // Recover an aligned ship directly. Cross from another corridor above the station.
        var start = r.Gap > ContactGap && r.Gap < 60 && r.Lateral < 3 && (_cleared || _origin != Target)
            ? StationLeg.Approach : _origin == Target ? StationLeg.Rendezvous : StationLeg.Depart;
        copy.Leg = start;
        copy.Automatic = true;
        if (copy.LocalPreview() is not { } preview) return false;
        _forecast = preview.Events;
        Leg = start;
        Automatic = true;
        Issue = RouteIssue.None;
        return true;
    }

    public bool CanSeparate => Leg == StationLeg.Rejected && LastContact is { } hit &&
        hit.Readings.Closing <= 2 && hit.Readings.Drift <= .5 && hit.Readings.Axis <= 5 && hit.Readings.Spin <= 2 && !EndOfData;

    public bool Separate()
    {
        if (!CanSeparate) return false;
        var pose = PortAt(Target, Seconds);
        // Model the normal contact impulse of the spring adapter. Keep tangential motion and spin.
        double impulse = Math.Max(0, pose.Measure(Receiver.At(Ship)).Closing + Limits.Release);
        Ship = Ship with { Velocity = Ship.Velocity + pose.Normal * impulse };
        Leg = StationLeg.Approach;
        _origin = Target;
        if (!CancelRoute()) return false;
        _cleared = false;
        return true;
    }
}
