// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

internal partial class SessionPanel : PilotPanel
{
    internal SessionScene Scene { get; init; } = null!;
    private readonly List<(Rect2 Area, Action Select)> _buttons = [];
    private FlightSession Flight => Scene.Flight;
    private string T(string key) => Tr("SESSION_" + key);
    private string Leg(StationLeg leg) => T(leg.ToString().ToUpperInvariant());
    private static string Id(Berth berth) => (berth.StationId == EarthStations.A ? "A" : "B") + " / " + berth.Code;
    private string Range => Flight.Distance < 1000 ? Number(Flight.Distance) + " m" : Number(Flight.Distance * .001) + " km";
    private static string Clock(double seconds) =>
        FormattableString.Invariant($"{(long)seconds / 3600:00}:{(int)(seconds / 60 % 60):00}:{(int)(seconds % 60):00}");

    public override void _Ready()
    {
        base._Ready();
        HideLanguageButtons();
    }

    internal void Click(Vector2 point)
    {
        foreach (var button in _buttons)
            if (button.Area.HasPoint(point))
            {
                button.Select();
                _buttons.Clear();
                return;
            }
    }

    public override void _Draw()
    {
        _buttons.Clear();
        switch (Scene.Page)
        {
            case Screen.Flight: Hud(); break;
            case Screen.Navigation: Navigation(); break;
            case Screen.Help: Help(); break;
            default: Menu(); break;
        }
    }

    private void ButtonAt(float x, float y, float width, string label, Action click, bool active = false)
    {
        Rect2 area = new(x, y, width, 40);
        DrawRect(area, active ? Aqua : new Color("142d41"));
        DrawRect(area, active ? Aqua : Frame, false);
        Text(x + 9, y + 26, label, 16, active ? Ink : White, true, width - 18, HorizontalAlignment.Center);
        _buttons.Add((area, click));
    }

    private void Menu()
    {
        Panel(48, 48, 391, 624);
        for (int i = 0; i < 3; i++)
            Line(81 + i * 14, 146, 104 + i * 14, 100, i == 2 ? White : Aqua, 8);
        Text(156, 145, "prlx", 69, White, true);
        Text(82, 205, T(Scene.Page == Screen.Title ? "EARTH" : Scene.Page.ToString().ToUpperInvariant()), 19, Aqua, true);
        Line(82, 224, 404, 224, Frame);
        int index = 0;
        foreach (string action in Scene.Options)
        {
            var y = 257 + index * 60;
            bool available = Scene.Available(action);
            bool focus = Scene.Choice == index;
            Rect2 area = new(80, y, 326, 50);
            DrawRect(area, focus ? Aqua : new Color("102437"));
            Color color = focus ? Ink : available ? White : new("728494");
            string label = T(action);
            if (action == "LANGUAGE") label += "    /    " + (Culture.Name == "pl" ? "Polski" : "English");
            if (action == "DISPLAY") label += "    /    " + T(Scene.Fullscreen ? "FULL" : "WINDOW");
            Text(99, y + 33, label, 21, color, focus, 262);
            if (focus) Text(373, y + 32, "→", 22, Ink, true);
            if (available) _buttons.Add((area, () => Scene.Activate(action)));
            index++;
        }
        if (Scene.Notice is { } notice) Text(81, 581, T(notice), 16, notice == "SAVED" ? Aqua : Warn, true, 325);
        Line(82, 604, 404, 604, Frame);
        Text(82, 640, T("MENU_KEYS"), 15, Soft, false, 325);
        if (Scene.Page == Screen.Title)
        {
            Panel(929, 598, 300, 74);
            Text(951, 629, T("A"), 19, White, true);
            Text(951, 654, "LEO-01    /    400 km    /    D01 – D12", 14, Aqua);
        }
    }

    private void Navigation()
    {
        Panel(40, 35, 1200, 650);
        Text(75, 88, T("NAV"), 31, White, true);
        Text(75, 123, T("EARTH") + "    /    400 km", 15, Aqua, true);
        Text(620, 86, Flight.Attached is { } port ? T("DOCKED") + "    " + Id(port) : Leg(Flight.Leg), 20, Warn, true);
        Text(620, 122, T("TARGET") + "    " + Id(Flight.Target) + "     /     " + Range, 19, Aqua, true);
        ButtonAt(1060, 66, 142, "F4   " + T("CLOSE"), () => Scene.Press(Key.F4));
        Line(75, 148, 1205, 148, Frame);
        Line(585, 174, 585, 640, Frame);
        Vector2 center = new(310, 357);
        DrawCircle(center, 158, new Color("0d2032"), true, -1, true);
        DrawCircle(center, 158, Frame, false, 2, true);
        DrawCircle(center, 126, Frame, false, 1, true);
        foreach (var berth in EarthStations.Berths)
        {
            bool terminal = berth.StationId == EarthStations.A;
            var offset = berth.Port.Offset;
            var p = terminal ? center + new Vector2((float)offset.X, (float)-offset.Y) * (158 / 96f) : new(460, 579);
            if (terminal) DrawLine(center, p, Frame, 2, true);
            bool here = berth == Flight.Attached, selected = berth == Flight.Target;
            var area = new Rect2(p - new Vector2(32, 18), new(64, 36));
            Color color = here ? Warn : selected ? Aqua : new("19374c");
            DrawRect(area, color);
            DrawRect(area, selected ? Aqua : here ? Warn : Frame, false, 1);
            Text(p.X - 30, p.Y + 6, berth.Code, 17, here || selected ? Ink : White, true, 60, HorizontalAlignment.Center);
            if (Flight.Attached != null) _buttons.Add((area, () => Scene.Choose(berth)));
        }
        DrawCircle(center, 66, Ink, true, -1, true);
        DrawCircle(center, 66, Frame, false, 2, true);
        Text(251, 354, T("A"), 19, White, true, 118, HorizontalAlignment.Center);
        Text(251, 378, "LEO-01", 14, Soft, false, 118, HorizontalAlignment.Center);
        Text(129, 585, T("B") + "     /     LEO-02", 18, White, true);
        Line(76, 550, 546, 550, Frame);
        Text(95, 637, T(Flight.Attached == null ? "LOCKED" : "NAV_KEYS"), 16, Soft, false, 445, HorizontalAlignment.Center);
        if (Flight.Attached == null)
        {
            Text(620, 230, Leg(Flight.Leg), 29, White, true);
            Text(620, 276, T(Flight.Automatic ? "AUTO" : "MANUAL"), 20, Aqua);
            Text(620, 323, T("CLOSE_NAV"), 17, Soft);
            return;
        }
        Text(620, 200, T("PLAN"), 21, White, true);
        if (Scene.Plan is { } plan)
        {
            Text(840, 199, "Δv   " + Number(plan.DeltaV, 1) + " m/s", 18, Aqua);
            int i = 0;
            foreach (var step in plan.Events)
            {
                float y = 248 + 36 * i++;
                DrawCircle(new(628, y - 6), 4, Aqua);
                if (i < plan.Events.Length) Line(628, y, 628, y + 24, Frame, 2);
                Text(649, y, Leg(step.Leg), 18, White);
                Text(1077, y, "+" + Clock((step.Tick - plan.DepartureTick) / (double)Flight.Rate), 17, Soft);
            }
        }
        else
        {
            Text(620, 265, Id(Flight.Attached.Value) + "     →     " + Id(Flight.Target), 33, White, true);
            Text(620, 322, T(Scene.Notice ?? (Flight.Target == Flight.Attached ? "SAME" : "EXPLAIN")), 18,
                Scene.Notice == null ? Soft : Warn, false, 580);
        }
        ButtonAt(620, 527, 578, "H     /     " + T(Scene.Hold ? "STOP" : "DIRECT"), () => Scene.Press(Key.H));
        if (Flight.Target != Flight.Attached)
            ButtonAt(620, 590, 578, "Enter     /     " + T(Scene.Plan == null ? "PREVIEW" : "FLY"), () => Scene.Press(Key.Enter), true);
    }

    private void StationLabels()
    {
        foreach (var berth in EarthStations.Berths)
        {
            if (berth.StationId != Scene.View.ViewedStation ||
                Scene.View.Project(berth.At(Flight.Seconds).Point) is not { } p) continue;
            bool selected = berth == Flight.Target, attached = berth == Flight.Attached;
            Color color = attached ? Warn : selected ? Aqua : White;
            float y = p.Y - 38;
            Line(p.X, y + 11, p.X, p.Y - 7, color);
            DrawRect(new(p.X - 23, y - 11, 46, 22), attached || selected ? color : Ink);
            Text(p.X - 23, y + 5, berth.Code, 14, attached || selected ? Ink : color, true, 46, HorizontalAlignment.Center);
        }
    }

    private void Hud()
    {
        if (Scene.Camera == 1) Canopy();
        if (Scene.Camera <= 2) Reticle();
        if (Scene.Camera == 3) StationLabels();
        if (Scene.Camera is not (3 or 5) && Flight.Distance > 5 && Scene.View.Marker is { X: > 32 and < 1248, Y: > 106 and < 540 } p)
        {
            DrawCircle(p, 14, Ink, false, 5, true);
            DrawCircle(p, 14, Aqua, false, 2, true);
            DrawRect(new(p.X - 40, p.Y + 19, 80, 24), Ink);
            Text(p.X - 40, p.Y + 36, Id(Flight.Target), 14, Aqua, true, 80, HorizontalAlignment.Center);
        }
        DrawRect(new(0, 0, 1280, 75), Ink);
        Identity(T("EARTH"), "PRLX-01");
        Text(385, 34, Leg(Flight.Leg), 19, White, true, 290);
        Text(385, 56, Flight.Attached is { } berth ? Id(berth) : T(Flight.Automatic ? "AUTO" : "MANUAL"), 15, Aqua, true);
        Text(704, 34, T("TARGET") + "   " + Id(Flight.Target), 18, White, true, 235);
        Text(704, 56, Range, 16, Aqua);
        Text(1022, 34, "T+ " + Clock(Flight.Seconds), 19, White, true);
        Text(1022, 56, (Scene.Paused ? T("PAUSED") + "    " : "") + "×" + Scene.Speed, 16, Scene.Paused ? Warn : Aqua, true);

        if (Flight.Attached == null && Scene.Camera <= 2)
        {
            var r = Flight.Approach;
            Panel(22, 234, 200, 222);
            (string, string)[] data = [("GAP", Number(r.Gap) + " m"), ("CLOSING", Number(r.Closing) + " m/s"),
                ("LATERAL", Number(r.Lateral) + " m"), ("DRIFT", Number(r.Drift) + " m/s"),
                ("AXIS", Number(r.Axis) + "°"), ("ROLL", Number(r.Roll) + "°")];
            for (int i = 0; i < data.Length; i++)
            {
                Text(34, 266 + i * 34, T(data[i].Item1), 14, Soft, false, 78);
                Text(114, 266 + i * 34, data[i].Item2, 15, White, true, 96, HorizontalAlignment.Right);
            }
            Thrusters(Flight.Craft, Flight.LastCommand);
        }
        if (Scene.Camera == 5)
        {
            string key = Flight.Seconds > LunarSystem.Duration ? "EXPIRED" : Scene.View.MoonHidden ? "HIDDEN" : "MOON";
            string source = Flight.Attached is { } at ? T(at.StationId == EarthStations.A ? "A" : "B") : "PRLX-01";
            Panel(386, 97, 508, Scene.View.MoonClearAt.HasValue ? 80 : 46);
            Centered(127, source + "    /    " + T(key), 18, White, true, 490);
            if (Scene.View.MoonClearAt is { } time)
                Centered(156, T("CLEAR") + "   " + Clock(Math.Ceiling(time - Flight.Seconds)), 16, Aqua);
        }
        if (Scene.Notice != null || Flight.Failed || Flight.Leg == StationLeg.Hold ||
            (Scene.Camera != 5 && (Flight.Attached != null || Scene.Paused)))
        {
            float top = Scene.Camera == 3 ? 574 : 491;
            Panel(382, top, 516, 56);
            string prompt = Scene.Notice ?? (Flight.Failed ? "RETRY" : Flight.Attached != null ? "NEXT" :
                Scene.Paused ? "UNPAUSE" : "PROCEED");
            Centered(top + 35, T(prompt), 20, Flight.Failed ? Fault : White, true, 483);
        }
        DrawRect(new(0, 644, 1280, 76), Ink);
        ButtonAt(20, 662, 199, "F4   " + T("NAV"), () => Scene.Press(Key.F4), Flight.Attached != null);
        ButtonAt(234, 662, 189, "1–5   " + T("CAM" + Scene.Camera), () => Scene.Press((Key)((int)Key.Key1 + Scene.Camera % 5)));
        ButtonAt(438, 662, 186, T("SPACE") + "   " + T(Scene.Paused ? "RESUME" : "PAUSE"), () => Scene.Press(Key.Space));
        ButtonAt(638, 662, 66, "Z   −", () => Scene.Press(Key.Z));
        ButtonAt(714, 662, 66, "X   +", () => Scene.Press(Key.X));
        if (!Flight.Failed)
        {
            bool docked = Flight.Attached != null;
            ButtonAt(795, 662, 171, docked ? "U   " + T("RELEASE") : "P   " + T(Flight.Leg == StationLeg.Hold ? "FINAL" : Flight.Automatic ? "MANUAL" : "AUTO"),
                () => Scene.Press(docked ? Key.U : Key.P));
        }
        ButtonAt(981, 662, 126, "F1   " + T("HELP"), () => Scene.Press(Key.F1));
        ButtonAt(1122, 662, 138, "F10   Menu", () => Scene.Press(Key.F10));
    }

    private void Help()
    {
        Panel(220, 54, 840, 612);
        Text(267, 113, T("HELP"), 30, White, true);
        ButtonAt(830, 82, 180, "Esc    " + T("CLOSE"), () => Scene.Press(Key.Escape));
        (string, string)[] lines = [("F4  /  B", "NAV_HELP"), ("H  /  Enter", "PLAN_HELP"), ("U  /  P", "AUTO_HELP"),
            ("W S   A D   R F", "MOVE"), ("↑ ↓   ← →   Q E", "TURN"), ("Shift", "FINE"),
            ("1 – 5", "CAMERAS"), ("Space   Z X", "TIME"), ("F10", "MENU_HELP")];
        int i = 0;
        foreach (var (key, label) in lines)
        {
            int y = 186 + 53 * i++;
            Line(267, y - 34, 1012, y - 34, Frame);
            Text(267, y, key, 18, Aqua, true);
            Text(476, y, T(label), 18, White, false, 540);
        }
    }
}
