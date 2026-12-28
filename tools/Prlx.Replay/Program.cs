// SPDX-License-Identifier: MIT
using System.Text.Json;
using Prlx.Simulation;

if (args is ["--itinerary", var basis, var input, var output])
    return StationReplay.Run(basis, input, output);

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: Prlx.Replay [--itinerary] SCENARIO.json [ITINERARY.json] TRACE.json");
    return 2;
}

using var document = JsonDocument.Parse(File.ReadAllBytes(args[0]));
Scenario scenario = Scenario.Read(document.RootElement);
var scripts = Scenario.ReadReplays(document.RootElement, out long horizon);
Body orbit = scenario.Station;
for (long i = 0; i < 3600L * scenario.Rate; i++)
    orbit = Flight.Coast(orbit, scenario.Mu, scenario.StepSeconds);

var runs = new Dictionary<string, object>();
foreach (var (name, pulses) in scripts)
{
    var exercise = new Exercise(scenario);
    exercise.Start();
    while (exercise.Tick < horizon && exercise.LastContact is null)
    {
        var pulse = pulses.FirstOrDefault(p => p.From <= exercise.Tick && exercise.Tick < p.Until);
        exercise.Step(pulse.Command);
    }
    if (exercise.LastContact is not Contact contact)
    {
        Console.Error.WriteLine($"Replay {name} timed out after {horizon} ticks.");
        return 1;
    }
    runs.Add(name, new
    {
        result = contact.Result.ToString(),
        time_s = contact.Seconds,
        lateral_m = contact.Readings.Lateral,
        closing_m_s = contact.Readings.Closing,
        lateral_speed_m_s = contact.Readings.Drift
    });
}

static double[] Components(Vec3 v) => [v.X, v.Y, v.Z];
var trace = new
{
    scenario = scenario.Id,
    version = scenario.Version,
    orbit_3600s = new { position_m = Components(orbit.Position), velocity_m_s = Components(orbit.Velocity) },
    replays = runs
};
Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(args[1]))!);
File.WriteAllText(args[1], JsonSerializer.Serialize(trace, new JsonSerializerOptions { WriteIndented = true }) + "\n");
return 0;
