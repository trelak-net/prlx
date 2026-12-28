// SPDX-License-Identifier: MIT
using System.Text.Json;
using Xunit;

namespace Prlx.Simulation.Tests;

public class SurveyTests
{
    [Fact]
    public void DeliveryUsesFlightTimeAndKeepsTheKuiperReportSeparate()
    {
        var basis = Scenario.Read(JsonSerializer.Deserialize<JsonElement>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "m1.json"))));
        var flight = new FlightSession(basis, HullType.Kepler);
        Assert.Equal(new[] { 35, 140, 320, 600 }, FlightSession.BulletinTimes);
        int delivered = 0;
        foreach (int time in FlightSession.BulletinTimes)
        {
            flight.Advance(time * flight.Rate - flight.Tick - 1);
            Assert.Equal(delivered, flight.Reports);
            Assert.False(flight.HasKuiperReport);
            flight.Advance(1);
            Assert.Equal(++delivered, flight.Reports);
            Assert.Equal(Math.Min(delivered, 3), flight.SurveyCount);
            Assert.Equal(time == 600, flight.HasKuiperReport);
        }
    }

    [Fact]
    public void BothLanguagesPreserveTheEvidenceAvailableAtPublication()
    {
        var reports = SurveyReport.S17;
        Assert.Equal(3, reports.Select(r => r.Source).Distinct().Count());
        Assert.Contains("17–20", reports[0].Pl.Finding);
        Assert.Contains("17–20", reports[0].En.Finding);
        Assert.Contains("18,4 ± 0,2", reports[1].Pl.Finding);
        Assert.Contains("18.4 ± 0.2", reports[1].En.Finding);
        Assert.Contains("S-17 b", reports[2].Pl.Headline);
        Assert.Contains("S-17 b", reports[2].En.Headline);
        Assert.All(reports.Take(2), r => Assert.DoesNotContain("S-17 b", $"{r.Pl} {r.En}"));
    }
}
