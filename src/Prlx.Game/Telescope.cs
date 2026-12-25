// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;
using Rotation = Prlx.Simulation.Rotation;

namespace Prlx.Game;

internal sealed class Telescope : FieldMission
{
    private long _tick;
    private double _pending;
    private int _speed = 1;
    private double _field, _stops;
    private Rotation _pose;
    private Observation? _record;
    private Eclipse _sky;
    private bool _labels = true;
    public override string Id => "M4";
    public override string Title => "OBSERVATORY";
    public override double Seconds => _tick / 120.0;
    public override int Speed => _speed;
    public override (string, string)[] Help => [("1   2   3   4","OBS_TARGETS"),("↑ ↓ ← →","OBS_PAN"),("W  S","OBS_ZOOM"),
        ("Q  E","OBS_EV"),("L","OBS_LABELS"),("Space","PAUSE_HINT"),("Z  X","OBS_TIME"),("C  /  F5","OBS_CAPTURE"),("F9","OBS_LOAD")];
    public Telescope(SurveyView view) : base(view) => Target(1);

    private void Target(int n)
    {
        Paused = true;
        _tick = n == 4 ? 3600 : 0;
        _speed = 1;
        _pending = 0;
        _stops = n == 4 ? -1 : 1;
        _field = n switch { 1 => 30, 2 => 29, 3 => 16, _ => 2.8 };
        Vec3 aim = n switch { 1 => Frames.Equatorial(85, -1), 2 => Frames.Equatorial(14, 60), 3 => Frames.Equatorial(101.287, -16.716), _ => Observatory.At(_tick).Sun };
        _pose = Frames.Look(aim, Vec3.Back);
        _record = null;
    }

    public override void KeyDown(Key key)
    {
        int n = (int)key - (int)Key.Key0;
        if (n is >= 1 and <= 4) Target(n);
        if (key == Key.Space) Paused = !Paused;
        if (key == Key.X) _speed = Math.Min(100, _speed * 10);
        if (key == Key.Z) _speed = Math.Max(1, _speed / 10);
        if (key == Key.L) _labels = !_labels;
        if (key is Key.C or Key.F5)
        {
            Paused = true;
            _record = Observatory.Record(_tick, _pose, _field, _stops);
            _record.Save(FilePath("m4.json"));
            Notify("OBS_SAVED");
            Capture();
        }
        if (key == Key.F9)
        {
            var data = Observation.Load(FilePath("m4.json"));
            Paused = true;
            (_tick, _pose, _field, _stops, _record) = (data.Tick, data.Pose, data.FieldDegrees, data.Exposure, data);
            _pending = 0;
            Notify("OBS_LOADED");
        }
    }

    private async void Capture()
    {
        var viewport = View.Root.GetViewport();
        if (DisplayServer.GetName() == "headless") return;
        await viewport.ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        if (!GodotObject.IsInstanceValid(View.Root) || !View.Root.IsInsideTree()) return;
        using var image = viewport.GetTexture().GetImage();
        if (image.SavePng(FilePath("m4.png")) != Error.Ok) Notify("FIELD_FILE_ERROR");
    }

    public override void Update(double seconds)
    {
        if (!Paused)
        {
            _pending += seconds * 120 * Speed;
            _tick = Math.Min(Observatory.End, _tick + (long)_pending);
            _pending -= Math.Floor(_pending);
            if (_tick == Observatory.End) Paused = true;
        }
        _field = Math.Clamp(_field * Math.Exp(seconds * Axis(Key.W, Key.S)), 1, 95);
        _stops = Math.Clamp(_stops + seconds * Axis(Key.Q, Key.E) * 2, -5, 5);
        var turn = new Vec3(Axis(Key.Down, Key.Up), Axis(Key.Right, Key.Left), 0);
        if (turn != default) _pose = (_pose * Rotation.FromRadians(turn * (seconds * _field * .012))).Unit();
        _sky = Observatory.At(_tick);
        View.Aim(_sky.Observer.Position, _pose, _field);
        View.Light(_sky.Sun, SurveyView.Disc(-View.Eye, LunarSystem.EarthRadius), new Color("1555bd"),
            exposure: Math.Pow(2, _stops), radius: _sky.SunRadius, visible: _sky.Visible, beta: _sky.Beta);
    }

    public override void Draw(FieldPanel h)
    {
        if (_labels)
        {
            Vector2? Pixel(Star s)
            {
                var d = _sky.Apparent(s.Direction);
                return d.Dot(_sky.Earth) > Math.Cos(_sky.EarthRadius) ? null : View.Project(d);
            }
            foreach (var chain in new int[][] { [39801, 35468, 36486, 37128, 37742, 39801], [36486, 34085, 38771, 37742], [432, 3712, 5394, 8538, 11415] })
            {
                Vector2? last = null;
                foreach (var hd in chain)
                {
                    var p = Pixel(Star.Catalog.First(s => s.Hd == hd));
                    if (p is { } end && last is { } start && end.DistanceTo(start) < 400)
                        h.DrawLine(start, end, new Color("6bcaca68"), 1, true);
                    last = p;
                }
            }
            foreach (var s in Star.Catalog.Take(90))
                if (s.Name != "" && s.Hd != 37128 && Pixel(s) is Vector2 p && p.X > 48 && p.X < 1130 && p.Y > 130 && p.Y < 590)
                    h.Label(p.X + 10, p.Y - 9, s.Name + "   " + h.N(s.Magnitude, 2), new Color("b9d8e6"), 14);
        }
        h.Card(24, 92, 245, "OBS_OPTICS", ("OBS_FOV", h.N(_field, 2) + "°"), ("OBS_EXPOSURE", h.N(_stops) + " EV"), ("OBS_SUN", h.N(_sky.Visible * 100) + " %"));
        if (_record != null)
        {
            h.Card(944, 92, 312, "OBS_SAMPLE", ("DURATION", "10 s  /  120 Hz"));
            var data = _record.LightCurve;
            h.DrawRect(new(944, 178, 312, 77), new Color("06121ef1"));
            Vector2[] pts = Enumerable.Range(0, 301).Select(i => new Vector2(950 + i, 243 - (float)data[4 * i] * 55)).ToArray();
            h.DrawPolyline(pts, new Color("ffc278"), 2, true);
            h.DrawLine(new(1100, 185), new(1100, 247), Colors.White);
        }
        h.Guide("OBS_TARGETS", "OBS_KEYS");
    }
}
