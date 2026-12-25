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

    internal static Scenario LoadScenario()
    {
        using var data = typeof(Main).Assembly.GetManifestResourceStream("m1.json")!;
        using var json = JsonDocument.Parse(data);
        return Scenario.Read(json.RootElement);
    }

    public override void _Ready()
    {
        var scenario = LoadScenario();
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

    internal static void BindControls(bool pilotOnly = false)
    {
        (string Name, Key Key)[] keys = pilotOnly ? [.. FlightKeys, ("fine", Key.Shift)] : [
            ("start", Key.Enter), ("autopilot", Key.P), ("release", Key.U), ("pause", Key.Space), ("reset", Key.Backspace),
            .. FlightKeys,
            ("fine", Key.Shift), ("help", Key.F1), ("language", Key.F2),
            ("camera_1", Key.Key1), ("camera_2", Key.Key2),
            ("camera_3", Key.Key3), ("camera_4", Key.Key4), ("camera_5", Key.Key5),
            ("terrain", Key.F3), ("sun", Key.L), ("ridge", Key.Key6),
            ("seek_back", Key.Left), ("seek_forward", Key.Right),
            ("navigation", Key.F4), ("save_flight", Key.F5), ("load_flight", Key.F9),
            ("voyage", Key.F6), ("look_back", Key.H), ("skip_trim", Key.K),
            ("expedition", Key.F7),
            ("assist", Key.C), ("reference", Key.V), ("plan", Key.B), ("discard", Key.Escape),
            ("slower", Key.Z), ("faster", Key.X), ("cancel_burn", Key.Delete), ("plane", Key.Tab),
            ("earlier", Key.J), ("later", Key.L), ("longer", Key.I), ("shorter", Key.K),
            ("first_sample", Key.Home), ("last_sample", Key.End)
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
        if (_flight.Mode == FlightMode.Ready && input.IsActionPressed("navigation"))
            GetTree().ChangeSceneToFile("res://Navigation.tscn");
        if (_flight.Mode == FlightMode.Ready && input.IsActionPressed("voyage"))
            GetTree().ChangeSceneToFile("res://Transfer.tscn");
        if (_flight.Mode == FlightMode.Ready && input.IsActionPressed("expedition"))
            GetTree().ChangeSceneToFile("res://Expedition.tscn");
        // A short tap can start and end between two physics ticks.
        if (_flight.Autopilot && !_clock.Paused && FlightKeys.Any(key => input.IsActionPressed(key.Name)))
            _flight.ToggleAutopilot();
        if (input.IsActionPressed("start")) _flight.Start();
        if (input.IsActionPressed("autopilot")) _flight.ToggleAutopilot();
        if (input.IsActionPressed("pause")) _clock.TogglePause();
        if (input.IsActionPressed("release") && !_clock.Paused) _flight.Release();
    }

    private Command ReadCommand(long tick) => _command;

    internal static Command ReadPilot(Craft craft)
    {
        bool fine = Input.IsActionPressed("fine");
        Vec3 translation = new(Input.GetAxis("left", "right"), Input.GetAxis("down", "up"),
            Input.GetAxis("forward", "reverse"));
        Vec3 rotation = new(Input.GetAxis("pitch_down", "pitch_up"), Input.GetAxis("yaw_right", "yaw_left"),
            Input.GetAxis("roll_right", "roll_left"));
        return craft.Input(translation, rotation, fine);
    }

    public override void _Process(double delta)
    {
        _command = _flight.Mode == FlightMode.Approach && !_clock.Paused && !_help
            ? ReadPilot(_flight.Scenario.Craft) : default;
        if (!_help) _clock.Advance(delta, ReadCommand);
        Snapshot frame = _clock.Display;
        _view.Show(frame, _camera, _flight.LastCommand);
        _hud.UpdateFrame(frame, _flight, _clock, _camera, Input.IsActionPressed("fine"), _help);
    }
}
