// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Prlx.Simulation;

public sealed partial class FreeFlight
{
    // A save contains physical state at one tick. Resume from that tick with a fresh, paused clock.
    private sealed record SaveData(int Format, string ScenarioId, int DataVersion, int Rate, string Frame,
        string ActiveVehicle, string StationId, bool Connected, long Tick, Snapshot State,
        bool Assist, FlightReference Reference, Command LastCommand, Pulse[] Burns);

    private const int SaveFormat = 1;
    private const string VehicleId = "prlx-01", StationId = "leo-01";

    public void Save(string path, FlightReference reference)
    {
        if (Impact != FlightHazard.None) throw new InvalidOperationException("The flight has ended.");
        var data = new SaveData(SaveFormat, Scenario.Id, Scenario.Version, Scenario.Rate, Scenario.Frame,
            VehicleId, StationId, false, Tick, Current, Assist, reference, LastCommand, _burns.ToArray());
        Restore(Scenario, data);
        FlightFile.Write(path, data);
    }

    public static FreeFlight Load(Scenario scenario, string path, out FlightReference reference)
    {
        var data = FlightFile.Read<SaveData>(path);
        var result = Restore(scenario, data);
        reference = data.Reference;
        return result;
    }

    private static FreeFlight Restore(Scenario scenario, SaveData data)
    {
        if (data.Format != SaveFormat || data.ScenarioId != scenario.Id || data.DataVersion != scenario.Version ||
            data.Frame != Scenario.Frame || data.Rate != scenario.Rate || data.ActiveVehicle != VehicleId ||
            data.StationId != StationId || data.Connected || !Enum.IsDefined(data.Reference))
            throw new InvalidDataException("Incompatible flight save.");

        var ship = data.State.Ship;
        double seconds = data.Tick / (double)scenario.Rate;
        var station = scenario.StationAt(seconds);
        var command = data.LastCommand;
        if (data.Tick < 0 || data.Tick > (1L << 52) || data.State.Seconds != seconds ||
            data.State.Station != station || !double.IsFinite(ship.Position.Length) ||
            ship.Position.Length <= scenario.Radius || (ship.Position - station.Position).Length <= StationRadius ||
            !double.IsFinite(ship.Velocity.Length) || !double.IsFinite(ship.Omega.Length) ||
            !(Math.Abs(ship.Attitude.Norm - 1) < 1e-10) ||
            command.Force.Clamp(scenario.Craft.ForceLimit) != command.Force ||
            command.Torque.Clamp(scenario.Craft.TorqueLimit) != command.Torque)
            throw new InvalidDataException("Invalid flight state.");

        var result = new FreeFlight(scenario)
        {
            Tick = data.Tick,
            Current = data.State,
            Assist = data.Assist,
            LastCommand = command
        };
        long end = 0;
        foreach (var burn in data.Burns)
        {
            // The first burn can already be in progress at the saved tick.
            if (burn.From < end || !result.ValidBurn(burn))
                throw new InvalidDataException("Invalid maneuver queue.");
            result._burns.Add(burn);
            end = burn.Until;
        }
        return result;
    }
}

internal static class FlightFile
{
    private static readonly JsonSerializerOptions Options = new()
    {
        IgnoreReadOnlyProperties = true,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true
    };

    internal static void Write<T>(string path, T data)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(file, data, Options);
                file.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    internal static T Read<T>(string path) where T : class
    {
        using var file = File.OpenRead(path);
        try
        {
            return JsonSerializer.Deserialize<T>(file, Options) ?? throw new InvalidDataException("Empty flight save.");
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("Invalid flight save.", ex);
        }
    }
}
