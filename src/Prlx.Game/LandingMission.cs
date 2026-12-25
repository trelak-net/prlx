// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;
using Rotation = Prlx.Simulation.Rotation;
namespace Prlx.Game;

internal sealed class LandingMission : FieldMission
{
    private readonly Node3D _root, _lander, _site, _flame;
    private readonly Models.Suit _suit;
    private LunarLanding _flight = new();
    private double _budget;
    private int _camera = 1;
    private bool _fast = true;
    public override string Id => "M6";
    public override string Title => "LANDING";
    public override double Seconds => _flight.Seconds;
    public override int Speed => _fast && _flight.Stage is LandingStage.Descent or LandingStage.Ascent ? 20 : 1;
    public override (string, string)[] Help => [("Enter","LAND_ARC"),("P","LAND_ASSIST"),("R   F","LAND_VERTICAL"),
        ("A   D","LAND_HORIZONTAL"),("U","LAND_HATCH"),("W A S D","LAND_WALK"),("E","LAND_SAMPLE"),
        ("1  2  3","LAND_CAMERA"),("Z  X","LAND_RATE"),("Space","PAUSE_HINT"),("F5   F9","SAVE_HINT")];

    public LandingMission(SurveyView view) : base(view)
    {
        _root = Models.Add(view.Root);
        _lander = Models.Add(_root);
        _flame = Models.Lander(_lander);
        _site = Models.Add(_root);
        Models.Ground(_site);
        _suit = new(_root);
    }

    public override void Dispose() => _root.QueueFree();
    public override void KeyDown(Key key)
    {
        var f = _flight;
        switch (key)
        {
            case Key.Space: if (!f.Finished && f.Stage != LandingStage.Orbit) Paused = !Paused; break;
            case Key.Enter:
                if (f.Stage is LandingStage.Orbit or LandingStage.Landed) { f.Begin(); Paused = false; }
                break;
            case Key.P: if (f.Stage == LandingStage.Final) { f.Assist(); Paused = false; } break;
            case Key.Z: case Key.X: _fast = key == Key.X; break;
            case Key.U: if (f.Airlock()) Paused = false; else Notify("LAND_TOO_FAR"); break;
            case Key.E: if (f.Stage == LandingStage.Walking) Notify(f.Sample() ? "LAND_COLLECTED" : "LAND_TOO_FAR"); break;
            case Key.Key1: case Key.Key2: case Key.Key3: _camera = (int)key - (int)Key.Key0; break;
            case Key.F5: f.Save(FilePath("m6.json")); Notify("FLIGHT_SAVED"); break;
            case Key.F9: _flight = LunarLanding.Load(FilePath("m6.json")); Paused = true; _budget = 0; Notify("FLIGHT_LOADED"); break;
        }
    }

    public override void Update(double seconds)
    {
        var f = _flight;
        if (!Paused)
        {
            _budget += seconds * 120 * Speed;
            Vec3 input = f.Stage == LandingStage.Walking ? new(Axis(Key.A, Key.D), 0, Axis(Key.W, Key.S)) : new(Axis(Key.A, Key.D), Axis(Key.F, Key.R), 0);
            while (_budget >= 1)
            {
                var old = f.Stage;
                f.Step(input);
                _budget--;
                if (old == f.Stage) continue;
                _budget = 0;
                Paused = f.Finished || f.Stage is LandingStage.Final or LandingStage.Returned;
                break;
            }
        }
        var local = f.Stage is not (LandingStage.Orbit or LandingStage.Descent or LandingStage.Returned) && f.Altitude < 190;
        _site.Visible = local;
        var q = local ? f.SiteFrame : Frames.Look(-Vec3.Back, f.Ship.Position.Unit());
        bool walking = f.Stage == LandingStage.Walking;
        var aim = walking ? f.Surface(f.Walker + Vec3.Up) : f.Ship.Position;
        Vec3 offset = _camera switch
        {
            2 => new Vec3(0, 19, 1),
            3 => new Vec3(-11, 2, 7),
            _ => walking ? new Vec3(.4, 3.8, 6) : new Vec3(6, 4, 12)
        };
        var eye = aim + q.Apply(offset);
        View.Aim(eye, Frames.Look(aim - eye, q.Apply(Vec3.Up)), 53);
        View.Place(_site, f.Surface(default), f.SiteFrame);
        View.Place(_lander, f.Ship.Position, f.Ship.Attitude);
        View.Place(_suit.Body, f.Surface(f.Walker + Vec3.Up * .905), q * Rotation.FromRadians(Vec3.Up * (f.Pace.Length > .01 ? Math.Atan2(-f.Pace.X, -f.Pace.Z) : 0)));
        _suit.Body.Visible = walking;
        _suit.Animate(f.Pace.Length > .01 ? (float)Math.Sin(f.Odometer * 5) : 0);
        _flame.Visible = f.Thrust > 1;
        var earth = LunarSystem.At(f.Seconds).Moon;
        View.Light(new(.8, .43, .55), SurveyView.Disc(-eye, LunarSystem.MoonRadius), new Color("78706b"),
            SurveyView.Disc(-earth - eye, LunarSystem.EarthRadius), satelliteTint: new Color("164893"));
    }

    public override void Draw(FieldPanel h)
    {
        var f = _flight;
        h.Card(25, 92, 260, "MOON", ("HEIGHT", h.Distance(f.Altitude)), ("LAND_CLIMB", h.N(f.Climb, 2) + " m/s"),
            ("LAND_EAST", h.N(f.Horizontal, 2) + " m/s"), ("M3_ENGINE", h.N(f.Thrust / 1000) + " kN"));
        bool walking = f.Stage == LandingStage.Walking;
        if (walking)
        {
            h.Card(980, 92, 275, "EVA_PACK", ("EVA_HATCH", h.Distance((f.Hatch - f.Walker).Length)), ("LAND_ROCK", h.Distance((LunarLanding.SamplePoint - f.Walker).Length)),
                ("LAND_WALKED", h.Distance(f.Odometer)));
            var target = f.Collected ? f.Hatch : LunarLanding.SamplePoint;
            h.Mark(View.Project(f.Surface(target + Vec3.Up) - View.Eye), h.Tr(f.Collected ? "EVA_HATCH" : "LAND_ROCK"));
        }
        else if (f.Stage is LandingStage.Final or LandingStage.Landed or LandingStage.HardLanding)
            h.Card(981, 92, 275, "LAND_GEAR", ("GAP", h.Distance(Math.Abs(f.Gap))), ("LAND_TOUCH", h.N(f.ContactSpeed, 2) + " m/s"), ("LIMIT", "1.50 m/s"));
        string action = f.Stage == LandingStage.Expired ? "M3_EXPIRED" : f.Guided ? "LAND_AUTO" : walking && f.Collected ? "LAND_BACK" : "LAND_" + f.Stage.ToString().ToUpperInvariant();
        h.Guide(action, "LAND_KEYS");
    }
}
