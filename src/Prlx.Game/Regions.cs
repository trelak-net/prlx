// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

public partial class SessionScene
{
    internal LibrationTarget[] Regions { get; private set; } = [];
    internal LibrationTarget? Region => Regions.ElementAtOrDefault(Choice);
    internal string RegionQuery { get; private set; } = "";
    internal StationPreview? RegionPreview { get; private set; }

    private void OpenRegions()
    {
        if (!CanOpenNavigation || Flight.FarSide) { Notice = "ROUTE_DEPARTURE"; return; }
        Open(Screen.Regions);
        FindRegion("");
    }

    private void FindRegion(string query)
    {
        RegionQuery = query;
        IEnumerable<LibrationTarget> points = LibrationPair.All.SelectMany(pair =>
            Enumerable.Range(1, 5).Select(point => new LibrationTarget(pair.Code, point)));
        Regions = Flight.ProbeDestinations().Concat(points).Where(x => _panel.MatchRegion(x, query)).ToArray();
        PickRegion(0);
    }

    internal void PickRegion(int index)
    {
        Choice = Math.Clamp(index, 0, Math.Max(0, Regions.Length - 1));
        RegionPreview = null;
        Notice = null;
    }

    private void RegionAction(string id)
    {
        switch (id)
        {
            case "ui.previous": PickRegion(Choice - 1); break;
            case "ui.next": PickRegion(Choice + 1); break;
            case "ui.first": PickRegion(0); break;
            case "ui.last": PickRegion(Regions.Length - 1); break;
            case "ui.page_up": PickRegion(Choice - 8); break;
            case "ui.page_down": PickRegion(Choice + 8); break;
            case "regions.erase":
                if (RegionQuery.Length > 0) FindRegion(RegionQuery[..System.Globalization.StringInfo.ParseCombiningCharacters(RegionQuery)[^1]]);
                break;
            case "regions.correct": CorrectProbe(); break;
            case "ui.activate" when Region is { } target:
                var request = new OrbitRequest(target.Destination(), 100);
                if (RegionPreview == null)
                {
                    var (plan, issue) = Flight.PlanTravel(request);
                    RegionPreview = plan;
                    if (plan == null) Notice = Flight.Orbit == request.Orbit ? "ALREADY_HERE" : RouteFailure(issue);
                    return;
                }
                if (Flight.StartTravel(request, RegionPreview) is not { } started)
                {
                    RegionPreview = null;
                    Notice = "STALE";
                    return;
                }
                Flight = started;
                RegionPreview = null;
                _draft = null;
                _budget = 0;
                SetFlightSpeed(100000);
                Reset(Screen.Flight);
                break;
        }
    }

    private void CorrectProbe()
    {
        if (Region?.Probe is not { } probe) return;
        bool sent = Flight.TrimProbe(probe.Id);
        int row = Choice;
        FindRegion(RegionQuery);
        PickRegion(row);
        Notice = sent ? "TRIM_SENT" : "TRIM_UNAVAILABLE";
    }
}

internal partial class SessionPanel
{
    private string RegionBody(string id) => id == "primary/earth" ? T("TERRA") : NameOf(id);
    private string PairName(LibrationPair pair) => RegionBody(pair.Primary) + " – " + RegionBody(pair.Secondary);
    private string RegionName(LibrationTarget region) =>
        $"{PairName(region.System)} / L{region.Point}" + (region.Probe is { } probe ? " · " + probe.Id : "");
    private string OrbitName(CatalogOrbit orbit) => orbit.Region is { } region ? RegionName(region) : NameOf(orbit.BodyId);

    internal bool MatchRegion(LibrationTarget region, string query)
    {
        var key = $"{RegionName(region)} {region.System.Primary} {region.System.Secondary}";
        return query.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .All(word => key.Contains(word, StringComparison.OrdinalIgnoreCase));
    }

    private void RegionPanel()
    {
        Panel(40, 35, 1200, 650);
        Text(74, 81, T("REGIONS"), 28, White, true, 940);
        ButtonAt(1034, 48, 178, KeyLabel("ui.back", "BACK"), () => Scene.Dispatch("ui.back"), false, 34);
        Line(64, 101, 1216, 101, Frame);
        Text(76, 142, Scene.RegionQuery.Length == 0 ? T("REGION_SEARCH") : Scene.RegionQuery + "▏", 19, Soft, false, 434);
        var regions = Scene.Regions;
        int first = Math.Clamp(Scene.Choice - 4, 0, Math.Max(0, regions.Length - 9));
        for (int i = first; i < Math.Min(regions.Length, first + 9); i++)
        {
            int row = i;
            ButtonAt(74, 166 + (i - first) * 48, 426, RegionName(regions[i]), () => Scene.PickRegion(row), row == Scene.Choice);
        }
        ScrollBar(510, 166, 424, first, 9, regions.Length);
        if (Scene.Region is not { } region) return;
        Text(76, 635, $"{Scene.Choice + 1} / {regions.Length}", 17, Soft);
        Text(552, 144, RegionName(region), 24, White, true, 642);
        Vector2 a = new(842, 325), b = new(994, 325);
        DrawArc(a, 152, 0, Mathf.Tau, 100, Frame, 1, true);
        DrawLine(new(603, 325), new(1170, 325), Frame, 1);
        DrawCircle(a, 14, Warn);
        DrawCircle(b, 7, Soft);
        Text(a.X - 30, a.Y + 40, RegionBody(region.System.Primary), 16, Soft, false, 107);
        Text(b.X - 30, b.Y + 40, RegionBody(region.System.Secondary), 16, Soft, false, 145);
        // Separate the two inner markers from the secondary at diagram scale.
        Vector2[] dots = [new(943, 325), new(1045, 325), new(690, 325), new(918, 193), new(918, 457)];
        for (int i = 0; i < 5; i++)
        {
            var p = dots[i];
            bool chosen = region.Point == i + 1;
            var color = chosen ? Aqua : White;
            DrawCircle(p, chosen ? 6 : 3, color);
            if (chosen) DrawCircle(p, 13, color, false, 1.5f, true);
            Text(p.X - 10, p.Y - 17, $"L{i + 1}", 15, color);
            int index = Array.FindIndex(regions, x => x.Pair == region.Pair && x.Point == i + 1 && x.Probe == null);
            if (index >= 0) _buttons.Add((new Rect2(p - new Vector2(18, 30), new Vector2(36, 48)), () => Scene.PickRegion(index)));
        }
        var state = region.At(Flight.Seconds);
        string info = region.Probe == null ? T("MAINTAINED_TRACK") : T("PROBE_APPROACH");
        Text(552, 502, info, 16, Soft, false, 645);
        Text(552, 532, T("RANGE") + "   " + FormatRange((state.Position - Flight.Ship.Position).Length), 18, White);
        if (Scene.RegionPreview is { } plan)
            Text(552, 572, T("DURATION") + "   " + Clock((plan.ArrivalTick - plan.DepartureTick) / (double)Flight.Rate) +
                "    Δv   " + Number(plan.DeltaV / 1000, 2) + " km/s", 18, Aqua, false, 644);
        else if (Scene.Notice != null) Text(552, 572, T(Scene.Notice), 17, Warn, false, 644);
        if (region.Probe is { CorrectionTime: null })
            ButtonAt(552, 604, 284, KeyLabel("regions.correct", "PROBE_TRIM"), () => Scene.Dispatch("regions.correct"));
        ButtonAt(862, 604, 330, KeyLabel("ui.activate", Scene.RegionPreview == null ? "PREVIEW" : "REGION_GO"),
            () => Scene.Dispatch("ui.activate"), true);
    }
}
