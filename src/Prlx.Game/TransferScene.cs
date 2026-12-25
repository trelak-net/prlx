// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

public partial class TransferScene : Node3D
{
    private Scenario _basis = null!;
    private View _view = null!;
    private TransferPanel _panel = null!;
    private CancellationTokenSource? _cancellation;
    private Task<TransferPreview>? _preview;
    private double _noticeSeconds;
    internal LunarTransfer Flight { get; private set; } = null!;
    internal TransferClock Clock { get; private set; } = null!;
    internal int Camera { get; private set; }
    internal bool Help { get; private set; }
    internal string? Notice { get; private set; }
    internal TransferPreview? Preview => _preview is { IsCompletedSuccessfully: true } ? _preview.Result : null;
    internal bool PredictionFailed => _preview?.IsFaulted == true;
    internal bool StationInRange => (Flight.Station.Position - Flight.Ship.Position).Length < 200000;

    public override void _Ready()
    {
        Main.BindControls();
        _basis = Main.LoadScenario();
        _view = new(this, _basis, orbital: true);
        var layer = new CanvasLayer();
        AddChild(layer);
        _panel = new TransferPanel();
        layer.AddChild(_panel);
        Start(new(_basis));
        GD.Print($"Loaded {Flight.Scenario.Id} at {LunarTransfer.Rate} Hz.");
    }

    private void Start(LunarTransfer flight)
    {
        ClearPreview();
        Flight = flight;
        Clock = new(flight) { Paused = !flight.Waiting };
        Camera = flight.Phase == TransferPhase.Approach ? 2 : 4;
        Notice = null;
    }

    private void ClearPreview()
    {
        _cancellation?.Cancel();
        _cancellation?.Dispose();
        _cancellation = null;
        _preview = null;
    }

    public override void _ExitTree() => ClearPreview();

    private void FileAction(bool save)
    {
        string path = ProjectSettings.GlobalizePath("user://m3.json");
        try
        {
            if (save) Flight.Save(path);
            else Start(LunarTransfer.Load(_basis, path));
            Notice = save ? "FLIGHT_SAVED" : "M3_LOADED";
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or InvalidOperationException)
        {
            GD.PushWarning($"M3 file operation failed: {ex.Message}");
            Notice = save ? "SAVE_FAILED" : "LOAD_FAILED";
        }
        _noticeSeconds = 2.5;
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.IsActionPressed("language")) { _panel.ToggleLanguage(); return; }
        if (key.IsActionPressed("help")) { Help = !Help; return; }
        if (Help) return;
        if (key.IsActionPressed("voyage")) { GetTree().ChangeSceneToFile("res://Main.tscn"); return; }
        if (key.IsActionPressed("reset")) Start(new(_basis));
        if (key.IsActionPressed("load_flight")) FileAction(false);
        for (int i = 1; i <= 5; i++)
            if (key.IsActionPressed($"camera_{i}") && (i != 3 || StationInRange)) Camera = i;
        if (Flight.Finished) return;
        if (key.IsActionPressed("save_flight")) FileAction(true);
        if (key.IsActionPressed("release")) Flight.Release();
        if (key.IsActionPressed("slower")) Clock.ChangeSpeed(false);
        if (key.IsActionPressed("faster")) Clock.ChangeSpeed(true);
        if (key.IsActionPressed("look_back")) Flight.ToggleLookBack();
        if (key.IsActionPressed("skip_trim")) Flight.SkipCorrection();
        if (key.IsActionPressed("pause") && !Flight.Waiting) Clock.Paused = !Clock.Paused;
        if (key.IsActionPressed("autopilot") && Flight.Phase == TransferPhase.Approach)
        {
            Flight.ToggleAutopilot();
            if (Flight.Autopilot) Clock.Paused = false;
        }
        if (Flight.Phase == TransferPhase.Plan)
        {
            int move = key.IsActionPressed("seek_back") ? -1 : key.IsActionPressed("seek_forward") ? 1 : 0;
            if (move != 0)
            {
                ClearPreview();
                int count = TransferPlan.Windows.Count;
                Flight.Select((Flight.Window + move + count) % count);
            }
            if (Preview == null) return;
        }
        if (key.IsActionPressed("start"))
        {
            ClearPreview();
            Flight.Confirm();
        }
    }

    public override void _Process(double delta)
    {
        _noticeSeconds -= delta;
        if (_noticeSeconds <= 0) Notice = null;
        var phase = Flight.Phase;
        if (!Help) Clock.Advance(delta, Main.ReadPilot(_basis.Craft));
        if (Flight.Phase == TransferPhase.Plan && _preview == null)
        {
            _cancellation = new();
            _preview = Flight.Predict(_cancellation.Token);
        }
        if (Camera == 3 && !StationInRange) Camera = 4;
        if (phase == TransferPhase.Align && Flight.Phase == TransferPhase.Approach) Camera = 2;
        var frame = Clock.Display;
        var sky = LunarSystem.At(frame.Seconds);
        _view.Show(frame, Camera, Flight.LastCommand, sky,
            Flight.Phase == TransferPhase.Approach ? _basis.Craft : Flight.Drive, Flight.LookingBack);
        _panel.UpdateDisplay(this, frame, sky);
    }
}
