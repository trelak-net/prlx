// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

internal partial class SessionPanel
{
    private void TelescopeControls()
    {
        Panel(18, 91, 1244, 49);
        string pan = Pair("scope.up", "scope.left") + " " + Pair("scope.down", "scope.right");
        Text(36, 122, $"{pan}    ·    {Pair("scope.less", "scope.more")}    {Scene.ScopeEv:+0;-0;0} EV", 16, Soft, true, 270);
        ButtonAt(312, 98, 182, KeyLabel("scope.center", "SCI_CENTER"), () => Scene.Dispatch("scope.center"), !Scene.ScopeCentered, 34);
        ButtonAt(503, 98, 225, KeyLabel("scope.track", "SCI_TRACK"), () => Scene.Dispatch("scope.track"), false, 34);
        ButtonAt(738, 98, 217, KeyLabel("scope.live", "SCI_LIVE"), () => Scene.Dispatch("scope.live"), Scene.ScopeLive, 34);
        ButtonAt(965, 98, 265, KeyLabel("science.open", "SCI_TITLE"), () => Scene.Dispatch("science.open"), false, 34);

        var occupied = new List<Rect2>();
        foreach (var (id, pixel) in Scene.View.ScopeTargets)
        {
            if (id == Scene.Article && Scene.ScopeCentered || pixel.Y < 150) continue;
            var hit = new Rect2(pixel.X - 10, pixel.Y - 10, 20, 20);
            _buttons.Add((hit, () => Scene.TrackTarget(id)));
            if (pixel.DistanceTo(new Vector2(640, 360)) < 22 || occupied.Count >= 8) continue;
            var box = new Rect2(Math.Clamp(pixel.X < 640 ? pixel.X - 176 : pixel.X + 11, 12, 1100), pixel.Y - 13, 165, 25);
            for (int line = 0; line < 5 && occupied.Any(b => b.Intersects(box)); line++)
                box.Position += new Vector2(0, pixel.Y < 366 ? 26 : -26);
            if (occupied.Any(b => b.Intersects(box))) continue;
            occupied.Add(box);
            DrawCircle(pixel, 8, Aqua, false, 1, true);
            if (Math.Abs(box.GetCenter().Y - pixel.Y) > 3)
                DrawLine(pixel, new(pixel.X, box.GetCenter().Y), Frame, 1, true);
            Text(box.Position.X + 3, box.Position.Y + 17, NameOf(id), 14, Aqua, true, 161,
                pixel.X < 640 ? HorizontalAlignment.Right : HorizontalAlignment.Left);
            _buttons.Add((box, () => Scene.TrackTarget(id)));
        }
    }

    private string ScienceTime(double t) => "T+" + Clock(t) + "." + ((int)(1000 * (t - Math.Floor(t)))).ToString("000", Culture);
    private string Device(string id) => id == FlightSession.VehicleId ? "PRLX-01" : Flight.ObservingName(id);
    private string Result(ScienceResult result) => T("SCI_" + result.ToString().ToUpperInvariant());

    private void SciencePanel()
    {
        Panel(22, 16, 1236, 683);
        var desk = Scene.Desk;
        Styled(48, 62, T("SCI_TITLE"), TextRole.PanelTitle, White, 250);
        void Tab(int index, string id, string label) =>
            ButtonAt(300 + index * 233, 34, 221, KeyLabel(id, label), () => Scene.Dispatch(id), desk.Tab == index);
        Tab(0, "science.plan", "SCI_PLAN");
        Tab(1, "science.history", "SCI_HISTORY");
        Tab(2, "science.compare", "SCI_COMPARE");
        ButtonAt(1010, 34, 217, KeyLabel("ui.back", "CLOSE"), () => Scene.Dispatch("ui.back"));
        Line(48, 94, 1228, 94, Frame);
        if (desk.Tab == 0) ScienceRequestPanel(desk);
        else if (desk.Tab == 1) ScienceHistory(desk);
        else ScienceCompare(desk);
        Line(48, 589, 1228, 589, Frame);
        Text(48, 622, T(Scene.Notice ?? (desk.Tab == 0 ? "SCI_PLAN_KEYS" : desk.Tab == 1 ? "SCI_HISTORY_KEYS" : "SCI_COMPARE_KEYS")),
            16, Scene.Notice == null ? Soft : Warn, true, 1172);
        Styled(48, 668, ScienceTime(Flight.Seconds), TextRole.Telemetry, Aqua, 236);
        Text(285, 668, T("SCI_PAUSED"), 16, Soft, false, 927);
    }

    private void ScienceSelector(int row, float x, float y, string label, string value, float width = 535)
    {
        bool selected = Scene.Desk.Row == row;
        Text(x, y + 24, T(label), 16, selected ? Aqua : White, true, 170);
        float left = x + 172;
        ButtonAt(left, y, 37, "‹", () => Scene.ScienceRow(row, -1), false, 36);
        ButtonAt(left + 42, y, width - 256, value, () => Scene.ScienceRow(row, 1), selected, 36);
        ButtonAt(x + width - 37, y, 37, "›", () => Scene.ScienceRow(row, 1), false, 36);
    }

    private void ScienceRequestPanel(ResearchDesk desk)
    {
        var p = desk.Preview;
        var q = desk.Request;
        Text(49, 142, NameOf(q.Target) + "   ·   " + Number(q.Field, 3) + "°   ·   V", 23, Aqua, true, 536);
        ScienceSelector(0, 48, 167, "SCI_SITE", Device(q.Site));
        ScienceSelector(1, 48, 216, "SCI_PROGRAM", T("SCI_MODE_" + q.Mode.ToString().ToUpperInvariant()));
        ScienceSelector(2, 48, 265, "SCI_START", q.Start is double t ? ScienceTime(t) : T("SCI_ASAP"));
        ScienceSelector(3, 48, 314, "SCI_EXPOSURE", Number(q.Exposure, 3) + " s   ·   " + q.Ev + " EV");
        ScienceSelector(4, 48, 363, "SCI_PAIR", T(q.Joint ? "SCI_PAIR_YES" : "SCI_PAIR_NO"));
        Text(49, 439, T("SCI_FRAMES") + "   " + q.Count + "    Δt   " + Number(q.Cadence, 1) + " s", 17, White, true, 530);
        Text(49, 473, T("SCI_KEEP") + "   " + Number(q.Retention, 0) + " s", 16, Soft, false, 530);
        ButtonAt(48, 516, 295, KeyLabel("science.window", "SCI_WINDOW"), () => Scene.Dispatch("science.window"));
        ButtonAt(355, 516, 228, KeyLabel("science.send", "SCI_SEND"), () => Scene.Dispatch("science.send"), p.CanSend);

        Line(602, 118, 602, 560, Frame);
        Text(625, 142, T("SCI_FORECAST"), 20, White, true, 587);
        void Entry(int row, string label, string value)
        {
            float y = 188 + row * 42;
            Text(625, y, T(label), 16, Soft, true, 226);
            Styled(846, y, value, TextRole.Telemetry, White, 376);
        }
        if (p.Command != 0 || p.CanSend)
        {
            Entry(0, "SCI_UPLINK", ScienceTime(p.Sent));
            Entry(1, "SCI_COMMAND", ScienceTime(p.Command));
            Entry(2, "SCI_DEADLINE", p.Status == ScienceResult.Late ? "—" : ScienceTime(p.Deadline));
            Entry(3, "SCI_EXPOSURE", ScienceTime(p.Start) + "  →  " + ScienceTime(p.End));
            Entry(4, "SCI_DOWNLINK", ScienceTime(p.Expected));
            Entry(5, "SCI_END", ScienceTime(p.LastReturn));
            Entry(6, "SCI_SETUP", "+2 s    /    +1 s");
        }
        string reason = Result(p.Status) + (p.Blocker == null ? "" : "   ·   " + NameOf(p.Blocker));
        Text(625, 492, p.Status == ScienceResult.Sent ? T("SCI_READY") : reason, 18,
            p.Status == ScienceResult.Sent ? Aqua : Warn, true, 580);
        Text(625, 542, T(q.Target == "55CNC" ? "SCI_GENERATED" : "SCI_SOURCE"), 15, Soft, false, 593);
    }

    private void ScienceHistory(ResearchDesk desk)
    {
        if (desk.Selected is not { } p)
        {
            Text(48, 144, T("SCI_EMPTY"), 20, Soft);
            return;
        }
        var q = p.Request;
        var events = desk.History.ToArray();
        int i = desk.Sequence;
        double start = p.Start + i * q.Cadence;
        ButtonAt(48, 116, 46, "↑", () => Scene.Dispatch("science.up"));
        ButtonAt(102, 116, 46, "↓", () => Scene.Dispatch("science.down"));
        Text(164, 143, $"{desk.Order} / {Flight.ScienceOrders}   ·   {Device(q.Site)}   ·   {NameOf(q.Target)}", 20, Aqua, true, 449);
        Text(49, 195, T("SCI_FORECAST") + "    " + ScienceTime(p.Expected), 17, White, true, 547);
        Text(49, 231, T("SCI_END") + "    " + ScienceTime(p.LastReturn), 17, Soft, false, 547);
        ScienceSelector(0, 48, 255, "SCI_SEGMENT", $"{i + 1} / {q.Count}");
        Text(49, 329, $"{ScienceTime(start)}    +{Number(q.Exposure, 3)} s    ·    V", 16, Soft, true, 550);
        Text(49, 363, T("SCI_EXPIRES") + "    " + ScienceTime(start + q.Exposure + q.Retention), 16, Soft, true, 550);
        string trace = events.MaxBy(e => e.Metadata.Length)!.Metadata;
        var ended = events.LastOrDefault(r => r.Result is ScienceResult.Late or ScienceResult.Canceled or ScienceResult.Offline);
        string state = i >= trace.Length ? "SCI_UNKNOWN" : trace[i] switch
        { '*' => "SCI_PULSE", '-' => "SCI_BLOCKED", _ => "SCI_QUIET" };
        Text(49, 402, ended != null && i >= trace.Length ? Result(ended.Result) : T(state), 17,
            state == "SCI_PULSE" || ended != null ? Warn : Aqua, true, 550);
        ButtonAt(48, 436, 258, KeyLabel("science.send", "SCI_RETRIEVE"), () => Scene.Dispatch("science.send"), true);
        ButtonAt(318, 436, 264, KeyLabel("science.cancel", "SCI_CANCEL"), () => Scene.Dispatch("science.cancel"));
        ButtonAt(48, 492, 258, KeyLabel("science.retry", "SCI_REPEAT"), () => Scene.Dispatch("science.retry"));
        ButtonAt(318, 492, 264, KeyLabel("science.wait", "SCI_WAIT"), () => Scene.Dispatch("science.wait"));

        Line(602, 118, 602, 560, Frame);
        Text(625, 143, T("SCI_RECEIVED"), 20, White, true);
        int row = 0;
        foreach (var e in events.Reverse().Take(10))
        {
            float y = 192 + row++ * 35;
            string detail = e.Plate?.Local == true ? "PRLX-01" : e.Blocker != null ? NameOf(e.Blocker) : $"#{e.Sequence + 1}";
            Styled(625, y, ScienceTime(e.Received), TextRole.Telemetry, Soft, 200);
            Text(815, y, Result(e.Result), 16, e.Plate == null ? White : Aqua, true, 274);
            Text(1092, y, detail, 15, Soft, false, 125);
        }
        Text(625, 557, T("SCI_AGE") + "   " + Number(Flight.Seconds - events[^1].Received, 1) + " s", 16, Soft, false, 559);
    }

    private void ScienceCompare(ResearchDesk desk)
    {
        if (desk.A is not { } a)
        {
            Text(48, 144, T("SCI_EMPTY"), 20, Soft);
            return;
        }
        var b = desk.B;
        string Title(int index, SciencePlate? img) => img == null ? "—" :
            $"{index + 1}   {NameOf(img.Target)}   /   {Device(img.Site)}";
        ScienceSelector(0, 48, 115, "SCI_A", Title(desk.Left, a), 565);
        ScienceSelector(1, 48, 161, "SCI_B", Title(desk.Right, b), 565);
        ScienceSelector(2, 48, 207, "SCI_POINT", desk.Candidate ? T("SCI_CANDIDATE") : NameOf(a.Target), 565);
        DrawField(desk, a, b);
        void Describe(SciencePlate p, float y, Color color, string label)
        {
            string model = p.Emission != null ? T("SCI_OPTICAL") : T("SCI_GEOMETRIC");
            Text(640, y, $"{label}   {Device(p.Site)}    ·    {ScienceTime(p.Epoch)}    ·    {model}", 17, color, true, 576);
            Text(640, y + 26, $"{Number(p.Field, 3)}°   ·   {p.Ev:+0;-0;0} EV   ·   {Number(p.End - p.Start, 3)} s   ·   " +
                $"{Number(p.ArcsecPerPixel, 3)}″/px   ·   {T("SCI_AGE")} {Clock(Flight.Seconds - p.Epoch)}", 15, Soft, false, 580);
            var origin = p.SolarObserver / World.Au;
            Styled(640, y + 50, $"J2000    ({Number(origin.X, 6)}, {Number(origin.Y, 6)}, {Number(origin.Z, 6)}) au", TextRole.Telemetry, Soft, 581);
        }
        Describe(a, 135, Aqua, "A");
        if (b != null) Describe(b, 223, Warn, "B");
        Line(640, 303, 1228, 303, Frame);
        if (desk.Fit is { } fit)
        {
            string result = fit.CatalogMatch ? "SCI_MATCH" : fit.Resolved ? "SCI_CANDIDATE" : "SCI_UNCERTAIN";
            Text(640, 337, T(result) + "    /    " + T(desk.Assisted ? "SCI_ASSISTED" : "SCI_MANUAL"), 18, Aqua, true, 575);
            Text(640, 372, T("SCI_SHIFT") + $"    {Number(fit.Angle, 3)}″  ±  {Number(fit.Sigma, 3)}″", 17, White, true, 580);
            Text(640, 402, T("SCI_BASE") + "    " + FormatRange(fit.Baseline), 17, White, true, 580);
            Text(640, 432, T("SCI_RESIDUAL") + "    " + Number(fit.Residual, 3) + "″", 17, White, true, 580);
            Text(640, 462, T("SCI_STATIC") + "    " + (fit.Range is double range ? FormatRange(range) : "—"), 16, Soft, true, 580);
            Text(640, 498, T(fit.Resolved ? "SCI_NEXT" : "SCI_LONGER"), 15, Warn, false, 580);
        }
        else Text(640, 352, T("SCI_NO_PAIR"), 17, Soft, true, 580);
        ButtonAt(640, 524, 176, KeyLabel("science.blink", "SCI_BLINK"), () => Scene.Dispatch("science.blink"), desk.Blink);
        ButtonAt(826, 524, 177, KeyLabel("science.match", "SCI_AUTO"), () => Scene.Dispatch("science.match"), desk.Assisted);
        ButtonAt(1013, 524, 205, KeyLabel("science.retry", "SCI_REPEAT"), () => Scene.Dispatch("science.retry"));
    }

    private void DrawField(ResearchDesk desk, SciencePlate a, SciencePlate? b)
    {
        // Register both snapshots on fixed J2000 catalog directions in A's tangent plane.
        Rect2 area = new(48, 253, 565, 318);
        DrawRect(area, new Color("040b13"));
        DrawRect(area, Frame, false);
        Vector2? Pixel(Vec3 ray)
        {
            var d = a.Pose.Inverse.Apply(ray);
            if (d.Z >= 0) return null;
            var pixel = area.GetCenter() + new Vector2((float)d.X, (float)-d.Y) *
                (float)(159 / (-d.Z * Math.Tan(a.Field * Frames.Degrees * .5)));
            return area.Grow(-9).HasPoint(pixel) ? pixel : null;
        }
        if (Scene.View.Plate is { } texture) DrawTextureRect(texture, area, false);
        bool showB = desk.ShowB;
        void Source(SciencePlate p, Color color, string name, bool candidate)
        {
            Vec3? ray = candidate ? p.Candidate : p.Direction;
            if (ray == null || Pixel(ray.Value) is not { } spot) return;
            DrawCircle(spot, candidate && p.Flash ? 6 : 3, color);
            DrawCircle(spot, name == "A" ? 9 : 13, color, false, desk.Candidate == candidate ? 2 : 1, true);
            Text(spot.X + 15, spot.Y + (name == "A" ? -7 : 12), name, 13, color, true);
            _buttons.Add((new(spot.X - 11, spot.Y - 11, 22, 22), () =>
            {
                desk.Candidate = candidate;
                desk.Assisted = false;
                desk.Row = 2;
            }
            ));
        }
        foreach (bool candidate in new[] { false, true })
        {
            if (!showB) Source(a, Aqua, "A", candidate);
            if (b != null && (!desk.Blink || showB)) Source(b, Warn, "B", candidate);
        }
        if (a.Candidate != null || b?.Candidate != null)
            Text(60, 554, T("SCI_GENERATED"), 14, Soft, true, 544);
    }
}
