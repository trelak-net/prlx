// SPDX-License-Identifier: MIT
using Prlx.Simulation;

namespace Prlx.Game;

public partial class SessionScene
{
    internal string[] Articles => Top.Targets;
    internal int LogPage => Top.LogPage;
    internal int Bulletin => Top.Bulletin;
    internal string Article => Top.SelectedId is { } id ? BodyCatalog.Find(id)?.Instrument ?? id : "";
    internal const int PageSize = 10;
    internal string Query => Top.Query;
    internal bool SearchCaret => Query.Length > 0 && !Categories && Top.CaretSeconds % 1 < .55;
    internal CatalogTree Tree => Top.Tree!;
    internal BodyType FilterType => Top.Filter;
    internal bool Categories => Top.Categories;
    internal bool Searching => FilterType != BodyType.All || Query.Trim().Length != 0;
    internal CatalogNode[] Results => Top.Results;
    internal int Index => Choice;
    internal CatalogNode? SelectedNode => Index >= 0 && Index < Results.Length ? Results[Index] : null;
    internal CatalogBody? Selected => SelectedNode?.Body;

    private void Information()
    {
        if (Page == Screen.Information) { Back(); return; }
        string? selected = Page == Screen.Navigation ? Place?.Body?.Instrument ??
            (DraftStation == World.Relay ? "K27" : IsEarth(DraftStation) ? "earth" : DraftStation) : null;
        Open(Screen.Information);
        Top.Targets = [.. (Flight.HasKuiperReport ? new[] { "K27" } : Array.Empty<string>()),
            "S17", World.Phobos, World.Moon, World.Mars, "mercury", "venus", "jupiter", "saturn",
            "uranus", "neptune", "pluto", "earth", "sun", "55CNC"];
        Top.Bulletin = Flight.SurveyCount;
        if (selected != null && !Articles.Contains(selected) && (BodyCatalog.Find(selected) != null || Instruments.ContainsKey(selected)))
            Top.Targets = [selected, .. Articles];
        SelectArticle(Math.Max(0, Array.IndexOf(Articles, selected)));
    }

    private void Catalog()
    {
        if (Page == Screen.Catalog) { Back(); return; }
        Open(Screen.Catalog);
        Top.Tree = new();
        Filter("");
    }

    private void Filter(string query)
    {
        Top.CaretSeconds = 0;
        Top.Query = query;
        Top.Results = Tree.Rows(query, FilterType, body => _panel.Translated(body.Instrument)).ToArray();
        Highlight(0);
    }

    internal void CycleType(int delta)
    {
        int count = Enum.GetValues<BodyType>().Length;
        Top.Filter = (BodyType)(((int)FilterType + delta + count) % count);
        Filter(Query);
    }

    internal void Highlight(int index)
    {
        Choice = Math.Clamp(index, 0, Math.Max(0, Results.Length - 1));
        Top.SelectedId = Selected?.Id;
        Notice = null;
    }

    internal void SelectResult(int index) { CategoryFocus(false); Highlight(index); }
    internal void PointResult() { CategoryFocus(false); Dispatch("scope.open"); }

    private void CategoryFocus(bool active)
    {
        if (Categories == active) return;
        Top.Categories = active;
        SuspendInput();
    }

    internal void Branch(int index, bool right)
    {
        CategoryFocus(false);
        Highlight(index);
        if (SelectedNode is not { } node) return;
        if (Searching)
        {
            Top.Filter = BodyType.All;
            for (var parent = node.Parent; parent != null; parent = parent.Parent) Tree.Expand(parent, true);
            Filter("");
            Highlight(Array.IndexOf(Results, node));
            return;
        }
        if (!right && !Tree.Expanded(node) && node.Parent != null)
            Highlight(Array.IndexOf(Results, node.Parent));
        else if (right && Tree.Expanded(node)) Highlight(Index + 1);
        else
        {
            Tree.Expand(node, right);
            Filter("");
            Highlight(index);
        }
    }

    private void CatalogAction(string id)
    {
        switch (id)
        {
            case "ui.focus_next" or "ui.focus_previous": CategoryFocus(!Categories); break;
            case "catalog.erase":
                CategoryFocus(false);
                if (Query.Length > 0) Filter(Query[..(Query.Length - (char.IsLowSurrogate(Query[^1]) ? 2 : 1))]);
                break;
            case "catalog.clear": CategoryFocus(false); Top.Filter = BodyType.All; Filter(""); break;
            case "catalog.category_previous" or "catalog.category_next":
                CycleType(id == "catalog.category_previous" ? -1 : 1);
                break;
            case "catalog.left" or "catalog.right":
                if (Categories) CycleType(id == "catalog.right" ? 1 : -1);
                else Branch(Index, id == "catalog.right");
                break;
            default:
                CategoryFocus(false);
                Highlight(id switch
                {
                    "ui.first" => 0,
                    "ui.last" => Results.Length - 1,
                    "catalog.up" => Index - 1,
                    "catalog.down" => Index + 1,
                    "ui.page_up" => Index - PageSize,
                    "ui.page_down" => Index + PageSize,
                    _ => Index
                });
                break;
        }
    }

    internal void SelectArticle(int index)
    {
        Top.Manual = null;
        Choice = (index + Articles.Length) % Articles.Length;
        Top.SelectedId = Articles[Choice];
        Notice = null;
    }

    private void OpenScope()
    {
        if (Flight.FarSide || SourceBody is { CanPoint: false } || Page == Screen.Catalog && (Categories || Selected is not { CanPoint: true }))
        { Notice = "NO_POINTING"; return; }
        string[] targets = Page == Screen.Catalog
            ? Results.Where(n => n.Body?.CanPoint == true).Select(n => n.Body!.Id).ToArray()
            : [.. Articles];
        int index = Array.IndexOf(targets, Top.SelectedId);
        if (index < 0) { Notice = "TARGET_MISSING"; return; }
        Open(Screen.Telescope);
        Top.Targets = targets;
        SelectArticle(index);
    }

    private static readonly Dictionary<string, CatalogBody> Instruments = BodyCatalog.All
        .Where(b => b.Kind == "primary" || b.Destination != null).ToDictionary(b => b.Instrument);
    internal CatalogBody? SourceBody => Top.SelectedId is { } id
        ? BodyCatalog.Find(id) ?? Instruments.GetValueOrDefault(id) : null;

    private void SourceAction(string id)
    {
        switch (id)
        {
            case "scope.open": OpenScope(); return;
            case "scope.previous" or "scope.next" when Articles.Length <= 1: return;
            case "scope.record":
                Notice = !TargetInField ? "SCI_OUTSIDE" : !Flight.Visible(Article) ? "BLOCKED" : !Flight.CanRecordScience ? "LOG_FULL" :
                    Flight.RecordScope(Article, ScopePose, ScopeField, Top.Ev) ? "RECORDED" : "OBSCURED";
                return;
            case "scope.track": TrackNext(); return;
            case "scope.live":
                Top.Tracking = !Top.Tracking && !Flight.Failed && !Flight.EndOfData;
                if (Top.Tracking) { _waitUntil = null; _scale = 0; }
                return;
            case "scope.up" or "scope.down" or "scope.left" or "scope.right":
                PanScope(id); return;
            case "scope.center": Top.Manual = null; Notice = null; return;
            case "scope.more" or "scope.less":
                Top.Ev = Math.Clamp(Top.Ev + (id == "scope.more" ? 1 : -1), -3, 3); return;
            case "info.page_up" or "info.page_down":
                Top.LogPage = Math.Clamp(LogPage + (id == "info.page_down" ? 1 : -1), 0, Math.Max(0, (Flight.Log.Count - 1) / 5));
                return;
            case "info.left" or "info.right" when Article == "S17" && Flight.SurveyCount > 0:
                Top.Bulletin = Math.Clamp(Bulletin + (id == "info.right" ? 1 : -1), 1, Flight.SurveyCount);
                return;
            case "info.previous" or "info.left" or "scope.previous": SelectArticle(Choice - 1); return;
            case "info.next" or "info.right" or "scope.next": SelectArticle(Choice + 1); return;
        }
    }
}
