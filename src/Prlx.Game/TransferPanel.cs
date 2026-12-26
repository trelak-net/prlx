// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

public partial class TransferPanel : DockingPanel
{
    private TransferScene _scene = null!;
    private LunarSky _sky;
    private Snapshot _frame;
    private LunarTransfer Flight => _scene.Flight;
    private TransferPhase Phase => Flight.Phase;
    private bool Docking => Phase is TransferPhase.Approach or TransferPhase.Joined or TransferPhase.Rejected;
    private static readonly Color Blue = new("6eb2ff");

    internal void UpdateDisplay(TransferScene scene, Snapshot frame, LunarSky sky)
    {
        _scene = scene;
        _sky = sky;
        _frame = frame;
        QueueRedraw();
    }

    private static string Timecode(double seconds)
    {
        long t = (long)seconds;
        return $"{t / 3600:00}:{t / 60 % 60:00}:{t % 60:00}";
    }

    private string Range(double meters) => meters >= 1000 ? Number(meters / 1000, 1) + " km" : Number(meters, 1) + " m";

    private void Row(float x, float y, string label, string value, Color? color = null, float width = 255)
    {
        Styled(x, y, label, TextRole.HudLabel, Soft, width * 0.53f);
        ReadoutField(x + width * .54f, y, width * .46f, value, color ?? White);
    }

    public override void _Draw()
    {
        if (_scene == null) return;
        bool planning = Phase == TransferPhase.Plan;
        if (!planning && _scene.Camera == 1) Canopy();
        if (!planning && _scene.Camera <= 2) Reticle();
        DrawRect(new(0, 0, 1280, 74), Ink);
        Line(0, 74, 1280, 74, Frame);
        Identity("M3", Flight.Scenario.Id);
        Keycap(257, 24, 36, "F2");
        Centered(32, Tr("M3_" + Phase.ToString().ToUpperInvariant()), 21, Flight.Finished ? Fault : Aqua, true, 490);
        bool paused = _scene.Clock.Paused || _scene.Help;
        Centered(56, Tr(paused ? "PAUSED" : Flight.Autopilot ? "AUTOPILOT" : "M3_ROUTE"), 14, paused ? Warn : Soft, true);
        Styled(943, 30, Tr("TIME_RATE").ToUpperInvariant(), TextRole.HudLabel, Soft);
        Styled(943, 56, paused || Flight.Waiting || Flight.Finished ? "×0" : "×" + _scene.Clock.Speed, TextRole.Telemetry, White);
        Styled(1104, 30, "T +", TextRole.HudLabel, Soft);
        Styled(1104, 56, Timecode(_frame.Seconds), TextRole.Telemetry, White);
        DrawRect(new(0, 640, 1280, 80), Ink);
        Line(0, 640, 1280, 640, Frame);
        if (planning) Planner();
        else
        {
            if (Docking) Approach();
            else Telemetry();
            Controls();
        }
        Keycap(1048, 666, 38, "F1");
        Text(1094, 685, Tr("HELP"), 15, White, false, 55);
        Keycap(1155, 666, 38, "F6");
        Text(1202, 685, Tr("RETURN"), 15, White, false, 67);
        if (!planning && _scene.Notice is { } notice)
        {
            Panel(422, 85, 436, 40);
            Centered(111, Tr(notice), 16, Warn, true, 415);
        }
        if (_scene.Help) HelpPanel();
    }

    private void Telemetry()
    {
        var ship = _frame.Ship;
        Panel(24, 95, 291, 204);
        Text(42, 124, Tr("PLANET").ToUpperInvariant(), 15, Blue, true);
        Row(42, 151, Tr("HEIGHT"), Range(ship.Position.Length - LunarSystem.EarthRadius));
        Row(42, 176, Tr("SPEED"), Number(ship.Velocity.Length, 1) + " m/s");
        Line(42, 193, 296, 193, Frame);
        Text(42, 217, Tr("MOON").ToUpperInvariant(), 15, Aqua, true);
        Row(42, 245, Tr("HEIGHT"), Range((ship.Position - _sky.Moon).Length - LunarSystem.MoonRadius));
        Row(42, 272, Tr("SPEED"), Number((ship.Velocity - _sky.MoonVelocity).Length, 1) + " m/s");

        Panel(965, 95, 291, 204);
        Text(983, 124, Tr(Flight.LunarTarget ? "M3_LUNAR_PORT" : "M3_LEO_PORT"), 15, Aqua, true, 253);
        Row(983, 151, Tr("RANGE"), Range((ship.Position - _frame.Station.Position).Length));
        Row(983, 176, Tr("REL_SPEED"), Number((ship.Velocity - _frame.Station.Velocity).Length, 2) + " m/s");
        Line(983, 193, 1238, 193, Frame);
        var force = Flight.LastCommand.Force.Length;
        Row(983, 221, Tr("M3_ENGINE"), Number(force / 1000, 2) + " kN", force > 0 ? Warn : White);
        Row(983, 248, Tr("M3_CRUISE"), "×" + _scene.Clock.CruiseSpeed);
        if (!Flight.Finished && Phase != TransferPhase.EarthDocked)
            Row(983, 275, Tr("M3_NEXT"), Timecode(Flight.NextEvent - _frame.Seconds), Aqua);
        if (_scene.Camera == 5)
        {
            Panel(488, 133, 304, 40);
            Centered(159, Tr("M3_SCOPE") + "   /   " + Tr(Flight.LookingBack ? "PLANET" : "MOON"), 16, White, true, 290);
        }
        if (Flight.Finished) return;
        Panel(301, 527, 678, 45);
        var arrival = Flight.Plan.Arrival;
        float X(double t) => 329 + 622 * (float)Math.Clamp(t / arrival, 0, 1);
        Line(329, 541, 951, 541, Frame, 3);
        Line(329, 541, X(_frame.Seconds), 541, Aqua, 3);
        foreach (int t in new[] { 0, TransferPlan.Trim, arrival })
            DrawCircle(new(X(t), 541), 4, _frame.Seconds >= t ? Aqua : Frame);
        DrawCircle(new(X(_frame.Seconds), 541), 6, White);
        Text(319, 563, Tr("PLANET"), 13, Soft);
        Text(X(TransferPlan.Trim) - 100, 563, Tr("M3_TRIM") + "   36 h", 13,
            Flight.SkippedCorrection ? Fault : Soft, true, 200, HorizontalAlignment.Center);
        Text(731, 563, Tr("MOON") + "   " + Timecode(arrival), 13, Soft, false, 229, HorizontalAlignment.Right);
        Thrusters(Flight.Drive, Flight.LastCommand);
    }

    private void Approach()
    {
        var r = Flight.Contact?.Readings ?? Flight.Current.Measure(Flight.Scenario);
        SetReadings(r, Flight.Scenario.Limits, Phase == TransferPhase.Joined);
        Motion();
        Alignment();
        if (Phase == TransferPhase.Rejected) Rejection();
        if (Flight.Contact is { } hit)
        {
            Panel(301, 543, 678, 77);
            Centered(571, Tr(hit.Result == ContactResult.Captured ? "LATCH" : "STOP"), 19,
                hit.Result == ContactResult.Captured ? Aqua : Fault, true);
            Centered(601, string.Format(Culture, Tr("CONTACT"), Number(hit.Seconds), Number(r.Closing, 3),
                Number(r.Lateral, 3)), 16, White, false, 640);
        }
        else Thrusters(Flight.Scenario.Craft, Flight.LastCommand);
    }

    private void Controls()
    {
        for (int i = 1; i <= 5; i++) Keycap(24 + (i - 1) * 36, 652, 29, i.ToString(), i == _scene.Camera);
        Text(26, 701, _scene.Camera == 5 ? Tr("M3_SCOPE") : Tr($"CAMERA_{_scene.Camera}"), 15, White, true, 202);
        string hint = Phase switch
        {
            TransferPhase.EarthDocked => "M3_UNDOCK",
            TransferPhase.Outbound or TransferPhase.Inbound => Flight.LookingBack ? "M3_TURN_MOON" : "M3_TURN_EARTH",
            TransferPhase.Correct => "M3_APPLY_TRIM",
            TransferPhase.Brake => "M3_APPLY_BRAKE",
            TransferPhase.Approach => Flight.Autopilot ? "M3_TAKE_OVER" : _scene.Clock.Paused ? "M3_START_DOCK" : "M3_PILOT",
            TransferPhase.Joined => "M3_DONE",
            _ => Flight.Finished ? "M3_RETRY" : "M3_GUIDED"
        };
        if (_scene.Clock.Paused && (Phase != TransferPhase.Approach || Flight.Autopilot)) hint = "M3_RESUME";
        Centered(671, Tr(hint), 19, Flight.Finished ? Warn : Aqua, true, 762);
        Centered(699, Tr(Phase == TransferPhase.Approach ? "M3_DOCK_TIP" : "M3_KEYS"), 15, White, false, 762);
    }

    private void Planner()
    {
        DrawRect(new(0, 74, 1280, 566), new Color("030a12"));
        Panel(24, 95, 818, 526);
        Text(46, 129, Tr("M3_PROJECTION"), 16, Aqua, true, 560);
        if (_scene.Notice is { } notice)
            Text(455, 129, Tr(notice), 15, Warn, true, 363, HorizontalAlignment.Right);
        else Text(602, 129, "J2000   /   TDB", 15, Soft, true, 216, HorizontalAlignment.Right);
        Line(46, 147, 820, 147, Frame);
        Panel(862, 95, 394, 526);
        Text(884, 129, Tr("M3_DURATION"), 16, Aqua, true, 330);
        for (int i = 0; i < TransferPlan.Windows.Count; i++)
            Keycap(883 + 119 * i, 153, 111, Timecode(TransferPlan.Windows[i].Arrival), i == Flight.Window);
        Line(885, 202, 1233, 202, Frame);
        var plan = Flight.Plan;
        Row(884, 237, Tr("M3_INJECTION"), Number(plan.Departure.Length, 1) + " m/s", width: 347);
        Row(884, 271, Tr("M3_TRIM"), Number(plan.Correction.Length, 1) + " m/s", width: 347);
        Row(884, 305, Tr("M3_BRAKING_DV"), Number(plan.Braking.Length, 1) + " m/s", width: 347);
        Row(884, 339, Tr("NOMINAL_DV"), Number(plan.DeltaV, 1) + " m/s", Warn, 347);
        Line(885, 366, 1233, 366, Frame);
        Text(884, 400, Tr("M3_PREDICTION"), 16, Aqua, true, 340);
        Keycap(32, 666, 80, "←   →");
        Text(125, 685, Tr("M3_DURATION"), 15, White, true, 235);
        if (_scene.Preview is not { } preview)
        {
            Centered(687, Tr(_scene.PredictionFailed ? "FORECAST_FAILED" : "M3_COMPUTING"), 17, Warn, true, 489);
            return;
        }
        Row(884, 438, Tr("M3_MINIMUM"), Number(preview.MinimumAltitude / 1000, 3) + " km", Aqua, 347);
        Row(884, 477, "T +", Timecode(preview.ClosestTime), width: 347);
        Row(884, 516, Tr("STATION_RANGE"), Range(preview.StationDistance), width: 347);
        Row(884, 555, Tr("REL_SPEED"), Number(preview.RelativeSpeed, 4) + " m/s", width: 347);
        Text(884, 599, Tr("M3_CENTER"), 14, Soft, false, 348);
        Plot(preview);
        Centered(686, Tr("M3_EXECUTE"), 19, Aqua, true, 550);
    }

    private void Plot(TransferPreview preview)
    {
        var points = preview.Path;
        Vec3 x = (points[^1].Moon.Unit() + points[0].Moon.Unit()).Unit();
        Vec3 y = TransferPlan.Pole.Cross(x).Unit();
        double scale = 316 / (points[^1].Moon - points[0].Moon).Dot(y);
        float start = 430 - (float)(points[^1].Moon.Dot(x) * scale * 0.5);
        Vector2 Project(Vec3 p) => new(start + (float)(p.Dot(x) * scale), 352 - (float)(p.Dot(y) * scale));
        for (int i = 0; i < 13; i++) Line(73 + i * 60, 170, 73 + i * 60, 539, new("152b3c"));
        for (int i = 0; i < 7; i++) Line(52, 195 + i * 60, 812, 195 + i * 60, new("152b3c"));
        DrawPolyline(points.Select(p => Project(p.Moon)).ToArray(), Frame, 2, true);
        DrawPolyline(points.Select(p => Project(p.Position)).ToArray(), Aqua, 2.4f, true);
        var origin = Project(points[0].Moon);
        DrawArc(origin, 10, 0, Mathf.Tau, 48, Soft, 2, true);
        Text(origin.X - 201, origin.Y + 5, Tr("MOON") + "   /   0 h", 15, Soft, true, 178, HorizontalAlignment.Right);
        for (int hour = 12; hour < 70; hour += 12)
        {
            var sample = points.First(p => p.Seconds == 3600 * hour);
            var position = Project(sample.Position);
            DrawCircle(Project(sample.Moon), 3, Soft);
            if (hour == 36) continue;
            DrawCircle(position, 4, White);
            Text(position.X - 34, position.Y + 29, hour + " h", 14, White, false, 68, HorizontalAlignment.Center);
        }
        var earth = Project(default);
        var moon = Project(points[^1].Moon);
        DrawCircle(earth, 19, new("34597c"));
        DrawCircle(earth, 13, Blue);
        DrawCircle(moon, 16, new("434e5d"));
        DrawCircle(moon, 10, White);
        Text(earth.X - 23, earth.Y + 48, Tr("PLANET"), 16, Blue, true);
        Text(moon.X - 213, moon.Y + 4, Tr("MOON") + "   /   " + Timecode(Flight.Plan.Arrival), 16, White, true, 187, HorizontalAlignment.Right);
        var trim = Project(points.First(p => p.Seconds == TransferPlan.Trim).Position);
        DrawCircle(trim, 7, Warn);
        Line(trim.X, trim.Y - 9, trim.X, trim.Y - 41, Warn);
        Line(trim.X, trim.Y - 41, trim.X - 25, trim.Y - 41, Warn);
        Text(trim.X - 228, trim.Y - 36, Tr("M3_TRIM") + "  /  36 h", 15, Warn, true, 190, HorizontalAlignment.Right);
        float length = (float)(50000000 * scale);
        Line(63, 571, 63 + length, 571, Soft, 2);
        Line(63, 565, 63, 577, Soft, 2);
        Line(63 + length, 565, 63 + length, 577, Soft, 2);
        Text(62, 600, "50 000 km", 14, Soft);
        Text(250, 599, Tr("M3_PLOT_HINT"), 14, Soft, false, 565, HorizontalAlignment.Right);
    }

    private void HelpPanel()
    {
        DrawRect(new(0, 74, 1280, 646), new Color("020811cd"));
        Panel(104, 100, 1072, 520);
        Centered(140, Tr("M3_ROUTE"), 21, Aqua, true);
        void Guide(int col, int line, string key, string label)
        {
            int x = 138 + col * 526, y = 168 + line * 41;
            Keycap(x, y, 122, key);
            Text(x + 135, y + 19, Tr(label), 16, White, false, 335);
        }
        Guide(0, 0, "U", "RELEASE");
        Guide(0, 1, "←   →", "M3_DURATION");
        Guide(0, 2, "Enter", "M3_CONFIRM");
        Guide(0, 3, "H", "M3_LOOK");
        Guide(0, 4, "K", "M3_SKIP");
        Guide(0, 5, "Z   X", "M3_WARP");
        Guide(0, 6, "Space", "PAUSE_HINT");
        Guide(0, 7, "F5   F9", "SAVE_HINT");
        Guide(0, 8, "Backspace", "RESET");
        Guide(1, 0, "1   2   3   4", "VIEWS");
        Guide(1, 1, "5", "M3_ZOOM");
        Guide(1, 2, "W S   A D   R F", "MOVE_AXES");
        Guide(1, 3, "↑ ↓   ← →   Q E", "TURN_AXES");
        Guide(1, 4, "Shift", "PRECISION");
        Guide(1, 5, "P", "AUTO_TOGGLE");
        Guide(1, 6, "F2", "LANGUAGE");
        Guide(1, 7, "F6", "RETURN");
        Guide(1, 8, "F1", "HELP");
        Centered(580, Tr("M3_LIMITS"), 16, Warn, true, 998);
    }
}
