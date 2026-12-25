// SPDX-License-Identifier: MIT
using System.Text.Json.Nodes;
using Xunit;

namespace Prlx.Simulation.Tests;

public class NetworkTests
{
    [Fact]
    public void KeyedSitesAreIndependentOfVisitOrderAndKeepCatalogMass()
    {
        var worlds = new Voyage(seed: 47);
        var other = new Voyage(seed: 47);
        var first = Network.Systems.Select(worlds.Site).ToArray();
        foreach (var id in Network.Systems.Reverse())
            Assert.Equal(first.Single(s => s.Id == id), other.Site(id));
        var cnc = worlds.Site(75732);
        Assert.Equal(7.99 * LunarSystem.EarthGM, cnc.GM);
        Assert.Equal(1.875 * LunarSystem.EarthRadius, cnc.Radius);
        Assert.Equal(cnc.GM, Network.Generate(75732, 99).GM);
        Assert.NotEqual(cnc.OrbitRadius, Network.Generate(75732, 99).OrbitRadius);
        Assert.NotEqual(worlds.Site(61421).Radius, Network.Generate(61421, 99).Radius);
        foreach (var site in first.Skip(1))
        {
            Assert.True(site.OrbitRadius > site.Radius);
            Assert.DoesNotContain(Star.From(site.Parsecs), s => s.Hd == site.Id);
            Assert.Contains(Star.From(site.Parsecs), s => s.Name == "Sol");
        }
    }

    [Fact]
    public void RetainSurveysAndInvestigateEverySystem()
    {
        string path = Path.GetTempFileName();
        try
        {
            var f = PassageTests.Encounter();
            Assert.False(f.Select(1));
            foreach (int id in new[] { 128620, 75732, 172167, 61421, 0 })
            {
                if (f.Link == null) Assert.True(f.Inspect());
                for (int i = 0; i < 4 && f.Link!.To != id; i++) Assert.True(f.Select(1));
                Assert.Equal(id, f.Link!.To);
                Assert.True(f.Toggle());
                Assert.False(f.Select(-1));
                Assert.True(f.Depart());
                for (int i = 0; i < 1830; i++) f.Step();
                Assert.True(f.Occupied);
                f.Save(path);
                var resumed = Voyage.Load(path);
                Assert.Equal(f.Site(id), resumed.Site(id));
                for (int i = 0; i < 600; i++)
                {
                    f.Step(); resumed.Step();
                    Assert.Equal(f.Tick, resumed.Tick);
                    Assert.Equal(f.CurrentId, resumed.CurrentId);
                    Assert.Equal(f.Link, resumed.Link);
                    Assert.Equal(f.Ship, resumed.Ship);
                    Assert.Equal(f.Last, resumed.Last);
                }
                f = resumed;
                PassageTests.Finish(f);
                Assert.Equal(id, f.CurrentId);
            }
            Assert.Equal(6, f.Visits.Count);
            Assert.Equal(5, f.Profiles.Count);
            Assert.Equal(2, f.Records.Count);
            var baseline = f.Profiles[0];
            foreach (var observation in f.Profiles.Skip(1))
            {
                Assert.NotEqual(baseline.Depth, observation.Depth);
                Assert.Equal(3, baseline.CommonGrooves(observation));
            }
            Assert.True(f.Inspect());
            Assert.Equal(baseline.Depth, f.Profiles[^1].Depth);
            f.Save(path);
            var data = JsonNode.Parse(File.ReadAllText(path))!;
            data["Archive"]!["Generator"] = 999;
            File.WriteAllText(path, data.ToJsonString());
            Assert.Throws<InvalidDataException>(() => Voyage.Load(path));
            Assert.Equal(6, f.Profiles.Count);
        }
        finally { File.Delete(path); }
    }
}
