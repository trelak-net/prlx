// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

internal enum Screen { Title, Flight, Navigation, Help, Menu, Settings, Load }

public partial class SessionScene : Node3D
{
    private readonly Scenario _basis = Main.LoadScenario();
    private readonly ConfigFile _display = new();
    private const string DisplayPath = "user://display.cfg";
    private readonly string _manual = ProjectSettings.GlobalizePath("user://earth.json");
    private readonly string _checkpoint = ProjectSettings.GlobalizePath("user://earth-checkpoint.json");
    private static readonly int[] Scales = [1, 10, 100];
    private SessionPanel _panel = null!;
    private Screen _previous;
    private double _budget;
    private int _scale;
    private bool _waitNeutral;
    private bool _playing;
    private bool _manualExists, _checkpointExists;

    internal FlightSession Flight { get; private set; } = null!;
    internal SessionView View { get; private set; } = null!;
    internal Screen Page { get; private set; }
    internal bool Paused { get; private set; }
    internal int Speed => Scales[_scale];
    internal int Camera { get; private set; }
    internal int Choice { get; private set; }
    internal bool Hold { get; private set; }
    internal StationPreview? Plan { get; private set; }
    internal bool Fullscreen => GetWindow().Mode == Window.ModeEnum.Fullscreen;
    internal string? Notice { get; private set; }
    internal string[] Options => Page switch
    {
        Screen.Title => ["CONTINUE", "NEW", "LOAD", "SETTINGS", "QUIT"],
        Screen.Menu => ["RESUME", "SAVE", "LOAD", "SETTINGS", "RETURN"],
        Screen.Load => ["MANUAL_SAVE", "CHECKPOINT", "BACK"],
        Screen.Settings => ["LANGUAGE", "DISPLAY", "BACK"],
        _ => []
    };

    public override void _Ready()
    {
        Main.BindControls(pilotOnly: true);
        if (_display.Load(DisplayPath) == Error.Ok && _display.GetValue("video", "fullscreen", false).AsBool())
            GetWindow().Mode = Window.ModeEnum.Fullscreen;
        Flight = new(_basis);
        View = new(this, _basis);
        var layer = new CanvasLayer();
        AddChild(layer);
        _panel = new() { Scene = this };
        layer.AddChild(_panel);
        Open(Screen.Title);
        GD.Print("Loaded Earth flight menu.");
    }

    private void Open(Screen page)
    {
        Notice = null;
        Page = page;
        Choice = 0;
        _waitNeutral = true;
        if (page is Screen.Menu or Screen.Load or Screen.Title)
        {
            _manualExists = File.Exists(_manual);
            _checkpointExists = File.Exists(_checkpoint);
            if (page is Screen.Load or Screen.Title && !Available(Options[0])) Choice = 1;
        }
    }

    internal bool Available(string action) => action switch
    {
        "CONTINUE" or "LOAD" => _manualExists || _checkpointExists,
        "CHECKPOINT" => _checkpointExists,
        "MANUAL_SAVE" => _manualExists,
        "SAVE" => !Flight.Failed,
        _ => true
    };

    private void Start(FlightSession flight)
    {
        Flight = flight;
        _playing = true;
        Paused = true;
        Camera = flight.Attached != null ? 3 : 4;
        _budget = _scale = 0;
        Hold = false;
        Plan = null;
        Open(Screen.Flight);
    }

    private bool Store(string path)
    {
        try
        {
            Flight.Save(path);
            _manualExists = File.Exists(_manual);
            _checkpointExists = File.Exists(_checkpoint);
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
        switch (action)
        {
            case "NEW":
                Start(new(_basis));
                Store(_checkpoint);
                break;
            case "CONTINUE":
                foreach (string path in new[] { _manual, _checkpoint }.Where(File.Exists).OrderByDescending(File.GetLastWriteTimeUtc))
                    if (Restore(path)) break;
                break;
            case "MANUAL_SAVE": Restore(_manual); break;
            case "CHECKPOINT": Restore(_checkpoint); break;
            case "LOAD": Open(Screen.Load); break;
            case "SAVE": if (Store(_manual)) Notice = "SAVED"; break;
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
            case "RETURN":
                if (!Flight.Failed && !Store(_checkpoint)) break;
                _playing = false;
                Flight = new(_basis);
                Open(Screen.Title);
                break;
            case "QUIT": GetTree().Quit(); break;
        }
    }

    internal void Choose(Berth berth)
    {
        if (Flight.Select(berth))
        {
            Plan = null;
            Notice = null;
        }
    }

    private void Preview()
    {
        if (Flight.Target == Flight.Attached) return;
        Plan = Flight.Preview(Flight.Target, Hold);
        Notice = Plan == null ? "NO_ROUTE" : null;
    }

    private void Navigate(Key key)
    {
        if (key == Key.F4 || (key == Key.Escape && Plan == null))
        {
            Plan = null;
            Open(Screen.Flight);
            return;
        }
        if (Flight.Attached == null) return;
        var target = Flight.Target;
        var berths = EarthStations.Berths;
        switch (key)
        {
            case Key.Left:
            case Key.Right:
                Choose(target.StationId == EarthStations.A ? EarthStations.Outpost : EarthStations.Home);
                break;
            case Key.Up:
            case Key.Down:
                int index = target.StationId == EarthStations.A ? target.Number - 1 : key == Key.Up ? 0 : -1;
                int count = EarthStations.Towers;
                Choose(berths[(index + (key == Key.Up ? -1 : 1) + count) % count]);
                break;
            case Key.H:
                Hold = !Hold;
                if (Plan != null) Preview();
                break;
            case Key.Escape: Plan = null; break;
            case Key.B: Preview(); break;
            case Key.Enter:
                if (Plan == null) Preview();
                else if (Flight.Release(true, Hold))
                {
                    Plan = null;
                    Paused = false;
                    Camera = 4;
                    _scale = 1;
                    _budget = 0;
                    Open(Screen.Flight);
                }
                break;
        }
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
            _panel.Click(click.Position);
        if (input is InputEventKey { Pressed: true, Echo: false } key)
            Press(key.PhysicalKeycode == Key.KpEnter ? Key.Enter : key.PhysicalKeycode);
    }

    internal void Press(Key key)
    {
        if (key == Key.F10 && _playing)
        {
            if (Page is Screen.Menu or Screen.Load or Screen.Settings) Open(_previous);
            else { _previous = Page; Open(Screen.Menu); }
            return;
        }
        if (Page == Screen.Navigation) { Navigate(key); return; }
        if (Page == Screen.Help)
        {
            if (key is Key.Escape or Key.F1) Open(Screen.Flight);
            return;
        }
        if (Page != Screen.Flight)
        {
            string[] options = Options;
            if (key == Key.Escape && Page != Screen.Title) Activate(Page == Screen.Menu ? "RESUME" : "BACK");
            if (key == Key.Enter) Activate(options[Choice]);
            if (key is Key.Down or Key.Up)
            {
                do { Choice = (Choice + (key == Key.Down ? 1 : -1) + options.Length) % options.Length; }
                while (!Available(options[Choice]));
            }
            return;
        }
        switch (key)
        {
            case Key.F1: Open(Screen.Help); break;
            case Key.F4:
            case Key.B:
                Open(Screen.Navigation);
                if (Flight.Target == Flight.Attached)
                    Choose(Flight.Target.StationId == EarthStations.A ? EarthStations.Outpost : EarthStations.Home);
                if (key == Key.B && Flight.Attached != null) Preview();
                break;
            case >= Key.Key1 and <= Key.Key5: Camera = (int)key - (int)Key.Key1 + 1; break;
            case Key.Space: Paused = !Paused; break;
            case Key.X: _scale = Math.Min(Scales.Length - 1, _scale + 1); break;
            case Key.Z: _scale = Math.Max(0, _scale - 1); break;
            case Key.U:
                if (Flight.Release()) { Paused = false; _scale = 0; Camera = 4; }
                break;
            case Key.P:
                if (Flight.Leg == StationLeg.Hold || !Flight.Automatic) Flight.ResumeGuidance();
                else { Flight.TakeControl(); _scale = 0; }
                break;
        }
    }

    private void Advance(double delta)
    {
        Command pilot = Main.ReadPilot(Flight.Craft);
        if (pilot == default) _waitNeutral = false;
        if (_waitNeutral) pilot = default;
        if (pilot != default && Flight.Attached == null) _scale = 0;
        _budget += Math.Min(delta, .25) * Speed * Flight.Rate;
        while (_budget >= 1)
        {
            _budget--;
            var leg = Flight.Leg;
            Flight.Step(pilot);
            if (Flight.Failed || (leg != StationLeg.Docked && Flight.Attached != null))
            {
                _scale = 0;
                _budget = 0;
                Paused = true;
                if (!Flight.Failed) Store(_checkpoint);
                break;
            }
            if (_scale > 0 && ((leg != StationLeg.Hold && Flight.Leg == StationLeg.Hold) ||
                (Flight.Attached == null && Flight.Distance < 1)))
            {
                _scale = 0;
                _budget = 0;
                break;
            }
        }
    }

    public override void _Process(double delta)
    {
        if (Page == Screen.Flight && !Paused && !Flight.Failed) Advance(delta);
        View.Render(Flight, _playing ? Camera : 0);
        _panel.QueueRedraw();
    }
}
