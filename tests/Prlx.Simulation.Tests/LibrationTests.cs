// SPDX-License-Identifier: MIT
using System.Text.Json;
using Prlx.Simulation;
using Xunit;

namespace Prlx.Simulation.Tests;

public class LibrationTests
{
    private static readonly Scenario Basis = Scenario.Read(JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "m1.json"))));

    [Fact]
    public void RotatingRegionsAndProjectedBaseline()
    {
        foreach (var pair in LibrationPair.All)
        {
            Assert.True(pair.TriangularStable);
            Assert.InRange(pair.Coordinates(1).X, .5, 1);
            Assert.InRange(pair.Coordinates(2).X, 1, 1.5);
            Assert.InRange(pair.Coordinates(3).X, -1.1, -.9);
            foreach (int i in new[] { 1, 2, 3 })
            {
                double x = pair.Coordinates(i).X;
                double mu = pair.MassFraction;
                var balance = x - mu - (1 - mu) * x / Math.Pow(Math.Abs(x), 3) - mu * (x - 1) / Math.Pow(Math.Abs(x - 1), 3);
                Assert.InRange(Math.Abs(balance), 0, 1e-12);
            }
            var baseline = (pair.Coordinates(4) - pair.Coordinates(5)) * World.Au;
            Assert.Equal(0, baseline.Cross(Vec3.Up).Length);
            Assert.InRange(baseline.Cross(Vec3.Right).Length / 1e9, 259.10, 259.12);
            var position = pair.At(2, 250000);
            var average = (pair.At(2, 250002).Position - pair.At(2, 249998).Position) / 4;
            Assert.InRange((position.Velocity - average).Length, 0, .05);
        }
    }

    [Theory]
    [InlineData("se")]
    [InlineData("em")]
    [InlineData("sm")]
    [InlineData("mp")]
    [InlineData("je")]
    [InlineData("st")]
    public void ReachMaintainedTrackFromAtlas(string pair)
    {
        foreach (int i in Enumerable.Range(1, 5))
        {
            var f = new FlightSession(Basis, HullType.Gemini);
            var target = new LibrationTarget(pair, i);
            var request = new OrbitRequest(target.Destination(), 100);
            var (plan, issue) = f.PlanTravel(request);
            Assert.True(plan != null, $"{target.Id} {issue}");
            f = f.StartTravel(request, plan)!;
            while (f.Cycling || f.Powered) Assert.True(f.Advance(long.MaxValue) > 0);
            Assert.True(f.Orbiting);
            Assert.Equal(target.At(f.Seconds), f.Ship);
            Assert.Empty(f.Recent);
            string file = Path.GetTempFileName();
            try
            {
                f.Save(file);
                var other = FlightSession.Load(Basis, file);
                f.Advance(120000);
                other.Advance(120000);
                Assert.Equal(f.Ship, other.Ship);
            }
            finally { File.Delete(file); }
        }
    }
}
