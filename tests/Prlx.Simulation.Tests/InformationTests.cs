// SPDX-License-Identifier: MIT
using System.Text.Json;
using Xunit;

namespace Prlx.Simulation.Tests;

public class InformationTests
{
    [Theory]
    [InlineData("pl")]
    [InlineData("en")]
    public void ArticleGraphAndCatalogResolve(string language)
    {
        var entries = Encyclopedia.Entries(language).ToDictionary(e => e.Id);
        Assert.Equal(137, entries.Count);
        Assert.Equal(5, entries.Values.Count(e => e.CatalogId != null));
        var tree = new CatalogTree();
        foreach (var article in entries.Values)
        {
            Assert.False(string.IsNullOrWhiteSpace(article.Title));
            Assert.False(string.IsNullOrWhiteSpace(article.Text));
            foreach (var link in article.Links) Assert.True(entries.ContainsKey(link), link);
            if (article.CatalogId is { } id) Assert.Equal(id, tree.Node(id).Body!.Id);
        }
    }

    [Fact]
    public void StoryClockAndElapsedPlayTimeSurviveSave()
    {
        var basis = Scenario.Read(JsonSerializer.Deserialize<JsonElement>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "m1.json"))));
        var game = new FlightSession(basis, HullType.Kepler);
        Assert.Equal(2070, game.StoryTime.Year);
        foreach (var report in SurveyReport.S17)
        {
            Assert.Equal(2070, report.Published.Year);
            Assert.True(report.Published <= DateOnly.FromDateTime(game.StoryTime.AddSeconds(report.Received)));
        }
        game.AddPlayTime(60);
        game.Advance(600 * game.Rate);
        string file = Path.GetTempFileName();
        try
        {
            game.Save(file);
            var copy = FlightSession.Load(basis, file);
            Assert.Equal(FlightSession.StoryEpoch.AddMinutes(10), copy.StoryTime);
            Assert.Equal(60, copy.PlaySeconds);
            Assert.Equal(3, copy.SurveyCount);
        }
        finally { File.Delete(file); }
    }
}
