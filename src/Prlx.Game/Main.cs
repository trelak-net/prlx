// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;
using System.Text.Json;
using FlightMode = Prlx.Simulation.Mode;

namespace Prlx.Game;

public partial class Main : Node3D
{
    private static readonly (string Name, Key Key)[] FlightKeys = [
        ("forward", Key.W), ("reverse", Key.S), ("left", Key.A), ("right", Key.D),
        ("down", Key.F), ("up", Key.R), ("pitch_up", Key.Up), ("pitch_down", Key.Down),
        ("yaw_left", Key.Left), ("yaw_right", Key.Right), ("roll_left", Key.Q), ("roll_right", Key.E)
    ];

    private Exercise _flight = null!;
    private FlightClock _clock = null!;
    private View _view = null!;
    private Instruments _hud = null!;
    private int _camera = 1;
    private bool _help;
    private Command _command;

    public override void _Ready()
    {
        using var data = typeof(Main).Assembly.GetManifestResourceStream("m1.json")!;
        using var json = JsonDocument.Parse(data);
        var scenario = Scenario.Read(json.RootElement);
        _flight = new(scenario);
        _clock = new(_flight);
        _view = new(this, scenario);
        _hud = new Instruments();
        var layer = new CanvasLayer();
        AddChild(layer);
        layer.AddChild(_hud);
        BindControls();
        GD.Print($"Loaded {scenario.Id} at {scenario.Rate} Hz.");
    }

    internal static void BindControls()
    {
        (string Name, Key Key)[] keys = [
            ("start", Key.Enter), ("autopilot", Key.P), ("release", Key.U), ("pause", Key.Space), ("reset", Key.Backspace),
            .. FlightKeys,
            ("fine", Key.Shift), ("help", Key.F1), ("language", Key.F2),
            ("camera_1", Key.Key1), ("camera_2", Key.Key2),
            ("camera_3", Key.Key3), ("camera_4", Key.Key4), ("camera_5", Key.Key5),
            ("terrain", Key.F3), ("sun", Key.L), ("ridge", Key.Key6),
            ("seek_back", Key.Left), ("seek_forward", Key.Right)
        ];
        foreach (var (name, key) in keys)
        {
            if (InputMap.HasAction(name)) continue;
            InputMap.AddAction(name);
            InputMap.ActionAddEvent(name, new InputEventKey { PhysicalKeycode = key });
        }
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true, Echo: false }) return;
        if (input.IsActionPressed("language"))
        {
            _hud.ToggleLanguage();
            return;
        }
        if (input.IsActionPressed("reset"))
        {
            _clock.Reset();
            _camera = 1;
            _help = false;
        }
        if (input.IsActionPressed("help")) _help = !_help;
        for (int i = 1; i <= 4; i++)
            if (input.IsActionPressed($"camera_{i}")) _camera = i;

        if (_help) return;
        if (_flight.Mode == FlightMode.Ready && input.IsActionPressed("terrain"))
            GetTree().ChangeSceneToFile("res://Atlas.tscn");
        // A short tap can start and end between two physics ticks.
        if (_flight.Autopilot && !_clock.Paused && FlightKeys.Any(key => input.IsActionPressed(key.Name)))
            _flight.ToggleAutopilot();
        if (input.IsActionPressed("start")) _flight.Start();
        if (input.IsActionPressed("autopilot")) _flight.ToggleAutopilot();
        if (input.IsActionPressed("pause")) _clock.TogglePause();
        if (input.IsActionPressed("release") && !_clock.Paused) _flight.Release();
    }

    private Command ReadCommand(long tick) => _command;

    public override void _Process(double delta)
    {
        bool fine = Input.IsActionPressed("fine");
        Vec3 translation = new(Input.GetAxis("left", "right"), Input.GetAxis("down", "up"),
            Input.GetAxis("forward", "reverse"));
        Vec3 rotation = new(Input.GetAxis("pitch_down", "pitch_up"), Input.GetAxis("yaw_right", "yaw_left"),
            Input.GetAxis("roll_right", "roll_left"));
        _command = _flight.Mode == FlightMode.Approach && !_clock.Paused && !_help
            ? _flight.Scenario.Craft.Input(translation, rotation, fine) : default;
        if (!_help) _clock.Advance(delta, ReadCommand);
        Snapshot frame = _clock.Display;
        _view.Show(frame, _camera, _flight.LastCommand);
        _hud.UpdateFrame(frame, _flight, _clock, _camera, fine, _help);
    }
}
