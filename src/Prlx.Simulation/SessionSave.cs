// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public sealed partial class FlightSession
{
    private sealed record SaveData(int Format, string Vehicle, long Tick, Body Ship, Berth? Attached,
        Berth Origin, Berth Target, bool Cleared, StationLeg Leg, bool Automatic, bool StopBeforeDocking,
        Command LastCommand, Contact? LastContact);

    public void Save(string path)
    {
        if (Failed) throw new InvalidOperationException("Cannot save a failed flight.");
        var data = new SaveData(1, VehicleId, Tick, Ship, Attached, _origin, Target, _cleared,
            Leg, Automatic, StopBeforeDocking, LastCommand, LastContact);
        Restore(_basis, data);
        FlightFile.Write(path, data);
    }

    public static FlightSession Load(Scenario basis, string path) =>
        Restore(basis, FlightFile.Read<SaveData>(path));

    private static FlightSession Restore(Scenario basis, SaveData data)
    {
        if (data.Format != 1 || data.Vehicle != VehicleId || data.Tick is < 0 or > (1L << 52) ||
            !data.Origin.Valid || !data.Target.Valid || !Enum.IsDefined(data.Leg) ||
            data.Leg is StationLeg.Impact or StationLeg.Rejected ||
            data.Attached.HasValue != (data.Leg == StationLeg.Docked) ||
            !Frames.Valid(data.Ship) || data.Ship.Position.Length <= LunarSystem.EarthRadius ||
            data.LastCommand.Force.Clamp(basis.Craft.ForceLimit) != data.LastCommand.Force ||
            data.LastCommand.Torque.Clamp(basis.Craft.TorqueLimit) != data.LastCommand.Torque)
            throw new InvalidDataException("Invalid Earth flight.");

        double seconds = data.Tick / (double)basis.Rate;
        if (data.Attached is { } berth)
        {
            if (!berth.Valid || data.Automatic || data.LastCommand != default ||
                data.Ship.Omega != default || data.Ship.Velocity != berth.At(seconds).Velocity ||
                (basis.ShipPort.At(data.Ship).Point - berth.At(seconds).Point).Length > 1e-6)
                throw new InvalidDataException("Inconsistent berth attachment.");
            var pose = berth.At(seconds).Measure(basis.ShipPort.At(data.Ship));
            if (basis.Limits.CheckAlignment(pose) != ContactResult.Captured)
                throw new InvalidDataException("Inconsistent berth alignment.");
        }
        if (data.LastContact is { } hit && (data.Attached == null || hit.Seconds < 0 ||
            hit.Seconds > seconds || hit.Result != ContactResult.Captured || basis.Limits.Check(hit.Readings) != hit.Result))
            throw new InvalidDataException("Invalid contact record.");

        var flight = new FlightSession(basis);
        flight.Select(data.Target);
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
        return flight;
    }
}
