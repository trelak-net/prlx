// SPDX-License-Identifier: MIT
using System.Text.Json.Nodes;
using Xunit;
using static Prlx.Simulation.Tests.FreeFlightTests;

namespace Prlx.Simulation.Tests;

public sealed class FlightSaveTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("prlx-flight-");
    private string Filename => Path.Combine(_directory.FullName, "flight.json");
    public void Dispose() => _directory.Delete(recursive: true);

    [Theory]
    [InlineData(120, false)]
    [InlineData(300, true)]
    public void ReloadBeforeOrDuringBurnReproducesNext600Ticks(int tick, bool assist)
    {
        var original = new FreeFlight(Case) { Assist = assist };
        Assert.True(original.Schedule(Burn(8, 1)));
        Assert.True(original.Schedule(Burn(2, 2)));
        for (int i = 0; i < tick; i++)
            original.Step(Case.Craft.Input(default, Vec3.Up, true));
        original.Save(Filename, FlightReference.Station);
        var loaded = FreeFlight.Load(Case, Filename, out var reference);
        Assert.Equal(FlightReference.Station, reference);
        Assert.Equal(assist, loaded.Assist);
        Assert.Equal(tick, loaded.Tick);
        Assert.Equal(original.Current, loaded.Current);
        Assert.Equal(original.LastCommand, loaded.LastCommand);
        Assert.Equal(original.Burns.ToArray(), loaded.Burns.ToArray());
        for (int i = 0; i < 600; i++)
        {
            original.Step();
            loaded.Step();
            Assert.Equal(original.Current, loaded.Current);
            Assert.Equal(original.LastCommand, loaded.LastCommand);
        }
        Assert.Equal(Burn(8, 1), Assert.Single(loaded.Burns));
    }

    [Fact]
    public void FailedSaveAndFailedLoadLeaveTheGoodSaveIntact()
    {
        var flight = new FreeFlight(Case);
        flight.Save(Filename, FlightReference.Earth);
        flight.Step();
        flight.Save(Filename, FlightReference.Station);
        var saved = File.ReadAllBytes(Filename);
        Assert.Throws<InvalidDataException>(() => flight.Save(Filename, (FlightReference)15));
        Assert.Throws<InvalidDataException>(() => FreeFlight.Load(Case with { Version = 2 }, Filename, out _));
        Assert.Equal(saved, File.ReadAllBytes(Filename));
        Assert.Equal(flight.Current, FreeFlight.Load(Case, Filename, out _).Current);
        Assert.Single(_directory.GetFiles());
    }

    [Theory]
    [InlineData("Frame", "\"unknown\"")]
    [InlineData("Tick", "-1")]
    [InlineData("Connected", "true")]
    [InlineData("ActiveVehicle", "\"other\"")]
    [InlineData("Burns", "null")]
    [InlineData("State", "{}")]
    [InlineData("Format", "999")]
    public void RejectsMismatchedOrIncompleteSaves(string field, string value)
    {
        var flight = new FreeFlight(Case);
        flight.Save(Filename, FlightReference.Earth);
        var node = JsonNode.Parse(File.ReadAllText(Filename))!;
        node[field] = JsonNode.Parse(value);
        File.WriteAllText(Filename, node.ToJsonString());
        Assert.Throws<InvalidDataException>(() => FreeFlight.Load(Case, Filename, out _));
    }

    [Fact]
    public void RejectsOverlappingBurns()
    {
        var flight = new FreeFlight(Case);
        Assert.True(flight.Schedule(Burn(2, 2)));
        flight.Save(Filename, FlightReference.Earth);
        var node = JsonNode.Parse(File.ReadAllText(Filename))!;
        var burns = node["Burns"]!.AsArray();
        burns.Add(burns[0]!.DeepClone());
        File.WriteAllText(Filename, node.ToJsonString());
        Assert.Throws<InvalidDataException>(() => FreeFlight.Load(Case, Filename, out _));
    }
}
