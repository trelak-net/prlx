// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;
using Environment = Godot.Environment;

namespace Prlx.Game;

public partial class Atlas : Node3D
{
    private readonly Camera3D _camera = new() { Fov = 46, Current = true };
    private readonly DirectionalLight3D _sun = new()
    {
        ShadowEnabled = true,
        LightEnergy = 1.65f,
        ShadowBias = 0.035f,
        DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel4Splits
    };
    private AtlasPanel _panel = null!;
    private AtlasSurface? _surface;
    private AtlasMesh? _terrain;
    private double _seconds;
    private bool _grazing;
    private bool _moving;
    private bool _ridge = OS.GetCmdlineUserArgs().Contains("--atlas-ridge");
    private readonly AtlasBenchmark? _benchmark = OS.GetCmdlineUserArgs().Contains("--atlas-benchmark")
        ? new AtlasBenchmark() : null;

    public override void _Ready()
    {
        _benchmark?.BeginSetup();
        Main.BindControls();
        var layer = new CanvasLayer();
        AddChild(layer);
        _panel = new AtlasPanel();
        layer.AddChild(_panel);
        AddChild(_camera);
        AddChild(_sun);
        var directory = ProjectSettings.GlobalizePath("res://../../local-data/atlas");
        try
        {
            _surface = new AtlasSurface(directory);
            _benchmark?.MarkSetup("elevations");
            _terrain = new AtlasMesh(this, _surface, directory);
            _benchmark?.MarkSetup("meshes");
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or System.Text.Json.JsonException
            or KeyNotFoundException or InvalidOperationException or FormatException or UnauthorizedAccessException)
        {
            GD.PushWarning($"Atlas data unavailable: {ex.Message}");
            if (_benchmark != null) GetTree().Quit(1);
            return;
        }
        AddChild(new WorldEnvironment
        {
            Environment = new Environment
            {
                BackgroundMode = Environment.BGMode.Color,
                BackgroundColor = Colors.Black,
                AmbientLightSource = Environment.AmbientSource.Color,
                AmbientLightColor = new("c7d0de"),
                AmbientLightEnergy = 0.034f,
                ReflectedLightSource = Environment.ReflectionSource.Disabled
            }
        });
        GD.Print($"Loaded T1 Atlas terrain. Track: {(_ridge ? "ridge" : "descent")}.");
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true } key || _benchmark != null) return;
        bool back = key.IsActionPressed("seek_back", allowEcho: true);
        if (back || key.IsActionPressed("seek_forward", allowEcho: true))
        {
            _seconds = Math.Clamp(_seconds + (back ? -1 : 1), 0, AtlasTrack.Duration);
            _moving = false;
            return;
        }
        if (key.Echo) return;
        if (input.IsActionPressed("terrain")) GetTree().ChangeSceneToFile("res://Main.tscn");
        if (input.IsActionPressed("language")) _panel.ToggleLanguage();
        if (input.IsActionPressed("sun")) _grazing = !_grazing;
        if (input.IsActionPressed("pause") || input.IsActionPressed("start"))
        {
            if (_seconds >= AtlasTrack.Duration) _seconds = 0;
            _moving = !_moving;
        }
        if (input.IsActionPressed("ridge"))
        {
            _ridge = true;
            _seconds = 0;
            _moving = false;
        }
        for (int i = 1; i <= 5; i++)
            if (input.IsActionPressed($"camera_{i}") || (i == 1 && input.IsActionPressed("reset")))
            {
                _ridge = false;
                _seconds = (i - 1) * 8;
                _moving = false;
            }
    }

    public override void _Process(double delta)
    {
        if (_surface == null || _terrain == null) return;
        if (_benchmark != null)
        {
            if (!_benchmark.Next(out _seconds, out _grazing)) GetTree().Quit();
        }
        else if (_moving)
        {
            _seconds = Math.Min(AtlasTrack.Duration, _seconds + Math.Min(delta, 0.1));
            if (_seconds == AtlasTrack.Duration) _moving = false;
        }
        AtlasTrack track = _ridge ? AtlasTrack.Ridge(_seconds) : AtlasTrack.At(_seconds);
        Vec3 eye = _surface.Point(track.East, track.South, track.Clearance);
        _camera.RotationDegrees = new(-(float)track.PitchDegrees, (float)track.YawDegrees, 0);
        _camera.Near = (float)Math.Max(0.25, track.Clearance / 100);
        _camera.Far = (float)Math.Min(10000000, 200000 + 3 * Math.Sqrt(track.Clearance * AtlasSurface.Radius) + track.Clearance);
        _sun.RotationDegrees = new(_grazing ? -10 : -40, 62, 0);
        _sun.DirectionalShadowMaxDistance = (float)Math.Clamp(track.Clearance * 4, 360, 250000);
        double focal = GetWindow().Size.Y / (2 * Math.Tan(_camera.Fov / (2 * AtlasSurface.Degrees)));
        int step = _terrain.Show(eye, track, focal);
        _panel.Update(_surface, track, _seconds, _moving, _grazing, _ridge, step);
    }
}
