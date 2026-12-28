// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

public partial class SessionScene
{
    internal NewsFilter FilterNews { get; private set; }
    internal Bulletin[] NewsItems => Flight.News(FilterNews);
    internal int NewsIndex => Math.Min(Choice, NewsItems.Length - 1);

    private void NewsAction(string id)
    {
        if (id == "info.news")
        {
            Open(Screen.News);
            FilterNews = NewsFilter.All;
            return;
        }
        if (id is "news.filter" or "news.previous")
        {
            int count = Enum.GetValues<NewsFilter>().Length;
            FilterNews = (NewsFilter)(((int)FilterNews + count + (id == "news.filter" ? 1 : -1)) % count);
            Choice = 0;
            return;
        }
        var entries = NewsItems;
        if (entries.Length == 0) return;
        Choice = NewsIndex;
        var report = entries[Choice];
        switch (id)
        {
            case "ui.previous": Choice = Math.Max(0, Choice - 1); return;
            case "ui.next": Choice = Math.Min(entries.Length - 1, Choice + 1); return;
            case "news.read": Flight.MarkRead(report, !Flight.IsRead(report)); break;
            case "news.save": Flight.Bookmark(report); break;
            case "news.follow": Flight.FollowStory(report); break;
            case "ui.activate":
                Flight.MarkRead(report);
                Information();
                Top.Bulletin = report.Story == "S17" ? report.Revision : Flight.SurveyCount;
                SelectArticle(Array.IndexOf(Articles, report.Story));
                return;
        }
        Choice = Math.Max(0, NewsIndex);
    }
}

internal partial class SessionPanel
{
    private void NewsPanel()
    {
        Panel(40, 35, 1200, 650);
        Styled(74, 88, T("KEY_INFO_NEWS"), TextRole.PanelTitle, White);
        string filter = T("NEWS_" + Scene.FilterNews.ToString().ToUpperInvariant());
        ButtonAt(479, 59, 67, "‹", () => Scene.Dispatch("news.previous"));
        ButtonAt(551, 59, 376, Shortcut("news.filter") + "   " + filter, () => Scene.Dispatch("news.filter"));
        ButtonAt(932, 59, 67, "›", () => Scene.Dispatch("news.filter"));
        ButtonAt(1034, 59, 162, KeyLabel("ui.back", "BACK"), () => Scene.Dispatch("ui.back"));
        Line(74, 115, 1196, 115, Frame);
        var rows = Scene.NewsItems;
        if (rows.Length == 0)
        {
            Text(76, 182, T("NEWS_NONE"), 19, Soft, false, 1040);
            return;
        }
        int index = Scene.NewsIndex;
        for (int i = 0; i < rows.Length; i++)
        {
            var report = rows[i];
            var source = report.Story == "S17" ? SurveyReport.S17[report.Revision - 1] : null;
            var content = Culture.Name == "pl" ? source?.Pl : source?.En;
            float y = 131 + i * 105;
            bool selected = i == index;
            Rect2 area = new(72, y, 1127, 100);
            DrawRect(area, selected ? TravelBox : TravelBg);
            if (selected) DrawRect(area, Aqua, false);
            int k = i;
            _buttons.Add((area, () => Scene.SelectRow(k, false)));
            string subject = NameOf(report.Story) + $"   /   {report.Revision}";
            if (!Flight.IsRead(report)) DrawCircle(new(90, y + 20), 5, Aqua);
            Text(106, y + 26, subject, 16, selected ? Aqua : White, true, 353);
            string tags = (Flight.Follows(report) ? T("NEWS_FOLLOWED") : "") +
                (Flight.IsSaved(report) ? "    " + T("NEWS_SAVED") : "");
            Text(466, y + 26, tags, 15, Aqua, true, 410);
            Styled(880, y + 26, T("RECEIVED") + " T+" + Clock(report.Receipt), TextRole.Telemetry, Soft, 297, HorizontalAlignment.Right);
            Text(106, y + 57, content?.Headline ?? T("REPORT"), 20, White, true, 1060);
            string line = source == null ? T("REPORT_NOTE") : $"{source.Source}     ·     {source.Published:yyyy-MM-dd}     ·     {content!.Status}";
            Text(106, y + 84, line, 16, Soft, false, 1060);
        }
        Text(74, 579, T("NEWS_HINT"), 16, Soft, false, 1100);
        var current = rows[index];
        ButtonAt(72, 606, 275, KeyLabel("news.follow", Flight.Follows(current) ? "NEWS_UNFOLLOW" : "KEY_NEWS_FOLLOW"),
            () => Scene.Dispatch("news.follow"));
        ButtonAt(355, 606, 275, KeyLabel("news.save", Flight.IsSaved(current) ? "NEWS_UNSAVE" : "KEY_NEWS_SAVE"),
            () => Scene.Dispatch("news.save"));
        ButtonAt(638, 606, 275, KeyLabel("news.read", Flight.IsRead(current) ? "NEWS_MARK_UNREAD" : "KEY_NEWS_READ"),
            () => Scene.Dispatch("news.read"));
        ButtonAt(921, 606, 276, KeyLabel("ui.activate", "NEWS_OPEN"), () => Scene.Dispatch("ui.activate"), true);
    }
}
