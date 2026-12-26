// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

internal enum Screen { Title, Hangar, Flight, Navigation, Help, Menu, Settings, Load, Save, Confirm, Overwrite, Information, Telescope, Catalog }

public partial class SessionScene : Node3D
{
    private readonly Scenario _basis = Main.LoadScenario();
    private readonly ConfigFile _display = new();
    private const string DisplayPath = "user://display.cfg";
    private SaveSlots _slots = null!;
    private readonly string _checkpoint = ProjectSettings.GlobalizePath("user://earth-checkpoint.json");
    private static readonly int[] Scales = [1, 10, 100, 1000, 10000, 100000, 1000000];
    private SessionPanel _panel = null!;
    private Screen _previous;
    private double _budget;
    private double _inspection;
    internal HullType Selection => (HullType)(Math.Clamp(Choice, 0, 3) + 1);
    private int _scale;
    private bool _waitNeutral;
    private bool _playing;
    internal Dictionary<int, SaveSlots.Entry> Saves { get; private set; } = [];
    internal bool Unsaved => _playing && !Flight.Failed && Flight.HasChanges;
    private Screen _cancelPage;
    private int _cancelChoice;
    private enum ExitTarget { MainMenu, Desktop }
    private ExitTarget? _exitTarget;
    internal bool ReturningToMenu => _exitTarget == ExitTarget.MainMenu;
    private int _slot;

    private void RefreshSlots() => Saves = _slots.Read().ToDictionary(x => x.Slot);
    private void AskQuit() => ConfirmExit(ExitTarget.Desktop);

    private void ConfirmExit(ExitTarget target)
    {
        if (_exitTarget != null || !IsProcessing()) return;
        _exitTarget = target;
        _cancelPage = Page;
        _cancelChoice = Choice;
        Open(Screen.Confirm);
    }

    private void CancelQuit()
    {
        _exitTarget = null;
        Open(_cancelPage);
        Choice = _cancelChoice;
    }

    private void FinishExit()
    {
        if (_exitTarget == ExitTarget.Desktop) { Quit(); return; }
        _exitTarget = null;
        _playing = false;
        Plan = null;
        Flight = new(_basis, HullType.Kepler);
        Open(Screen.Title);
    }

    internal void PickSlot(int slot)
    {
        if (Page == Screen.Load)
        {
            if (Saves.ContainsKey(slot)) Restore(_slots.FileName(slot));
            return;
        }
        Choice = slot - 1;
        _slot = slot;
        if (Saves.ContainsKey(slot)) Open(Screen.Overwrite);
        else WriteSlot();
    }

    private void WriteSlot()
    {
        if (!Store(_slots.FileName(_slot))) return;
        if (_exitTarget != null) { FinishExit(); return; }
        Open(Screen.Menu);
        Notice = "SAVED";
    }

    internal FlightSession Flight { get; private set; } = null!;
    internal SessionView View { get; private set; } = null!;
    internal Screen Page { get; private set; }
    internal bool Paused { get; private set; }
    internal int Speed => Flight.Cycling || Flight.Control != Activity.Cabin ? 1 : Math.Min(Scales[_scale], Flight.Cargo != null ? 100 : Flight.InTransit ? 10 : Flight.Powered ?
        (Flight.Leg == StationLeg.Transfer ? 1000000 : Flight.Leg is StationLeg.Depart or StationLeg.Rendezvous ? 100 : 1000)
        : Flight.Attached != null ? 10000 : 100);
    internal int Camera { get; private set; }
    internal int Choice { get; private set; }
    internal bool RoundTrip { get; private set; }
    internal bool Hold { get; private set; }
    private Task<(StationPreview? Plan, RouteIssue Issue)>? _pending;
    private StationPreview? _plan;
    internal StationPreview? Plan
    {
        get => _plan;
        private set { _pending = null; _plan = value; if (Notice == "COMPUTING") Notice = null; }
    }
    internal int Entry { get; private set; }
    internal int LogPage { get; private set; }
    internal int Bulletin { get; private set; }
    internal bool Relative { get; private set; }
    internal string[] Articles => [..(Flight.Reports>=4 ? new[]{"K27"} : Array.Empty<string>()), "S17",World.Phobos,World.Moon,World.Mars,
        "mercury","venus","jupiter","saturn","uranus","neptune","pluto","earth","sun","55CNC"];
    internal string Article => _catalogInstrument ?? Articles[Entry % Articles.Length];
    private Screen _catalogParent;
    private string? _catalogInstrument;
    internal string Query { get; private set; } = "";
    internal CatalogTree Tree { get; } = new();
    internal BodyType FilterType { get; private set; }
    internal bool Searching => FilterType != BodyType.All || Query.Trim().Length != 0;
    internal CatalogNode[] Results { get; private set; } = [];
    internal int Index { get; private set; }
    internal CatalogNode? SelectedNode => Results.Length > 0 ? Results[Index] : null;
    internal CatalogBody? Selected => SelectedNode?.Body;
    internal const int PageSize = 10;

    private void Filter(string query)
    {
        Query = query;
        Index = 0;
        Notice = null;
        Results = Tree.Rows(query, FilterType, body => _panel.Translated(body.Instrument)).ToArray();
    }

    internal void CycleType(int delta)
    {
        int count = Enum.GetValues<BodyType>().Length;
        FilterType = (BodyType)(((int)FilterType + delta + count) % count);
        Filter(Query);
    }

    internal void Highlight(int index)
    {
        Index = Math.Clamp(index, 0, Math.Max(0, Results.Length - 1));
        Notice = null;
    }

    internal void Branch(int index, bool right)
    {
        Highlight(index);
        if (SelectedNode is not { } node) return;
        if (Searching)
        {
            FilterType = BodyType.All;
            for (var parent = node.Parent; parent != null; parent = parent.Parent) Tree.Expand(parent, true);
            Filter("");
            Highlight(Array.IndexOf(Results, node));
        }
        if (!right && !Tree.Expanded(node) && node.Parent != null)
            Highlight(Array.IndexOf(Results, node.Parent));
        else if (right && Tree.Expanded(node)) Highlight(Index + 1);
        else
        {
            Tree.Expand(node, right);
            int position = Index;
            Filter("");
            Highlight(position);
        }
    }

    private void DirectoryKey(Key key)
    {
        switch (key)
        {
            case Key.Escape:
            case Key.Tab: Open(_catalogParent); break;
            case Key.Backspace: if (Query.Length > 0) Filter(Query[..^1]); break;
            case Key.Home: FilterType = BodyType.All; Filter(""); break;
            case Key.End: Highlight(Results.Length - 1); break;
            case Key.F3: CycleType(1); break;
            case Key.Left:
            case Key.Right: Branch(Index, key == Key.Right); break;
            case Key.Down: Highlight(Index + 1); break;
            case Key.Up: Highlight(Index - 1); break;
            case Key.Pageup: Highlight(Index - PageSize); break;
            case Key.Pagedown: Highlight(Index + PageSize); break;
            case Key.Enter:
                if (Selected is { CanPoint: true } body && !Flight.FarSide)
                {
                    _catalogInstrument = body.Instrument;
                    Open(Screen.Telescope);
                }
                else Notice = "NO_POINTING";
                break;
            case Key.F4:
                if (Selected != null) PlanCatalog(Selected, Selected.Destination == null);
                break;
        }
    }

    internal CatalogOrbit? DraftOrbit { get; private set; }

    internal void PlanCatalog(CatalogBody body, bool orbit)
    {
        if (!Flight.CanPlan || Flight.FarSide)
        {
            Notice = Flight.EndOfData ? "ROUTE_TIMELIMIT" : "ROUTE_DEPARTURE";
            return;
        }
        Plan = null;
        RoundTrip = Hold = false;
        Open(Screen.Navigation);
        if (!orbit && body.Destination is { } station) Choose(new(station, 1));
        else DraftOrbit = new(body.Id, body.OrbitKinds[0]);
    }

    private string RouteFailure(RouteIssue issue) => Flight.EndOfData ? "ROUTE_TIMELIMIT" : issue == RouteIssue.None ?
        "NO_ROUTE" : "ROUTE_" + issue.ToString().ToUpperInvariant();

    internal CabinAudio Sound { get; private set; } = null!;
    internal Berth? Diversion { get; private set; }
    internal Berth Draft => Diversion ?? Flight.Target;
    internal bool Fullscreen => GetWindow().Mode == Window.ModeEnum.Fullscreen;
    internal string? Notice { get; private set; }
    internal string[] Options => Page switch
    {
        Screen.Title => ["CONTINUE", "NEW", "LOAD", "SETTINGS", "QUIT"],
        Screen.Hangar => ["KEPLER", "POLARIS", "MANTA", "GEMINI"],
        Screen.Menu => ["RESUME", "SAVE", "LOAD", "SETTINGS", "END_GAME"],
        Screen.Confirm when ReturningToMenu => Unsaved ? ["CANCEL", "SAVE_RETURN", "DISCARD_RETURN"] : ["CANCEL", "RETURN"],
        Screen.Confirm => Unsaved ? ["CANCEL", "SAVE_QUIT", "DISCARD"] : ["CANCEL", "QUIT_NOW"],
        Screen.Overwrite => ["KEEP_SLOT", "REPLACE"],
        Screen.Settings => ["LANGUAGE", "DISPLAY", .. CabinAudio.Channels, "BACK"],
        _ => []
    };

    public override void _Ready()
    {
        Main.BindControls(pilotOnly: true);
        if (Engine.MaxFps == 0) Engine.MaxFps = 60;
        RenderingServer.DirectionalShadowAtlasSetSize(2048, true);
        if (_display.Load(DisplayPath) == Error.Ok && _display.GetValue("video", "fullscreen", false).AsBool())
            GetWindow().Mode = Window.ModeEnum.Fullscreen;
        Flight = new(_basis, HullType.Kepler);
        Sound = new(this, _display);
        GetTree().AutoAcceptQuit = false;
        _slots = new(ProjectSettings.GlobalizePath("user://"), _basis);
        GetWindow().CloseRequested += AskQuit;
        View = new(this, _basis);
        var layer = new CanvasLayer();
        AddChild(layer);
        _panel = new() { Scene = this };
        layer.AddChild(_panel);
        Open(Screen.Title);
        GD.Print("Loaded Earth flight menu.");
    }

    private void Quit()
    {
        if (!IsProcessing()) return;
        SetProcess(false);
        SetProcessUnhandledInput(false);
        Sound.Stop();
        // Let the audio mixer release the final playback buffers before the tree exits.
        var tree = GetTree();
        tree.CreateTimer(.16).Timeout += () => tree.Quit();
    }

    private void Open(Screen page)
    {
        Notice = null;
        _panel.ResetHudInput();
        Page = page;
        if (page == Screen.Flight) { Diversion = null; DraftOrbit = null; }
        Choice = 0;
        _waitNeutral = true;
        if (page is Screen.Menu or Screen.Load or Screen.Save or Screen.Title)
        {
            RefreshSlots();
            if (page == Screen.Title && !Available("CONTINUE")) Choice = 1;
            if (page == Screen.Load) Choice = Newest?.Slot ?? 0;
            if (page == Screen.Save)
                Choice = Enumerable.Range(1, SaveSlots.Count).FirstOrDefault(n => !Saves.ContainsKey(n), 1) - 1;
        }
    }

    private SaveSlots.Entry? Newest => Saves.Values.Where(x => x.Game != null).MaxBy(x => x.Modified);
    internal bool Available(string action) => action switch
    {
        "CONTINUE" => Newest != null,
        "LOAD" => Saves.Count > 0,
        "SAVE" => !Flight.Failed,
        _ => true
    };

    private void Start(FlightSession flight)
    {
        Flight = flight;
        Entry = 0;
        _catalogInstrument = null;
        _playing = true;
        _exitTarget = null;
        Paused = true;
        Camera = (flight.Orbiting || flight.Attached != null) && flight.Control == Activity.Cabin ? 3 : 4;
        _budget = _scale = 0;
        RoundTrip = false;
        Hold = false;
        Plan = null;
        Open(Screen.Flight);
    }

    private bool Store(string path)
    {
        try
        {
            Flight.Save(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException)
        {
            GD.PushWarning(ex.Message);
            Notice = "SAVE_ERROR";
            return false;
        }
    }

    private bool Restore(string path)
    {
        try
        {
            Start(FlightSession.Load(_basis, path));
            return true;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            GD.PushWarning(ex.Message);
            Notice = ex is InvalidDataException ? "BAD_SAVE" : "READ_ERROR";
            return false;
        }
    }

    internal void Activate(string action)
    {
        if (!Available(action)) return;
        if (CabinAudio.Channels.Contains(action)) { Adjust(action, 10); return; }
        switch (action)
        {
            case "NEW":
                Open(Screen.Hangar);
                _inspection = 0;
                break;
            case "KEPLER" or "POLARIS" or "MANTA" or "GEMINI" when Page == Screen.Hangar:
                Start(new(_basis, Enum.Parse<HullType>(action, true), Saves.Values.Select(x => x.Game?.Playthrough ?? 0).DefaultIfEmpty().Max() + 1));
                Store(_checkpoint);
                break;
            case "CONTINUE":
                if (Newest is { } entry) Restore(_slots.FileName(entry.Slot));
                break;
            case "KEEP_SLOT": Open(Screen.Save); Choice = _slot - 1; break;
            case "REPLACE": WriteSlot(); break;
            case "CANCEL": CancelQuit(); break;
            case "RETURN" or "DISCARD_RETURN" or "QUIT_NOW" or "DISCARD": FinishExit(); break;
            case "LOAD": Open(Screen.Load); break;
            case "SAVE" or "SAVE_RETURN" or "SAVE_QUIT": Open(Screen.Save); break;
            case "SETTINGS": Open(Screen.Settings); break;
            case "LANGUAGE": _panel.ToggleLanguage(); break;
            case "DISPLAY":
                bool full = !Fullscreen;
                GetWindow().Mode = full ? Window.ModeEnum.Fullscreen : Window.ModeEnum.Windowed;
                _display.SetValue("video", "fullscreen", full);
                if (_display.Save(DisplayPath) != Error.Ok) Notice = "SAVE_ERROR";
                break;
            case "BACK": Open(_playing ? Screen.Menu : Screen.Title); break;
            case "RESUME": Open(_previous); break;
            case "END_GAME": ConfirmExit(ExitTarget.MainMenu); break;
            case "QUIT": AskQuit(); break;
        }
    }

    private void Adjust(string action, int delta)
    {
        Sound.Change(action, delta);
        if (_display.Save(DisplayPath) != Error.Ok) Notice = "SAVE_ERROR";
    }

    internal void SelectArticle(int i) { Entry = i; Notice = null; }

    internal void Choose(Berth berth)
    {
        if (Flight.CanDivert && berth.StationId is EarthStations.A or EarthStations.B)
        {
            Diversion = berth == Flight.Target ? null : berth;
            Plan = null;
            Notice = null;
            return;
        }
        if (Flight.Select(berth))
        {
            DraftOrbit = null;
            if (!Flight.LocalTrip) RoundTrip = false;
            Plan = null;
            Notice = null;
        }
    }

    private void Preview()
    {
        if (DraftOrbit == null && Flight.Target == Flight.Attached) return;
        if (_pending != null) return;
        Plan = null;
        Notice = "COMPUTING";
        _pending = Flight.PreviewAsync(Diversion, DraftOrbit, Hold);
    }

    private void Navigate(Key key)
    {
        if (key == Key.F4 || (key == Key.Escape && Plan == null))
        {
            Plan = null;
            Open(Screen.Flight);
            return;
        }
        if (DraftOrbit is { } orbit && key is not (Key.Left or Key.Right or Key.Enter or Key.B or Key.Escape))
        {
            var body = BodyCatalog.Get(orbit.BodyId);
            if (key == Key.O)
            {
                var kinds = body.OrbitKinds;
                DraftOrbit = new(body.Id, kinds[(kinds.ToList().IndexOf(orbit.Kind) + 1) % kinds.Count]);
            }
            else if (key == Key.T) Flight.Configure(Flight.OrbitOffsetKm,
                Flight.DurationPercent == 160 ? 80 : Flight.DurationPercent + 20, false);
            else if (key == Key.R && body.Destination != null) Choose(new(body.Destination, 1));
            else return;
            Plan = null;
            Notice = null;
            return;
        }
        if (key == Key.C && Flight.ChangeClearance()) { Plan = null; Notice = null; return; }
        if (!Flight.CanPlan && !Flight.CanDivert) return;
        var target = Draft;
        var stations = Flight.CanDivert ? new[] { EarthStations.A, EarthStations.B } : Flight.AvailableStations.ToArray();
        if (stations.Length == 0) return;
        switch (key)
        {
            case Key.Left:
            case Key.Right:
                int next = Array.IndexOf(stations, target.StationId) + (key == Key.Left ? -1 : 1);
                Choose(new(stations[(next + stations.Length) % stations.Length], 1));
                break;
            case Key.Up:
            case Key.Down:
                var ports = Flight.Berths(target.StationId);
                int index = Array.IndexOf(ports, target);
                Choose(ports[(index + (key == Key.Up ? -1 : 1) + ports.Length) % ports.Length]);
                break;
            case Key.Y:
                if (Flight.ReturnPort != null) Flight.CancelReturn();
                else if (Flight.LocalTrip) RoundTrip = !RoundTrip;
                Plan = null;
                break;
            case Key.O:
            case Key.T:
            case Key.Pageup:
            case Key.Pagedown:
                int delta = key == Key.Pageup ? 25 : key == Key.Pagedown ? -25 : 0;
                if (Flight.LocalTrip && !Flight.ReviewCapture && key != Key.O) break;
                int height = Flight.LocalTrip && key == Key.O ? 20 : Flight.OrbitOffsetKm + delta;
                Flight.Configure(Math.Clamp(height, 20, 500),
                    key == Key.T ? (Flight.DurationPercent == 160 ? 80 : Flight.DurationPercent + 20) : Flight.DurationPercent,
                    key == Key.O ? !Flight.ReviewCapture : Flight.ReviewCapture);
                Plan = null;
                Notice = null;
                break;
            case Key.H:
                Hold = !Hold;
                if (Plan != null || _pending != null) { Plan = null; Preview(); }
                break;
            case Key.Escape: Plan = null; break;
            case Key.B: Preview(); break;
            case Key.Enter:
                if (Plan == null) Preview();
                else if (DraftOrbit is { } goal ? Flight.StartOrbit(goal) :
                    Diversion is { } b ? Flight.Divert(b, Hold) : Flight.StartTrip(Hold, RoundTrip))
                {
                    Plan = null;
                    RoundTrip = false;
                    Paused = false;
                    Camera = 4;
                    _scale = Flight.Powered ? 5 : 1;
                    _budget = 0;
                    Open(Screen.Flight);
                }
                else { Plan = null; Notice = RouteFailure(Flight.Issue); }
                break;
        }
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
        {
            if (_panel.Click(click.Position)) GetViewport().SetInputAsHandled();
            return;
        }
        if (input is InputEventMouseMotion motion && Page == Screen.Flight)
            _panel.HoverHud(motion.Position);
        if (input is InputEventKey { Pressed: false } release) _panel.ReleaseHudKey(release.PhysicalKeycode);
        if (input is InputEventKey { Pressed: true, Echo: false } key)
        {
            if (Page == Screen.Catalog && key.PhysicalKeycode == Key.F4 && key.ShiftPressed && Selected is { } body)
            {
                PlanCatalog(body, true);
                return;
            }
            if (Page == Screen.Catalog && key.Unicode is >= 32 and < 65536 && !char.IsControl((char)key.Unicode))
            {
                if (Query.Length < 50) Filter(Query + (char)key.Unicode);
                return;
            }
            Key code = key.PhysicalKeycode == Key.KpEnter ? Key.Enter : key.PhysicalKeycode;
            if (Page == Screen.Flight && _panel.HandleHudKey(code, key.ShiftPressed))
            {
                GetViewport().SetInputAsHandled();
                return;
            }
            Press(code);
        }
    }

    private void RecordObservation()
    {
        Notice = !Flight.Visible(Article) ? "BLOCKED" : Flight.Log.Count >= 500 ? "LOG_FULL" :
            Flight.Observe(Article) ? "RECORDED" : "OBSCURED";
        LogPage = 0;
    }

    internal void Press(Key key)
    {
        if (Page is Screen.Load or Screen.Save)
        {
            int first = Page == Screen.Load ? 0 : 1;
            int move = key switch
            {
                Key.Down => 1,
                Key.Up => -1,
                Key.Pageup => -10,
                Key.Pagedown => 10,
                Key.Home => -31,
                Key.End => 31,
                _ => 0
            };
            Choice = Math.Clamp(Choice + move, 0, SaveSlots.Count - first);
            if (key == Key.Enter) PickSlot(Choice + first);
            if (key is Key.Escape or Key.F10)
            {
                if (_exitTarget != null) Open(Screen.Confirm);
                else Activate("BACK");
            }
            return;
        }
        if (Page is Screen.Confirm or Screen.Overwrite && key is Key.Escape or Key.F10)
        {
            Activate(Options[0]);
            return;
        }
        if (key == Key.F10 && _playing)
        {
            if (Page is Screen.Menu or Screen.Load or Screen.Settings) Open(_previous);
            else { _previous = Page; Open(Screen.Menu); }
            return;
        }
        if (Page == Screen.Catalog) { DirectoryKey(key); return; }
        if (key == Key.Tab && Page is Screen.Information or Screen.Navigation)
        {
            _catalogParent = Page;
            FilterType = BodyType.All;
            Tree.CollapseAll();
            Filter("");
            Open(Screen.Catalog);
            return;
        }
        if (Page == Screen.Telescope && _catalogInstrument != null)
        {
            if (key is Key.I or Key.Escape)
            {
                _catalogInstrument = null;
                Open(Screen.Catalog);
            }
            else if (key == Key.Enter) RecordObservation();
            return;
        }
        if (Page == Screen.Information || Page == Screen.Telescope)
        {
            if (Page == Screen.Information && key is Key.Pageup or Key.Pagedown)
                LogPage = Math.Clamp(LogPage + (key == Key.Pagedown ? 1 : -1), 0, Math.Max(0, (Flight.Log.Count - 1) / 5));
            if (Page == Screen.Information && Article == "S17" && Flight.Reports > 0 && key is Key.Left or Key.Right)
                Bulletin = Math.Clamp(Bulletin + (key == Key.Right ? 1 : -1), 1, Math.Min(3, Flight.Reports));
            if (key is Key.I or Key.Escape) { Open(Page == Screen.Telescope ? Screen.Information : Screen.Flight); return; }
            if (key is Key.Down or Key.Up)
            {
                Entry = (Entry + Articles.Length + (key == Key.Down ? 1 : -1)) % Articles.Length;
                Notice = null;
            }
            if (key == Key.Enter && !Flight.FarSide)
            {
                if (Page == Screen.Information) Open(Screen.Telescope);
                else RecordObservation();
            }
            if (key == Key.B && Flight.CanPlan)
            {
                var b = new Berth(Article == "K27" ? World.Relay : Article == "earth" ? EarthStations.A : Article, 1);
                if (Flight.CanVisit(b)) { Open(Screen.Navigation); Choose(b); }
                else if (BodyCatalog.All.FirstOrDefault(x => x.Instrument == Article) is { } body) PlanCatalog(body, true);
                else Notice = "NO_ROUTE";
            }
            return;
        }
        if (key == Key.I && Page is Screen.Navigation or Screen.Flight) { Entry = LogPage = 0; Bulletin = Math.Min(3, Flight.Reports); Open(Screen.Information); return; }
        if (Page == Screen.Navigation) { Navigate(key); return; }
        if (Page == Screen.Help)
        {
            if (key is Key.Escape or Key.F1) Open(Screen.Flight);
            return;
        }
        if (Page != Screen.Flight)
        {
            string[] options = Options;
            if (Page == Screen.Hangar)
            {
                if (key is >= Key.Key1 and <= Key.Key4) Choice = (int)key - (int)Key.Key1;
                if (key is Key.Left or Key.Right) key = key == Key.Left ? Key.Up : Key.Down;
                if (key is not Key.Enter) _inspection = 0;
            }
            if (key == Key.Escape && Page != Screen.Title) Activate(Page == Screen.Menu ? "RESUME" : "BACK");
            if (key is Key.Left or Key.Right && CabinAudio.Channels.Contains(options[Choice]))
                Adjust(options[Choice], key == Key.Left ? -10 : 10);
            if (key == Key.Enter) Activate(options[Choice]);
            if (key is Key.Down or Key.Up)
            {
                do { Choice = (Choice + (key == Key.Down ? 1 : -1) + options.Length) % options.Length; }
                while (!Available(options[Choice]));
            }
            return;
        }
        if (key == Key.Y && Flight.ReturnPort != null)
        {
            Flight.CancelReturn();
            Notice = "DELAYED";
            return;
        }
        if (Flight.Cargo is { } cargo && key is Key.J or Key.K)
        {
            Flight.CargoDirection(key == Key.K ? 1 : cargo.Direction == 0 ? -1 : 0);
            Paused = false;
            _scale = 2;
            return;
        }
        if (Flight.Review && key is Key.Pageup or Key.Pagedown or Key.Enter or Key.P)
        {
            if (key is Key.Pageup or Key.Pagedown)
                Flight.Configure(Math.Clamp(Flight.OrbitOffsetKm + (key == Key.Pageup ? 25 : -25), 20, 500), Flight.DurationPercent, true);
            else if (key == Key.Enter ? Flight.Correct() : Flight.ResumeGuidance())
            {
                Paused = false;
                Notice = null;
            }
            else Notice = "NO_ROUTE";
            return;
        }
        switch (key)
        {
            case Key.F1: Open(Screen.Help); break;
            case Key.V: Relative = !Relative; break;
            case Key.J:
                if (Flight.OpenTransit(new TransitHull(1600, 3000, 0, 0)))
                {
                    Camera = 3;
                    Paused = false;
                    _scale = 2;
                    Notice = null;
                }
                break;
            case Key.G:
                if (Flight.Attached?.StationId == World.Relay && Flight.InspectRelay())
                { Camera = 3; Store(_checkpoint); Notice = "LINK"; break; }
                if (Flight.Airlock())
                {
                    _scale = 0;
                    Camera = 4;
                    Paused = Flight.Control == Activity.Cabin;
                    if (Paused) Store(_checkpoint);
                    Notice = null;
                }
                break;
            case Key.L:
                if (Flight.SurfaceFlight())
                {
                    Camera = 4;
                    Paused = false;
                    _scale = 2;
                    Notice = null;
                }
                else if (Flight.Review || Flight.Landed || Flight.Attached?.StationId is World.Moon or World.Mars) Notice = "NO_ROUTE";
                break;
            case Key.F4:
            case Key.B:
                if (!CanOpenNavigation) break;
                Open(Screen.Navigation);
                if (Flight.Target == Flight.Attached)
                    Choose(Flight.FarSide ? new(World.Relay, 1) : Flight.Target.StationId == World.Relay && Flight.Identified ? new(World.Far, 1) : Flight.Target.StationId == EarthStations.A ? EarthStations.Outpost : EarthStations.Home);
                if (key == Key.B && Flight.CanPlan) Preview();
                break;
            case >= Key.Key1 and <= Key.Key5: Camera = (int)key - (int)Key.Key1 + 1; break;
            case Key.Space: Paused = !Paused; break;
            case Key.X: _scale = Math.Min(Scales.Length - 1, _scale + 1); break;
            case Key.Z: _scale = Math.Max(0, _scale - 1); break;
            case Key.U:
                if (Flight.Release()) { Paused = false; _scale = 0; Camera = 4; }
                break;
            case Key.P:
                if (Flight.Cycling || Flight.Orbiting) break;
                if (Flight.Control != Activity.Cabin) { Flight.ToggleAssist(); break; }
                if (Flight.Powered) { Paused = !Paused; break; }
                if (Flight.Leg == StationLeg.Hold || !Flight.Automatic) Flight.ResumeGuidance();
                else { Flight.TakeControl(); _scale = 0; }
                break;
        }
    }

    private void Advance(double delta)
    {
        Command pilot = Main.ReadPilot(Flight.Control != Activity.Cabin ? Spacewalk.Pack : Flight.Craft);
        pilot = _panel.ExcludeHudKeys(pilot);
        if (pilot == default) _waitNeutral = false;
        if (_waitNeutral) pilot = default;
        if (pilot != default && Flight.Attached == null && !Flight.Powered && !Flight.Orbiting) _scale = 0;
        _budget += Math.Min(delta, .25) * Speed * Flight.Rate;
        while (_budget >= 1)
        {
            var leg = Flight.Leg;
            bool movingCargo = Flight.Cargo != null;
            bool waiting = Flight.DepartureTick != null;
            int speed = Speed;
            long remaining = Flight.UntilEvent;
            long advanced = Flight.Advance((long)_budget, pilot);
            if (Flight.Leg != leg || remaining > 0 && Flight.UntilEvent <= Flight.Rate * 10) Sound.Event(Flight, leg, remaining);
            _budget -= advanced;
            if (Flight.Cycling && Flight.Leg != leg)
            {
                Camera = 4;
                _budget = 0;
                if (Flight.Leg == StationLeg.Locking) _scale = 0;
                break;
            }
            if (leg != Flight.Leg && Flight.InTransit) Camera = 3;
            bool cleared = movingCargo && Flight.Cargo == null;
            bool docked = leg != StationLeg.Docked && Flight.Attached != null;
            bool landed = leg != StationLeg.Landed && Flight.Landed;
            if (Flight.Orbiting && leg != StationLeg.Orbiting)
            {
                Camera = 3;
                _scale = 0;
                _budget = 0;
                if (!Store(_checkpoint)) Paused = true;
                break;
            }
            if (docked) { Flight.Configure(120, 100, false); Hold = false; }
            if (docked && !Flight.EndOfData)
            {
                _scale = Flight.DepartureTick != null ? 2 : 0;
                _budget = 0;
                if (!Store(_checkpoint)) Paused = true;
                break;
            }
            if (waiting && Flight.DepartureTick == null)
            {
                _budget = 0;
                if (Flight.Attached != null) { Paused = true; Notice = "DELAYED"; }
                else { Camera = 4; _scale = 2; Notice = null; }
                Store(_checkpoint);
                break;
            }
            if (advanced == 0 || Flight.Review || Flight.Failed || Flight.EndOfData || cleared || docked || landed)
            {
                if (!Flight.Review) _scale = 0;
                Paused = true;
                _budget = 0;
                if (cleared || docked || landed || Flight.Review) Store(_checkpoint);
                break;
            }
            if (_scale > 0 && ((leg != StationLeg.Hold && Flight.Leg == StationLeg.Hold) ||
                (!Flight.Powered && Flight.Attached == null && !Flight.Orbiting && Flight.Distance < 1)))
            {
                _scale = 0;
                _budget = 0;
                break;
            }
            if (speed != Speed) { _budget = 0; break; }
        }
    }

    public override void _Process(double delta)
    {
        if (Page == Screen.Navigation && _pending is { IsCompleted: true } result)
        {
            if (result.IsCompletedSuccessfully)
            {
                Plan = result.Result.Plan;
                Notice = Plan == null ? RouteFailure(result.Result.Issue) : null;
            }
            else
            {
                GD.PushWarning(result.Exception?.Message ?? "Preview cancelled.");
                Plan = null;
                Notice = "NO_ROUTE";
            }
        }
        if (Page == Screen.Flight && !Paused && !Flight.Failed)
        {
            Flight.AddPlayTime(delta);
            Advance(delta);
        }
        if (Page == Screen.Hangar)
        {
            _inspection += delta;
            View.Showcase(Selection, _inspection);
        }
        else View.Render(Flight, _playing ? Page == Screen.Telescope ? 6 : Camera : 0, Page == Screen.Telescope ? Article : null);
        Sound.Update(Flight, _playing, Page == Screen.Flight && !Paused && !Flight.Failed, delta);
        _panel.QueueRedraw();
    }
}
