// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;
using Rotation = Prlx.Simulation.Rotation;

namespace Prlx.Game;

internal sealed partial class SurveyMission : FieldMission
{
    private readonly Node3D _root, _ship, _station;
    private readonly Thrusters _jets;
    private Voyage _flight = new();
    private double _budget;
    private int _camera = 1, _warp = 100;
    public override string Id => "M7";
    public override string Title => "MARS";
    public override double Seconds => _flight.Seconds;
    public override int Speed => !_flight.Guided || _flight.Range < 50 ? 1 :
        Math.Min(_warp, _flight.Range < 1200 ? 10 : 100);
    public override (string, string)[] Help => [("Enter","SURVEY_GO"),("C","SURVEY_CAPTURE"),("P","SURVEY_MANUAL"),
        ("W S   A D   R F","MOVE_AXES"),("↑ ↓   ← →   Q E","TURN_AXES"),("Shift","PRECISION"),("1   2   3","SURVEY_CAMERAS"),
        ("Space","PAUSE_HINT"),("Z   X","SURVEY_WARP"),("F5   F9","SAVE_HINT")];

    public SurveyMission(SurveyView view) : base(view)
    {
        _root = Models.Add(view.Root);
        _ship = Models.Add(_root);
        _jets = new(_ship, Voyage.ShipType);
        Models.Vehicle(_ship, _jets, -4);
        _station = Models.Add(_root);
        Models.Station(_station, 8);
    }

    public override void Dispose() => _root.QueueFree();
    private void Save() => _flight.Save(FilePath("m7.json"));
    public override void KeyDown(Key key)
    {
        switch (key)
        {
            case Key.Space: Paused = !Paused; break;
            case Key.Enter: _flight.Guide(true); Paused = false; break;
            case Key.P: _flight.Guide(!_flight.Guided); Paused = false; break;
            case Key.Z: _warp = Math.Max(1, _warp / 10); break;
            case Key.X: _warp = Math.Min(100, _warp * 10); break;
            case Key.C:
                if (_flight.Scan()) { Paused = true; Save(); }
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
                f.Step(pilot);
                if (f.End || f.Lost || (f.Guided && f.Ready)) { Paused = true; _budget = 0; break; }
            }
        }
        var ship = f.Ship;
        Body station = MarsSystem.Station(Seconds);
        Vec3 up = f.Sky.Phobos.Attitude.Apply(Vec3.Back);
        Vec3 aim = f.Fix.HasValue ? f.Contact.Position : f.Sky.Phobos.Position;
        var pose = Frames.Look(aim - ship.Position, up);
        Vec3 eye = ship.Position + pose.Apply(new(0, 3.6, 14));
        if (_camera == 2) { pose = ship.Attitude; eye = ship.Position + pose.Apply(new(0, 0, -4.5)); }
        if (_camera == 3)
        {
            eye = station.Position + station.Attitude.Apply(new Vec3(84, 37, 26));
            pose = Frames.Look(station.Position - eye, up);
        }
        View.Aim(eye, pose, 54);
        View.Light(f.Sky.Sun - eye, SurveyView.Disc(-eye, MarsSystem.Radius), new Color("dc6039"),
            SurveyView.Disc(f.Sky.Phobos.Position - eye, MarsSystem.PhobosRadius), 1.65, .0031, satelliteTint: new("79685c"));
        View.Place(_ship, ship.Position, ship.Attitude);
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
        h.Guide(f.End ? "SURVEY_END" : f.Lost ? "SURVEY_LOST" : f.Ready ? f.Fix.HasValue ? "SURVEY_FOUND" : "SURVEY_SCAN" :
            f.Guided && !Paused ? "SURVEY_AUTO" : f.Fix.HasValue ? "SURVEY_FOLLOW" : f.Records.Count == 0 ? "SURVEY_FIRST" : "SURVEY_NEXT", "SURVEY_KEYS");
    }
}
