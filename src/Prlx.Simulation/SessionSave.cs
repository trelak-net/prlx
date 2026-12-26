// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public sealed partial class FlightSession
{
    private sealed record Operations(Activity Control, Body Pilot, bool Assist, bool Returning, Rotation Site, double Epoch);
    private sealed record Journey(Arc[] Arcs, int Index, Body? Relative, bool Review, bool ReviewCapture,
        int Altitude, int Duration, bool FarSide, LogEntry[] Log);
    private sealed record SaveData(int Format, string Vehicle, long Tick, Body Ship, Berth? Attached,
        Berth Origin, Berth Target, bool Cleared, StationLeg Leg, bool Automatic, bool StopBeforeDocking,
        Command LastCommand, Contact? LastContact, Journey? Journey = null, Operations? Operations = null, Berth? Closed = null, CargoTransit? Cargo = null, Berth? ReturnPort = null, long? DepartureTick = null,
        int Playthrough = 1, double PlaySeconds = 0, CatalogOrbit? Orbit = null);

    private SaveData? _saved;
    public bool HasChanges => _saved != Capture();
    public int Playthrough { get; private set; } = 1;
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

    private SaveData Capture() => new(4, VehicleId, Tick, Ship, Attached, _origin, Target, _cleared,
            Leg, Automatic, StopBeforeDocking, LastCommand, LastContact, new Journey(Route, ArcIndex, _relative, Review, ReviewCapture,
            OrbitOffsetKm, DurationPercent, FarSide, _log), new Operations(Control, Pilot, Assist, Returning, _site, _siteTime), Closed, Cargo, ReturnPort, DepartureTick, Playthrough, PlaySeconds, Orbit);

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
        if (data.Playthrough <= 0 || data.PlaySeconds < 0 || !double.IsFinite(data.PlaySeconds) || data.Format is not (1 or 2 or 3 or 4) || (data.Format >= 2 && data.Journey == null) || data.Vehicle != VehicleId || data.Tick is < 0 or > (120L * World.Duration) ||
            !data.Origin.Valid || !data.Target.Valid || !Enum.IsDefined(data.Leg) ||
            data.Leg is StationLeg.Impact or StationLeg.Rejected ||
            data.Attached.HasValue != (data.Leg == StationLeg.Docked) ||
            !Frames.Valid(data.Ship) || data.Ship.Position.Length <= LunarSystem.EarthRadius ||
            data.LastCommand.Force.Length > DriveAcceleration * basis.Craft.Mass ||
            data.LastCommand.Torque.Clamp(basis.Craft.TorqueLimit) != data.LastCommand.Torque)
            throw new InvalidDataException("Invalid Earth flight.");

        double seconds = data.Tick / (double)basis.Rate;
        var flight = new FlightSession(basis);
        if (data.Attached is { } berth)
        {
            if (!berth.Valid || data.Automatic || data.LastCommand != default)
                throw new InvalidDataException("Inconsistent berth attachment.");
            bool legacy = data.Format < 3 && berth.StationId == World.Moon;
            var station = berth.StationAt(seconds);
            if (legacy) station = station with { Attitude = Frames.Look(-TransferPlan.Pole, Vec3.Up), Omega = default };
            var port = berth.Port.At(station);
            var shipPort = basis.ShipPort.At(data.Ship);
            if ((port.Spin - shipPort.Spin).Length > 1e-12 || (shipPort.Velocity - port.Velocity).Length > 1e-9 ||
                (shipPort.Point - port.Point).Length > Math.Max(1e-6, data.Ship.Position.Length * 5e-16))
                throw new InvalidDataException("Inconsistent berth attachment.");
            var pose = port.Measure(shipPort);
            if (legacy) data = data with { Ship = flight.AtBerth(berth, seconds) };
            if (basis.Limits.CheckAlignment(pose) != ContactResult.Captured)
                throw new InvalidDataException("Inconsistent berth alignment.");
        }
        if (data.LastContact is { } hit && (data.Attached == null || hit.Seconds < 0 ||
            hit.Seconds > seconds || hit.Result != ContactResult.Captured || basis.Limits.Check(hit.Readings) != hit.Result))
            throw new InvalidDataException("Invalid contact record.");

        flight.Target = data.Target;
        flight._destination = basis with { StationPort = data.Target.Port };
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
                if (data.Tick < a.Start || data.Tick >= a.End || data.Attached != null || !data.Automatic ||
                    (!j.Review && data.Leg != a.Phase)) throw new InvalidDataException("Invalid flight phase.");
            }
            else if (j.Review) throw new InvalidDataException("Invalid review.");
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
                op.Control == Activity.Suit && data.Attached == null)
                throw new InvalidDataException("Invalid pilot state.");
            flight.Control = op.Control;
            flight.Pilot = op.Pilot;
            flight.Assist = op.Assist;
            flight.Returning = op.Returning;
            flight._site = op.Site;
            flight._siteTime = op.Epoch;
        }
        if (data.Closed is { } closed && (!closed.Valid || data.Attached == closed))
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
            if (!next.Valid || !IsEarth(next) || !IsEarth(data.Target) || data.Attached.HasValue != data.DepartureTick.HasValue ||
                data.DepartureTick is long due && (next != data.Target || next == data.Attached || due <= data.Tick ||
                    due > data.Tick + (long)flight.Rate * StopoverSeconds || due >= World.Duration * (long)flight.Rate))
                throw new InvalidDataException("Invalid return schedule.");
            flight.ReturnPort = next;
            flight.DepartureTick = data.DepartureTick;
        }
        else if (data.DepartureTick.HasValue) throw new InvalidDataException("Missing return berth.");
        flight.Orbit = data.Orbit;
        if (flight.Orbiting && flight.Orbit == null) throw new InvalidDataException("Missing orbital destination.");
        if (data.Orbit is { } orbit)
        {
            if (data.Format < 4 || !orbit.Valid || flight.FarSide || flight.Attached != null || flight.Review ||
                flight.Control != Activity.Cabin || flight._relative != null || flight.ReturnPort != null ||
                flight.Route.Length == 0 || flight.Route[^1].Phase != StationLeg.Capture ||
                flight.Orbiting != !flight.Powered || flight.Orbiting && (flight.Automatic || flight.Ship != orbit.At(seconds)) ||
                flight.Route[^1].To != orbit.At(flight.Route[^1].End / (double)flight.Rate))
                throw new InvalidDataException("Invalid orbital destination.");
        }
        flight.Playthrough = data.Playthrough;
        flight.PlaySeconds = data.PlaySeconds;
        flight._saved = flight.Capture();
        return flight;
    }
}
