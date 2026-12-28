// SPDX-License-Identifier: MIT
using System.Text.Json;
using Prlx.Game;
using Xunit;

namespace Prlx.Simulation.Tests;

public class NewsTests
{
    private static readonly Scenario Basis = Scenario.Read(JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "m1.json"))));

    [Fact]
    public void DeliveryUsesTheFlightTickAndFollowsTheStoryAcrossRevisions()
    {
        FlightSession f = new(Basis);
        f.Advance(35 * f.Rate - 1);
        Assert.Empty(f.News());
        Assert.False(f.FollowStory(new("K27", 1, 600)));
        Assert.False(f.MarkRead(new("S17", 1, 35)));
        f.Advance(1);
        var report = Assert.Single(f.News(NewsFilter.Unread));
        var preview = f.CopyForPlanning();
        Assert.True(preview.FollowStory(report));
        Assert.Empty(f.News(NewsFilter.Followed));
        Assert.True(f.FollowStory(report));
        Assert.True(f.MarkRead(report));
        Assert.True(f.Bookmark(report));
        f.Advance(285 * f.Rate);
        Assert.Equal(3, f.News(NewsFilter.Followed).Length);
        Assert.Equal(2, f.News(NewsFilter.Unread).Length);
        Assert.Equal(report, Assert.Single(f.News(NewsFilter.Saved)));
        Assert.Empty(f.News(NewsFilter.MovingSources));
        f.Advance(280 * f.Rate);
        var outer = Assert.Single(f.News(NewsFilter.SolarSystem));
        Assert.Equal(outer, Assert.Single(f.News(NewsFilter.MovingSources)));
        Assert.False(f.Follows(outer));
        Assert.Equal(f.News(NewsFilter.OtherSystems), f.News(NewsFilter.Transits));
        Assert.False(f.Located);
    }

    [Fact]
    public void ABookmarkAndFollowStateSurviveReloadWithoutChangingTheFlight()
    {
        FlightSession f = new(Basis, HullType.Kepler);
        f.Advance(600 * f.Rate);
        var ship = f.Ship;
        var report = f.News()[1];
        Assert.True(f.FollowStory(report));
        Assert.True(f.MarkRead(report));
        Assert.True(f.Bookmark(report));
        string path = Path.GetTempFileName();
        try
        {
            f.Save(path);
            var copy = FlightSession.Load(Basis, path);
            Assert.False(copy.HasChanges);
            Assert.True(copy.Follows(report));
            Assert.True(copy.IsRead(report));
            Assert.True(copy.IsSaved(report));
            Assert.True(copy.MarkRead(report, false));
            Assert.True(copy.FollowStory(report));
            Assert.True(copy.Bookmark(report));
            Assert.Empty(copy.News(NewsFilter.Followed));
            Assert.Empty(copy.News(NewsFilter.Saved));
            Assert.Equal(4, copy.News(NewsFilter.Unread).Length);
            Assert.True(copy.HasChanges);
            Assert.Equal(ship, copy.Ship);
            Assert.Equal(f.Tick, copy.Tick);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void BulletinActionsOnlyApplyToTheReader()
    {
        ControlMap map = new();
        Assert.Equal("info.news", map.Find("info", "KeyN")?.Id);
        Assert.Equal("news.follow", map.Find("news", "KeyW")?.Id);
        Assert.Equal("news.previous", map.Find("news", "Shift+KeyF")?.Id);
        Assert.Equal("axis.forward", map.Find("local", "KeyW")?.Id);
    }
}
