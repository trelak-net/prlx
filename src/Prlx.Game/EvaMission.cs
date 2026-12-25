// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

internal sealed class EvaMission : FieldMission
{
    private readonly Node3D _root, _ship;
    private readonly Models.Suit _suit;
    private readonly Thrusters _jets;
    private Spacewalk _flight;
    private double _budget;
    private int _camera = 1;
    public override string Id => "M5";
    public override string Title => "SPACEWALK";
    public override double Seconds => _flight.Tick / 120.0;
    public override (string, string)[] Help => [("U","EVA_LOCK"),("P","EVA_GUIDE"),("H","EVA_RETURN"),("Enter","EVA_CHECK"),
        ("W S   A D   R F","MOVE_AXES"),("↑ ↓   ← →   Q E","TURN_AXES"),("Shift","PRECISION"),("1   2   3","EVA_VIEWS"),
        ("Space","PAUSE_HINT"),("F5   F9","SAVE_HINT")];

    public EvaMission(SurveyView view) : base(view)
    {
        var basis = Main.LoadScenario();
        _flight = new(basis.Craft);
        _root = Models.Add(view.Root);
        _ship = Models.Add(_root);
        _jets = new(_ship, basis.Craft);
        Models.Vehicle(_ship, _jets, (float)basis.ShipPort.Offset.Z);
        Models.Airlock(_ship);
        _suit = new(_root);
    }

    public override void Dispose() => _root.QueueFree();
    public override void KeyDown(Key key)
    {
        switch (key)
        {
            case Key.Space: Paused = !Paused; break;
            case Key.U:
                if (_flight.Airlock()) { Paused = false; _camera = 1; }
                else Notify("EVA_UNSAFE");
                break;
            case Key.Enter: Notify(_flight.Inspect() ? "EVA_REPORT" : "EVA_UNSAFE"); break;
            case Key.P: _flight.Guide(); Paused = false; break;
            case Key.H: _flight.Guide(true); Paused = false; break;
            case Key.Key1: case Key.Key2: case Key.Key3: _camera = (int)key - (int)Key.Key0; break;
            case Key.F5: _flight.Save(FilePath("m5.json")); Notify("FLIGHT_SAVED"); break;
            case Key.F9: _flight = Spacewalk.Load(_flight.Vehicle, FilePath("m5.json")); _budget = 0; Paused = true; Notify("FLIGHT_LOADED"); break;
        }
    }

    public override void Update(double seconds)
    {
        var f = _flight;
        if (!Paused)
        {
            _budget += seconds * 120;
            var input = Main.ReadPilot(f.Outside ? Spacewalk.Pack : f.Vehicle);
            while (_budget >= 1) { f.Step(input); _budget--; }
        }
        var ship = f.Ship;
        Vec3 aim = f.Outside ? ship.Position + (f.Suit.Position - ship.Position) * .52 : ship.Position;
        Vec3 offset = _camera switch { 2 => new Vec3(4, 4, 12), 3 => new Vec3(0, 12, 2), _ => new Vec3(10, 4, 8) };
        Vec3 eye = aim + ship.Attitude.Apply(offset);
        View.Aim(eye, Frames.Look(aim - eye, ship.Attitude.Apply(Vec3.Up)), 46);
        View.Light(ship.Attitude.Apply(new Vec3(.8, .9, .51)), SurveyView.Disc(-eye, LunarSystem.EarthRadius), new Color("1a64cf"));
        View.Place(_ship, ship.Position, ship.Attitude);
        _jets.Show(f.Outside ? default : f.Last, null);
        _suit.Body.Visible = f.Outside;
        _suit.Animate(.15f, f.Last.Force.Z < 0);
        View.Place(_suit.Body, f.Suit.Position, f.Suit.Attitude);
    }

    public override void Draw(FieldPanel h)
    {
        var f = _flight;
        h.Card(25, 92, 267, f.Outside ? "EVA_PACK" : "EVA_SHIP", ("SPEED", h.N(f.Ship.Velocity.Length) + " m/s"),
            ("SPIN", h.N(f.Ship.Omega.Length / Frames.Degrees, 2) + "°/s"), ("EVA_BUMPS", f.Bumps.ToString()));
        if (f.Outside)
        {
            string target = f.Returning ? "EVA_HATCH" : "EVA_BELL";
            h.Card(983, 92, 273, target, ("RANGE", h.Distance(f.Range)), ("REL_SPEED", h.N(f.Speed, 3) + " m/s"),
                ("CONTROL", h.Tr(f.Guided ? "AUTOPILOT" : "MANUAL")));
            h.Mark(View.Project(f.Target.Position - View.Eye), h.Tr(target), !f.Ready);
        }
        string action = f.Complete ? "EVA_DONE" : !f.Outside ? "EVA_START" : f.Ready ? f.Returning ? "EVA_ENTER" : "EVA_INSPECT" :
            f.Guided ? "EVA_FLYING" : "EVA_MOVE";
        h.Guide(action, "EVA_KEYS");
    }
}
