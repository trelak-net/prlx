// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

internal partial class SessionPanel : PilotPanel
{
    internal SessionScene Scene { get; init; } = null!;
    private readonly List<(Rect2 Area, Action Select)> _buttons = [];
    private readonly Dictionary<PlayerAffiliation, Texture2D> _affiliationMarks = [];
    private FlightSession Flight => Scene.Flight;
    private string T(string key) => Tr("SESSION_" + key);
    private string Leg(StationLeg leg) => T(leg.ToString().ToUpperInvariant());
    internal string Translated(string id) => T(id == "earth" ? "TERRA" : id.ToUpperInvariant());
    private string NameOf(string id) => id.Contains('/') ? BodyCatalog.Find(id) is { } b ?
        b.Kind == "primary" ? Translated(b.Instrument) : b.Name : id : Translated(id);
    private string OrbitLabel(CatalogOrbit orbit) => T("ORBIT_" + orbit.Kind.ToString().ToUpperInvariant());
    private string OrbitData(CatalogBody b)
    {
        if (!b.UsesCsoc) return T("ORBIT_ELEMENTS");
        var fields = new List<string>();
        if (b.GeneratedPath) fields.Add(T("EST_TRAJECTORY"));
        if (b.EstimatedRadius) fields.Add(T("EST_SIZE"));
        if (b.EstimatedMass) fields.Add(T("EST_MASS"));
        return "CSOC · " + T("ESTIMATED") + " " + string.Join(", ", fields);
    }
    private string OrbitRange(CatalogOrbit orbit) => FormatRange(((orbit.Region?.At(Flight.Seconds) ?? BodyCatalog.Get(orbit.BodyId).Center(Flight.Seconds)).Position - Flight.Ship.Position).Length);
    private string Station(string id) => id switch
    {
        EarthStations.A or EarthStations.B or World.Relay => NameOf(id),
        World.Moon => T("LUNAR_STATION"),
        World.Mars => T("STATION_MARS"),
        World.Far => T("FAR_STATION"),
        _ => T("STATION_PREFIX") + " " + NameOf(id)
    };
    private string Id(Berth berth) => Station(berth.StationId) + " / " + berth.Code;
    private string Range => FormatRange(Flight.RangeTo(Flight.Target));
    private string FormatRange(double distance) => distance > 1e10 ? Number(distance / World.Au, 3) + " au" : distance > 1e7 ? Number(distance / 1000, 0) + " km" : distance < 1000 ? Number(distance) + " m" : Number(distance * .001) + " km";
    private static string Clock(double seconds) =>
        FormattableString.Invariant($"{(long)seconds / 3600:00}:{(int)(seconds / 60 % 60):00}:{(int)(seconds % 60):00}");

    public override void _Ready()
    {
        base._Ready();
        HideLanguageButtons();
        LoadHudIcons();
        foreach (var affiliation in FleetFinish.Choices)
        {
            var mark = FleetFinish.ForAffiliation(affiliation).Badge;
            _affiliationMarks[affiliation] = GD.Load<Texture2D>($"res://marks/{mark}.png");
        }
    }

    internal bool Click(InputEventMouseButton click)
    {
        Vector2 point = click.Position;
        if (Scene.Page == Screen.Flight) return ClickHud(point);
        if (Scene.Page == Screen.Hangar && click.DoubleClick && MenuRow(Scene.Choice).HasPoint(point))
        {
            Scene.Dispatch("ui.activate");
            return true;
        }
        foreach (var button in _buttons)
            if (button.Area.HasPoint(point))
            {
                button.Select();
                _buttons.Clear();
                return true;
            }
        return false;
    }

    public override void _Draw()
    {
        _buttons.Clear();
        switch (Scene.Page)
        {
            case Screen.Save:
            case Screen.Load: Slots(); break;
            case Screen.Regions: RegionPanel(); break;
            case Screen.Flight: Hud(); break;
            case Screen.DeviceName:
            case Screen.AscentFrames: FieldPanel(); break;
            case Screen.Information: Information(); break;
            case Screen.Catalog: Directory(); break;
            case Screen.Telescope: Instrument(); break;
            case Screen.Science: SciencePanel(); break;
            case Screen.Navigation: Navigation(); break;
            case Screen.Preview: PreviewPanel(); break;
            case Screen.News: NewsPanel(); break;
            case Screen.Itinerary: ItineraryPanel(); break;
            case Screen.Ports: DockingPorts(); break;
            case Screen.Interaction: Interaction(); break;
            case Screen.Library: Library(); break;
            case Screen.Bindings: Bindings(); break;
            case Screen.EditBinding: BindingMenu(); break;
            case Screen.Help: Help(); break;
            default: Menu(); break;
        }
    }

    private void ButtonAt(float x, float y, float width, string label, Action click, bool active = false, float height = 40)
    {
        Rect2 area = new(x, y, width, height);
        DrawRect(area, active ? Aqua : new Color("142d41"));
        DrawRect(area, active ? Aqua : Frame, false);
        Text(x + 9, y + height * .5f + 6, label, 16, active ? Ink : White, true, width - 18, HorizontalAlignment.Center);
        _buttons.Add((area, click));
    }

    private string AffiliationName(PlayerAffiliation affiliation) => T("AFFILIATION_" + affiliation.ToString().ToUpperInvariant());

    private string SaveLabel(FlightSession game)
    {
        string location = game.FreeFlight ? T("COAST") :
            game.Orbit is { } orbit ? T(game.Orbiting ? "ORBIT_KEY" : "EN_ROUTE") + " " + OrbitName(orbit) : game.Attached is { } port ? Id(port) : game.Landed ? NameOf(game.Target.StationId) :
            T("EN_ROUTE") + " " + (game.SurfaceDestination ? LandingName(game.Target.StationId) : Station(game.Target.StationId));
        string identity = game.Affiliation == PlayerAffiliation.Legacy ? "" : $" · {AffiliationName(game.Affiliation)}";
        return $"{T("PLAYTHROUGH")} {game.Playthrough}{identity} - {location} - {Clock(game.PlaySeconds)}";
    }

    private string KeyLabel(string id, string label) => Shortcut(id) + "   " + T(label);
    private string Pair(string a, string b) => Shortcut(a) + " " + Shortcut(b);

    private void Slots()
    {
        Panel(150, 43, 980, 634);
        bool save = Scene.Page == Screen.Save;
        int offset = Scene.Choice / 10 * 10;
        Styled(190, 100, T(save ? "SAVE" : "LOAD"), TextRole.PanelTitle, White);
        ButtonAt(880, 67, 210, T("BACK"), () => Scene.Dispatch("ui.back"));
        int first = save ? 1 : 0;
        ScrollBar(1100, 131, 435, offset, 10, SaveSlots.Count + 1 - first);
        for (int i = 0; i < 10 && offset + i + first <= SaveSlots.Count; i++)
        {
            int slot = first + offset + i;
            string label = !Scene.Saves.TryGetValue(slot, out var item) ? T("FREE_SLOT") :
                item.Game is { } game ? SaveLabel(game) : T("BAD_SAVE");
            float y = 131 + i * 44;
            Text(190, y + 26, slot == 0 ? T("CHECKPOINT") : $"{slot:00}", 16, Soft, true, 146);
            ButtonAt(345, y, 745, label, () => Scene.SelectRow(slot - first, true), offset + i == Scene.Choice, 39);
        }
        ButtonAt(190, 596, 132, "‹", () => Scene.Dispatch("ui.page_up"));
        ButtonAt(333, 596, 132, "›", () => Scene.Dispatch("ui.page_down"));
        Text(485, 623, $"{1 + offset / 10} / {(SaveSlots.Count - first) / 10 + 1}", 18, Aqua);
        Text(565, 622, Scene.Notice == null ? "" : T(Scene.Notice), 16, Scene.Notice == null ? Soft : Fault, false, 525);
    }

    private Rect2 MenuRow(int index) => Scene.Page == Screen.Settings
        ? new(80, 231 + index * 35, 470, 32)
        : new(80, 240 + index * 55, 326, 50);

    private void Menu()
    {
        Panel(48, 48, Scene.Page == Screen.Settings ? 535 : 391, 624);
        for (int i = 0; i < 3; i++)
            Line(81 + i * 14, 146, 104 + i * 14, 100, i == 2 ? White : Aqua, 8);
        Styled(156, 145, "PRLX", TextRole.Logo, White, 249);
        Styled(82, 205, T(Scene.Page switch
        {
            Screen.Title => "EARTH",
            Screen.Confirm when Scene.ReturningToMenu => Scene.Unsaved ? "UNSAVED_RETURN" : "CONFIRM_RETURN",
            Screen.Confirm when Scene.Unsaved => "UNSAVED",
            _ => Scene.Page.ToString().ToUpperInvariant()
        }), TextRole.PanelTitle, Aqua, 325);
        Line(82, 224, Scene.Page == Screen.Settings ? 550 : 404, 224, Frame);
        int index = 0;
        foreach (string action in Scene.Options)
        {
            Rect2 area = MenuRow(index);
            if (Scene.Page == Screen.Settings) { Setting(index++, action, area); continue; }
            float y = area.Position.Y;
            bool available = Scene.Available(action);
            bool focus = Scene.Choice == index;
            DrawRect(area, focus ? Aqua : new Color("102437"));
            Color color = focus ? Ink : available ? White : new("728494");
            string label = T(action);
            float baseline = y + 32;
            Styled(99, baseline, label, TextRole.MainMenu, color, 262);
            if (focus && action is "NEW" or "LOAD" or "SAVE" or "SETTINGS" or "END_GAME" or "QUIT" or "SAVE_RETURN" or "SAVE_QUIT") Text(373, baseline, "→", 22, Ink, true);
            int row = index;
            if (available) _buttons.Add((area, () => Scene.SelectRow(row, Scene.Page != Screen.Hangar)));
            index++;
        }
        if ((Scene.Notice ?? (Scene.Page == Screen.Title ? Scene.BindingWarning : null)) is { } notice)
            Text(81, Scene.Page == Screen.Hangar ? 568 : 599, T(notice), 16, notice == "SAVED" ? Aqua : Warn, true, 325);
        if (Scene.Page == Screen.Hangar)
        {
            HangarAffiliation();
            HangarReadout();
            return;
        }
        if (Scene.Page == Screen.Title)
        {
            Panel(929, 598, 300, 74);
            Text(951, 629, T("A"), 19, White, true);
            Text(951, 654, "HESTIA    /    400 km    /    12 D + 2 X", 14, Aqua);
        }
    }

    private static string TimeLabel(TimeMode mode) => "TIME_" + mode.ToString().ToUpperInvariant();

    private void ScrollBar(float x, float y, float height, int first, int visible, int count)
    {
        if (count <= visible) return;
        float thumb = Math.Max(12, height * visible / count);
        float offset = (height - thumb) * Math.Clamp(first / (float)(count - visible), 0, 1);
        DrawRect(new Rect2(x, y, 5, height), Frame);
        DrawRect(new Rect2(x, y + offset, 5, thumb), Aqua);
    }

    private void Setting(int index, string action, Rect2 area)
    {
        bool selected = Scene.Choice == index;
        float y = area.Position.Y;
        DrawRect(area, selected ? new Color("205155") : new Color("102437"));
        if (selected) DrawRect(area, Aqua, false);
        bool navigation = action is "BINDINGS" or "BACK";
        bool number = CabinAudio.Channels.Contains(action);
        Text(94, y + 22, T(action), 17, White, true, navigation ? 405 : 222);
        string value = action switch
        {
            "LANGUAGE" => Culture.Name == "pl" ? "Polski" : "English",
            "TIME_CONTROL" => T(TimeLabel(Scene.TimeControl)),
            "LIGHTS" => T(Scene.SteadyLights ? "STEADY" : "PULSE"),
            "DISPLAY" => T(Scene.Fullscreen ? "FULL" : "WINDOW"),
            _ => number ? Scene.Sound.Level(action) + " %" : "→"
        };
        float right = number ? 496 : 535;
        Text(316, y + 22, value, 17, Aqua, true, right - 316, HorizontalAlignment.Right);
        if (selected && number)
        {
            _buttons.Add((new(394, y, 38, 32), () => Scene.Dispatch("settings.decrease")));
            _buttons.Add((new(507, y, 38, 32), () => Scene.Dispatch("settings.increase")));
        }
        if (number)
        {
            Text(406, y + 23, "‹", 22, Aqua, true);
            Text(522, y + 23, "›", 22, Aqua, true);
        }
        if (selected && !navigation && !number)
        {
            float width = Width(value, Typography.SemiBold, 17) + 22;
            _buttons.Add((new(546 - width, y, width, 32), () => Scene.Dispatch("ui.activate")));
        }
        _buttons.Add((area, () => Scene.SelectRow(index, selected && navigation)));
    }

    private void HangarAffiliation()
    {
        const string previous = "hangar.affiliation_previous", next = "hangar.affiliation_next";
        Line(82, 469, 404, 469, Frame);
        Styled(82, 493, T("AFFILIATION"), TextRole.HudLabel, Aqua, 322);
        ButtonAt(82, 503, 48, "‹", () => Scene.Dispatch(previous));
        DrawRect(new Rect2(136, 503, 214, 40), new Color("142d41"));
        DrawTextureRect(_affiliationMarks[Scene.SelectedAffiliation], new Rect2(144, 511, 48, 24), false);
        Text(199, 529, AffiliationName(Scene.SelectedAffiliation), 18, White, true, 143, HorizontalAlignment.Center);
        ButtonAt(356, 503, 48, "›", () => Scene.Dispatch(next));
        var finish = Scene.FinishPreview;
        void Change(string id, int y, string label, string value)
        {
            string key = Shortcut(id);
            ButtonAt(468, y, 352, $"{key}  {T(label)} · {value.ToUpperInvariant()}   ›", () => Scene.Dispatch(id), false, 34);
        }
        Change("hangar.paint", 554, "SHIP_PAINT", finish.Preset);
        Change("hangar.mark", 593, "SHIP_BADGE", finish.Badge);
        string prefix = Scene.Finish.Atlas == StationOperator.Automatic ? T("AUTO") + " / " : "";
        Change("hangar.operator", 632, "ATLAS_OPERATOR", prefix + Scene.AtlasOperator);
        ButtonAt(80, 588, 326, T("START_FLIGHT"), () => Scene.Dispatch("ui.activate"), true, 50);
    }

    private void HangarReadout()
    {
        // Keep the first line below the deployed feet of Polaris throughout its rotation.
        const float left = 866, baseline = 597;
        const int charactersPerSecond = 34;
        int remaining = 1 + (int)(Scene.InspectionSeconds * charactersPerSecond);
        Rect2 cursor = default;

        void Write(float x, float y, string text, Font font, int size, Color ink)
        {
            if (remaining <= 0) return;
            string visible = text[..Math.Min(remaining, text.Length)];
            float end = Glyphs(x, y, visible, font, size, ink);
            cursor = new(end + 3, y - size * .8f, size * .5f, size);
            remaining -= visible.Length;
        }

        void Field(float y, string label, string value)
        {
            remaining -= 4; // Pause briefly at each line break.
            Write(left, y, T(label) + ":", Digits, 17, Muted);
            Write(left + 125, y, value, Digits, 17, Aqua);
        }

        var hull = HullProfile.For(Scene.Selection);
        Vec3 size = hull.Max - hull.Min;
        Write(left, baseline, Scene.Selection.ToString().ToUpperInvariant(), Typography.For(TextRole.PanelTitle).Font, 26, White);
        Field(baseline + 30, "DIMENSIONS", $"{Number(size.X, 1)} × {Number(size.Y, 1)} × {Number(size.Z, 1)} m");
        Field(baseline + 55, "HULL_MASS", Number(hull.Mass / 1000, 0) + " t");
        Field(baseline + 80, "DOCK_PORT", T(hull.Receiver.Normal.Y > 0 ? "TOP_DOCK" : "NOSE_DOCK"));
        if (Scene.InspectionSeconds % 1 < .55) DrawRect(cursor, Aqua);
    }

    private string DisplayName(CatalogNode node) => node.Body is { Kind: "primary" } b ? NameOf(b.Instrument) : node.Name;

    private void Diagram(CatalogNode selected)
    {
        var host = selected.Parent ?? selected;
        // Keep the outer orbit and its selection ring below the diagram title.
        var center = new Vector2(902, 337);
        var group = host.Children.Take(8).ToList();
        if (selected != host && !group.Contains(selected)) group.Add(selected);
        DrawRect(new Rect2(611, 232, 586, 190), new Color("0a1e2d"));
        void Dot(CatalogNode node, Vector2 at, float radius)
        {
            bool active = node == selected;
            Color color = node.Body?.Category == BodyType.Star ? Warn : active ? Aqua : White;
            DrawCircle(at, radius, color, true, -1, true);
            if (active) DrawCircle(at, radius + 5, Aqua, false, 1.8f, true);
            if (active || node == host || group.Count <= 3)
                Styled(at.X - 74, at.Y + (at.Y > 390 ? -15 : radius + 19), DisplayName(node), TextRole.ObjectName, color, 148, HorizontalAlignment.Center);
        }
        var dots = new List<(CatalogNode, Vector2)>();
        for (int i = 0; i < group.Count; i++)
        {
            float radius = 52 + (i + 1) * 195f / group.Count;
            Vector2 Point(float angle) => center + new Vector2(Mathf.Cos(angle), .27f * Mathf.Sin(angle)) * radius;
            var orbit = Enumerable.Range(0, 97).Select(n => Point(Mathf.Tau * n / 96)).ToArray();
            DrawPolyline(orbit, group[i] == selected ? Aqua : Frame, 1, true);
            dots.Add((group[i], Point(i * 2.4f + .38f)));
        }
        Dot(host, center, 11);
        foreach (var (node, point) in dots) Dot(node, point, node == selected ? 6 : 4);
        Styled(624, 252, T("SCHEMATIC"), TextRole.HudLabel, Soft);
    }

    private void Directory()
    {
        Panel(40, 35, 1200, 650);
        Styled(74, 89, T("CATALOG"), TextRole.PanelTitle, White, 300);
        Text(385, 76, "NASA / JPL     ·     2026-12-25", 16, Soft);
        if (Scene.Selected?.UsesCsoc == true) Text(385, 100, "CSOC    /    " + T("CSOC"), 16, Aqua, false, 620);
        ButtonAt(1034, 60, 162, T("BACK"), () => Scene.Dispatch("ui.back"));
        Line(74, 115, 1196, 115, Frame);
        DrawRect(new Rect2(75, 131, 472, 40), new Color("142d41"));
        if (Scene.Query.Length == 0) Text(89, 157, T("SEARCH"), 17, Soft, true, 446);
        else
        {
            const float available = 440;
            Text(89, 157, Scene.Query, 17, Aqua, true, available);
            if (Scene.SearchCaret)
                DrawRect(new Rect2(92 + Math.Min(available, Width(Scene.Query, size: 17)), 141, 2, 20), Aqua);
        }
        ButtonAt(75, 179, 48, "‹", () => Scene.Dispatch("catalog.category_previous"));
        ButtonAt(129, 179, 364, T(Scene.FilterType.ToString().ToUpperInvariant()), () => Scene.Dispatch("ui.focus_next"), Scene.Categories);
        ButtonAt(499, 179, 48, "›", () => Scene.Dispatch("catalog.category_next"));
        var results = Scene.Results;
        int offset = Scene.Index / SessionScene.PageSize * SessionScene.PageSize;
        ScrollBar(555, 229, 356, offset, SessionScene.PageSize, results.Length);
        for (int i = offset; i < Math.Min(offset + SessionScene.PageSize, results.Length); i++)
        {
            int k = i;
            var node = results[i];
            bool focus = !Scene.Categories && i == Scene.Index, expanded = Scene.Tree.Expanded(node);
            bool branch = !Scene.Searching && node.Children.Count > 0;
            float y = 229 + (i - offset) * 36;
            float x = 81 + (Scene.Searching ? 0 : node.Depth * 24);
            var area = new Rect2(75, y, 472, 32);
            DrawRect(area, focus ? Aqua : new Color("12293b"));
            if (branch)
            {
                Text(x, y + 22, expanded ? "−" : "+", 20, focus ? Ink : Aqua, true, 24, HorizontalAlignment.Center);
                _buttons.Add((new(x, y, 27, 32), () => Scene.Branch(k, !expanded)));
            }
            string label = DisplayName(node);
            if (Scene.Searching && node.Parent != null) label += "   ·   " + DisplayName(node.Parent);
            Text(x + 29, y + 22, label, 17, focus ? Ink : White, focus, 427 - (x - 81));
            _buttons.Add((area, () => Scene.SelectResult(k)));
        }
        ButtonAt(75, 600, 218, T("CLEAR_FILTERS"), () => Scene.Dispatch("catalog.clear"));
        ButtonAt(302, 600, 245, T("ENCYCLOPEDIA"), () => Scene.Dispatch("info.library"));
        int page = 0;
        foreach (string command in new[] { "ui.first", "ui.page_up", "ui.page_down", "ui.last" })
            ButtonAt(611 + 149 * page++, 646, 137, command switch { "ui.first" => "«", "ui.page_up" => "‹", "ui.page_down" => "›", _ => "»" }, () => Scene.Dispatch(command), false, 30);
        if (Scene.Notice != null) Text(611, 600, T(Scene.Notice), 16, Warn, true, 576);
        Line(576, 145, 576, 650, Frame);
        if (Scene.SelectedNode is not { } current)
        {
            Text(611, 173, T("NO_RESULTS"), 21, White, true);
            return;
        }
        Text(1000, 155, (Scene.Index + 1) + " / " + results.Length, 16, Soft, true, 198, HorizontalAlignment.Right);
        Text(611, 196, DisplayName(current), 28, White, true, 586);
        Diagram(current);
        if (current.Body is not { } obj) return;
        Text(611, 155, T(obj.Category.ToString().ToUpperInvariant()), 19, Aqua, true, 360);
        Text(611, 219, (obj.Designation + "    " + (current.Parent == null ? "" : DisplayName(current.Parent))).Trim(), 15, Soft, false, 576);
        if (obj.Satellite)
        {
            var axis = obj.SatelliteAxis.Length > 0 ? obj.SatelliteAxis + " km" : "—";
            var period = obj.SatellitePeriod.Length > 0 ? obj.SatellitePeriod + (obj.Kind == "sat" ? " " + T("CATALOG_DAY") : " h") : "—";
            Text(611, 451, $"{T("DISCOVERED")}  {obj.DiscoveryYear}      a  {axis}      P  {period}", 16, White, false, 585);
            Text(611, 477, T("CATALOG_SOURCE"), 15, Soft);
        }
        else
        {
            var size = obj.DiameterKm is double diameter ? Number(diameter, 2) +
                (obj.DiameterSigma is double sigma ? " ± " + Number(sigma, 2) :
                obj.DiameterBounds.Length > 0 ? " " + obj.DiameterBounds : "") + " km" :
                obj.NasaDiameterKm is double published ? "≈ " + Number(published, 0) + " km · NASA" :
                "≈ " + Number(obj.Radius / 500, 2) + " km · CSOC";
            Text(611, 451, T("DIAMETER") + "    " + size + (obj.AxisAu is double a ? "      a  " + Number(a, 4) + " au" : ""), 16, White, false, 585);
            Text(611, 477, T(obj.Kind == "primary" ? "SOURCE" : obj.CanPoint ? "ELEMENTS" : "ELEMENTS_ONLY"), 15, Soft, false, 585);
        }
        if (obj.CanPoint && !Flight.FarSide)
            ButtonAt(611, 493, 285, KeyLabel("scope.open", "OBSERVE"), () => Scene.PointResult());
        else Text(611, 520, T("NO_POINTING"), 15, Soft, false, 285);
        if (Scene.Searching) ButtonAt(910, 493, 285, T("BROWSE_TREE"), () => Scene.Branch(Scene.Index, true));
        TargetButtons(611, 539, 584);
        ButtonAt(611, 609, 584, KeyLabel("nav.pin", "ADD_VISIT"), () => Scene.Dispatch("nav.pin"), false, 31);
        if (Scene.Notice == null) Text(611, 600, OrbitData(obj), 16, obj.GeneratedPath ? Warn : Soft, true, 576);
    }

    private void TargetButtons(float x, float y, float width)
    {
        if (Scene.SourceBody == null && Scene.Article != "K27") return;
        bool both = Scene.SourceBody?.Destination != null;
        string label = Scene.WaitingPlanner ? "INSERT" : "PLAN_TO";
        ButtonAt(x, y, both ? width * .5f - 6 : width, KeyLabel("nav.target", label), () => Scene.Dispatch("nav.target"), true);
        if (both) ButtonAt(x + width * .5f + 6, y, width * .5f - 6, KeyLabel("nav.orbit_target", label) +
            " · " + T("ORBIT_KEY"), () => Scene.Dispatch("nav.orbit_target"));
    }

    private void SurveyBulletin()
    {
        int index = Scene.Bulletin;
        var report = SurveyReport.S17[index - 1];
        var copy = Culture.Name == "pl" ? report.Pl : report.En;
        Text(610, 163, T("SURVEY_ARCHIVE"), 15, Soft, false, 310);
        ButtonAt(962, 132, 52, "‹", () => Scene.Dispatch("info.left"));
        Text(1014, 158, $"{index} / {Flight.SurveyCount}", 16, White, true, 116, HorizontalAlignment.Center);
        ButtonAt(1130, 132, 52, "›", () => Scene.Dispatch("info.right"));
        Text(385, 201, report.Source, 16, Aqua, true, 398);
        Text(795, 201, $"{T("PUBLISHED")} {report.Published:yyyy-MM-dd}    {T("RECEIVED")} T+{Clock(report.Received)}",
            15, Soft, false, 390, HorizontalAlignment.Right);
        Text(385, 235, copy.Headline, 21, White, true, 799);
        Text(385, 264, copy.Evidence, 16, White, false, 799);
        Text(385, 290, copy.Finding, 16, White, false, 799);
        Text(385, 320, copy.Status, 16, Aqua, true, 380);
    }

    private void Information()
    {
        Panel(40, 35, 1200, 650);
        Styled(74, 89, T("INFO"), TextRole.PanelTitle, White);
        ButtonAt(273, 60, 176, KeyLabel("info.news", "KEY_INFO_NEWS") + "   " + Flight.News(NewsFilter.Unread).Length, () => Scene.Dispatch("info.news"));
        ButtonAt(461, 60, 157, KeyLabel("science.open", "SCI_TITLE"), () => Scene.Dispatch("science.open"));
        ButtonAt(630, 60, 197, T("ENCYCLOPEDIA"), () => Scene.Dispatch("info.library"));
        ButtonAt(839, 60, 183, KeyLabel("catalog.toggle", "CATALOG"), () => Scene.Dispatch("catalog.toggle"));
        ButtonAt(1034, 60, 162, KeyLabel("ui.back", "CLOSE"), () => Scene.Dispatch("ui.back"));
        Line(74, 115, 1196, 115, Frame);
        var keys = Scene.Articles;
        for (int i = 0; i < keys.Length; i++)
        {
            float y = 134 + i * 32;
            var rect = new Rect2(72, y, 270, 30);
            bool active = Scene.Article == keys[i];
            DrawRect(rect, active ? Aqua : new Color("142d41"));
            Text(86, y + 21, NameOf(keys[i]), 16, active ? Ink : White, active, 245);
            int k = i;
            _buttons.Add((rect, () => Scene.SelectArticle(k)));
        }
        if (Scene.Article.Length == 0)
        {
            Text(385, 167, T("TARGET_MISSING"), 18, Warn);
            return;
        }
        bool survey = Scene.Article == "S17" && Scene.Bulletin > 0;
        Text(385, 167, NameOf(Scene.Article), 26, Aqua, true, survey ? 215 : 790);
        if (survey) SurveyBulletin();
        else if (Scene.Article == "K27" || Scene.Article == "S17" || Scene.Article == "55CNC")
        {
            string key = Scene.Article switch
            {
                "K27" => Flight.Identified ? "FOUND" : Flight.Located ? "FIT" : "REPORT",
                "S17" => "NEWS0",
                _ => "ARCHIVE"
            };
            Text(385, 213, T(key), 19, White, true, 799);
            Styled(385, 247, T(key + "_NOTE"), TextRole.Body, Soft, 799);
        }
        else
        {
            var id = Scene.Article;
            double radius = Scene.SourceBody!.Radius;
            Styled(385, 213, T("RADIUS"), TextRole.HudLabel, Soft, 140);
            Reading(530, 213, 184, Number(radius / 1000, 1), "km", White);
            Styled(385, 247, Scene.SourceBody.UsesCsoc ? OrbitData(Scene.SourceBody) : T(id == World.Phobos ? "PHOBOS_NOTE" : "SOURCE"), TextRole.Body, Soft, 796);
        }
        int offset = survey ? 38 : 0;
        if (!Flight.FarSide)
        {
            Text(survey ? 795 : 385, 285 + offset, T(Flight.Visible(Scene.Article) ? "CLEAR_SKY" : "BLOCKED"), 16, Warn, true, survey ? 390 : 799);
            ButtonAt(385, 312 + offset, 218, KeyLabel("scope.open", "OBSERVE"), () => Scene.Dispatch("scope.open"), true);
            TargetButtons(615, 312 + offset, 567);
        }
        Line(385, 381 + offset, 1196, 381 + offset, Frame);
        Styled(385, 420 + offset, T("LOG"), TextRole.PanelTitle, Aqua);
        if (Flight.Log.Count > 5)
        {
            ScrollBar(1190, 438 + offset, 125, Scene.LogPage * 5, 5, Flight.Log.Count);
            Text(890, 419 + offset, (Scene.LogPage + 1) + " / " + ((Flight.Log.Count + 4) / 5), 16, Soft, true);
            ButtonAt(980, 392 + offset, 94, "‹", () => Scene.Dispatch("info.page_up"));
            ButtonAt(1088, 392 + offset, 94, "›", () => Scene.Dispatch("info.page_down"));
        }
        int row = 0;
        foreach (var e in Flight.Log.Reverse().Skip(Scene.LogPage * 5).Take(5))
        {
            float y = 454 + offset + row++ * (survey ? 25 : 29);
            Styled(385, y, Clock(e.Tick / (double)Flight.Rate), TextRole.Telemetry, Soft);
            Text(546, y, NameOf(e.Id), 16, White, true, 638);
        }
        if (row == 0) Text(385, 454 + offset, T("EMPTY"), 16, Soft);
        if (Scene.Notice != null) Text(385, 634, T(Scene.Notice), 16, Warn, false, 807);
    }

    private void Instrument()
    {
        TelescopeControls();
        Panel(18, 16, 1244, 66);
        Text(44, 57, T("OBSERVE") + "    /    " + NameOf(Scene.Article), 21, Aqua, true, 630);
        string field = Scene.ScopeField.ToString("0.###", Culture);
        Styled(735, 56, Clock(Flight.Seconds) + "   TDB    /    " + field + "°", TextRole.Telemetry, White);
        ButtonAt(1060, 28, 173, KeyLabel("ui.back", "CLOSE"), () => Scene.Dispatch("ui.back"));
        Panel(154, 553, 972, 56);
        ButtonAt(165, 561, 72, Shortcut("scope.previous"), () => Scene.Dispatch("scope.previous"));
        ButtonAt(1043, 561, 72, Shortcut("scope.next"), () => Scene.Dispatch("scope.next"));
        Centered(588, $"{Scene.Choice + 1} / {Scene.Articles.Length}     ·     " +
            (!Scene.TargetInField ? T("SCI_OUTSIDE") : Flight.Occluder(Scene.Article) is { } blocker ? T("BLOCKER") + " · " + NameOf(blocker) :
                T(Scene.Notice ?? "CLEAR_SKY")), 17, Soft, true, 790);
        Panel(18, 621, 1244, 78);
        ButtonAt(40, 640, 320, KeyLabel("scope.record", "RECORD"), () => Scene.Dispatch("scope.record"));
        TargetButtons(388, 640, 844);
        if (Scene.Article == "K27" && Scene.ScopeCentered)
        {
            DrawCircle(new(640, 360), Flight.Located ? 5 : 15, Warn, false, 2, true);
            Centered(510, T(Flight.Located ? "FIT" : "BASELINE"), 17, Warn, true, 810);
        }
    }

}
