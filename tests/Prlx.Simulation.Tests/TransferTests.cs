// SPDX-License-Identifier: MIT
using System.Text.Json;
using Xunit;
using Xunit.Abstractions;

namespace Prlx.Simulation.Tests;

public class TransferTests(ITestOutputHelper log)
{
    internal static readonly Scenario Basis = Scenario.Read(JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "m1.json"))));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void TransferAndManualDocking(int window)
    {
        var mission = new LunarTransfer(Basis);
        mission.Select(window);
        mission.Release();
        var samples = JsonSerializer.Deserialize<double[][][]>(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "m3-flight-check.json")))![window];
        int sample = 0;
        double min = double.MaxValue, positionError = 0, speedError = 0;
        while (mission.Phase != TransferPhase.Approach && !mission.Finished)
        {
            if (mission.Waiting) mission.Confirm();
            mission.Step();
            var cmd = mission.LastCommand;
            if (cmd.Force != cmd.Force.Clamp(mission.Drive.ForceLimit) || cmd.Torque != cmd.Torque.Clamp(mission.Drive.TorqueLimit))
                Assert.Fail("Exceeded drive limits.");
            if (mission.Tick % 120 != 0) continue;
            if (sample < samples.Length && mission.Seconds == samples[sample][0])
            {
                var row = samples[sample++];
                positionError = Math.Max(positionError, (mission.Ship.Position - new Vec3(row[1], row[2], row[3])).Length);
                speedError = Math.Max(speedError, (mission.Ship.Velocity - new Vec3(row[4], row[5], row[6])).Length);
            }
            var moon = LunarSystem.At(mission.Seconds);
            min = Math.Min(min, (mission.Ship.Position - moon.Moon).Length - LunarSystem.MoonRadius);
            Assert.True(mission.Ship.Position.Length > LunarSystem.EarthRadius);
        }
        log.WriteLine($"Reference difference: {positionError:R} m, {speedError:R} m/s.");
        Assert.Equal(7, sample);
        Assert.InRange(positionError, 0, 0.01);
        Assert.InRange(speedError, 0, 0.00001);
        var state = mission.Current;
        var target = state.Measure(Basis);
        var sky = LunarSystem.At(state.Seconds);
        var dv = state.Ship.Velocity - sky.MoonVelocity;
        double energy = dv.Dot(dv) / 2 - LunarSystem.MoonGM / (state.Ship.Position - sky.Moon).Length;
        log.WriteLine($"t={state.Seconds} s, minimum altitude={min:R} m, energy={energy:R} J/kg, {target}");
        Assert.Equal(TransferPhase.Approach, mission.Phase);
        Assert.True(energy < 0);
        Assert.InRange(min, 99000, 101000);
        Assert.InRange(target.Gap, 14.9, 15.1);
        Assert.InRange(target.Lateral, 0, 0.1);
        Assert.InRange(target.Drift, 0, 0.001);
        for (int i = 0; i < 14000 && mission.Phase == TransferPhase.Approach; i++)
            mission.Step(i < 42 ? Basis.Craft.Input(-Vec3.Back, default, false) : default);
        log.WriteLine($"End: {mission.Contact}, {mission.Current.Measure(Basis)}");
        Assert.Equal(TransferPhase.Joined, mission.Phase);
        for (int i = 0; i < 600; i++) mission.Step();
        Assert.InRange(Math.Abs(mission.Current.Measure(Basis).Gap), 0, 1e-6);
    }

    [Fact]
    public async Task DecisionsAndReplay()
    {
        string path = Path.GetTempFileName();
        try
        {
            var flight = new LunarTransfer(Basis);
            var clock = new TransferClock(flight);
            void Run(LunarTransfer ship, TransferClock timer, TransferPhase expected)
            {
                for (int i = 0; i < 10000 && !ship.Waiting && !timer.Paused && !ship.Finished; i++)
                    timer.Advance(0.1);
                var stopped = ship.Current;
                timer.Advance(1);
                Assert.Equal(stopped, ship.Current);
                Assert.Equal(expected, ship.Phase);
            }

            flight.Release();
            Run(flight, clock, TransferPhase.Plan);
            var before = flight.Current;
            var preview = await flight.Predict();
            Assert.Equal(before, flight.Current);
            for (int hour = 12; hour < 70; hour += 12)
                Assert.Contains(preview.Path, point => point.Seconds == hour * 3600);
            Assert.InRange(preview.StationDistance, 26.9, 27.1);
            Assert.InRange(preview.RelativeSpeed, 0, 0.001);
            Assert.InRange(preview.MinimumAltitude, 99000, 101000);
            flight.Confirm();
            for (int i = 0; i < 300 && !flight.Cruising; i++) clock.Advance(0.1);
            Assert.True(flight.Cruising);
            for (int i = 0; i < 4; i++) clock.ChangeSpeed(false);
            for (int i = 0; i < 15; i++) clock.Advance(0.1);
            Assert.Equal(281, flight.Seconds);
            Assert.Equal(280.5, clock.Display.Seconds);
            for (int i = 0; i < 4; i++) clock.ChangeSpeed(true);
            flight.ToggleLookBack();
            clock.Advance(0.1);
            Assert.True((-flight.Ship.Position.Unit()).Dot(flight.Ship.Attitude.Apply(-Vec3.Back)) > 0.999);
            Run(flight, clock, TransferPhase.Correct);
            flight.Save(path);
            var omitted = LunarTransfer.Load(Basis, path);
            Assert.Equal(flight.Current, omitted.Current);
            omitted.SkipCorrection();
            var missed = new TransferClock(omitted);
            for (int i = 0; i < 1000 && !omitted.Finished; i++)
            {
                if (omitted.Waiting) omitted.Confirm();
                missed.Advance(0.1);
            }
            log.WriteLine($"Without trim: {omitted.Phase} at {omitted.Seconds} s. Station range {(omitted.Ship.Position - omitted.Station.Position).Length} m.");
            Assert.True(omitted.Phase is TransferPhase.Missed or TransferPhase.Impact);
            var copy = LunarTransfer.Load(Basis, path);
            flight.Confirm();
            copy.Confirm();
            for (int i = 0; i < 600; i++)
            {
                flight.Step();
                copy.Step();
                Assert.Equal(flight.Current, copy.Current);
                Assert.Equal(flight.LastCommand, copy.LastCommand);
            }
            var slower = new TransferClock(copy);
            slower.ChangeSpeed(false);
            Assert.Equal(1000, slower.CruiseSpeed);
            foreach (var (craft, timer) in new[] { (flight, clock), (copy, slower) })
            {
                Run(craft, timer, TransferPhase.Brake);
                craft.Confirm();
                Run(craft, timer, TransferPhase.Approach);
                Assert.True(timer.Paused);
                Assert.Equal(1, timer.Speed);
            }
            Assert.Equal(flight.Current, copy.Current);
            for (int i = 0; i < 2000 && !copy.Finished; i++)
                copy.Step(Basis.Craft.Input(-Vec3.Back, default, false));
            Assert.Equal(TransferPhase.Rejected, copy.Phase);
            Assert.True(copy.Contact!.Value.Result.HasFlag(ContactResult.TooFast));
            flight.ToggleAutopilot();
            for (int i = 0; i < 20000 && flight.Phase == TransferPhase.Approach; i++) flight.Step();
            Assert.Equal(TransferPhase.Joined, flight.Phase);
            flight.Save(path);
            Assert.Equal(flight.Current, LunarTransfer.Load(Basis, path).Current);
            File.WriteAllText(path, File.ReadAllText(path).Replace("\"Window\": 1", "\"Window\": -1"));
            Assert.Throws<InvalidDataException>(() => LunarTransfer.Load(Basis, path));
            File.WriteAllText(path, "{");
            Assert.Throws<InvalidDataException>(() => LunarTransfer.Load(Basis, path));
        }
        finally { File.Delete(path); }
    }
}
