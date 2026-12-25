// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;
using System.Globalization;
using FlightMode = Prlx.Simulation.Mode;

namespace Prlx.Game;

public partial class Instruments : Control
{
    private static readonly Color Ink = new("06121ef1"), Frame = new("355168");
    private static readonly Color White = new("f3faff"), Soft = new("a5bfd0");
    private static readonly Color Aqua = new("64f1df"), Warn = new("ffc278"), Fault = new("ff866b");
    private const string SettingsPath = "user://settings.cfg";
    private static readonly Vector2 Center = new(640, 360);
    private readonly ConfigFile _settings = new();
    private CultureInfo _culture = null!;
    private Button _polish = null!;
    private Button _english = null!;
    private Font _font = null!;
    private Font _bold = null!;
    private Exercise _flight = null!;
    private FlightClock _clock = null!;
    private Snapshot _frame;
    private Readings _r;
    private Limits _limits;
    private ContactResult _flags;
    private int _camera;
    private bool _help;
    private bool _fine;

    public override void _Ready()
    {
        _font = ThemeDB.FallbackFont;
        _bold = new FontVariation { BaseFont = _font, VariationEmbolden = 0.65f };
        _polish = LanguageButton(300, "pl");
        _english = LanguageButton(342, "en");
        Error error = _settings.Load(SettingsPath);
        if (error is not (Error.Ok or Error.FileNotFound))
            GD.PushWarning($"Could not load {SettingsPath} ({error}). Using Polish.");
        bool english = error == Error.Ok && _settings.GetValue("interface", "language", "pl").AsString() == "en";
        SetLanguage(english ? "en" : "pl", save: false);
    }

    private Button LanguageButton(float x, string code)
    {
        var button = new Button
        {
            Text = code.ToUpperInvariant(),
            Position = new(x, 24),
            Size = new(39, 26),
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand
        };
        button.AddThemeFontOverride("font", _bold);
        button.AddThemeFontSizeOverride("font_size", 14);
        button.AddThemeStyleboxOverride("normal", new StyleBoxFlat { BgColor = new("192d3e") });
        var highlight = new StyleBoxFlat { BgColor = Frame };
        button.AddThemeStyleboxOverride("hover", highlight);
        button.AddThemeStyleboxOverride("pressed", highlight);
        button.AddThemeStyleboxOverride("hover_pressed", highlight);
        button.AddThemeStyleboxOverride("disabled", new StyleBoxFlat { BgColor = Aqua });
        button.AddThemeColorOverride("font_disabled_color", Ink);
        button.Pressed += () => SetLanguage(code);
        AddChild(button);
        return button;
    }

    public void ToggleLanguage() => SetLanguage(_culture.Name == "pl" ? "en" : "pl");

    private void SetLanguage(string code, bool save = true)
    {
        _culture = CultureInfo.GetCultureInfo(code);
        TranslationServer.SetLocale(code);
        _polish.Disabled = code == "pl";
        _english.Disabled = code == "en";
        if (!save) return;
        _settings.SetValue("interface", "language", code);
        Error error = _settings.Save(SettingsPath);
        if (error != Error.Ok) GD.PushWarning($"Could not save the language in {SettingsPath} ({error}).");
    }

    public void UpdateFrame(Snapshot frame, Exercise flight, FlightClock clock, int camera, bool fine, bool help)
    {
        _frame = frame;
        _flight = flight;
        _clock = clock;
        _camera = camera;
        _fine = fine;
        _help = help;
        _r = frame.Measure(flight.Scenario);
        _limits = flight.Scenario.Limits;
        _flags = _limits.Check(_r);
        QueueRedraw();
    }

    private string Number(double value, int decimals = 2, bool sign = false)
    {
        double rounded = Math.Round(value, decimals);
        return (sign && rounded > 0 ? "+" : "") + (rounded == 0 ? 0 : rounded).ToString($"F{decimals}", _culture);
    }

    private void Text(float x, float y, string text, int size, Color color,
        bool bold = false, float width = -1, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        Font font = bold ? _bold : _font;
        while (width > 0 && size > 11 && font.GetStringSize(text, fontSize: size).X > width) size--;
        DrawString(font, new(x, y), text, align, width, size, color);
    }

    private void Centered(float y, string text, int size, Color color, bool bold = false, float width = 680) =>
        Text(640 - width / 2, y, text, size, color, bold, width, HorizontalAlignment.Center);

    private void Line(float x, float y, float endX, float endY, Color color, float weight = 1) =>
        DrawLine(new(x, y), new(endX, endY), color, weight, true);

    private void Panel(float x, float y, float w, float h)
    {
        Rect2 rect = new(x, y, w, h);
        DrawRect(rect, Ink);
        DrawRect(rect, Frame, false, 1);
        Line(x, y, x + 24, y, Aqua, 2);
    }

    private void Keycap(float x, float y, float width, string label, bool active = false)
    {
        DrawRect(new(x, y, width, 26), active ? Aqua : new Color("192d3e"));
        DrawRect(new(x, y, width, 26), active ? Aqua : Frame, false);
        Text(x, y + 18, label, 14, active ? Ink : White, true, width, HorizontalAlignment.Center);
    }

    public override void _Draw()
    {
        if (_flight is null) return;
        if (_camera == 1) Canopy();
        if (_camera <= 2) Reticle();
        Header();
        Motion();
        Alignment();
        if (_flight.Mode == FlightMode.Approach) Thrusters();
        Footer();
        if (_flight.Mode == FlightMode.Rejected) Rejection();
        if (_help) HelpPanel();
        Keycap(257, 24, 36, "F2");
    }

    private void Canopy()
    {
        foreach (int side in new[] { -1, 1 })
        {
            float Edge(float offset) => 640 + side * (640 - offset);
            Vector2[] rim = [new(Edge(0), 72), new(Edge(0), 648), new(Edge(270), 648),
                new(Edge(245), 602), new(Edge(76), 538), new(Edge(31), 195), new(Edge(193), 72)];
            DrawColoredPolygon(rim, new Color("091421"));
            DrawPolyline(rim, new Color("38485c"), 6, true);
            Line(Edge(12), 168, Edge(153), 61, Frame, 11);
            Line(Edge(105), 566, Edge(224), 612, Frame, 12);
            Line(Edge(116), 571, Edge(177), 595, Aqua, 2);
        }
    }

    private void Reticle()
    {
        for (int i = 0; i < 4; i++)
        {
            float a = Mathf.Pi * 0.5f * i;
            Vector2 d = Vector2.Right.Rotated(a);
            foreach (bool outline in new[] { true, false })
            {
                Color color = outline ? new("001523ce") : White;
                float weight = outline ? 3.5f : 1.5f;
                DrawLine(Center + d * 9, Center + d * 21, color, weight, true);
                DrawArc(Center, 75, a - 0.22f, a + 0.22f, 18, color, weight, true);
                DrawLine(Center + d * 75, Center + d * 89, color, weight, true);
            }
        }
        DrawCircle(Center, 2.4f, Aqua);
    }

    private string Status()
    {
        string phase = _flight.Autopilot ? $"AP_{_flight.Guidance}" :
            _flight.Departing ? "DEPARTING" : _flight.Mode.ToString();
        string status = Tr(_clock.Paused ? "PAUSED" : phase.ToUpperInvariant());
        return _flight.Autopilot ? Tr("AUTOPILOT") + "   ·   " + status : status;
    }

    private void Header()
    {
        DrawRect(new(0, 0, 1280, 74), Ink);
        Line(0, 74, 1280, 74, Frame);
        for (int i = 0; i < 3; i++)
            Line(28 + i * 8, 48, 40 + i * 8, 24, i == 2 ? White : Aqua, 4);
        Text(68, 47, "prlx", 31, White, true);
        Line(152, 20, 152, 54, Frame);
        Text(172, 34, "M1.1", 16, Aqua, true);
        Text(172, 55, _flight.Scenario.Id, 13, Soft);
        Color color = _flight.Mode == FlightMode.Rejected ? Fault : _clock.Paused ? Warn : Aqua;
        Centered(29, Status(), 16, color, true);
        string objective = _flight.LastContact is Contact contact
            ? string.Format(Tr("CONTACT"), Number(contact.Seconds, 2), Number(contact.Readings.Closing, 3),
                Number(contact.Readings.Lateral, 3))
            : _flight.Departing ? Tr("REARM") : string.Format(Tr("MISSION"), Number(_limits.Closing));
        Centered(55, objective, 17, White, false, 486);
        Text(1010, 32, Tr("EARTH"), 13, Soft);
        Text(1010, 56, Number(_frame.Ship.Velocity.Length / 1000, 3) + " km/s", 17, White, true);
        Line(1136, 20, 1136, 54, Frame);
        long tenths = (long)(_frame.Seconds * 10);
        Text(1160, 32, "T +", 13, Soft);
        string elapsed = string.Create(_culture, $"{tenths / 600:00}:{tenths % 600 / 10.0:00.0}");
        Text(1160, 56, elapsed, 20, White, true);
        string? note = _clock.Paused || !_flight.Running ? null : _clock.Slow ? "SLOW" :
            _fine && !_flight.Autopilot ? "FINE" : null;
        if (note != null)
        {
            DrawRect(new(485, 84, 310, 29), Ink);
            Centered(104, Tr(note), 14, Warn, true);
        }
    }

    private void Motion()
    {
        Panel(24, 168, 232, 382);
        Text(41, 195, Tr("PORT"), 14, Aqua, true, 200);
        Line(41, 210, 239, 210, Frame);
        Text(41, 238, Tr("GAP"), 16, Soft);
        Text(41, 280, Number(_r.Gap) + " m", 36, White, true, 201);
        Row(41, 314, Tr("CLOSING"), Number(_r.Closing, 3, true) + " m/s",
            "0 < v ≤ " + Number(_limits.Closing) + " m/s", ContactResult.NotClosing | ContactResult.TooFast);
        Line(41, 365, 239, 365, Frame);
        Row(41, 394, Tr("DRIFT"), Number(_r.Drift, 3) + " m/s", "≤ " + Number(_limits.Drift) + " m/s",
            ContactResult.LateralSpeed);
        Text(41, 452, "X   " + Number(_r.Vx, 3, true) + " m/s", 15, White, false, 198);
        Text(41, 477, "Y   " + Number(_r.Vy, 3, true) + " m/s", 15, White, false, 198);
        bool inRange = _flags == ContactResult.Captured;
        bool docked = _flight.Mode == FlightMode.Docked;
        Color color = inRange || docked ? Aqua : Warn;
        Line(41, 496, 239, 496, Frame);
        DrawCircle(new(47, 521), 4, color);
        Text(62, 527, Tr(docked ? "DOCKED" : inRange ? "ALIGN" : "EXCESS"), 14, color, true, 175);
    }

    private void Row(float x, float y, string label, string value, string limit, ContactResult mask)
    {
        bool bad = (_flags & mask) != 0 && _flight.Mode != FlightMode.Docked;
        Text(x, y, label, 16, Soft, false, 90);
        Text(x + 92, y, value, 17, bad ? Warn : White, true, 106, HorizontalAlignment.Right);
        Text(x, y + 23, (bad ? "!   " : "") + limit, 14, bad ? Warn : Soft, false, 198, HorizontalAlignment.Right);
    }

    private void Alignment()
    {
        Panel(1024, 139, 232, 438);
        Text(1041, 166, Tr("POSITION"), 14, Aqua, true, 198);
        Vector2 origin = new(1140, 241);
        Line(1052, 241, 1228, 241, Frame);
        Line(1140, 187, 1140, 295, Frame);
        DrawArc(origin, 52, 0, Mathf.Tau, 64, Frame, 1, true);
        DrawArc(origin, 26, 0, Mathf.Tau, 48, Aqua, 1.5f, true);
        DrawPolyline(new Vector2[] { new(1134, 194), new(1140, 187), new(1146, 194) }, Aqua, 2, true);
        Vector2 offset = new((float)_r.X, -(float)_r.Y);
        Vector2 marker = origin + (offset * (26 / (float)_limits.Lateral)).LimitLength(55);
        Vector2 drift = new((float)_r.Vx, -(float)_r.Vy);
        Vector2 tip = marker + (drift * 450).LimitLength(27);
        if (marker.DistanceTo(tip) > 2)
        {
            DrawLine(marker, tip, Warn, 2, true);
            DrawCircle(tip, 2, Warn);
        }
        DrawCircle(marker, 5, _r.Lateral > _limits.Lateral ? Warn : Aqua);
        Text(1041, 321, "X  " + Number(_r.X, 2, true) + " m", 15, White, true, 96);
        Text(1132, 321, "Y  " + Number(_r.Y, 2, true) + " m", 15, White, true, 107, HorizontalAlignment.Right);
        Line(1041, 337, 1239, 337, Frame);
        foreach (var (flag, label, actual, limit, unit, y) in Metrics().Skip(2))
            Row(1041, y, Tr(label), actual + unit, "≤ " + Number(limit) + unit, flag);
    }

    private IEnumerable<(ContactResult Flag, string Label, string Actual, double Limit, string Unit, int Y)> Metrics()
    {
        yield return (ContactResult.TooFast | ContactResult.NotClosing, "CLOSING", Number(_r.Closing, 3, true), _limits.Closing, " m/s", 0);
        yield return (ContactResult.LateralSpeed, "DRIFT", Number(_r.Drift, 3), _limits.Drift, " m/s", 0);
        yield return (ContactResult.Offset, "LATERAL", Number(_r.Lateral, 3), _limits.Lateral, " m", 362);
        yield return (ContactResult.Axis, "AXIS", Number(_r.Axis), _limits.Axis, "°", 418);
        yield return (ContactResult.Roll, "ROLL", double.IsNaN(_r.Roll) ? Tr("UNDEFINED") : Number(_r.Roll), _limits.Roll, "°", 474);
        yield return (ContactResult.Spin, "SPIN", Number(_r.Spin), _limits.Spin, "°/s", 530);
    }

    private void Thrusters()
    {
        var craft = _flight.Scenario.Craft;
        Vec3 force = _flight.LastCommand.Force / craft.ForceLimit;
        Vec3 torque = _flight.LastCommand.Torque / craft.TorqueLimit;
        Panel(301, 582, 678, 42);
        AxisGauge(360, "A", "D", force.X);
        AxisGauge(472, "F", "R", force.Y);
        AxisGauge(584, "W", "S", force.Z);
        AxisGauge(696, "↑", "↓", -torque.X);
        AxisGauge(808, "←", "→", -torque.Y);
        AxisGauge(920, "Q", "E", -torque.Z);
    }

    private void AxisGauge(float x, string negative, string positive, double fraction)
    {
        float amount = (float)fraction;
        Text(x - 53, 609, negative, 15, amount < -0.001f ? Aqua : Soft, true, 20, HorizontalAlignment.Center);
        Text(x + 33, 609, positive, 15, amount > 0.001f ? Aqua : Soft, true, 20, HorizontalAlignment.Center);
        DrawRect(new(x - 29, 600, 58, 6), Frame);
        if (Math.Abs(amount) > 0.001f)
        {
            float w = Math.Max(2, 29 * Math.Abs(amount));
            DrawRect(new(amount < 0 ? x - w : x, 600, w, 6), Aqua);
        }
        Line(x, 596, x, 610, White);
    }

    private void Footer()
    {
        DrawRect(new(0, 640, 1280, 80), Ink);
        Line(0, 640, 1280, 640, Frame);
        for (int i = 1; i <= 4; i++) Keycap(26 + (i - 1) * 36, 666, 29, i.ToString(), i == _camera);
        Text(177, 685, Tr($"CAMERA_{_camera}"), 16, White, true, 115);
        Keycap(1006, 666, 63, "Space");
        Text(1078, 685, Tr(_clock.Paused ? "RESUME" : "PAUSE"), 15, White);
        Keycap(1157, 666, 36, "F1");
        Text(1202, 685, Tr("HELP"), 15, White);
        if (_clock.Paused) Centered(686, "Space   /   " + Tr("RESUME"), 19, Warn, true);
        else if (_flight.Mode == FlightMode.Ready)
        {
            Centered(671, "Enter   /   " + Tr("MANUAL") + "        P   /   " + Tr("AUTO_START"), 19, Aqua, true);
            Centered(699, Tr("READY_HINT"), 15, White, false, 668);
        }
        else if (_flight.Mode == FlightMode.Docked) Centered(687, Tr("LATCH") + "     ·     U   /   " + Tr("RELEASE"), 20, Aqua, true);
        else if (_flight.Mode == FlightMode.Rejected) Centered(687, "Backspace   /   " + Tr("RESET"), 19, Warn, true);
        else if (_flight.Autopilot)
        {
            Centered(671, "P   /   " + Tr("TAKE_OVER"), 19, Aqua, true);
            Centered(699, Tr("AUTO_HINT"), 15, White, false, 668);
        }
        else
        {
            string hint = _flight.Departing ? "DEPART_HINT" : _r.Closing < 0 ? "FREE" :
                _r.Drift > _limits.Drift ? "BRAKE" : _r.X > _limits.Lateral ? (_r.Gap > 0.65 ? "READY_HINT" : "HINT") :
                _flags != ContactResult.Captured ? "WARN" : "COAST";
            Centered(671, "P   /   " + Tr("AUTO_START"), 18, Aqua, true);
            Centered(699, Tr(hint), 15, White, false, 668);
        }
    }

    private void Rejection()
    {
        var rows = Metrics().Where(m => (_flags & m.Flag) != 0).ToArray();
        int y = 360 - (104 + rows.Length * 32) / 2;
        Panel(383, y, 514, 104 + rows.Length * 32);
        Centered(y + 34, Tr("STOP"), 22, Fault, true);
        Text(591, y + 68, Tr("VALUE"), 15, Soft);
        Text(747, y + 68, Tr("LIMIT"), 15, Soft);
        foreach (var row in rows)
        {
            y += 32;
            Text(409, y + 68, Tr(row.Label), 17, White);
            Text(591, y + 68, row.Actual + row.Unit, 17, Warn, true, 146);
            string limit = _flags.HasFlag(ContactResult.NotClosing) && row.Label == "CLOSING"
                ? "> 0" : "≤ " + Number(row.Limit);
            Text(747, y + 68, limit + row.Unit, 17, White);
        }
    }

    private void HelpPanel()
    {
        DrawRect(new(0, 0, 1280, 720), new Color("020811bf"));
        Panel(200, 101, 880, 518);
        Text(232, 145, Tr("CONTROL"), 19, Aqua, true);
        Text(672, 145, Tr("VIEW"), 19, Aqua, true);
        (string Key, string Label)[] bindings = [
            ("W / S", "THRUST"), ("A / D", "LATERAL_KEYS"), ("F / R", "VERTICAL"),
            ("↑ / ↓", "PITCH"), ("← / →", "YAW"), ("Q / E", "ROLL_KEYS"), ("Shift", "PRECISION"),
            ("P", "AUTO_TOGGLE"),
            ("1", "CAMERA_1"), ("2", "CAMERA_2"), ("3", "CAMERA_3"), ("4", "CAMERA_4"),
            ("Enter", "START"), ("U", "RELEASE"), ("Space", "PAUSE"), ("Backspace", "RESET")
        ];
        for (int i = 0; i < bindings.Length; i++)
        {
            int x = i < 8 ? 232 : 672;
            int y = 173 + i % 8 * 39;
            Keycap(x, y, 94, bindings[i].Key);
            Text(x + 111, y + 19, Tr(bindings[i].Label), 16, White, false, 289);
        }
        Line(232, 496, 1048, 496, Frame);
        Centered(528, Tr("HELP_HINT"), 17, Warn, true, 805);
        Centered(556, Tr("HELP_AXIS"), 16, White, false, 805);
        Centered(594, "F1   /   " + Tr("RETURN") + "        F2   /   " + Tr("LANGUAGE"), 16, Aqua, true);
    }
}
