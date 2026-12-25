// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

internal abstract class FieldMission(SurveyView view) : IDisposable
{
    protected SurveyView View { get; } = view;
    public abstract string Id { get; }
    public abstract string Title { get; }
    public abstract (string Key, string Label)[] Help { get; }
    public abstract void KeyDown(Key key);
    public abstract void Update(double seconds);
    public abstract void Draw(FieldPanel hud);
    public virtual void Dispose() { }
    public bool Paused { get; protected set; } = true;
    public virtual int Speed => 1;
    public virtual double Seconds => 0;
    protected static string FilePath(string name) => ProjectSettings.GlobalizePath("user://" + name);
    protected static double Axis(Key minus, Key plus) => (Input.IsPhysicalKeyPressed(plus) ? 1 : 0) - (Input.IsPhysicalKeyPressed(minus) ? 1 : 0);
    public string? Notice { get; private set; }
    private double _display;
    public void Elapse(double delta)
    {
        if ((_display -= delta) <= 0) Notice = null;
    }
    protected void Notify(string label)
    {
        Notice = label;
        _display = 3;
    }
    public void Failure(Exception ex)
    {
        GD.PushWarning($"{Id} file operation failed: {ex.Message}");
        Notify("FIELD_FILE_ERROR");
    }
}

public partial class Expedition : Node3D
{
    private FieldPanel _hud = null!;
    private SurveyView _view = null!;
    private FieldMission? _mission;
    private bool _help;
    private int _choice;
    internal static readonly string[] Missions = ["OBSERVATORY", "SPACEWALK", "LANDING", "MARS"];
    public override void _Ready()
    {
        Main.BindControls();
        _view = new(this);
        var layer = new CanvasLayer();
        AddChild(layer);
        _hud = new FieldPanel();
        layer.AddChild(_hud);
        Open(0);
        GD.Print("Loaded expeditions.");
    }

    private void Open(int number)
    {
        _mission?.Dispose();
        _help = false;
        _choice = number;
        _view.SetSystem(default);
        _mission = number switch
        {
            1 => new Telescope(_view),
            2 => new EvaMission(_view),
            3 => new LandingMission(_view),
            4 => new SurveyMission(_view),
            _ => null
        };
        if (_mission == null)
        {
            _view.Aim(default, Frames.Look(Frames.Equatorial(75, -2), Vec3.Back), 62);
            _view.Light(Vec3.Back, default, Colors.Black, exposure: 2, radius: 0);
        }
    }

    public override void _ExitTree() => _mission?.Dispose();

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true, Echo: false } k) return;
        if (k.IsActionPressed("language")) { _hud.ToggleLanguage(); return; }
        if (k.PhysicalKeycode == Key.F7 || (k.PhysicalKeycode == Key.Escape && _mission == null))
        {
            GetTree().ChangeSceneToFile("res://Main.tscn");
            return;
        }
        if (_mission == null)
        {
            int number = (int)k.PhysicalKeycode - (int)Key.Key0;
            if (number >= 1 && number <= Missions.Length) Open(number);
            return;
        }
        if (k.PhysicalKeycode == Key.F1) { _help = !_help; return; }
        if (k.PhysicalKeycode == Key.Escape) { if (_help) _help = false; else Open(0); return; }
        if (_help) return;
        if (k.PhysicalKeycode == Key.Backspace) { Open(_choice); return; }
        try { _mission.KeyDown(k.PhysicalKeycode); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        { _mission.Failure(ex); }
    }

    public override void _Process(double delta)
    {
        _mission?.Elapse(delta);
        _mission?.Update(_help ? 0 : Math.Min(.1, delta));
        _hud.Display(_mission, _help);
    }
}
