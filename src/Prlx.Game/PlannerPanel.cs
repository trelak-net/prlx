// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

internal partial class SessionPanel
{
    private string Goal => Scene.DraftOrbit is { } orbit ? NameOf(orbit.BodyId) : Id(Scene.Draft);

    private string Description(PlanField field, bool preview = false)
    {
        string Label(string id, string label) => preview ? T(label) : KeyLabel(id, label);
        return field switch
        {
            PlanField.Target => T("TARGET") + "   ·   " + Goal,
            PlanField.Mode => T("DESTINATION_TYPE") + "   ·   " + T(Scene.DraftOrbit == null ? "STATION" : "ORBIT_KEY"),
            PlanField.Orbit => OrbitLabel(Scene.DraftOrbit!),
            PlanField.Duration => Label("nav.duration", "DURATION") + "   ·   " + Scene.Duration + " %",
            PlanField.Height => (preview ? "" : Pair("orbit.lower", "orbit.raise") + "   ") + T("HEIGHT") + "   +" + Scene.Height + " km",
            PlanField.Review => Label("nav.review", Scene.ReviewRoute ? Scene.LocalRoute ? "VIA_REVIEW" : "REVIEW" : "NO_REVIEW"),
            PlanField.Hold => Label("nav.hold", Scene.Hold ? "STOP" : "DIRECT"),
            PlanField.Return => Label("nav.return", Scene.RoundTrip ? "STOP_OVER" : "SINGLE_TRIP"),
            PlanField.CancelReturn => Label("nav.return", "CANCEL_TRIP"),
            PlanField.Clearance => Label("nav.port", Scene.Draft == Flight.Closed ? "REOPEN" : "CLOSE_PORT") + "  " + Scene.Draft.Code,
            _ => Label("nav.preview", "PREVIEW")
        };

    }

    private void Navigation()
    {
        Panel(40, 35, 1200, 650);
        Styled(75, 88, T("NAV"), TextRole.PanelTitle, White);
        ButtonAt(327, 49, 220, KeyLabel("info.toggle", "INFO"), () => Scene.Dispatch("info.toggle"));
        ButtonAt(327, 95, 220, KeyLabel("catalog.toggle", "CATALOG"), () => Scene.Dispatch("catalog.toggle"));
        Text(75, 123, T(Flight.FarSide ? "CENTAURI" : "SOL"), 15, Aqua, true);
        Text(600, 86, Flight.Attached is { } port ? T("DOCKED") + "    " + Id(port) : Leg(Flight.Leg), 19, Warn, true, 432);
        var orbital = Scene.DraftOrbit ?? (Flight.Orbiting ? null : Flight.Orbit);
        Text(600, 122, orbital != null ? NameOf(orbital.BodyId) + "   /   " + OrbitRange(orbital) :
            Goal + "   /   " + Range, 19, Aqua, true, 592);
        ButtonAt(1040, 57, 158, KeyLabel("nav.toggle", "CLOSE"), () => Scene.Dispatch("nav.toggle"));
        Line(75, 148, 1205, 148, Frame);
        Line(565, 166, 565, 653, Frame);
        int row = 0;
        foreach (string station in Flight.AvailableStations.Where(id => !Flight.CanDivert || id is EarthStations.A or EarthStations.B))
        {
            float x = 76 + 240 * (row % 2), y = 161 + 36 * (row / 2);
            ButtonAt(x, y, 230, Station(station), () => Scene.Choose(new(station, 1)), orbital == null && Scene.Draft.StationId == station, 32);
            row++;
        }
        if (orbital == null)
        {
            string id = Scene.Draft.StationId;
            var ports = Flight.Berths(id);
            Text(76, 500, Station(id) + (Flight.Profile == null ? "" : "    /    " + Fleet.Layout(id)), 16, Soft, true, 474);
            int columns = ports.Length > 12 ? 7 : 6;
            for (int i = 0; i < ports.Length; i++)
            {
                var berth = ports[i];
                float width = 474f / columns;
                float x = 76 + i % columns * width, y = 512 + i / columns * 45;
                ButtonAt(x, y, width - 6, berth.Code, () => Scene.Choose(berth), berth == Scene.Draft);
                if (berth == Flight.Attached || berth == Flight.Closed)
                    Line(x, y + 40, x + width - 6, y + 40, berth == Flight.Closed ? Fault : Warn, 4);
            }
        }
        else
        {
            var body = BodyCatalog.Get(orbital.BodyId);
            Text(76, 500, OrbitLabel(orbital) + "   ·   " + FormatRange(orbital.Altitude), 19, Aqua, true, 474);
            Text(76, 535, Clock(orbital.Period) + "     /     " + Number(orbital.Speed, 2) + " m/s", 17, White, true);
            Text(76, 569, OrbitData(body), 15, body.UsesCsoc ? Warn : Soft, false, 474);
            if (body.UsesCsoc) Text(76, 593, T("CSOC"), 14, Soft, false, 474);
        }

        Text(76, 628, Pair("nav.left", "nav.right") + "   " + T("STATION") + "      " +
            Pair("nav.port_up", "nav.port_down") + "   " + T("BERTH"), 16, Soft, true);
        Text(76, 654, Pair("ui.focus_next", "ui.focus_previous") + "   " + T("FIELDS") + "     " +
            KeyLabel("nav.activate", "SELECT_ROW"), 16, Soft, false, 474);
        float line = 162;
        var fields = Scene.Fields().ToArray();
        if (!Scene.CanEdit)
        {
            Text(600, 200, T("LOCKED"), 18, Soft, false, 596);
            Text(600, 244, T(Flight.Automatic ? "AUTO" : "MANUAL"), 19, Aqua);
            line = 278;
        }
        bool immediate = false;
        foreach (var field in fields)
        {
            if (!immediate && field is PlanField.Clearance or PlanField.CancelReturn)
            {
                Text(600, line + 19, T("IMMEDIATE"), 15, Warn, true, 596);
                line += 29;
                immediate = true;
            }
            bool focus = Scene.Field == field;
            if (field == PlanField.Target || field == PlanField.Preview || immediate)
                ButtonAt(600, line, 596, Description(field), () => Scene.ActivateField(field), focus, 36);
            else
            {
                ButtonAt(600, line, 52, "‹", () => Scene.ChangeField(field, -1), false, 36);
                ButtonAt(660, line, 476, Description(field), () => Scene.ChangeField(field), focus, 36);
                ButtonAt(1144, line, 52, "›", () => Scene.ChangeField(field), false, 36);
            }
            line += 41;
        }
        string? note = Scene.Notice ?? (orbital != null ? null : Scene.Draft == Flight.Closed ? "ROUTE_CLOSED" :
            Scene.Draft == Flight.Attached ? "SAME" : fields.Contains(PlanField.Clearance) ? "CLOSE_EFFECT" : null);
        if (note != null) Text(600, 649, T(note), 16, Warn, false, 598);
    }

    private void PreviewPanel()
    {
        Panel(90, 43, 1100, 634);
        Styled(130, 102, T("PREVIEW"), TextRole.PanelTitle, White);
        ButtonAt(958, 70, 190, KeyLabel("ui.back", "BACK"), () => Scene.Dispatch("ui.back"));
        Line(130, 129, 1148, 129, Frame);
        Text(130, 173, Goal, 23, Aqua, true, 449);
        float row = 218;
        foreach (var field in Scene.Fields().Where(f => f is not (PlanField.Clearance or PlanField.CancelReturn or PlanField.Preview or PlanField.Target)))
        {
            Text(130, row, Description(field, true), 17, White, true, 448);
            row += 34;
        }
        if (Flight.Attached != null) Text(130, 500, T("AUTO_RELEASE"), 17, Warn, true, 445);
        Line(591, 155, 591, 554, Frame);
        if (Scene.Plan is { } plan)
        {
            float pitch = Math.Min(33, 386f / plan.Events.Length);
            int i = 0;
            foreach (var step in plan.Events)
            {
                float y = 172 + pitch * i++;
                DrawCircle(new(623, y - 6), 4, Aqua);
                if (i < plan.Events.Length) Line(623, y, 623, y + pitch - 12, Frame, 2);
                Styled(643, y, Leg(step.Leg), TextRole.Body, White, 340);
                Styled(988, y, "+" + Clock((step.Tick - plan.DepartureTick) / (double)Flight.Rate), TextRole.Telemetry, Soft, 160, HorizontalAlignment.Right);
            }
            Text(130, 547, "Δv    " + (plan.DeltaV >= 10000 ? Number(plan.DeltaV / 1000, 1) + " km/s" : Number(plan.DeltaV, 1) + " m/s"), 20, Aqua, true);
            ButtonAt(610, 588, 538, KeyLabel("nav.commit", "FLY"), () => Scene.Dispatch("nav.commit"), true, 48);
        }
        else Text(620, 189, T("COMPUTING"), 21, Soft);
        Text(130, 619, T(Scene.Paused ? "PAUSED" : "READY_LIVE"), 16, Soft, true, 440);
    }
}
