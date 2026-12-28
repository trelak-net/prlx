// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public sealed partial class FlightSession
{
    private sealed record Operations(Activity Control, Body Pilot, bool Assist, bool Returning, Rotation Site, double Epoch, Body? Rest = null, bool Regional = false, long? LockStart = null);
    private sealed record Journey(Arc[] Arcs, int Index, Body? Relative, bool Review, bool ReviewCapture,
        int Altitude, int Duration, bool FarSide, LogEntry[] Log, bool Manual = false);
    private sealed record SaveData(int Format, string Vehicle, long Tick, Body Ship, Berth? Attached,
        Berth Origin, Berth Target, bool Cleared, StationLeg Leg, bool Automatic, bool StopBeforeDocking,
        Command LastCommand, Contact? LastContact, Journey? Journey = null, Operations? Operations = null, Berth? Closed = null, CargoTransit? Cargo = null, Berth? ReturnPort = null, long? DepartureTick = null,
        int Playthrough = 1, double PlaySeconds = 0, CatalogOrbit? Orbit = null, HullType Hull = HullType.Legacy, long CouplingStart = 0, double Roll = 0,
        string[]? Pins = null, string[]? Recent = null, bool FlightAssist = false, bool Stabilizing = false,
        Vec3 FreeDrift = default, PlayerAffiliation Affiliation = PlayerAffiliation.Legacy, ExteriorOptions Exterior = default, bool RequestedDocking = false, Berth[]? Occupied = null, Schedule? Itinerary = null, FieldState? Field = null, NewsState? News = null, Shuttle[]? Traffic = null, ScienceState? Science = null);

    private const int SaveFormat = 6;
    private SaveData? _saved;
    public bool HasChanges => _saved != Capture();
    public int Playthrough { get; private set; } = 1;
    public PlayerAffiliation Affiliation { get; }
    public double PlaySeconds { get; private set; }

    public FlightSession(Scenario basis, int playthrough) : this(basis)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(playthrough);
        Playthrough = playthrough;
    }

    public void AddPlayTime(double seconds)
    {
        if (seconds < 0 || !double.IsFinite(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
        PlaySeconds += seconds;
    }

    private SaveData Capture() => new(SaveFormat, VehicleId, Tick, Ship, Attached, _origin, Target, _cleared,
            Leg, Automatic, StopBeforeDocking, LastCommand, LastContact, new Journey(Route, ArcIndex, _relative, Review, ReviewCapture,
            OrbitOffsetKm, DurationPercent, FarSide, _log, ManualRoute), new Operations(Control, Pilot, Assist, Returning, _site, _siteTime, _rest, Regional: true, LockStart: _lockStart), Closed, Cargo, ReturnPort, DepartureTick, Playthrough, PlaySeconds, Orbit, Hull, _couplingStart, _roll, _pins, _recent,
            FlightAssist, Stabilizing, _freeDrift, Affiliation, Exterior, RequestedDocking, _occupied, SaveSchedule(), new(_devices, _slot, Work, _ascentFrames), _news, _shuttles, _science);

    public void Save(string path)
    {
        if (Failed) throw new InvalidOperationException("Cannot save a failed flight.");
        var data = Capture();
        Restore(_basis, data);
        FlightFile.Write(path, data);
        _saved = data;
    }

    public static FlightSession Load(Scenario basis, string path) =>
        Restore(basis, FlightFile.Read<SaveData>(path));

    private static FlightSession Restore(Scenario basis, SaveData data)
    {
        if (!Enum.IsDefined(data.Hull) || data.Format < SaveFormat && (data.Format == 5) != (data.Hull != HullType.Legacy))
            throw new InvalidDataException("Invalid vehicle profile.");
        if (!Enum.IsDefined(data.Affiliation) || !data.Exterior.Valid)
            throw new InvalidDataException("Invalid player affiliation.");
        var flight = new FlightSession(basis, data.Hull, affiliation: data.Affiliation) { Exterior = data.Exterior };
        basis = flight._basis;
        bool unlocking = data.Leg == StationLeg.Unlocking;
        bool locking = data.Leg == StationLeg.Locking;
        if (data.Playthrough <= 0 || data.PlaySeconds < 0 || !double.IsFinite(data.PlaySeconds) || data.Format is < 1 or > SaveFormat || (data.Format >= 2 && data.Journey == null) || data.Vehicle != VehicleId || data.Tick is < 0 or > (120L * World.Duration) ||
            !flight.ValidBerth(data.Origin) || !flight.ValidBerth(data.Target) || !Enum.IsDefined(data.Leg) ||
            data.Leg is StationLeg.Impact or StationLeg.Rejected ||
            data.Attached.HasValue != (data.Leg == StationLeg.Docked) ||
            !Frames.Valid(data.Ship) || data.Ship.Position.Length <= LunarSystem.EarthRadius ||
            data.LastCommand.Force.Length > DriveAcceleration * basis.Craft.Mass ||
            data.LastCommand.Torque.Clamp(basis.Craft.TorqueLimit) != data.LastCommand.Torque)
            throw new InvalidDataException("Invalid Earth flight.");

        double seconds = data.Tick / (double)basis.Rate;
        flight._couplingStart = data.CouplingStart;
        flight._roll = data.Roll;
        if (!double.IsFinite(data.Roll) || Math.Abs(data.Roll) > basis.Limits.Roll * Math.PI / 180 ||
            (data.Hull == HullType.Legacy || (!locking && !unlocking && data.Attached == null)) && data.Roll != 0 ||
            (!locking && !unlocking && data.CouplingStart != 0))
            throw new InvalidDataException("Invalid dock pose.");
        if (data.Attached is { } berth)
        {
            if (!flight.ValidBerth(berth) || data.Automatic || data.LastCommand != default)
                throw new InvalidDataException("Inconsistent berth attachment.");
            var port = flight.Socket(berth).At(SavedStation(berth, seconds, data.Format));
            var shipPort = basis.ShipPort.At(data.Ship);
            if ((port.Spin - shipPort.Spin).Length > 1e-12 || (shipPort.Velocity - port.Velocity).Length > 1e-9 ||
                (shipPort.Point - port.Point).Length > Math.Max(1e-6, data.Ship.Position.Length * 5e-16))
                throw new InvalidDataException("Inconsistent berth attachment.");
            var pose = port.Measure(shipPort);
            if (basis.Limits.CheckAlignment(pose) != ContactResult.Captured)
                throw new InvalidDataException("Inconsistent berth alignment.");
        }
        if (data.LastContact is { } hit && (data.Attached == null && !locking || hit.Seconds < 0 ||
            hit.Seconds > seconds || hit.Result != ContactResult.Captured || basis.Limits.Check(hit.Readings) != hit.Result))
            throw new InvalidDataException("Invalid contact record.");

        flight.Target = data.Target;
        flight._destination = basis with { StationPort = flight.Socket(data.Target) };
        if (data.Journey is { } j)
        {
            if (j.Index < 0 || j.Index > j.Arcs.Length || j.Arcs.Length > 16 ||
                j.Log.Length > 512 || j.Log.Any(e => e.Tick > data.Tick || e.Tick < 0 || string.IsNullOrEmpty(e.Id)) ||
                j.Relative is { } relative && !Frames.Valid(relative) ||
                !flight.Configure(j.Altitude, j.Duration, j.ReviewCapture))
                throw new InvalidDataException("Invalid route.");
            for (int i = 0; i < j.Arcs.Length; i++)
            {
                var a = j.Arcs[i];
                if (a == null || a.Start < 0 || a.Start >= a.End || a.End > World.Duration * (long)basis.Rate ||
                    !Enum.IsDefined(a.Phase) || !Frames.Valid(a.From) || !Frames.Valid(a.To) ||
                    i > 0 && j.Arcs[i - 1].End != a.Start) throw new InvalidDataException("Invalid arc.");
            }
            if (j.Index < j.Arcs.Length)
            {
                var a = j.Arcs[j.Index];
                // While the pilot reviews the orbit, the next departure has no fixed date.
                if (j.Review && (a.Phase != StationLeg.Descend || data.Leg is not (StationLeg.Capture or StationLeg.Correction) ||
                    data.Target.StationId is World.Relay or World.Far))
                    throw new InvalidDataException("Invalid parking orbit.");
                if ((unlocking ? j.Index != 0 || a.Start != data.CouplingStart + flight.CycleTicks || a.Phase != StationLeg.Depart : data.Tick < a.Start) || !j.Review && !j.Manual && data.Tick >= a.End ||
                    data.Attached != null || data.Automatic == j.Manual || j.Manual && (j.Review || unlocking || j.Relative != null) ||
                    (!unlocking && !j.Review && data.Leg != a.Phase)) throw new InvalidDataException("Invalid flight phase.");
            }
            else if (j.Review || j.Manual) throw new InvalidDataException("Invalid review.");
            flight.Route = j.Arcs;
            flight.ArcIndex = j.Index;
            flight._relative = j.Relative;
            flight.Review = j.Review;
            flight.FarSide = j.FarSide;
            flight._log = j.Log;
        }
        if (data.Operations is { } op)
        {
            if (!Enum.IsDefined(op.Control) || !Frames.Valid(op.Pilot) || Math.Abs(op.Site.Norm - 1) > 1e-8 ||
                op.Control == Activity.Walk && data.Leg != StationLeg.Landed ||
                op.Control == Activity.Suit && data.Attached == null && data.Leg is not (StationLeg.Coast or StationLeg.Orbiting) ||
                op.LockStart is long start && (start < 0 || start > data.Tick || op.Control == Activity.Cabin ||
                    !op.Returning && data.Tick - start >= 4L * basis.Rate))
                throw new InvalidDataException("Invalid pilot state.");
            flight._lockStart = op.LockStart;
            flight.Control = op.Control;
            flight.Pilot = op.Pilot;
            flight.Assist = op.Assist;
            flight.Returning = op.Returning;
            flight._site = op.Site;
            flight._siteTime = op.Epoch;
            flight._rest = op.Rest;
        }
        if (data.Closed is { } closed && (!flight.ValidBerth(closed) || data.Attached == closed))
            throw new InvalidDataException("Invalid closure.");
        flight.Closed = data.Closed;
        flight.Tick = data.Tick;
        flight.Ship = data.Ship;
        flight.Attached = data.Attached;
        flight._origin = data.Origin;
        flight._cleared = data.Cleared;
        flight.Leg = data.Leg;
        flight.Automatic = data.Automatic;
        flight.StopBeforeDocking = data.StopBeforeDocking;
        flight.LastCommand = data.LastCommand;
        flight.LastContact = data.LastContact;
        if (flight.ManualRoute && !flight.CanPilotRoute)
            throw new InvalidDataException("Invalid manual route.");
        flight.RestoreGround(data.Operations?.Regional == true);
        if (data.Cargo is { } cargo)
        {
            if (!flight.AtGate || cargo.FromFar != flight.FarSide || cargo.Direction is < -1 or > 1 ||
               !cargo.Hull.Fits || Math.Abs(cargo.Speed) > CargoTransit.Limit ||
               Math.Abs(cargo.Z) > cargo.Hull.Extent + 100 || flight.Control != Activity.Cabin)
                throw new InvalidDataException("Invalid transit.");
            flight.Cargo = cargo;
        }
        if (data.ReturnPort is { } next)
        {
            if (!flight.ValidBerth(next) || (data.Itinerary?.Pending.Length ?? 0) == 0 && (!IsEarth(next) || !IsEarth(data.Target)) || data.Attached.HasValue != data.DepartureTick.HasValue ||
                data.DepartureTick is long due && (next != data.Target || next == data.Attached || due <= data.Tick ||
                    due > data.Tick + (long)flight.Rate * (data.Itinerary?.Stay ?? StopoverSeconds) || due >= World.Duration * (long)flight.Rate))
                throw new InvalidDataException("Invalid return schedule.");
            flight.ReturnPort = next;
            flight.DepartureTick = data.DepartureTick;
        }
        else if (data.DepartureTick.HasValue) throw new InvalidDataException("Missing return berth.");
        flight.Orbit = data.Orbit;
        flight._occupied = data.Occupied ?? [];
        if (flight._occupied.Any(b => !flight.ValidBerth(b) || b == flight.Connected) ||
            flight._occupied.Distinct().Count() != flight._occupied.Length)
            throw new InvalidDataException("Invalid occupied ports.");
        if (data.RequestedDocking)
        {
            if (flight.Blocked(data.Target) || flight.Powered || data.Orbit != null || data.Target.StationId != data.Origin.StationId ||
                flight.Control != Activity.Cabin || flight.Leg is not (StationLeg.Approach or StationLeg.Depart or StationLeg.Climb
                or StationLeg.Transfer or StationLeg.Descend or StationLeg.Rendezvous))
                throw new InvalidDataException("Invalid docking clearance.");
            flight.RequestedDocking = true;
        }
        if (flight.FreeFlight && (flight.Automatic || flight.Route.Length != 0 || flight.Orbit != null ||
            flight.ReturnPort != null || flight.Target != flight.Origin))
            throw new InvalidDataException("Invalid free flight state.");
        if (flight.Orbiting && flight.Orbit == null) throw new InvalidDataException("Missing orbital destination.");
        if (data.Orbit is { } orbit)
        {
            if (data.Format < 4 || !orbit.Valid || flight.FarSide || flight.Attached != null || flight.Review ||
                !flight.Orbiting && flight.Control != Activity.Cabin || flight._relative != null || flight.ReturnPort != null ||
                flight.Route.Length == 0 || flight.Route[^1].Phase != StationLeg.Capture ||
                flight.Orbiting != !flight.Powered || flight.Orbiting && (flight.Automatic || flight.Ship != orbit.At(seconds)) ||
                flight.Route[^1].To != orbit.At(flight.Route[^1].End / (double)flight.Rate))
                throw new InvalidDataException("Invalid orbital destination.");
        }
        if (flight.Cycling && (flight.Profile == null || data.CouplingStart < 0 ||
            data.Tick < data.CouplingStart || data.Tick - data.CouplingStart >= flight.CycleTicks ||
            data.LastCommand != default || flight.Control != Activity.Cabin || flight.Review || flight._relative != null ||
            flight.Closed == flight.Connected || locking && (flight.Automatic || flight.Powered || data.LastContact == null) ||
            unlocking && data.LastContact != null))
            throw new InvalidDataException("Invalid coupling sequence.");
        if (flight.Profile != null && flight.Connected is { } connected)
        {
            var port = flight.Socket(connected).At(SavedStation(connected, seconds, data.Format));
            var cycle = flight.Mechanism;
            if (flight.AtPort(port, cycle.Gap, data.Roll, cycle.Speed) != data.Ship)
                throw new InvalidDataException("Inconsistent receiver pose.");
        }
        if (data.Format < SaveFormat) flight.UpgradeStationFrames(data.Format);
        if (!double.IsFinite(data.FreeDrift.Length) ||
            (data.FlightAssist || data.Stabilizing || data.FreeDrift != default) && (!flight.CanStabilize && !(flight.FreeFlight && flight.Control == Activity.Suit) || flight.Automatic))
            throw new InvalidDataException("Invalid manual flight state.");
        flight.FlightAssist = data.FlightAssist;
        flight.Stabilizing = data.Stabilizing;
        flight._freeDrift = data.FreeDrift;
        flight.Playthrough = data.Playthrough;
        flight.PlaySeconds = data.PlaySeconds;
        flight._pins = ReadPlaces(data.Pins);
        flight._recent = ReadPlaces(data.Recent);
        flight.RestoreSchedule(data.Itinerary);
        flight.RestoreEquipment(data.Field);
        flight.RestoreNews(data.News);
        flight.RestoreTraffic(data.Traffic);
        flight.RestoreScience(data.Science);
        flight._saved = flight.Capture();
        return flight;
    }
}
