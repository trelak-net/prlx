// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

public partial class NavigationScene : Node3D
{
    private Scenario _scenario = null!;
    private View _view = null!;
    private NavigationPanel _panel = null!;
    internal FreeFlight Flight { get; private set; } = null!;
    internal NavigationClock Clock { get; private set; } = null!;
    internal FlightReference Reference { get; private set; }
    internal ManeuverPlan? Plan { get; private set; }
    internal int Camera { get; private set; } = 4;
    internal bool Help { get; private set; }
    internal string? Notice { get; private set; }
    internal Vector2? Marker => Camera == 3 ? null : _view.StationMarker();
    private double _noticeSeconds;
    private bool _dragging;

    public override void _Ready()
    {
        Main.BindControls();
        _scenario = FreeFlight.Training(Main.LoadScenario());
        _view = new(this, _scenario, orbital: true);
        var layer = new CanvasLayer();
        AddChild(layer);
        _panel = new NavigationPanel();
        layer.AddChild(_panel);
        StartFlight(new FreeFlight(_scenario), FlightReference.Station);
        GD.Print($"Loaded {_scenario.Id} at {_scenario.Rate} Hz.");
    }

    private void StartFlight(FreeFlight flight, FlightReference reference)
    {
        Reference = reference;
        Flight = flight;
        Clock = new(flight);
        Camera = 4;
        Notice = null;
    }

    private void Notify(string message)
    {
        Notice = message;
        _noticeSeconds = 3;
    }

    private void FileAction(bool save)
    {
        string path = ProjectSettings.GlobalizePath("user://m2.json");
        try
        {
            if (save)
            {
                Flight.Save(path, Reference);
                Notify("FLIGHT_SAVED");
            }
            else
            {
                var loaded = FreeFlight.Load(_scenario, path, out var reference);
                StartFlight(loaded, reference);
                Notify("FLIGHT_LOADED");
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException)
        {
            GD.PushWarning($"M2 file operation failed: {ex.Message}");
            Notify(save ? "SAVE_FAILED" : "LOAD_FAILED");
        }
    }

    private void EndPlan()
    {
        Plan?.Dispose();
        Plan = null;
        _dragging = false;
    }

    public override void _ExitTree() => EndPlan();

    public override void _UnhandledInput(InputEvent input)
    {
        if (Plan is { } plan && !Help && input is InputEventMouse mouse)
        {
            if (mouse is InputEventMouseButton { ButtonIndex: MouseButton.Left } button)
                _dragging = button.Pressed && NavigationPanel.Timeline.HasPoint(mouse.Position);
            if (_dragging)
            {
                var bar = NavigationPanel.Timeline;
                double ratio = Math.Clamp((mouse.Position.X - bar.Position.X) / bar.Size.X, 0, 1);
                plan.Cursor = (int)Math.Round(ratio * FlightForecast.Horizon);
            }
            return;
        }
        if (input is not InputEventKey { Pressed: true } key) return;
        if (key.IsActionPressed("language")) { _panel.ToggleLanguage(); return; }
        if (key.IsActionPressed("help")) { Help = !Help; _dragging = false; return; }
        if (Help) return;
        if (Plan != null) { EditPlan(Plan, key); return; }
        if (key.Echo) return;
        if (key.IsActionPressed("navigation")) GetTree().ChangeSceneToFile("res://Main.tscn");
        if (key.IsActionPressed("reset")) StartFlight(new FreeFlight(_scenario), FlightReference.Station);
        if (key.IsActionPressed("load_flight")) FileAction(false);
        for (int i = 1; i <= 4; i++)
            if (key.IsActionPressed($"camera_{i}")) Camera = i;
        if (key.IsActionPressed("reference"))
            Reference = Reference == FlightReference.Station ? FlightReference.Earth : FlightReference.Station;
        if (Flight.Impact != FlightHazard.None) return;
        if (key.IsActionPressed("save_flight")) FileAction(true);
        if (key.IsActionPressed("assist")) Flight.Assist = !Flight.Assist;
        if (key.IsActionPressed("pause") || key.IsActionPressed("start")) Clock.Paused = !Clock.Paused;
        if (key.IsActionPressed("faster")) ChangeSpeed(Math.Min(100, Clock.Speed * 10));
        if (key.IsActionPressed("slower")) ChangeSpeed(Math.Max(1, Clock.Speed / 10));
        if (key.IsActionPressed("cancel_burn") && Flight.Burns.Count > 0)
        {
            Flight.CancelNextBurn();
            Notify("BURN_REMOVED");
        }
        if (key.IsActionPressed("plan"))
        {
            Clock.Paused = true;
            Notice = null;
            Plan = new ManeuverPlan(Flight);
        }
    }

    private void ChangeSpeed(int speed)
    {
        Clock.SetSpeed(speed);
        if (Clock.Limit != FlightHazard.None) Notify($"LIMIT_{Clock.Limit.ToString().ToUpperInvariant()}");
    }

    private void EditPlan(ManeuverPlan plan, InputEventKey key)
    {
        if (key.IsActionPressed("discard")) { EndPlan(); return; }
        if (key.IsActionPressed("start") && plan.Ready && Flight.Schedule(plan.Burn))
        {
            EndPlan();
            Notify("BURN_ADDED");
            return;
        }
        if (key.IsActionPressed("plane")) plan.Plane = (plan.Plane + 1) % 3;
        bool Press(string action) => key.IsActionPressed(action, allowEcho: true);
        int Axis(string minus, string plus) => Press(minus) ? -1 : Press(plus) ? 1 : 0;
        int offset = Axis("seek_back", "seek_forward") * (key.ShiftPressed ? 1 : 30);
        plan.Cursor = Math.Clamp(plan.Cursor + offset, 0, FlightForecast.Horizon);
        if (Press("first_sample")) plan.Cursor = 0;
        if (Press("last_sample")) plan.Cursor = FlightForecast.Horizon;
        int delay = plan.Delay + Axis("earlier", "later") * (key.ShiftPressed ? 1 : 10);
        int duration = plan.Duration + Axis("shorter", "longer");
        string? axis = Press("forward") ? "W" : Press("reverse") ? "S" :
            Press("left") ? "A" : Press("right") ? "D" : Press("down") ? "F" : Press("up") ? "R" : null;
        plan.Edit(delay, duration, axis ?? plan.Axis, axis == null ? plan.Fine : key.ShiftPressed);
    }

    public override void _Process(double delta)
    {
        _noticeSeconds -= delta;
        if (_noticeSeconds <= 0) Notice = null;
        if (!Help && !Clock.Paused)
        {
            int speed = Clock.Speed;
            Clock.Advance(delta, Main.ReadPilot(_scenario.Craft));
            if (speed > Clock.Speed && Clock.Limit != FlightHazard.None)
                Notify($"LIMIT_{Clock.Limit.ToString().ToUpperInvariant()}");
        }
        Snapshot frame = Clock.Display;
        _view.Show(frame, Camera, Flight.LastCommand);
        _panel.UpdateDisplay(this, frame);
    }
}
