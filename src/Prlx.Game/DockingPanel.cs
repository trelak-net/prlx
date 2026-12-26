// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

public abstract partial class DockingPanel : PilotPanel
{
    protected Readings Readout { get; private set; }
    protected Limits Thresholds { get; private set; }
    protected ContactResult Violations { get; private set; }
    private bool Connected { get; set; }

    protected void SetReadings(Readings readings, Limits limits, bool connected)
    {
        Readout = readings;
        Thresholds = limits;
        Violations = limits.Check(readings);
        Connected = connected;
    }

    protected void Motion()
    {
        Panel(24, 168, 232, 382);
        Styled(41, 195, Tr("PORT"), TextRole.PanelTitle, Aqua, 200);
        Line(41, 210, 239, 210, Frame);
        Styled(41, 238, Tr("GAP"), TextRole.HudLabel, Soft);
        Reading(41, 280, 198, Number(Readout.Gap), "m", White);
        Row(41, 314, Tr("CLOSING"), Number(Readout.Closing, 3, true) + " m/s",
            "0 < v ≤ " + Number(Thresholds.Closing) + " m/s", ContactResult.NotClosing | ContactResult.TooFast);
        Line(41, 365, 239, 365, Frame);
        Row(41, 394, Tr("DRIFT"), Number(Readout.Drift, 3) + " m/s", "≤ " + Number(Thresholds.Drift) + " m/s",
            ContactResult.LateralSpeed);
        Styled(41, 452, "X", TextRole.HudLabel, Soft);
        Styled(41, 477, "Y", TextRole.HudLabel, Soft);
        Reading(133, 452, 106, Number(Readout.Vx, 3, true), "m/s", White);
        Reading(133, 477, 106, Number(Readout.Vy, 3, true), "m/s", White);
        bool inRange = Violations == ContactResult.Captured;
        bool docked = Connected;
        Color color = inRange || docked ? Aqua : Warn;
        Line(41, 496, 239, 496, Frame);
        DrawCircle(new(47, 521), 4, color);
        Text(62, 527, Tr(docked ? "DOCKED" : inRange ? "ALIGN" : "EXCESS"), 14, color, true, 175);
    }

    private void Row(float x, float y, string label, string value, string limit, ContactResult mask)
    {
        bool bad = (Violations & mask) != 0 && !Connected;
        Styled(x, y, label, TextRole.HudLabel, Soft, 90);
        ReadoutField(x + 92, y, 106, value, bad ? Warn : White);
        Styled(x, y + 23, (bad ? "!   " : "") + limit, TextRole.Diagnostics, bad ? Warn : Soft, 198, HorizontalAlignment.Right);
    }

    protected void Alignment()
    {
        Panel(1024, 139, 232, 438);
        Styled(1041, 166, Tr("POSITION"), TextRole.PanelTitle, Aqua, 198);
        Vector2 origin = new(1140, 241);
        Line(1052, 241, 1228, 241, Frame);
        Line(1140, 187, 1140, 295, Frame);
        DrawArc(origin, 52, 0, Mathf.Tau, 64, Frame, 1, true);
        DrawArc(origin, 26, 0, Mathf.Tau, 48, Aqua, 1.5f, true);
        DrawPolyline(new Vector2[] { new(1134, 194), new(1140, 187), new(1146, 194) }, Aqua, 2, true);
        Vector2 offset = new((float)Readout.X, -(float)Readout.Y);
        Vector2 marker = origin + (offset * (26 / (float)Thresholds.Lateral)).LimitLength(55);
        Vector2 drift = new((float)Readout.Vx, -(float)Readout.Vy);
        Vector2 tip = marker + (drift * 450).LimitLength(27);
        if (marker.DistanceTo(tip) > 2)
        {
            DrawLine(marker, tip, Warn, 2, true);
            DrawCircle(tip, 2, Warn);
        }
        DrawCircle(marker, 5, Readout.Lateral > Thresholds.Lateral ? Warn : Aqua);
        Styled(1041, 321, "X  " + Number(Readout.X, 2, true) + " m", TextRole.Coordinates, White, 96);
        Styled(1132, 321, "Y  " + Number(Readout.Y, 2, true) + " m", TextRole.Coordinates, White, 107, HorizontalAlignment.Right);
        Line(1041, 337, 1239, 337, Frame);
        foreach (var (flag, label, actual, limit, unit, y) in Metrics().Skip(2))
            Row(1041, y, Tr(label), actual + unit, "≤ " + Number(limit) + unit, flag);
    }

    private IEnumerable<(ContactResult Flag, string Label, string Actual, double Limit, string Unit, int Y)> Metrics()
    {
        yield return (ContactResult.TooFast | ContactResult.NotClosing, "CLOSING", Number(Readout.Closing, 3, true), Thresholds.Closing, " m/s", 0);
        yield return (ContactResult.LateralSpeed, "DRIFT", Number(Readout.Drift, 3), Thresholds.Drift, " m/s", 0);
        yield return (ContactResult.Offset, "LATERAL", Number(Readout.Lateral, 3), Thresholds.Lateral, " m", 362);
        yield return (ContactResult.Axis, "AXIS", Number(Readout.Axis), Thresholds.Axis, "°", 418);
        yield return (ContactResult.Roll, "ROLL", double.IsNaN(Readout.Roll) ? Tr("UNDEFINED") : Number(Readout.Roll), Thresholds.Roll, "°", 474);
        yield return (ContactResult.Spin, "SPIN", Number(Readout.Spin), Thresholds.Spin, "°/s", 530);
    }

    protected void Rejection()
    {
        var rows = Metrics().Where(m => (Violations & m.Flag) != 0).ToArray();
        int y = 360 - (104 + rows.Length * 32) / 2;
        Panel(383, y, 514, 104 + rows.Length * 32);
        Centered(y + 34, Tr("STOP"), 22, Fault, true);
        Text(591, y + 68, Tr("VALUE"), 15, Soft);
        Text(747, y + 68, Tr("LIMIT"), 15, Soft);
        foreach (var row in rows)
        {
            y += 32;
            Text(409, y + 68, Tr(row.Label), 17, White);
            Reading(591, y + 68, 146, row.Actual, row.Unit.Trim(), Warn);
            string limit = Violations.HasFlag(ContactResult.NotClosing) && row.Label == "CLOSING"
                ? "> 0" : "≤ " + Number(row.Limit);
            Reading(747, y + 68, 146, limit, row.Unit.Trim(), White);
        }
    }
}
