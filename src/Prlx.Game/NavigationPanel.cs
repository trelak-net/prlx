// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

public partial class NavigationPanel : PilotPanel
{
    internal static readonly Rect2 Timeline = new(53, 561, 786, 40);
    private NavigationScene _scene = null!;
    private Snapshot _frame;

    internal void UpdateDisplay(NavigationScene scene, Snapshot frame)
    {
        _scene = scene;
        _frame = frame;
        QueueRedraw();
    }

    private string Distance(double value) => value >= 1000 ? Number(value / 1000, 3) + " km" : Number(value, 1) + " m";
    private string Timecode(double seconds)
    {
        long t = (long)seconds;
        return $"{t / 3600:00}:{t / 60 % 60:00}:{t % 60:00}";
    }

    private void Right(float x, float y, string text, Color color, float width, int size = 16)
    {
        if (text.Length > 0 && (char.IsDigit(text[0]) || text[0] is '-' or '+'))
            ReadoutField(x - width, y, width, text, color);
        else Text(x - width, y, text, size, color, true, width, HorizontalAlignment.Right);
    }

    public override void _Draw()
    {
        if (_scene == null) return;
        var clock = _scene.Clock;
        var flight = _scene.Flight;
        if (_scene.Plan == null && _scene.Camera == 1) Canopy();
        if (_scene.Plan == null && _scene.Camera <= 2) Reticle();
        DrawRect(new(0, 0, 1280, 74), Ink);
        Line(0, 74, 1280, 74, Frame);
        Identity("M2", flight.Scenario.Id);
        Keycap(257, 24, 36, "F2");
        Centered(32, Tr(_scene.Plan == null ? "FREE_FLIGHT" : "PLANNER").ToUpperInvariant(), 20, Aqua, true, 460);
        bool paused = clock.Paused || _scene.Help;
        string status = paused ? "PAUSED" : clock.Slow ? "SLOW" : "IN_FLIGHT";
        Centered(56, Tr(status), 14, paused || clock.Slow ? Warn : Soft, true);
        Styled(967, 30, Tr("TIME_RATE").ToUpperInvariant(), TextRole.HudLabel, Soft);
        Styled(967, 56, "×" + clock.Speed, TextRole.Telemetry, White);
        Styled(1116, 30, "T +", TextRole.HudLabel, Soft);
        Styled(1116, 56, Timecode(_frame.Seconds), TextRole.Telemetry, White);
        DrawRect(new(0, 640, 1280, 80), Ink);
        Line(0, 640, 1280, 640, Frame);
        if (_scene.Plan is { } plan) Planner(plan);
        else Cockpit(flight);
        if (_scene.Help) HelpPanel();
    }

    private void Cockpit(FreeFlight flight)
    {
        if (_scene.Marker is Vector2 marker)
        {
            Vector2 origin = new(640, 360);
            var delta = marker - origin;
            float scale = Math.Max(Math.Abs(delta.X) / 310, Math.Abs(delta.Y) / 198);
            if (scale > 1)
            {
                var tip = origin + delta / scale;
                var back = -delta.Normalized() * 15;
                DrawColoredPolygon([tip, tip + back.Rotated(0.52f), tip + back.Rotated(-0.52f)], Aqua);
                Text(tip.X - 46, tip.Y + (delta.Y < 0 ? 34 : -22), Tr("CAMERA_3"), 13, Aqua, true, 92,
                    HorizontalAlignment.Center);
            }
            else
            {
                DrawArc(marker, 21, 0, Mathf.Tau, 60, Ink, 4, true);
                DrawArc(marker, 21, 0, Mathf.Tau, 60, Aqua, 1.6f, true);
                DrawLine(marker + Vector2.Down * 21, marker + Vector2.Down * 31, Aqua, 2, true);
            }
        }
        var relative = Navigation.Read(_frame, _scene.Reference);
        var station = Navigation.Read(_frame, FlightReference.Station);
        Panel(24, 117, 266, 386);
        Keycap(40, 134, 30, "V");
        Text(82, 153, Tr(_scene.Reference == FlightReference.Station ? "REL_STATION" : "EARTH"), 15, Aqua, true, 190);
        Line(40, 176, 274, 176, Frame);
        bool earth = _scene.Reference == FlightReference.Earth;
        Text(40, 202, Tr(earth ? "HEIGHT" : "RANGE"), 15, Soft);
        double altitude = _frame.Ship.Position.Length - flight.Scenario.Radius;
        Right(274, 202, Distance(earth ? altitude : relative.Position.Length), White, 155);
        Text(40, 235, Tr("SPEED"), 15, Soft);
        Right(274, 235, Number(relative.Velocity.Length, 3) + " m/s", White, 152);
        Line(40, 255, 274, 255, Frame);
        Text(40, 282, Tr("VECTORS"), 14, Soft, true);
        Right(165, 316, Tr("NOSE"), Aqua, 95, 14);
        Right(274, 316, Tr("VELOCITY"), Warn, 99, 14);
        Vec3 nose = relative.Nose;
        bool moving = relative.Velocity.Length > 1e-9;
        Vec3 motion = moving ? relative.Velocity.Unit() : default;
        void Component(int y, string axis, double a, double b)
        {
            Text(40, y, axis, 15, Soft, true);
            Right(165, y, Number(a, 3, true), White, 95);
            Right(274, y, moving ? Number(b, 3, true) : "—", White, 95);
        }
        Component(347, "X", nose.X, motion.X);
        Component(379, "Y", nose.Y, motion.Y);
        Component(411, "Z", nose.Z, motion.Z);
        Line(40, 433, 274, 433, Frame);
        Text(40, 470, Tr("SPIN"), 15, Soft);
        Right(274, 470, Number(_frame.Ship.Omega.Length * 180 / Math.PI) + "°/s", White, 145);

        Panel(990, 117, 266, 202);
        Keycap(1006, 134, 30, "C", flight.Assist);
        Text(1049, 153, Tr(flight.Assist ? "ASSIST" : "MANUAL").ToUpperInvariant(), 15, Aqua, true, 186);
        Line(1006, 176, 1240, 176, Frame);
        Text(1006, 202, Tr(earth ? "STATION_RANGE" : "EARTH_HEIGHT"), 14, Soft);
        double range = station.Position.Length;
        ReadoutField(1006, 239, 232, Distance(earth ? range : altitude), White);
        Text(1006, 270, Tr("STATION_CLOSING"), 14, Soft, false, 232);
        double closing = range == 0 ? 0 : -station.Velocity.Dot(station.Position) / range;
        Reading(1006, 297, 232, Number(closing, 3, true), "m/s", range <= FreeFlight.ProtectedRadius ? Warn : White);
        Panel(990, 338, 266, 165);
        Text(1006, 368, Tr("QUEUE"), 14, Aqua, true, 196);
        Right(1240, 368, flight.Burns.Count.ToString(Culture), White, 37);
        Line(1006, 383, 1240, 383, Frame);
        if (flight.Burns.Count > 0)
        {
            var next = flight.Burns[0];
            bool active = next.From <= flight.Tick;
            double seconds = ((active ? next.Until : next.From) - flight.Tick) / (double)flight.Scenario.Rate;
            Text(1006, 413, Tr(active ? "FIRING" : "NEXT_BURN"), 15, active ? Warn : Soft, true, 120);
            Right(1240, 413, Number(seconds, 1) + " s", White, 108);
            Vec3 f = next.Command.Force;
            string axis = f.Z < 0 ? "W" : f.Z > 0 ? "S" : f.X < 0 ? "A" : f.X > 0 ? "D" : f.Y < 0 ? "F" : "R";
            Text(1006, 446, axis + "   ·   " + Number(f.Length / 1000, 1) + " kN   ·   " +
                Number((next.Until - next.From) / (double)flight.Scenario.Rate, 1) + " s", 16, White);
            Text(1006, 483, "Del   /   " + Tr("REMOVE_BURN"), 14, Soft, false, 232);
        }
        else
        {
            Text(1006, 422, Tr("NO_BURNS"), 16, White, false, 230);
            Text(1006, 473, "B   /   " + Tr("PLANNER"), 15, Aqua, true, 232);
        }
        Thrusters(flight.Scenario.Craft, flight.LastCommand);
        if (flight.Impact != FlightHazard.None)
        {
            Panel(340, 295, 600, 118);
            Centered(340, Tr(flight.Impact == FlightHazard.Earth ? "HIT_EARTH" : "HIT_STATION"), 20, Fault, true, 570);
            Centered(384, "F9   /   " + Tr("LOAD") + "      Backspace   /   " + Tr("RESET"), 17, White, true, 570);
        }
        else if (_scene.Notice != null)
        {
            Panel(374, 92, 532, 42);
            Centered(119, Tr(_scene.Notice), 16, Warn, true, 510);
        }
        for (int i = 1; i <= 4; i++) Keycap(26 + (i - 1) * 36, 666, 29, i.ToString(), i == _scene.Camera);
        Text(177, 685, Tr($"CAMERA_{_scene.Camera}"), 16, White, true, 115);
        Centered(671, "Space   /   " + Tr(_scene.Clock.Paused ? "RESUME" : "PAUSE") +
            "       Z X   /   " + Tr("TIME_RATE") + "       B   /   " + Tr("PLANNER"), 17, Aqua, true, 660);
        Centered(700, "F5   /   " + Tr("SAVE") + "       F9   /   " + Tr("LOAD"), 15, White, false, 640);
        Text(1000, 685, "F1   /   " + Tr("HELP"), 15, White, true, 100);
        Text(1110, 685, "F4   /   " + Tr("DOCKING"), 15, White, true, 155);
    }

    private void HelpPanel()
    {
        DrawRect(new(0, 74, 1280, 646), new Color("020811cf"));
        Panel(142, 91, 996, 530);
        Text(173, 130, Tr("CONTROL"), 19, Aqua, true);
        Text(666, 130, Tr("PLANNER").ToUpperInvariant(), 19, Aqua, true);
        (string Keys, string Message)[] keys = [
            ("W S / A D / F R", "MOVE_AXES"), ("↑ ↓ / ← → / Q E", "TURN_AXES"), ("Shift", "PRECISION"),
            ("C", "ASSIST_HINT"), ("V", "FRAME_HINT"), ("Space", "PAUSE_HINT"), ("Z / X", "RATE_HINT"),
            ("1 – 4", "VIEWS"), ("F5 / F9", "SAVE_HINT"), ("Backspace", "RESET"),
            ("B", "PLAN_HINT"), ("J / L", "START_HINT"), ("K / I", "DURATION_HINT"),
            ("W S / A D / F R", "AXIS_HINT"), ("Shift", "PLAN_FINE"), ("← / →", "SEEK_HINT"),
            ("Home / End", "RANGE_HINT"), ("Tab", "CHANGE_PLANE"), ("Enter / Esc", "DECIDE"),
            ("Del", "REMOVE_BURN")
        ];
        for (int i = 0; i < keys.Length; i++)
        {
            int x = i < 10 ? 173 : 666, y = 151 + i % 10 * 37;
            Keycap(x, y, 122, keys[i].Keys);
            Text(x + 135, y + 19, Tr(keys[i].Message), 15, White, false, 307);
        }
        Line(173, 530, 1104, 530, Frame);
        Centered(561, Tr("WARP_HINT"), 16, Warn, true, 924);
        Centered(596, "F1   /   " + Tr("RETURN") + "         F2   /   " + Tr("LANGUAGE"), 16, Aqua, true);
    }

    private void Planner(ManeuverPlan plan)
    {
        DrawRect(new(0, 75, 1280, 565), new Color("030e19e7"));
        Panel(24, 95, 844, 524);
        Panel(888, 95, 368, 524);
        Text(50, 130, Tr("STATION_PLOT"), 16, White, true, 263);
        string axes = plan.Plane switch { 0 => "X / Y", 1 => "X / Z", _ => "Y / Z" };
        Keycap(332, 111, 44, "Tab");
        Text(386, 130, axes, 15, White, true);
        Line(477, 124, 500, 124, Aqua, 3);
        Text(510, 130, Tr("BASE_PATH"), 15, Aqua, true, 135);
        Line(667, 124, 690, 124, Warn, 3);
        Text(700, 130, Tr("NEW_PATH"), 15, Warn, true, 145);
        var baseline = plan.Baseline;
        var candidate = plan.Candidate;
        if (baseline != null) Plot(plan, baseline, candidate);
        if (!plan.Ready)
        {
            string message = plan.Failed ? "FORECAST_FAILED" : plan.Conflict ? "OVERLAP" : "CALCULATING";
            Panel(211, 304, 470, 48);
            Text(218, 335, Tr(message), 16, plan.Conflict || plan.Failed ? Fault : White, true, 456, HorizontalAlignment.Center);
        }
        Text(52, 549, Tr("CURSOR") + "    +" + Timecode(plan.Cursor), 16, White, true);
        Right(839, 549, "←  →   ±30 s       Shift   ±1 s", Soft, 305, 14);
        Line(53, 581, 839, 581, Frame, 5);
        float X(int time) => Timeline.Position.X + time * Timeline.Size.X / FlightForecast.Horizon;
        Line(53, 581, X(plan.Cursor), 581, Aqua, 3);
        for (int i = 0; i <= 6; i++)
        {
            float x = X(i * 600);
            Line(x, 574, x, 588, Soft);
            Text(x - 24, 606, (i * 10) + " min", 12, Soft, false, 48, HorizontalAlignment.Center);
        }
        float burnX = X(plan.Delay);
        DrawRect(new(burnX, 562, Math.Max(3, X(plan.Delay + plan.Duration) - burnX), 12), Warn);
        DrawCircle(new(X(plan.Cursor), 581), 7, Aqua);

        Text(911, 130, Tr("BURN_SETTINGS"), 16, Aqua, true);
        void Setting(int y, string keys, string label, string value)
        {
            Keycap(911, y - 19, 53, keys);
            Text(977, y, Tr(label), 15, Soft, false, 117);
            Right(1233, y, value, White, 135);
        }
        Setting(172, "J / L", "BURN_START", "+" + Timecode(plan.Delay));
        Setting(211, "K / I", "DURATION", plan.Duration + " s");
        Setting(250, plan.Axis, "THRUST_AXIS", Number(plan.Burn.Command.Force.Length / 1000, 1) + " kN");
        Text(912, 287, Tr("NOMINAL_DV"), 15, Soft);
        Right(1233, 287, Number(plan.DeltaV, 2) + " m/s", White, 180);
        Line(911, 307, 1233, 307, Frame);
        Text(912, 338, Tr("CLOSEST"), 15, White, true, 320);
        Right(1114, 370, Tr("BASE_PATH"), Aqua, 112, 14);
        Right(1233, 370, Tr("NEW_PATH"), Warn, 110, 14);
        Text(912, 400, "T +", 14, Soft);
        Text(912, 431, Tr("RANGE"), 14, Soft, false, 88);
        Text(912, 462, Tr("REL_SPEED"), 14, Soft, false, 90);
        Line(911, 482, 1233, 482, Frame);
        Text(912, 512, Tr("AT_CURSOR"), 15, White, true, 319);
        Text(912, 545, Tr("RANGE"), 14, Soft, false, 88);
        Text(912, 576, Tr("REL_SPEED"), 14, Soft, false, 90);

        void Values(FlightForecast? path, float x)
        {
            if (path == null) return;
            var near = path.Closest;
            Right(x, 400, Timecode(near.Seconds - _frame.Seconds), White, 108, 15);
            Right(x, 431, Distance(near.Distance), near.Distance < FreeFlight.ProtectedRadius ? Fault : White, 108, 15);
            Right(x, 462, Number(near.Speed, 2) + " m/s", White, 108, 15);
            if (plan.Cursor < path.Samples.Count && path.Samples[plan.Cursor].Seconds + 1e-6 >= _frame.Seconds + plan.Cursor)
            {
                var point = Navigation.Read(path.Samples[plan.Cursor], FlightReference.Station);
                Right(x, 545, Distance(point.Position.Length), White, 108, 15);
                Right(x, 576, Number(point.Velocity.Length, 2) + " m/s", White, 108, 15);
            }
            if (path.Impact != FlightHazard.None)
                Right(x, 603, Tr(path.Impact == FlightHazard.Station ? "CAMERA_3" : "PLANET"), Fault, 108, 14);
        }
        Values(baseline, 1114);
        Values(candidate, 1233);
        Text(28, 672, "W S   /   A D   /   F R     " + Tr("AXIS_HINT"), 16, White, true, 563);
        Text(28, 700, "Shift    " + Tr("PLAN_FINE"), 15, Soft, false, 563);
        Right(1248, 672, "Enter    /    " + Tr("CONFIRM"), plan.Ready ? Aqua : Soft, 426, 18);
        Right(1248, 700, "Esc    /    " + Tr("DISCARD"), White, 426, 16);
        Text(606, 685, "F1   /   " + Tr("HELP"), 16, White, true);
    }

    private void Plot(ManeuverPlan plan, FlightForecast baseline, FlightForecast? candidate)
    {
        var rect = new Rect2(52, 150, 788, 369);
        DrawRect(rect, new Color("040f19"));
        Vector2 Project(Snapshot sample)
        {
            Vec3 offset = sample.Ship.Position - sample.Station.Position;
            return plan.Plane switch
            {
                0 => new((float)offset.X, -(float)offset.Y),
                1 => new((float)offset.X, -(float)offset.Z),
                _ => new((float)offset.Y, -(float)offset.Z)
            };
        }

        // Fit both paths and the protected zone at the same scale on each axis.
        const float zone = (float)FreeFlight.ProtectedRadius;
        var bounds = new Rect2(-zone, -zone, 2 * zone, 2 * zone);
        foreach (var point in baseline.Samples) bounds = bounds.Expand(Project(point));
        if (candidate != null)
            foreach (var point in candidate.Samples) bounds = bounds.Expand(Project(point));
        float scale = Math.Min((rect.Size.X - 74) / bounds.Size.X, (rect.Size.Y - 62) / bounds.Size.Y);
        var station = rect.GetCenter() - bounds.GetCenter() * scale;
        float metres = 100;
        while (metres * scale < 47) metres *= 2;
        float step = metres * scale;
        for (float x = station.X % step; x < rect.End.X; x += step)
            if (x >= rect.Position.X) Line(x, rect.Position.Y, x, rect.End.Y, new Color("152f42"));
        for (float y = station.Y % step; y < rect.End.Y; y += step)
            if (y >= rect.Position.Y) Line(rect.Position.X, y, rect.End.X, y, new Color("152f42"));
        Line(rect.Position.X, station.Y, rect.End.X, station.Y, Frame);
        Line(station.X, rect.Position.Y, station.X, rect.End.Y, Frame);
        float radius = zone * scale;
        DrawCircle(station, radius, new Color("ff866b24"));
        DrawArc(station, radius, 0, Mathf.Tau, 48, Fault, 1, true);
        DrawRect(new(station - Vector2.One * 4, Vector2.One * 8), White);
        if (station.X > 140) Right(station.X - 14, station.Y - 10, Tr("CAMERA_3"), White, 76, 13);
        else Text(station.X + 11, station.Y - 10, Tr("CAMERA_3"), 13, White, true);
        Line(68, 499, 68 + step, 499, Soft, 2);
        Line(68, 494, 68, 504, Soft);
        Line(68 + step, 494, 68 + step, 504, Soft);
        Text(77 + step, 504, Number(metres, 0) + " m", 13, Soft);

        void DrawPath(FlightForecast path, Color color, bool proposed)
        {
            var samples = path.Samples;
            Vector2 Point(int index) => station + Project(samples[index]) * scale;
            var points = new Vector2[(samples.Count - 1 + 4) / 5 + 1];
            for (int i = 0; i < points.Length; i++) points[i] = Point(Math.Min(samples.Count - 1, i * 5));
            if (points.Length > 1) DrawPolyline(points, color, 2.4f, true);
            for (int i = 600; i < samples.Count; i += 600) DrawCircle(Point(i), 3.5f, color);
            if (plan.Cursor < samples.Count)
            {
                var cursor = Point(plan.Cursor);
                DrawArc(cursor, proposed ? 10 : 7, 0, Mathf.Tau, 32, color, 2, true);
                DrawCircle(cursor, 3, color);
            }
            if (proposed && plan.Delay < samples.Count)
            {
                var p = Point(plan.Delay);
                DrawPolyline([p + Vector2.Up * 7, p + Vector2.Right * 7, p + Vector2.Down * 7,
                    p + Vector2.Left * 7, p + Vector2.Up * 7], Warn, 2, true);
            }
        }
        DrawPath(baseline, Aqua, false);
        if (candidate != null) DrawPath(candidate, Warn, true);
        DrawCircle(station + Project(baseline.Samples[0]) * scale, 4, White);
        if (baseline.Closest.Distance < zone || candidate?.Closest.Distance < zone)
        {
            DrawRect(new(60, 157, 223, 28), Ink);
            Text(70, 177, Tr("ZONE_WARNING") + " < " + Number(zone, 0) + " m", 14, Fault, true, 204);
        }
    }
}
