// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;
using Rotation = Prlx.Simulation.Rotation;

namespace Prlx.Game;

internal sealed partial class SurveyMission : FieldMission
{
    private readonly Node3D _root, _ship, _station;
    private readonly Thrusters _jets;
    private readonly PassageView _passage;
    private bool Close => _flight.Fix.HasValue && (_flight.CurrentId != 0 || _flight.Range < 300 || _flight.Link != null);
    private Voyage _flight = new();
    private double _budget;
    private int _camera = 1, _warp = 100;
    public override string Id => _flight.NetworkKnown ? "M9" : Close ? "M8" : "M7";
    public override string Title => _reading ? "JOURNAL" : _flight.NetworkKnown ? "LOG_NETWORK" : Close ? "GATE_TITLE" : "MARS";
    public override double Seconds => _flight.Seconds;
    public override int Speed => _flight.Open || !_flight.Guided || _flight.Range < 50 ? 1 :
        Math.Min(_warp, _flight.Range < 1200 ? 10 : 100);
    public override (string, string)[] Help => Close ? [("C","GATE_INSPECT"),("O","GATE_TOGGLE"),("V","GATE_SEND"),("Enter","GATE_TRAVEL"),
        ("R","GATE_REVERSE"),("←   →","LOG_SELECT"),("L   ↑   ↓","LOG_NAV"),("1   2   3","GATE_CAMERAS"),("Space","PAUSE_HINT"),("F5   F9","SAVE_HINT")] : [("Enter","SURVEY_GO"),("C","SURVEY_CAPTURE"),("P","SURVEY_MANUAL"),
        ("W S   A D   R F","MOVE_AXES"),("↑ ↓   ← →   Q E","TURN_AXES"),("Shift","PRECISION"),("1   2   3","SURVEY_CAMERAS"),
        ("Space","PAUSE_HINT"),("Z   X","SURVEY_WARP"),("L","JOURNAL"),("F5   F9","SAVE_HINT")];

    public SurveyMission(SurveyView view) : base(view)
    {
        _root = Models.Add(view.Root);
        _ship = Models.Add(_root);
        _jets = new(_ship, Voyage.ShipType);
        Models.Vehicle(_ship, _jets, -4);
        _station = Models.Add(_root);
        Models.Station(_station, 8);
        _passage = new(_root);
    }

    public override void Dispose() => _root.QueueFree();
    private void Save() => _flight.Save(FilePath("m7.json"));
    public override void KeyDown(Key key)
    {
        if (ReadLog(key)) return;
        switch (key)
        {
            case Key.Left or Key.Right when _flight.Link is { Open: false } && _flight.NetworkKnown:
                if (_flight.Select(key == Key.Left ? -1 : 1)) Save();
                break;
            case Key.Space: Paused = !Paused; break;
            case Key.Enter:
                if (_flight.Open && !_flight.Flying && !_flight.Depart()) { Notify("GATE_BLOCKED"); break; }
                _flight.Guide(true); Paused = false; break;
            case Key.O:
                if (!_flight.Toggle()) Notify("GATE_BLOCKED");
                else { Paused = true; Save(); }
                break;
            case Key.V:
                if (_flight.Launch()) Paused = false;
                else Notify("GATE_BLOCKED");
                break;
            case Key.R when _flight.Open:
                if (_flight.Reverse()) Paused = false;
                break;
            case Key.P: _flight.Guide(!_flight.Guided); Paused = false; break;
            case Key.Z: _warp = Math.Max(1, _warp / 10); break;
            case Key.X: _warp = Math.Min(100, _warp * 10); break;
            case Key.C:
                if (_flight.Scan() || _flight.Inspect()) { Paused = true; Save(); }
                else Notify("SURVEY_NEAR");
                break;
            case Key.Key1: case Key.Key2: case Key.Key3: _camera = (int)key - (int)Key.Key0; break;
            case Key.F5: Save(); Notify("FLIGHT_SAVED"); break;
            case Key.F9: _flight = Voyage.Load(FilePath("m7.json")); _budget = 0; Paused = true; Notify("FLIGHT_LOADED"); break;
        }
    }

    public override void Update(double seconds)
    {
        var f = _flight;
        if (!Paused)
        {
            _budget += seconds * 120;
            var pilot = Main.ReadPilot(Voyage.ShipType);
            while (_budget * Speed >= 1)
            {
                _budget -= 1.0 / Speed;
                bool moving = f.Flying || f.Testing;
                f.Step(pilot);
                if (f.End || f.Lost || (!f.Testing && f.Guided && f.Ready))
                {
                    Paused = true; _budget = 0;
                    if (moving)
                    {
                        try { Save(); }
                        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Failure(ex); }
                    }
                    break;
                }
            }
        }
        var ship = f.Ship;
        Body station = MarsSystem.Station(Seconds);
        Vec3 up = f.Sky.Phobos.Attitude.Apply(Vec3.Back);
        Vec3 aim = f.Fix.HasValue ? f.Contact.Position : f.Sky.Phobos.Position;
        var pose = Close ? f.Contact.Attitude * Rotation.FromRadians(Vec3.Up * (f.Side < 0 ? Math.PI : 0)) :
            Frames.Look(aim - ship.Position, up);
        Vec3 eye = ship.Position + pose.Apply(new(0, 3.6, 18));
        if (_camera == 2) { pose = ship.Attitude; eye = ship.Position + pose.Apply(new(0, 0, -4.5)); }
        if (_camera == 3 && Close)
        {
            eye = ship.Position + ship.Attitude.Apply(new(0, 0, 5));
            pose = ship.Attitude * Rotation.FromRadians(Vec3.Up * Math.PI);
        }
        else if (_camera == 3)
        {
            eye = station.Position + station.Attitude.Apply(new Vec3(84, 37, 26));
            pose = Frames.Look(station.Position - eye, up);
        }
        _passage.Render(f, View, _ship, eye, pose);
        _station.Visible = _passage.EyeSystem == 0;
        View.Place(_station, station.Position, station.Attitude);
        _jets.Show(f.Last, null);
    }

    private void Traces(FieldPanel h)
    {
        var records = _flight.Records;
        if (records.Count == 0) return;
        h.DrawRect(new(24, 447, 296, 165), new Color("06121ef1"));
        h.Label(40, 475, h.Tr("SURVEY_FLUX"), new Color("8debdf"));
        for (int i = 0; i < records.Count; i++)
        {
            float y = 493 + 56 * i;
            var color = i == 0 ? new Color("ffc278") : new Color("9cd7ff");
            h.Label(40, y + 20, i == 0 ? "A" : "B", color);
            h.DrawPolyline(records[i].Flux.Select((flux, k) => new Vector2(63 + 1.5f * k, y + 37 * (1 - (float)flux))).ToArray(), color, 2, true);
        }
    }

    public override void Draw(FieldPanel h)
    {
        var f = _flight;
        if (_reading) { DrawLog(h); return; }
        if (Close) { DrawGate(h); return; }
        string label = f.Fix.HasValue ? "SURVEY_FIX" : f.Records.Count == 0 ? "SURVEY_A" : "SURVEY_B";
        h.Card(24, 92, 296, "PHOBOS", ("ALTITUDE", h.Distance((f.Ship.Position - f.Sky.Phobos.Position).Length - MarsSystem.PhobosRadius)),
            ("SURVEY_STATION", h.Distance((f.Ship.Position - MarsSystem.Station(Seconds).Position).Length)),
            ("CONTROL", h.Tr(f.Guided ? "AUTOPILOT" : "MANUAL")));
        h.Card(969, 92, 285, label, ("RANGE", h.Distance(f.Range)), ("REL_SPEED", h.N(f.Speed, 2) + " m/s"));
        if (_camera != 3 && !f.Ready) h.Mark(View.Project(f.Target.Position - View.Eye), h.Tr(label));
        Traces(h);
        if (f.Fix.HasValue)
        {
            var a = f.Records[0]; var b = f.Records[1];
            h.Card(969, 218, 285, "SURVEY_PAIR", ("SURVEY_BASE", h.Distance((a.Origin - b.Origin).Length)),
                ("SURVEY_ANGLE", h.N(Math.Acos(a.Direction.Dot(b.Direction)) / Frames.Degrees) + "°"));
        }
        h.Guide(f.End ? "SURVEY_END" : f.Lost ? "SURVEY_LOST" : f.Ready ? "SURVEY_SCAN" :
            f.Guided && !Paused ? "SURVEY_AUTO" : f.Fix.HasValue ? "SURVEY_FOLLOW" : f.Records.Count == 0 ? "SURVEY_FIRST" : "SURVEY_NEXT", "SURVEY_KEYS");
    }

    private void DrawGate(FieldPanel h)
    {
        var f = _flight;
        var link = f.Link;
        var local = f.Local;
        h.Card(24, 92, 293, f.Current.Name, ("GATE_PLANE", h.Distance(local.Z)),
            ("GATE_VEL", h.N(f.AxialSpeed, 2) + " m/s"), ("GATE_OFFSET", h.Distance(Math.Sqrt(local.X * local.X + local.Y * local.Y))),
            ("GATE_VIEW", f.Site(_passage.EyeSystem).Name));
        if (link != null)
        {
            h.Card(961, 92, 294, f.Site(link.To).Name, ("GATE_STATUS", h.Tr(f.Occupied ? "GATE_INSIDE" : f.Open ? "GATE_ON" : "GATE_OFF")),
                ("GATE_HEIGHT", h.Distance(f.ExitHeight())), ("GATE_SPAN", h.Distance(f.Ring.Radius * 2)));
            if (link.Probe is { } probe)
            {
                var id = link.ProbeAcross ? link.To : link.From;
                h.Card(961, 248, 294, "GATE_PROBE", ("GATE_SIGNAL", f.Site(id).Name),
                    ("GATE_PLANE", h.Distance(Passage.Local(f.Gate(id), probe.Position).Z)),
                    ("SPEED", h.N(probe.Velocity.Length) + " m/s"));
            }
        }
        if (f.NetworkKnown && !f.Flying) SiteCard(h, link?.To ?? f.CurrentId);
        if (f.Flying)
        {
            float x = 640 + (float)Math.Clamp(local.Z * 15, -165, 165);
            h.DrawRect(new(450, 546, 380, 65), new Color("06121ef1"));
            h.DrawLine(new(462, 581), new(818, 581), new Color("516675"), 2);
            h.DrawRect(new(x - 60, 574, 120, 14), new Color("b4c6cf"));
            h.DrawLine(new(640, 552), new(640, 606), new Color("75eae3"), 3);
            h.Label(462, 567, f.Site(link!.Side > 0 ? link.To : link.From).Name, Colors.White, 13, 165);
            h.Label(661, 567, f.Site(link.Side > 0 ? link.From : link.To).Name, Colors.White, 13, 165);
        }
        string prompt = f.End ? "SURVEY_END" : f.Lost ? "SURVEY_LOST" : f.Testing ? "GATE_MEASURE" :
            f.Flying ? link!.Backing ? "GATE_BACKING" : "GATE_TRANSIT" :
            !f.Ready ? f.Guided && !Paused ? "SURVEY_AUTO" : "GATE_APPROACH" : link == null ? "GATE_CONTACT" : !f.Open ? f.NetworkKnown ? "LOG_CHOOSE" : "GATE_READY" :
            link.ProbeAcross ? "GATE_REPORT" : "GATE_LAUNCH";
        h.Guide(prompt, "LOG_KEYS");
    }
}
