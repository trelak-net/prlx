// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

internal enum Screen { Title, Regions, Hangar, Flight, Navigation, Preview, Help, Menu, Settings, Bindings, EditBinding, Load, Save, Confirm, Overwrite, Information, Telescope, Catalog, Library, Interaction, Ports, Itinerary, News, DeviceName, AscentFrames, Science }
internal enum TimeMode { Manual, Automatic, Events }

public partial class SessionScene : Node3D
{
    // Keep parent state in place while a child owns input. A second catalog may
    // sit above a planner opened from a different catalog.
    private sealed class Layer(Screen page)
    {
        public readonly Screen Page = page;
        public int Choice, LogPage, Bulletin;
        public int LinkIndex = -1;
        public string? BookId;
        public string? Notice, SelectedId;
        public string[] Targets = [];
        public CatalogTree? Tree;
        public CatalogNode[] Results = [];
        public BodyType Filter;
        public string Query = "";
        public double CaretSeconds;
        public bool Categories;
        public double ScopeField = DefaultScopeField;
        public Prlx.Simulation.Rotation? Manual;
        public int Ev;
        public bool Tracking;
        public ResearchDesk? Research;
        public string HelpContext = "";
        public HashSet<string> Inactive = [];
        public HudAction[] Interactions = [];
    }

    private readonly List<Layer> _layers = [];
    private Layer Top => _layers[^1];
    internal const double DefaultScopeField = 12;
    internal double ScopeField => Top.ScopeField;
    internal Screen Page => Top.Page;
    internal int Depth => _layers.Count;
    internal int Choice { get => Top.Choice; private set => Top.Choice = value; }
    internal string? Notice { get => Top.Notice; private set => Top.Notice = value; }
    private readonly Scenario _basis = Main.LoadScenario();
    private readonly ConfigFile _display = new();
    private const string DisplayPath = "user://display.cfg";
    private SaveSlots _slots = null!;
    private readonly string _checkpoint = ProjectSettings.GlobalizePath("user://earth-checkpoint.json");
    private static readonly int[] Scales = [1, 10, 100, 1000, 10000, 100000, 1000000];
    private SessionPanel _panel = null!;
    private const long MicrosecondsPerSecond = 1_000_000;
    private ulong? _lastFlightTime;
    private long _budget;
    internal double InspectionSeconds { get; private set; }
    private int _nextPlaythrough;
    internal bool SteadyLights { get; private set; }
    internal PlayerAffiliation SelectedAffiliation { get; private set; } = PlayerAffiliation.Esa;
    internal ExteriorOptions Finish { get; private set; }
    internal FleetFinish.Paint FinishPreview => FleetFinish.Ship(_nextPlaythrough, Selection, SelectedAffiliation, Finish);
    internal string AtlasOperator => FleetFinish.Operator(_nextPlaythrough, EarthStations.A, Finish);
    internal HullType Selection => (HullType)(Math.Clamp(Choice, 0, 3) + 1);
    private int _scale;
    private bool _playing;
    internal Dictionary<int, SaveSlots.Entry> Saves { get; private set; } = [];
    internal bool Unsaved => _playing && !Flight.Failed && Flight.HasChanges;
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
        Open(Screen.Confirm);
    }

    private void CancelQuit()
    {
        _exitTarget = null;
        Back();
    }

    private void FinishExit()
    {
        if (_exitTarget == ExitTarget.Desktop) { Quit(); return; }
        _exitTarget = null;
        _playing = false;
        Flight = new(_basis, HullType.Kepler);
        Reset(Screen.Title);
    }

    private void Open(Screen page)
    {
        string context = page == Screen.Help ? Context : "";
        var layer = new Layer(page) { HelpContext = context };
        if (page == Screen.Help)
            layer.Inactive = Controls.Spec.Actions.Where(a => Controls.Applies(a.Id, context) && !Enabled(a.Id)).Select(a => a.Id).ToHashSet();
        _layers.Add(layer);
        SuspendInput();
        if (page is Screen.Menu or Screen.Load or Screen.Save or Screen.Title)
        {
            RefreshSlots();
            if (page == Screen.Title && !Available("CONTINUE")) Choice = 1;
            if (page == Screen.Load) Choice = Newest?.Slot ?? 0;
            if (page == Screen.Save)
                Choice = Enumerable.Range(1, SaveSlots.Count).FirstOrDefault(n => !Saves.ContainsKey(n), 1) - 1;
        }
    }

    private void Reset(Screen root)
    {
        _layers.Clear();
        _panel.ResetHudInput();
        CancelPreview();
        CancelSchedule();
        _draft = null;
        _correction = null;
        _capturing = false;
        Open(root);
    }

    private void Back()
    {
        if (_layers.Count < 2) return;
        if (Page == Screen.Preview) CancelPreview();
        if (Page == Screen.Itinerary) CancelSchedule();
        if (Page == Screen.Bindings) _capturing = false;
        _layers.RemoveAt(_layers.Count - 1);
        // Both editions use stable article IDs but sort titles independently.
        if (Top.BookId is { } bookId)
            Choice = Books.ToList().FindIndex(book => book.Id == bookId);
        else if (Top.SelectedId is { } target)
        {
            // Frozen source arrays preserve the original order across nested selectors.
            Choice = Page == Screen.Catalog ? Array.FindIndex(Results, r => r.Body?.Id == target) :
                Array.IndexOf(Articles, target);
            if (Choice < 0)
            {
                if (Page == Screen.Telescope) Back();
                else Top.SelectedId = null;
                Notice = "TARGET_MISSING";
            }
        }
        SuspendInput();
    }

    private void SuspendInput()
    {
        _owner.Suspend();
        Flight.ReleaseThrust();
        _panel.ClearButtons();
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
        Back();
        if (Page == Screen.Save) Back();
        RefreshSlots();
        Notice = "SAVED";
    }

    internal FlightSession Flight { get; private set; } = null!;
    internal SessionView View { get; private set; } = null!;
    internal bool Paused { get; private set; }
    internal TimeMode TimeControl { get; private set; } = TimeMode.Automatic;
    internal int Speed => Flight.Control != Activity.Cabin ? 1 :
        TimeControl == TimeMode.Automatic ? Math.Min(Scales[_scale], SpeedLimit) : Scales[_scale];
    private int SpeedLimit => Flight.Cycling || Flight.Review || Flight.ManualRoute ? 1 :
        Flight.Landing ? SurfaceView.Warp(Flight).Limit :
        Flight.Cargo != null ? 100 : Flight.InTransit ? 10 : Flight.Powered ?
        (Flight.Leg == StationLeg.Transfer ? 1000000 : Flight.Leg is StationLeg.Depart or StationLeg.Rendezvous ? 100 : 1000)
        : Flight.Attached != null ? 10000 : 100;
    internal ImageReceiver Images { get; private set; } = new();
    internal int Camera { get; private set; }
    internal bool Relative { get; private set; }
    private string RouteFailure(RouteIssue issue) => Flight.EndOfData ? "ROUTE_TIMELIMIT" : issue == RouteIssue.None ?
        "NO_ROUTE" : "ROUTE_" + issue.ToString().ToUpperInvariant();

    internal CabinAudio Sound { get; private set; } = null!;
    internal bool Fullscreen => GetWindow().Mode == Window.ModeEnum.Fullscreen;
    internal string[] Options => Page switch
    {
        Screen.Title => ["CONTINUE", "NEW", "LOAD", "SETTINGS", "QUIT"],
        Screen.Hangar => ["KEPLER", "POLARIS", "MANTA", "GEMINI"],
        Screen.Menu => ["RESUME", "SAVE", "LOAD", "SETTINGS", "END_GAME"],
        Screen.Confirm when ReturningToMenu => Unsaved ? ["CANCEL", "SAVE_RETURN", "DISCARD_RETURN"] : ["CANCEL", "RETURN"],
        Screen.Confirm => Unsaved ? ["CANCEL", "SAVE_QUIT", "DISCARD"] : ["CANCEL", "QUIT_NOW"],
        Screen.Overwrite => ["KEEP_SLOT", "REPLACE"],
        Screen.EditBinding => ["BIND_REPLACE", "BIND_ADD", "BIND_CLEAR", "BIND_RESET", "BACK"],
        Screen.Settings => ["LANGUAGE", "DISPLAY", .. CabinAudio.Channels, "TIME_CONTROL", "LIGHTS", "BINDINGS", "BACK"],
        _ => []
    };

    public override void _Ready()
    {
        LoadControls();
        GetWindow().FocusExited += () => { _owner.Blur(); Flight.ReleaseThrust(); _shiftCandidate = false; };
        if (Engine.MaxFps == 0) Engine.MaxFps = 60;
        RenderingServer.DirectionalShadowAtlasSetSize(2048, true);
        if (_display.Load(DisplayPath) == Error.Ok && _display.GetValue("video", "fullscreen", false).AsBool())
            GetWindow().Mode = Window.ModeEnum.Fullscreen;
        Flight = new(_basis, HullType.Kepler);
        SteadyLights = _display.GetValue("video", "steady_lights", false).AsBool();
        if (Enum.TryParse<TimeMode>(_display.GetValue("flight", "time_mode", "").AsString(), out var mode) && Enum.IsDefined(mode))
            TimeControl = mode;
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
        bool fromFlightMenu = _playing;
        Flight = flight;
        View.ResetMount();
        Images = new();
        _playing = true;
        _exitTarget = null;
        Paused = fromFlightMenu;
        Camera = flight.Control != Activity.Cabin ? 4 :
            !fromFlightMenu ? 1 : flight.Orbiting || flight.Attached != null ? 3 : 4;
        _lastFlightTime = null;
        _budget = _scale = 0;
        _waitUntil = null;
        Relative = false;
        Reset(Screen.Flight);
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
            case "TIME_CONTROL": ChangeTimeControl(1); break;
            case "NEW":
                _nextPlaythrough = Saves.Values.Select(x => x.Game?.Playthrough ?? 0).DefaultIfEmpty().Max() + 1;
                SelectedAffiliation = PlayerAffiliation.Esa;
                Finish = default;
                Open(Screen.Hangar);
                InspectionSeconds = 0;
                break;
            case "KEPLER" or "POLARIS" or "MANTA" or "GEMINI" when Page == Screen.Hangar:
                Start(new(_basis, Enum.Parse<HullType>(action, true), _nextPlaythrough, SelectedAffiliation) { Exterior = Finish });
                Store(_checkpoint);
                break;
            case "CONTINUE":
                if (Newest is { } entry) Restore(_slots.FileName(entry.Slot));
                break;
            case "KEEP_SLOT": Back(); break;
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
            case "LIGHTS":
                SteadyLights = !SteadyLights;
                _display.SetValue("video", "steady_lights", SteadyLights);
                if (_display.Save(DisplayPath) != Error.Ok) Notice = "SAVE_ERROR";
                break;
            case "BIND_REPLACE": Back(); BeginCapture(); break;
            case "BIND_ADD": Back(); BeginCapture(true); break;
            case "BIND_CLEAR": Back(); SetBinding([]); break;
            case "BIND_RESET": Back(); SetBinding(null); break;
            case "BINDINGS": Open(Screen.Bindings); BuildBindings(); break;
            case "BACK": Back(); break;
            case "RESUME": Back(); break;
            case "END_GAME": ConfirmExit(ExitTarget.MainMenu); break;
            case "QUIT": AskQuit(); break;
        }
    }

    private void Adjust(string action, int delta)
    {
        Sound.Change(action, delta);
        if (_display.Save(DisplayPath) != Error.Ok) Notice = "SAVE_ERROR";
    }

    private void ChangeTimeControl(int direction)
    {
        var modes = Enum.GetValues<TimeMode>();
        SelectTimeControl(modes[((int)TimeControl + direction + modes.Length) % modes.Length]);
    }

    internal void SelectTimeControl(TimeMode mode)
    {
        if (mode == TimeControl) return;
        // Carry the displayed speed into manual control, including during a capped approach.
        _scale = Array.IndexOf(Scales, Speed);
        TimeControl = mode;
        _display.SetValue("flight", "time_mode", TimeControl.ToString());
        Notice = _display.Save(DisplayPath) == Error.Ok ? null : "SAVE_ERROR";
    }

    private void SetFlightSpeed(int automatic)
    {
        if (TimeControl == TimeMode.Manual) return;
        _scale = TimeControl == TimeMode.Automatic ? Array.IndexOf(Scales, automatic) : 0;
    }

    private void Advance(long elapsedUs)
    {
        Command pilot = PilotCommand();
        if (pilot != default && Flight.Attached == null && !Flight.Powered && !Flight.Orbiting) SetFlightSpeed(1);
        // A long frame still contributes the full interval. Avoid overflow if
        // a system resumes from sleep beyond the end of the ephemeris.
        long scale = (long)Speed * Flight.Rate;
        long remainingBudget = (World.Duration * (long)Flight.Rate - Flight.Tick) * MicrosecondsPerSecond;
        _budget = Math.Min(remainingBudget, _budget + Math.Min(elapsedUs, remainingBudget / scale + 1) * scale);
        int steps = 0;
        while (_budget >= MicrosecondsPerSecond)
        {
            var leg = Flight.Leg;
            int arc = Flight.ArcIndex;
            bool reviewing = Flight.Review;
            bool movingCargo = Flight.Cargo != null;
            bool waiting = Flight.DepartureTick != null;
            int speed = Speed;
            bool checkGap = speed > 1 && TimeControl != TimeMode.Manual && !Flight.Powered &&
                Flight.Attached == null && !Flight.Orbiting && !Flight.Cycling && !Flight.Landed;
            bool outside = checkGap && Flight.Distance >= 1;
            long remaining = Flight.UntilEvent;
            long request = _budget / MicrosecondsPerSecond;
            long boundary = Flight.Landing && !Flight.Cycling ? SurfaceView.Warp(Flight).Ticks : long.MaxValue;
            request = Math.Min(request, boundary);
            if (_waitUntil is long until) request = Math.Min(request, until - Flight.Tick);
            var prior = Images.Pending && request >= 2 ? Flight.CopyForPlanning() : null;
            int reports = Flight.ScienceReportCount;
            long advanced = Flight.Advance(request, pilot);
            if (Flight.ScienceReportCount != reports && Flight.ScienceReports.Skip(reports).Any(r => r.Result == ScienceResult.Alert))
                Notice = "SCI_NEW_ALERT";
            if (Images.Pending) Images.Update(Flight, prior, pilot);
            bool review = !reviewing && Flight.Review;
            if (Flight.Leg != leg || review || remaining > 0 && Flight.UntilEvent <= Flight.Rate * 10) Sound.Event(Flight, leg, remaining);
            _budget -= advanced * MicrosecondsPerSecond;
            bool near = checkGap && Flight.Distance < 1;
            bool milestone = leg != Flight.Leg || arc != Flight.ArcIndex || review || advanced == boundary || outside && near;
            if (TimeControl == TimeMode.Events && milestone) _scale = 0;
            if (TimeControl == TimeMode.Automatic && (near || leg != Flight.Leg && Flight.Leg is StationLeg.Hold or StationLeg.Locking))
                _scale = 0;
            if (leg != Flight.Leg && Flight.InTransit) Camera = 3;
            bool cleared = movingCargo && Flight.Cargo == null;
            bool docked = leg != StationLeg.Docked && Flight.Attached != null;
            bool landed = leg != StationLeg.Landed && Flight.Landed;
            bool orbit = Flight.Orbiting && leg != StationLeg.Orbiting;
            bool departed = waiting && Flight.DepartureTick == null;
            if (orbit)
            {
                _draft = null;
                Camera = 3;
                SetFlightSpeed(1);
            }
            if (docked)
            {
                Flight.Configure(120, 100, false);
                _draft = null;
                SetFlightSpeed(Flight.DepartureTick != null ? 100 : 1);
            }
            if (departed)
            {
                _draft = null;
                Notice = Flight.Attached != null ? "DELAYED" : null;
                SetFlightSpeed(Flight.Attached != null ? 1 : 100);
            }
            if (cleared || landed) SetFlightSpeed(1);
            if (cleared || docked || landed || review || orbit || departed)
            {
                if (!Store(_checkpoint)) Paused = true;
            }
            if (_waitUntil is long stop && (Flight.Tick >= stop || milestone || Flight.EndOfData || Flight.Failed))
            {
                _waitUntil = null;
                _scale = 0;
                Paused = true;
                Notice = Flight.Tick >= stop ? "SCI_CHECK" : null;
            }
            if (Page == Screen.Telescope && (review || docked || landed || Flight.Failed || Flight.FarSide))
            {
                Top.Tracking = false;
                Paused = true;
                if (Flight.FarSide) Back();
            }
            // Present the contact tick saved above. Carry unused ticks to the next
            // frame at the same speed, so the clock keeps running after touchdown.
            if (landed && !Paused && speed == Speed) break;
            // End the old frame budget on a speed change. At very high manual speeds,
            // bound the work per frame without skipping a single contact tick.
            steps++;
            if (advanced == 0 || Flight.Failed || Flight.EndOfData || Paused || speed != Speed)
            {
                _budget = 0;
                break;
            }
            // Keep the remaining ticks for the next frame, including at high warp.
            if (steps >= (speed > 100 ? 1024 : Flight.Rate * 100)) break;
        }
    }

    public override void _Process(double delta) => UpdateFrame(delta, Time.GetTicksUsec());

    internal void UpdateFrame(double delta, ulong? nowUs = null)
    {
        PollPreview();
        PollSchedule();
        CheckOwner();
        if (Page == Screen.Catalog) Top.CaretSeconds += delta;
        // Godot caps the frame delta when rendering stalls. Measure active flight
        // with monotonic timestamps. A menu or pause breaks the interval.
        var previous = _lastFlightTime;
        _lastFlightTime = Running ? nowUs : null;
        if (Running)
        {
            long elapsedUs = previous.HasValue && nowUs.HasValue
                ? (long)(nowUs.Value - previous.Value)
                : (long)Math.Round(delta * MicrosecondsPerSecond);
            Flight.AddPlayTime(elapsedUs / (double)MicrosecondsPerSecond);
            Advance(elapsedUs);
        }
        if (Page == Screen.Hangar)
        {
            InspectionSeconds += delta;
            View.Showcase(Selection, InspectionSeconds, _nextPlaythrough, SelectedAffiliation, SteadyLights, Finish);
        }
        else
        {
            bool telescope = Page == Screen.Telescope;
            if (Page == Screen.Flight && Camera == 7 && Images.Last is { } image)
                View.Photograph(image, Flight.Rate);
            if (Page == Screen.Science && Desk.Tab == 2 && Desk.A is { } first)
                View.RegisterImage(Desk.ShowB ? Desk.B! : first, first);
            int view = !_playing ? 0 : telescope ? 6 : Camera == 7 ? 1 : Camera;
            if (Page == Screen.AscentFrames) View.ShowAscent(Flight, Flight.AscentFrames[Choice]);
            else View.Render(Flight, view, telescope ? Article : null,
                SteadyLights || _playing && Speed > 1, ScopeField, telescope ? Top.Manual : null, telescope ? Top.Ev : 0);
        }
        CheckOwner();
        Sound.Update(Flight, _playing, Running, delta);
        _panel.QueueRedraw();
    }
}
