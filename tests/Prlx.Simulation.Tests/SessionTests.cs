// SPDX-License-Identifier: MIT
using System.Text.Json;
using Xunit;

namespace Prlx.Simulation.Tests;

public class SessionTests
{
    private static readonly Scenario Basis = Scenario.Read(JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "m1.json"))));

    [Fact]
    public void ThirtySlotsAndCheckpointAreIndependent()
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            var slots = new SaveSlots(folder.FullName, Basis);
            Assert.EndsWith("earth.json", slots.FileName(1));
            Assert.Throws<ArgumentOutOfRangeException>(() => slots.FileName(31));
            var f = new FlightSession(Basis, 7);
            Assert.True(f.HasChanges);
            for (int i = 0; i <= 30; i++)
            {
                f.AddPlayTime(1.5);
                f.Advance(12000);
                Assert.True(f.HasChanges);
                f.Save(slots.FileName(i));
                Assert.False(f.HasChanges);
            }
            Assert.Equal(31, slots.Read().Count());
            foreach (var item in slots.Read())
            {
                var game = Assert.IsType<FlightSession>(item.Game);
                Assert.Equal(7, game.Playthrough);
                Assert.Equal((item.Slot + 1) * 1.5, game.PlaySeconds);
                Assert.Equal((item.Slot + 1) * 12000, game.Tick);
                Assert.False(game.HasChanges);
                Assert.True(game.Select(new(World.Mars, 1)));
                Assert.True(game.HasChanges);
            }
            File.WriteAllText(slots.FileName(2), "{");
            Assert.Null(slots.Read().Single(x => x.Slot == 2).Game);
            Assert.Equal(30, slots.Read().Count(x => x.Game != null));
        }
        finally { folder.Delete(true); }
    }

    private static FlightSession Reload(FlightSession flight)
    {
        string path = Path.GetTempFileName();
        try
        {
            flight.Save(path);
            return FlightSession.Load(Basis, path);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(PlayerAffiliation.Esa)]
    [InlineData(PlayerAffiliation.Nasa)]
    [InlineData(PlayerAffiliation.Polsa)]
    [InlineData(PlayerAffiliation.Asterion)]
    [InlineData(PlayerAffiliation.Tethys)]
    [InlineData(PlayerAffiliation.Independent)]
    public void AffiliationIsIndependentOfHullAndPersists(PlayerAffiliation affiliation)
    {
        foreach (var hull in Enum.GetValues<HullType>().Where(h => h != HullType.Legacy))
        {
            var f = new FlightSession(Basis, hull, 3, affiliation);
            var baseline = new FlightSession(Basis, hull, 3);
            Assert.Equal(baseline.Ship, f.Ship);
            Assert.Equal(baseline.Craft, f.Craft);
            Assert.Equal(affiliation, f.CopyForPlanning().Affiliation);
            var copy = Reload(f);
            Assert.Equal(hull, copy.Hull);
            Assert.Equal(3, copy.Playthrough);
            Assert.Equal(affiliation, copy.Affiliation);
            Assert.False(copy.HasChanges);
            Assert.Equal(f.Ship, copy.Ship);
        }
    }

    [Fact]
    public void MissingAffiliationPreservesLegacyAndUnknownValueIsRejected()
    {
        string path = Path.GetTempFileName();
        try
        {
            var f = new FlightSession(Basis, HullType.Gemini, 4);
            f.Save(path);
            var data = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(path))!.AsObject();
            Assert.True(data.Remove("Affiliation"));
            File.WriteAllText(path, data.ToJsonString());
            var legacy = FlightSession.Load(Basis, path);
            Assert.Equal(PlayerAffiliation.Legacy, legacy.Affiliation);
            Assert.Equal(f.Hull, legacy.Hull);
            Assert.Equal(f.Playthrough, legacy.Playthrough);
            Assert.Equal(f.Ship, legacy.Ship);
            data["Affiliation"] = 999;
            File.WriteAllText(path, data.ToJsonString());
            Assert.Throws<InvalidDataException>(() => FlightSession.Load(Basis, path));
            Assert.Throws<ArgumentOutOfRangeException>(() => new FlightSession(Basis, HullType.Kepler, 1, (PlayerAffiliation)999));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void DockedSelectionAndTimeSurviveRestart()
    {
        var f = new FlightSession(Basis);
        var start = f.Ship;
        Assert.Equal(13, EarthStations.Berths.Distinct().Count());
        Assert.False(f.Select(new(EarthStations.B, 2)));
        Assert.True(f.Select(EarthStations.Outpost));
        for (int i = 0; i < 1200; i++) f.Step();
        f = Reload(f);
        Assert.Equal(1200, f.Tick);
        Assert.Equal(EarthStations.Home, f.Attached);
        Assert.Equal(EarthStations.Outpost, f.Target);
        Assert.True((f.Ship.Position - start.Position).Length > 76000);
        Assert.InRange((f.Ship.Position - EarthStations.Home.StationAt(f.Seconds).Position).Length, 109.17, 109.19);
        Assert.InRange((EarthStations.Home.StationAt(f.Seconds).Position - f.Current.Station.Position).Length, 9999.99, 10000);
        Assert.InRange((f.Ship.Velocity - f.Current.Station.Velocity).Length, 11.30, 11.32);
        Assert.True(f.Release());
        Assert.InRange((f.Ship.Velocity - EarthStations.Home.At(f.Seconds).Velocity).Length, .399999, .400001);
        Assert.False(f.Release());
    }

    private static void Fly(FlightSession f, Berth port)
    {
        long start = f.Tick;
        Assert.True(f.Select(port));
        var preview = f.Preview(port);
        Assert.Equal(start, f.Tick);
        Assert.NotNull(f.Attached);
        Assert.True(f.Release(true));
        while (f.Attached == null && !f.Failed && f.Tick < start + 1800 * f.Rate)
        {
            f.Step();
            Assert.True(f.LastCommand.Force == f.LastCommand.Force.Clamp(f.Craft.ForceLimit));
            Assert.True(f.LastCommand.Torque == f.LastCommand.Torque.Clamp(f.Craft.TorqueLimit));
        }
        Assert.True(f.Attached == port, $"{port} after {f.Seconds} s at {f.Leg}, distance {f.Distance}, {f.Approach}");
        Assert.NotNull(preview);
        Assert.Equal(preview.ArrivalTick, f.Tick);
        Assert.Equal(ContactResult.Captured, f.LastContact!.Value.Result);
        Assert.InRange(f.Distance, 0, 1e-6);
    }

    [Fact]
    public void AutomaticRoundTripAndBerthChange()
    {
        var f = new FlightSession(Basis);
        Fly(f, EarthStations.Outpost);
        f = Reload(f);
        Fly(f, new(EarthStations.A, 8));
        f = Reload(f);
        Fly(f, new(EarthStations.A, 12));
    }

    [Fact]
    public void DelayedDepartureAndEveryTower()
    {
        var f = new FlightSession(Basis);
        for (int i = 0; i < 2200 * f.Rate; i++) f.Step();
        foreach (var target in EarthStations.Berths.Reverse())
        {
            Assert.True(f.Select(target));
            Assert.True(f.Release(true));
            Assert.False(f.Select(EarthStations.Home));
            long end = f.Tick + 1800 * f.Rate;
            while (f.Attached == null && !f.Failed && f.Tick < end) f.Step();
            Assert.Equal(target, f.Attached);
            Assert.Equal(ContactResult.Captured, f.LastContact!.Value.Result);
        }
    }

    [Fact]
    public void ExcessiveClosingSpeedCannotLatch()
    {
        var f = new FlightSession(Basis);
        Assert.True(f.Select(EarthStations.Home));
        Assert.False(f.Release(true));
        Assert.True(f.Release());
        for (int i = 0; i < 5 * f.Rate; i++) f.Step();
        for (int i = 0; i < 6 * f.Rate; i++) f.Step(f.Craft.Input(-Vec3.Back, default, false));
        Assert.Equal(StationLeg.Rejected, f.Leg);
        Assert.True(f.LastContact!.Value.Result.HasFlag(ContactResult.TooFast));
        Assert.Null(f.Attached);
    }

    [Fact]
    public void MidflightReloadHoldAndManualTakeover()
    {
        var f = new FlightSession(Basis);
        Assert.True(f.Release(true, true));
        for (int i = 0; i < 15000; i++) f.Step();
        var copy = Reload(f);
        for (int i = 0; i < 600; i++)
        {
            f.Step();
            copy.Step();
            Assert.Equal(f.Current, copy.Current);
            Assert.Equal(f.LastCommand, copy.LastCommand);
        }
        for (int i = 0; i < 1800 * f.Rate && f.Leg != StationLeg.Hold; i++) f.Step();
        Assert.Equal(StationLeg.Hold, f.Leg);
        for (int i = 0; i < 1200; i++) f.Step();
        Assert.InRange(f.Approach.Gap, 19.99, 20.01);
        var manual = f.Craft.Input(Vec3.Right, default, true);
        f.Step(manual);
        Assert.False(f.Automatic);
        Assert.Equal(manual, f.LastCommand);
        Assert.True(f.ResumeGuidance());
        for (int i = 0; i < 120 * f.Rate; i++) f.Step();
        Assert.Equal(EarthStations.Outpost, f.Attached);
    }

    [Fact]
    public void InvalidSavedTargetCannotReplaceFlight()
    {
        var f = new FlightSession(Basis);
        string file = Path.GetTempFileName();
        try
        {
            f.Save(file);
            File.WriteAllText(file, File.ReadAllText(file).Replace(EarthStations.B, "unknown"));
            Assert.Throws<InvalidDataException>(() => FlightSession.Load(Basis, file));
            Assert.Equal(EarthStations.Home, f.Attached);
        }
        finally { File.Delete(file); }
    }
}
