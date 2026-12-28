// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public enum NewsFilter { All, Unread, Followed, Saved, Transits, MovingSources, SolarSystem, OtherSystems }

/// <summary>Revision is one-based. Receipt is simulation time in seconds from the story epoch.</summary>
public readonly record struct Bulletin(string Story, int Revision, int Receipt)
{
    public string Id => FormattableString.Invariant($"{Story}/{Receipt}");
}

public sealed partial class FlightSession
{
    private sealed record NewsState(string[] Read, string[] Saved, string[] Followed);
    private NewsState _news = new([], [], []);

    // Only the simulation tick determines delivery. A preview shares immutable reader state.
    private IEnumerable<Bulletin> Delivered()
    {
        if (HasKuiperReport) yield return new("K27", 1, KuiperReportTime);
        for (int i = SurveyCount; i > 0; i--)
            yield return new("S17", i, SurveyReport.S17[i - 1].Received);
    }

    public bool IsRead(Bulletin report) => _news.Read.Contains(report.Id);
    public bool IsSaved(Bulletin report) => _news.Saved.Contains(report.Id);
    public bool Follows(Bulletin report) => _news.Followed.Contains(report.Story);

    public Bulletin[] News(NewsFilter filter = NewsFilter.All) => Delivered().Where(report => filter switch
    {
        NewsFilter.All => true,
        NewsFilter.Unread => !IsRead(report),
        NewsFilter.Saved => IsSaved(report),
        NewsFilter.Followed => Follows(report),
        NewsFilter.SolarSystem or NewsFilter.MovingSources => report.Story == "K27",
        NewsFilter.OtherSystems or NewsFilter.Transits => report.Story == "S17",
        _ => false
    }).ToArray();

    private static string[] Toggle(string[] ids, string id) => ids.Contains(id) ? [.. ids.Where(s => s != id)] : [.. ids, id];

    public bool MarkRead(Bulletin report, bool read = true)
    {
        if (!Delivered().Contains(report)) return false;
        if (IsRead(report) != read) _news = _news with { Read = Toggle(_news.Read, report.Id) };
        return true;
    }

    public bool Bookmark(Bulletin report)
    {
        if (!Delivered().Contains(report)) return false;
        _news = _news with { Saved = Toggle(_news.Saved, report.Id) };
        return true;
    }

    public bool FollowStory(Bulletin report)
    {
        if (!Delivered().Contains(report)) return false;
        _news = _news with { Followed = Toggle(_news.Followed, report.Story) };
        return true;
    }

    private void RestoreNews(NewsState? news)
    {
        if (news == null) return;
        bool Valid(string[] entries, bool story = false) => entries.Distinct().Count() == entries.Length &&
            entries.All(id => Delivered().Any(r => (story ? r.Story : r.Id) == id));
        if (!Valid(news.Read) || !Valid(news.Saved) || !Valid(news.Followed, true))
            throw new InvalidDataException("Invalid bulletin selection.");
        _news = news;
    }
}
