// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

internal partial class SessionPanel
{
    private string ActionName(ManeuverKind kind) => T("EDIT_" + kind.ToString().ToUpperInvariant());

    private void ItineraryPanel()
    {
        Panel(40, 35, 1200, 650);
        Styled(67, 82, T(Scene.TraceVisible ? "KEY_EDIT_HISTORY" : "KEY_NAV_ITINERARY"), TextRole.PanelTitle, White, 560);
        if (Flight.CanEditStops)
            ButtonAt(669, 52, 340, KeyLabel("edit.history", Scene.TraceVisible ? "KEY_NAV_ITINERARY" : "KEY_EDIT_HISTORY"),
                () => Scene.Dispatch("edit.history"));
        ButtonAt(1020, 52, 188, KeyLabel("ui.back", "BACK"), () => Scene.Dispatch("ui.back"));
        if (Scene.TraceVisible) { TraceList(); return; }
        var rows = Scene.TimelineRows;
        int first = Math.Clamp(Scene.Choice - 5, 0, Math.Max(0, rows.Length - 11));
        Text(68, 127, T("EDIT_COLUMNS"), 16, Soft, true, 1100);
        for (int n = first; n < Math.Min(rows.Length, first + 11); n++)
        {
            int row = n;
            var (i, j) = rows[n];
            var stop = Scene.Stops[i];
            bool current = Scene.Choice == n;
            float y = 142 + 31 * (n - first);
            if (current) DrawRect(new Rect2(66, y, 1143, 30), TravelBox);
            void Cell(int field, float x, float width, string text)
            {
                bool active = current && Scene.Column == field;
                Rect2 rect = new(x, y, width, 30);
                if (active) DrawRect(rect, Aqua, false);
                Text(x + 8, y + 21, text, 16, active ? Aqua : j < 0 ? White : Soft, active, width - 16);
                _buttons.Add((rect, () => Scene.PickTimelineCell(row, field)));
            }
            if (j == -1)
            {
                Text(76, y + 21, $"{i + 1:00}", 16, Scene.FailedStop == i + 1 ? Warn : Aqua, true);
                Cell(0, 115, 352, Station(stop.Destination.StationId));
                Cell(1, 470, 120, stop.Destination.Code);
                Cell(2, 595, 224, T("EDIT_STAY") + " " + Clock(stop.StaySeconds));
                if (Scene.SchedulePreview is { } preview)
                {
                    var leg = preview.Legs[i];
                    Styled(823, y + 21, "+" + Clock((leg.ArrivalTick - Flight.Tick) / (double)Flight.Rate) +
                        "    Δv " + Number(leg.DeltaV, 1) + " m/s", TextRole.Telemetry, Aqua, 376, HorizontalAlignment.Right);
                }
                else if (Flight.Blocked(stop.Destination))
                    Text(843, y + 21, T(Flight.IsOccupied(stop.Destination) ? "PORT_OCCUPIED" : "PORT_CLOSED"), 16, Warn);
            }
            else
            {
                var m = stop.Edits[j];
                Cell(0, 149, 220, $"{j + 1:00}   " + ActionName(m.Kind));
                Cell(1, 372, 138, "+" + m.Start + " s");
                Cell(2, 515, 138, m.Duration + " s");
                if (m.Kind != ManeuverKind.Coast)
                {
                    Cell(3, 660, 220, T("EDIT_AXIS_" + m.Axis.ToString().ToUpperInvariant()));
                    Cell(4, 883, 180, m.Magnitude + (m.Kind == ManeuverKind.Turn ? "°" : " %"));
                }
            }
        }
        Line(67, 492, 1209, 492, Frame);
        Text(68, 518, Pair("ui.previous", "ui.next") + "   " + T("EDIT_ROW") + "      " +
            KeyLabel("ui.focus_next", "EDIT_FIELD") + "      " + Pair("edit.less", "edit.more") + "   " + T("EDIT_VALUE"), 16, Soft);
        Text(68, 547, T("EDIT_FRAME"), 16, White, false, 1140);
        string error = Scene.FailedStop > 0 ? $"#{Scene.FailedStop}   " : "";
        if (Scene.Notice != null) Text(68, 577, error + T(Scene.Notice), 16, Warn, true, 1140);
        else if (Scene.SchedulePreview != null) Text(68, 577, T("EDIT_REVIEW"), 16, Aqua, true, 1140);
        string[] actions = ["edit.stop", "edit.maneuver", "edit.remove", "edit.check", "ui.activate"];
        for (int n = 0; n < actions.Length; n++)
        {
            string id = actions[n];
            string key = n == 4 ? "FLY" : "KEY_" + id.Replace('.', '_').ToUpperInvariant();
            ButtonAt(66 + 230 * n, 608, 221, KeyLabel(id, key), () => Scene.Dispatch(id), n == 4 && Scene.SchedulePreview != null);
        }
    }

    private void TraceList()
    {
        var trace = Flight.History;
        Text(68, 128, T("EDIT_TRACE"), 16, Soft, true, 1130);
        int first = Math.Clamp(Scene.Choice - 6, 0, Math.Max(0, trace.Count - 14));
        if (trace.Count == 0) Text(72, 179, T("EMPTY"), 18, Soft);
        for (int n = first; n < Math.Min(trace.Count, first + 14); n++)
        {
            var point = trace[trace.Count - 1 - n];
            float y = 166 + (n - first) * 32;
            Color color = n == Scene.Choice ? Aqua : White;
            string name = point.Action is { } m ? $"#{point.Index} " + ActionName(m) + " · " + T(point.End ? "EDIT_END" : "EDIT_START") : Leg(point.Leg);
            Styled(72, y, point.Tick.ToString(), TextRole.Telemetry, color, 134);
            Text(216, y, Id(point.Port), 16, color, false, 360);
            Text(590, y, name, 16, color, false, 388);
            if (point.Expected.HasValue)
                Styled(982, y, (point.Tick - point.Expected.Value).ToString("+0;-0;0"), TextRole.Telemetry, color, 210, HorizontalAlignment.Right);
        }
        Text(70, 647, Pair("ui.previous", "ui.next") + "     " + T("EDIT_TRACE_HINT"), 16, Soft);
    }
}
