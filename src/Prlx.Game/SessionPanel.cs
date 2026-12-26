// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

internal partial class SessionPanel : PilotPanel
{
    internal SessionScene Scene { get; init; } = null!;
    private readonly List<(Rect2 Area, Action Select)> _buttons = [];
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
    private string OrbitRange(CatalogOrbit orbit) => FormatRange((BodyCatalog.Get(orbit.BodyId).Center(Flight.Seconds).Position - Flight.Ship.Position).Length);
    private string Station(string id) => id switch
    {
        EarthStations.A or EarthStations.B or World.Relay => NameOf(id),
        World.Moon => T("LUNAR_STATION"),
        World.Far => T("FAR_STATION"),
        _ => T("STATION_PREFIX") + " " + NameOf(id)
    };
    private string Id(Berth berth) => Station(berth.StationId) + " / " + berth.Code;
    private string Range => FormatRange(Flight.RangeTo(Scene.Page == Screen.Navigation ? Scene.Draft : Flight.Target));
    private string FormatRange(double distance) => distance > 1e10 ? Number(distance / World.Au, 3) + " au" : distance > 1e7 ? Number(distance / 1000, 0) + " km" : distance < 1000 ? Number(distance) + " m" : Number(distance * .001) + " km";
    private static string Clock(double seconds) =>
        FormattableString.Invariant($"{(long)seconds / 3600:00}:{(int)(seconds / 60 % 60):00}:{(int)(seconds % 60):00}");

    public override void _Ready()
    {
        base._Ready();
        HideLanguageButtons();
        LoadHudIcons();
    }

    internal bool Click(Vector2 point)
    {
        if (Scene.Page == Screen.Flight) return ClickHud(point);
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
            case Screen.Flight: Hud(); break;
            case Screen.Information: Information(); break;
            case Screen.Catalog: Directory(); break;
            case Screen.Telescope: Instrument(); break;
            case Screen.Navigation: Navigation(); break;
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

    private string SaveLabel(FlightSession game)
    {
        string location = game.Orbit is { } orbit ? T(game.Orbiting ? "ORBIT_KEY" : "EN_ROUTE") + " " + NameOf(orbit.BodyId) : game.Attached is { } port ? Id(port) : game.Landed ? NameOf(game.Target.StationId) :
            T("EN_ROUTE") + " " + Station(game.Target.StationId);
        return $"{T("PLAYTHROUGH")} {game.Playthrough} - {location} - {Clock(game.PlaySeconds)}";
    }

    private void Slots()
    {
        Panel(150, 43, 980, 634);
        bool save = Scene.Page == Screen.Save;
        int offset = Scene.Choice / 10 * 10;
        Styled(190, 100, T(save ? "SAVE" : "LOAD"), TextRole.PanelTitle, White);
        ButtonAt(880, 67, 210, "Esc   " + T("BACK"), () => Scene.Press(Key.Escape));
        int first = save ? 1 : 0;
        for (int i = 0; i < 10 && offset + i + first <= SaveSlots.Count; i++)
        {
            int slot = first + offset + i;
            string label = !Scene.Saves.TryGetValue(slot, out var item) ? T("FREE_SLOT") :
                item.Game is { } game ? SaveLabel(game) : T("BAD_SAVE");
            float y = 131 + i * 44;
            Text(190, y + 26, slot == 0 ? T("CHECKPOINT") : $"{slot:00}", 16, Soft, true, 146);
            ButtonAt(345, y, 745, label, () => Scene.PickSlot(slot), offset + i == Scene.Choice, 39);
        }
        ButtonAt(190, 596, 132, "PgUp", () => Scene.Press(Key.Pageup));
        ButtonAt(333, 596, 132, "PgDn", () => Scene.Press(Key.Pagedown));
        Text(485, 623, $"{1 + offset / 10} / {(SaveSlots.Count - first) / 10 + 1}", 18, Aqua);
        Text(565, 622, T(Scene.Notice ?? "MENU_KEYS"), 16, Scene.Notice == null ? Soft : Fault, false, 525);
    }

    private void Menu()
    {
        Panel(48, 48, 391, 624);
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
        Line(82, 224, 404, 224, Frame);
        int index = 0;
        foreach (string action in Scene.Options)
        {
            var y = Scene.Page == Screen.Settings ? 235 + index * 51 : 240 + index * 55;
            bool available = Scene.Available(action);
            bool focus = Scene.Choice == index;
            Rect2 area = new(80, y, 326, 50);
            DrawRect(area, focus ? Aqua : new Color("102437"));
            Color color = focus ? Ink : available ? White : new("728494");
            string label = T(action);
            if (CabinAudio.Channels.Contains(action))
                label += "   ‹ " + Scene.Sound.Level(action) + " % ›";
            if (action == "LANGUAGE") label += "    /    " + (Culture.Name == "pl" ? "Polski" : "English");
            if (action == "DISPLAY") label += "    /    " + T(Scene.Fullscreen ? "FULL" : "WINDOW");
            Styled(99, y + 32, label, TextRole.MainMenu, color, 262);
            if (focus) Text(373, y + 32, "→", 22, Ink, true);
            if (available) _buttons.Add((area, () => Scene.Activate(action)));
            index++;
        }
        if (Scene.Notice is { } notice) Text(81, 596, T(notice), 16, notice == "SAVED" ? Aqua : Warn, true, 325);
        Line(82, 604, 404, 604, Frame);
        Text(82, 640, T("MENU_KEYS"), 15, Soft, false, 325);
        if (Scene.Page == Screen.Hangar)
        {
            var hull = HullProfile.For(Scene.Selection);
            Vec3 size = hull.Max - hull.Min;
            Panel(581, 570, 648, 102);
            Styled(605, 605, Scene.Selection.ToString().ToUpperInvariant(), TextRole.PanelTitle, White, 270);
            Text(605, 644, $"{Number(size.X, 1)} × {Number(size.Y, 1)} × {Number(size.Z, 1)} m   /   {hull.Mass / 1000} t", 17, Aqua);
            Text(898, 605, T(Scene.Selection == HullType.Polaris ? "TOP_DOCK" : "NOSE_DOCK"), 17, Soft, true, 300, HorizontalAlignment.Right);
            Text(998, 644, "Enter   /   " + T("BOARD_SHIP"), 17, White, true, 200, HorizontalAlignment.Right);
        }
        if (Scene.Page == Screen.Title)
        {
            Panel(929, 598, 300, 74);
            Text(951, 629, T("A"), 19, White, true);
            Text(951, 654, "HESTIA    /    400 km    /    12 D + 2 X", 14, Aqua);
        }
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
        ButtonAt(1034, 60, 162, "Esc   " + T("BACK"), () => Scene.Press(Key.Escape));
        Line(74, 115, 1196, 115, Frame);
        DrawRect(new Rect2(75, 131, 472, 40), new Color("142d41"));
        Text(89, 157, Scene.Query.Length == 0 ? T("SEARCH") : Scene.Query + "_", 17, Scene.Query.Length == 0 ? Soft : Aqua, true, 446);
        ButtonAt(75, 179, 48, "‹", () => Scene.CycleType(-1));
        ButtonAt(129, 179, 364, "F3    " + T(Scene.FilterType.ToString().ToUpperInvariant()), () => Scene.CycleType(1), Scene.FilterType != BodyType.All);
        ButtonAt(499, 179, 48, "›", () => Scene.CycleType(1));
        var results = Scene.Results;
        int offset = Scene.Index / SessionScene.PageSize * SessionScene.PageSize;
        for (int i = offset; i < Math.Min(offset + SessionScene.PageSize, results.Length); i++)
        {
            int k = i;
            var node = results[i];
            bool focus = i == Scene.Index, expanded = Scene.Tree.Expanded(node);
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
            _buttons.Add((area, () => Scene.Highlight(k)));
        }
        Text(75, 618, T("CATALOG_KEYS"), 15, Soft, false, 475);
        Text(75, 648, T("CATALOG_HINT"), 15, Aqua, false, 475);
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
            ButtonAt(611, 493, 285, "Enter    /    " + T("OBSERVE"), () => Scene.Press(Key.Enter));
        else Text(611, 520, T("NO_POINTING"), 15, Soft, false, 285);
        if (Scene.Searching) ButtonAt(910, 493, 285, T("BROWSE_TREE"), () => Scene.Press(Key.Right));
        bool available = Flight.CanPlan && !Flight.FarSide;
        if (available)
        {
            if (obj.Destination is { } site)
                ButtonAt(611, 547, 285, "F4   " + Station(site), () => Scene.PlanCatalog(obj, false), true);
            bool both = obj.Destination != null;
            ButtonAt(both ? 910 : 611, 547, both ? 285 : 584, (both ? "Shift+F4   " : "F4   ") + T("ORBIT_GOAL"),
                () => Scene.PlanCatalog(obj, true), !both);
        }
        Text(611, 609, Scene.Notice != null ? T(Scene.Notice) : !available ? T("ROUTE_DEPARTURE") : OrbitData(obj), 16,
            obj.GeneratedPath || Scene.Notice != null ? Warn : Soft, true, 576);
        foreach (var (label, key, i) in new[] { ("Home", Key.Home, 0), ("PgUp", Key.Pageup, 1), ("PgDn", Key.Pagedown, 2), ("End", Key.End, 3) })
            ButtonAt(611 + 149 * i, 624, 137, label, () => Scene.Press(key));
    }

    private void Information()
    {
        Panel(40, 35, 1200, 650);
        Styled(74, 89, T("INFO"), TextRole.PanelTitle, White);
        ButtonAt(755, 60, 243, "Tab    " + T("CATALOG"), () => Scene.Press(Key.Tab));
        ButtonAt(1034, 60, 162, "Esc   " + T("CLOSE"), () => Scene.Press(Key.Escape));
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
        Text(385, 167, NameOf(Scene.Article), 26, Aqua, true, 790);
        if (Scene.Article == "K27" || Scene.Article == "S17" || Scene.Article == "55CNC")
        {
            string key = Scene.Article switch
            {
                "K27" => Flight.Identified ? "FOUND" : Flight.Located ? "FIT" : "REPORT",
                "S17" => "NEWS" + Scene.Bulletin,
                _ => "ARCHIVE"
            };
            if (Scene.Article == "S17" && Scene.Bulletin > 0)
            {
                ButtonAt(865, 132, 52, "←", () => Scene.Press(Key.Left));
                Text(931, 158, "T+" + Clock(FlightSession.BulletinTimes[Scene.Bulletin - 1]) + "   " + Scene.Bulletin + " / " + Math.Min(3, Flight.Reports), 16, White, true, 188);
                ButtonAt(1130, 132, 52, "→", () => Scene.Press(Key.Right));
            }
            Text(385, 213, T(key), 19, White, true, 799);
            Styled(385, 247, T(key + "_NOTE"), TextRole.Body, Soft, 799);
        }
        else
        {
            var id = Scene.Article;
            var site = id == "sun" ? null : World.Host(id);
            double radius = id == "sun" ? 6.96e8 : id == World.Phobos ? MarsSystem.PhobosRadius : site!.Radius;
            Styled(385, 213, T("RADIUS"), TextRole.HudLabel, Soft, 140);
            Reading(530, 213, 184, Number(radius / 1000, 1), "km", White);
            Styled(385, 247, T(id == World.Phobos ? "PHOBOS_NOTE" : "SOURCE"), TextRole.Body, Soft, 796);
        }
        if (!Flight.FarSide)
        {
            Text(385, 285, T(Flight.Visible(Scene.Article) ? "CLEAR_SKY" : "BLOCKED"), 16, Warn, true);
            ButtonAt(385, 312, 380, "Enter     /     " + T("OBSERVE"), () => Scene.Press(Key.Enter), true);
            ButtonAt(780, 312, 402, "B     /     " + T("PLAN"), () => Scene.Press(Key.B));
        }
        Line(385, 381, 1196, 381, Frame);
        Styled(385, 420, T("LOG"), TextRole.PanelTitle, Aqua);
        if (Flight.Log.Count > 5)
        {
            Text(890, 419, (Scene.LogPage + 1) + " / " + ((Flight.Log.Count + 4) / 5), 16, Soft, true);
            ButtonAt(980, 392, 94, "PgUp", () => Scene.Press(Key.Pageup));
            ButtonAt(1088, 392, 94, "PgDn", () => Scene.Press(Key.Pagedown));
        }
        int row = 0;
        foreach (var e in Flight.Log.Reverse().Skip(Scene.LogPage * 5).Take(5))
        {
            float y = 454 + row++ * 29;
            Styled(385, y, Clock(e.Tick / (double)Flight.Rate), TextRole.Telemetry, Soft);
            Text(546, y, NameOf(e.Id), 16, White, true, 638);
        }
        if (row == 0) Text(385, 454, T("EMPTY"), 16, Soft);
        Text(385, 634, Scene.Notice != null ? T(Scene.Notice) : T("INFO_KEYS"), 16, Warn, false, 807);
    }

    private void Instrument()
    {
        Panel(18, 16, 1244, 66);
        Text(44, 57, T("OBSERVE") + "    /    " + NameOf(Scene.Article), 21, Aqua, true, 630);
        Styled(735, 56, Clock(Flight.Seconds) + "   TDB    /    12°", TextRole.Telemetry, White);
        ButtonAt(1060, 28, 173, "Esc   " + T("CLOSE"), () => Scene.Press(Key.Escape));
        Reticle();
        Panel(154, 569, 972, 38);
        Centered(594, T("TELESCOPE_TIP"), 16, Soft, false, 945);
        Panel(18, 621, 1244, 78);
        ButtonAt(40, 640, 287, "Enter   " + T("RECORD"), () => Scene.Press(Key.Enter), true);
        Text(371, 666, T(Scene.Notice ?? (Flight.Visible(Scene.Article) ? "CLEAR_SKY" : "BLOCKED")), 19, White, true, 820);
        if (Scene.Article == "K27")
        {
            DrawCircle(new(640, 360), Flight.Located ? 5 : 15, Warn, false, 2, true);
            Centered(510, T(Flight.Located ? "FIT" : "BASELINE"), 17, Warn, true, 810);
        }
    }

    private void Navigation()
    {
        Panel(40, 35, 1200, 650);
        Styled(75, 88, T("NAV"), TextRole.PanelTitle, White);
        ButtonAt(327, 49, 220, "I    " + T("INFO"), () => Scene.Press(Key.I));
        ButtonAt(327, 95, 220, "Tab   " + T("CATALOG"), () => Scene.Press(Key.Tab));
        Text(75, 123, T(Flight.FarSide ? "CENTAURI" : "SOL"), 15, Aqua, true);
        Text(620, 86, Flight.Attached is { } port ? T("DOCKED") + "    " + Id(port) : Leg(Flight.Leg), 20, Warn, true, 416);
        var orbital = Scene.DraftOrbit ?? (Flight.Orbiting ? null : Flight.Orbit);
        Text(620, 122, T("TARGET") + "    " + (orbital != null ? NameOf(orbital.BodyId) + "    /    " + OrbitRange(orbital) :
            Id(Scene.Draft) + "     /     " + Range), 19, Aqua, true, 582);
        ButtonAt(1060, 66, 142, "F4   " + T("CLOSE"), () => Scene.Press(Key.F4));
        Line(75, 148, 1205, 148, Frame);
        Line(585, 174, 585, 640, Frame);
        int row = 0;
        foreach (string station in Flight.AvailableStations)
        {
            float x = 76 + 240 * (row % 2), y = 154 + 37 * (row / 2);
            ButtonAt(x, y, 230, Station(station), () => Scene.Choose(new(station, 1)), orbital == null && Scene.Draft.StationId == station, 33);
            row++;
        }
        if (orbital == null)
        {
            string id = Scene.Draft.StationId;
            var ports = Flight.Berths(id);
            Text(76, 500, Station(id) + (Flight.Profile == null ? "" : "    /    " + Fleet.Layout(id)), 16, Soft, true, 474);
            int columns = ports.Length > 12 ? 7 : 6;
            for (int i = 0; i < ports.Length; i++)
            {
                var berth = ports[i];
                float width = 474f / columns;
                float x = 76 + i % columns * width, y = 512 + i / columns * 45;
                ButtonAt(x, y, width - 6, berth.Code, () => Scene.Choose(berth), berth == Scene.Draft);
                if (berth == Flight.Attached) Line(x, y + 40, x + width - 6, y + 40, Warn, 4);
            }
        }
        Text(80, 637, T(!Flight.CanPlan && !Flight.CanDivert ? "LOCKED" : "NAV_KEYS"), 16, Soft, false, 462, HorizontalAlignment.Center);
        if (orbital == null && !Flight.Failed && !Flight.InTransit && Flight.Target != Flight.Attached && Scene.Diversion == null)
            ButtonAt(969, 154, 229, "C   " + T(Flight.Target == Flight.Closed ? "REOPEN" : "CLOSE_PORT"), () => Scene.Press(Key.C));
        if (!Flight.CanPlan && Scene.Diversion == null)
        {
            Text(620, 230, Leg(Flight.Leg), 29, White, true);
            Text(620, 276, T(Flight.Automatic ? "AUTO" : "MANUAL"), 20, Aqua);
            Text(620, 323, orbital == null ? T(Flight.Closed == Flight.Target ? "CLOSED" : "RESERVED") : OrbitLabel(orbital), 17, Warn);
            Text(620, 370, T(Flight.CanDivert ? "DIVERT" : "CLOSE_NAV"), 17, Soft);
            return;
        }
        Styled(620, 200, T("PLAN"), TextRole.PanelTitle, White);
        if (Scene.Plan is { } plan)
        {
            Styled(788, 199, "Δv", TextRole.Body, Soft);
            ReadoutField(812, 199, 144, plan.DeltaV >= 10000 ? Number(plan.DeltaV / 1000, 1) + " km/s" : Number(plan.DeltaV, 1) + " m/s", Aqua);
            int i = 0;
            foreach (var step in plan.Events)
            {
                float y = 230 + 30 * i++;
                DrawCircle(new(628, y - 6), 4, Aqua);
                if (i < plan.Events.Length) Line(628, y, 628, y + 18, Frame, 2);
                Styled(649, y, Leg(step.Leg), TextRole.Body, White, 387);
                Styled(1056, y, "+" + Clock((step.Tick - plan.DepartureTick) / (double)Flight.Rate), TextRole.Telemetry, Soft, 140, HorizontalAlignment.Right);
            }
        }
        else if (orbital != null)
        {
            var body = BodyCatalog.Get(orbital.BodyId);
            Text(620, 252, NameOf(body.Id) + "     /     " + OrbitLabel(orbital), 25, White, true, 576);
            Styled(620, 297, T("ALT"), TextRole.HudLabel, Soft, 114);
            ReadoutField(740, 297, 160, FormatRange(orbital.Altitude), Aqua);
            Styled(920, 297, T("ORBIT_SPEED"), TextRole.HudLabel, Soft, 116);
            Reading(1040, 297, 156, Number(orbital.Speed, 2), "m/s", Aqua);
            Styled(620, 332, T("ORBIT_PERIOD"), TextRole.HudLabel, Soft, 144);
            Styled(768, 332, Clock(orbital.Period), TextRole.Telemetry, White, 100, HorizontalAlignment.Right);
            Text(620, 367, OrbitData(body), 16, body.UsesCsoc ? Warn : Soft, false, 575);
            if (body.UsesCsoc) Text(620, 391, T("CSOC"), 15, Soft, false, 575);
            Text(620, 418, Scene.Notice == null ? T("ORBIT_TIP") : T(Scene.Notice), 17, Scene.Notice == null ? Soft : Fault, false, 578);
        }
        else
        {
            string from = Flight.Orbiting ? T("ORBIT_KEY") + " " + NameOf(Flight.Orbit!.BodyId) : Id(Flight.Attached ?? Flight.Target);
            Text(620, 265, from + "     →     " + Id(Scene.Draft), 33, White, true, 578);
            Text(620, 322, T(Scene.Notice ?? (Scene.Draft == Flight.Closed ? "CLOSED" : Scene.Draft == Flight.Attached ? "SAME" : "EXPLAIN")), 18,
                Scene.Notice == null ? Soft : Warn, false, 580);
        }
        if (orbital != null)
        {
            ButtonAt(620, 472, 390, "O   " + OrbitLabel(orbital), () => Scene.Press(Key.O));
            ButtonAt(1020, 472, 178, "T   " + Flight.DurationPercent + " %", () => Scene.Press(Key.T));
            if (BodyCatalog.Get(orbital.BodyId).Destination is { } dock)
                ButtonAt(620, 527, 578, "R   " + Station(dock), () => Scene.Press(Key.R));
            ButtonAt(620, 590, 578, "Enter     /     " + T(Scene.Notice == "COMPUTING" ? "COMPUTING" : Scene.Plan == null ? "PREVIEW" : "FLY"), () => Scene.Press(Key.Enter), true);
            return;
        }
        if (Flight.LongRoute(Scene.Draft) && Scene.Draft.StationId is not (World.Far or World.Relay))
        {
            ButtonAt(620, 472, 202, "O   " + T(Flight.ReviewCapture ? "REVIEW" : "NO_REVIEW"), () => Scene.Press(Key.O), Flight.ReviewCapture);
            ButtonAt(830, 472, 138, "T   " + Flight.DurationPercent + " %", () => Scene.Press(Key.T));
            ButtonAt(976, 472, 50, "−", () => Scene.Press(Key.Pagedown));
            Reading(1034, 498, 104, "+" + Flight.OrbitOffsetKm, "km", Aqua);
            ButtonAt(1148, 472, 50, "+", () => Scene.Press(Key.Pageup));
        }
        else if (Flight.LocalTrip)
            ButtonAt(620, 472, 578, "O     /     " + T("VIA_ORBIT"), () => Scene.Press(Key.O));
        ButtonAt(620, 527, Flight.LocalTrip ? 281 : 578, "H     /     " + T(Scene.Hold ? "STOP" : "DIRECT"), () => Scene.Press(Key.H));
        if (Flight.LocalTrip)
            ButtonAt(909, 527, 289, "Y     /     " + T(Flight.ReturnPort != null ? "CANCEL_TRIP" : Scene.RoundTrip ? "STOP_OVER" : "SINGLE_TRIP"), () => Scene.Press(Key.Y), Scene.RoundTrip);
        if (Scene.Draft != Flight.Attached && Scene.Draft != Flight.Closed)
            ButtonAt(620, 590, 578, "Enter     /     " + T(Scene.Notice == "COMPUTING" ? "COMPUTING" : Scene.Plan == null ? "PREVIEW" : "FLY"), () => Scene.Press(Key.Enter), true);
    }

    private void Help()
    {
        Panel(220, 54, 840, 612);
        Styled(267, 113, T("HELP"), TextRole.PanelTitle, White);
        ButtonAt(830, 82, 180, "Esc    " + T("CLOSE"), () => Scene.Press(Key.Escape));
        (string, string)[] lines = [("F4  /  B", "NAV_HELP"), ("H  /  Enter", "PLAN_HELP"), ("U  /  P", "AUTO_HELP"),
            ("W S   A D   R F", "MOVE"), ("↑ ↓   ← →   Q E", "TURN"), ("Shift", "FINE"),
            ("1 – 5", "CAMERAS"), (T("SPACE")+"   Z X", "TIME"), ("F10", "MENU_HELP"),("I    G    L    V","EXTRA_HELP"),("O    T    PgUp / PgDn","ORBIT_HELP")];
        int i = 0;
        foreach (var (key, label) in lines)
        {
            int y = 175 + 44 * i++;
            Line(267, y - 34, 1012, y - 34, Frame);
            Text(267, y, key, 18, Aqua, true);
            Text(476, y, T(label), 18, White, false, 540);
        }
    }
}
