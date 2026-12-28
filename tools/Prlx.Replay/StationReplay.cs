// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.Json.Serialization;
using Prlx.Simulation;

// Inputs contain only commanded actions and intervals. Forecast and flight are separate runs.
internal static class StationReplay
{
    private sealed record Replay(HullType Hull, StationStop[] Stops, PilotInterval[]? Pilot = null);
    private sealed record PilotInterval(long Start, long End, Vec3 Translation, Vec3 Rotation, bool Fine);

    private sealed record Event(TracePoint Point, Body Atlas, Body Zenith);
    private sealed record Comparison(string VehicleId, int Rate, IReadOnlyList<StationPreview> Planned, Event[] Actual);
    public static int Run(string basis, string input, string output)
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            IgnoreReadOnlyProperties = true,
            RespectNullableAnnotations = true,
            RespectRequiredConstructorParameters = true,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            Converters = { new JsonStringEnumConverter() }
        };
        var job = JsonSerializer.Deserialize<Replay>(File.ReadAllText(input), options) ?? throw new InvalidDataException("Empty replay.");
        using var data = JsonDocument.Parse(File.ReadAllBytes(basis));
        FlightSession start = new(Scenario.Read(data.RootElement), job.Hull);
        var prediction = start.PlanItinerary(job.Stops);
        if (prediction.Plan == null || start.StartItinerary(prediction.Plan) is not { } flight)
        {
            Console.Error.WriteLine($"Cannot fly stop {prediction.FailedStop} ({prediction.Issue}).");
            return 1;
        }
        foreach (var run in job.Pilot ?? [])
        {
            var limit = new Vec3(1, 1, 1);
            if (run.Start < flight.Tick || run.End <= run.Start || run.End - run.Start > 1800L * flight.Rate ||
                run.Translation.Clamp(limit) != run.Translation || run.Rotation.Clamp(limit) != run.Rotation)
                throw new InvalidDataException("Invalid input interval.");
            while (flight.Tick < run.Start && flight.Advance(run.Start - flight.Tick) > 0) { }
            if (flight.Tick != run.Start || !flight.LocalGuidance) return 1;
            flight.TakeControl();
            var command = flight.Craft.Input(run.Translation, run.Rotation, run.Fine);
            while (flight.Tick < run.End && flight.Advance(1, command) > 0) { }
            if (flight.Tick != run.End || !flight.ResumeGuidance()) return 1;
        }
        for (int i = 0; i < job.Stops.Length * 220000 && (flight.Attached == null || flight.DepartureTick != null); i++)
            if (flight.Advance(long.MaxValue) == 0) break;
        var result = new Comparison(FlightSession.VehicleId, flight.Rate, prediction.Plan.Legs,
            flight.History.Select(point => new Event(point,
                EarthStations.At(EarthStations.A, point.Tick / (double)flight.Rate),
                EarthStations.At(EarthStations.B, point.Tick / (double)flight.Rate))).ToArray());
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        File.WriteAllText(output, JsonSerializer.Serialize(result, options) + "\n");
        Console.WriteLine($"Recorded {flight.History.Count} events through tick {flight.Tick}.");
        return flight.Attached == job.Stops[^1].Destination &&
            flight.History.Count(e => e.Leg == StationLeg.Docked) == job.Stops.Length ? 0 : 1;
    }
}
