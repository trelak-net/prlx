// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

internal partial class SessionPanel
{
    private static readonly Color TravelBg = new("09141e"), TravelRail = new("0e1c29"), TravelBox = new("152938");
    private const float RailEnd = 484, DetailX = 512, DetailWidth = 700;
    private const int RowsPerPage = 7;

    private string PhaseName(StationLeg leg, bool surface, bool final) => surface ? leg switch
    {
        StationLeg.Descend => T("DEORBIT"),
        StationLeg.Landing => T(final ? "FINAL_DESCENT" : "SURFACE_BRAKE"),
        _ => Leg(leg)
    } : Leg(leg);

    private string LandingOrbit(string id, int offset)
    {
        var site = World.Host(id);
        return T("LANDING_ORBIT") + "   " + FormatRange(site.Orbit - site.Radius + offset * 1000);
    }

    private string LandingName(string id) => NameOf(id) + " · " + T("SURFACE_SITE");
    private string FlightEndpoint => Flight.Orbit is { } orbit ? orbit.Region != null ? OrbitName(orbit) : NameOf(orbit.BodyId) + " · " + OrbitLabel(orbit) :
        Flight.SurfaceDestination ? LandingName(Flight.Target.StationId) : Id(Flight.Target);
    private string FlightLocation => Flight.FreeFlight ? Leg(Flight.Leg) : Flight.Attached is { } port ? Id(port) : Flight.Orbiting ?
        FlightEndpoint :
        Leg(Flight.Leg) + "   →   " + FlightEndpoint;
    private string PlaceName(TravelPlace place) => place.Missing ? T("TARGET_MISSING") :
        place.Body is { } body ? NameOf(body.Id) : Station(place.Stations[0]);
    private string Intent(VisitPurpose purpose) => T("VISIT_" + purpose.ToString().ToUpperInvariant());
    private string PortOption(Berth port) => port.Code + (port == Flight.Closed ? "  ·  " + T("PORT_BLOCKED") :
        port == Flight.Attached ? "  ·  " + T("DOCKED") : Flight.IsOccupied(port) ? "  ·  " + T("PORT_OCCUPIED") : port == Flight.Reserved ? "  ·  " + T("RESERVED_PORT") : "");

    private string ValueLabel(PlanField field, int index) => field switch
    {
        PlanField.Mode => Intent(Scene.Place!.Purposes[index]),
        PlanField.Station => Station(Scene.Place!.Stations[index]),
        PlanField.Berth => index == 0 ? T("ASSIGN_AUTO") : PortOption(Flight.Berths(Scene.DraftStation!)[index - 1]),
        PlanField.Orbit => OrbitLabel(new(Scene.Place!.Id, Scene.Place.Body!.OrbitKinds[index])),
        PlanField.Duration => (80 + 20 * index) + " %",
        _ => ""
    };

    private string ParameterLabel(PlanField field, bool preview = false)
    {
        string Key(string id) => preview ? "" : Shortcut(id) + "   ";
        string Value() => ValueLabel(field, Scene.FieldValue(field));
        return field switch
        {
            PlanField.Station => Value(),
            PlanField.Berth => T("BERTH") + "   ·   " + Value(),
            PlanField.Orbit => T("ORBIT_KEY") + "   ·   " + Value(),
            PlanField.Duration => Key("nav.duration") + T("DURATION") + "   ·   " + Value(),
            PlanField.Height when Scene.DraftOrbit is { } goal => T("RAISE_ORBIT") + "   +" + FormatRange(goal.RaiseSteps * goal.StepMetres),
            PlanField.Height when Scene.LandingBody is { } id =>
                (preview ? "" : Pair("orbit.lower", "orbit.raise") + "   ") + LandingOrbit(id, Scene.Height),
            PlanField.Height => (preview ? "" : Pair("orbit.lower", "orbit.raise") + "   ") + T("HEIGHT") + "   +" + Scene.Height + " km",
            PlanField.Review => Key("nav.review") + T(Scene.ReviewRoute ? "VIA_REVIEW" : "NO_REVIEW"),
            PlanField.Hold => Key("nav.hold") + T(Scene.Hold ? "STOP" : "DIRECT"),
            PlanField.Return => Key("nav.return") + T(Scene.RoundTrip ? "STOP_OVER" : "SINGLE_TRIP"),
            PlanField.CancelRoute => T("CANCEL_ROUTE"),
            PlanField.CancelReturn => Key("nav.return") + T("CANCEL_TRIP"),
            PlanField.Clearance when Scene.OperationalPort is { } port =>
                Key("nav.port") + T(port == Flight.Closed ? "REOPEN" : "CLOSE_PORT") + "   " + Id(port),
            _ => ""
        };
    }

    private void Navigation()
    {
        DrawRect(new Rect2(40, 35, 1200, 650), TravelBg);
        DrawRect(new Rect2(40, 96, RailEnd - 40, 589), TravelRail);
        DrawRect(new Rect2(40, 35, 1200, 650), Frame, false);
        Line(40, 96, 1240, 96, Frame);
        Line(RailEnd, 96, RailEnd, 685, Frame);
        ButtonAt(61, 48, 62, Shortcut("nav.toggle"), () => Scene.Dispatch("nav.toggle"), false, 34);
        Text(139, 74, T("TRAVEL"), 24, White, true, 327);
        Styled(479, 71, FlightLocation + "   ·   " + Flight.Hull, TextRole.Telemetry, Soft, 313, HorizontalAlignment.Right);
        ButtonAt(801, 48, 218, KeyLabel("nav.regions", "REGIONS_SHORT"), () => Scene.Dispatch("nav.regions"), false, 34);
        ButtonAt(1034, 48, 178, KeyLabel("ui.back", "BACK"), () => Scene.Dispatch("ui.back"), false, 34);
        PlacesList();
        if (Scene.ActiveRoute) CurrentFlight();
        else if (Scene.Place is { } place) PlaceDetails(place);
        else
        {
            Text(DetailX, 192, T("ADD_PLACE"), 23, White);
            ButtonAt(DetailX, 220, 414, KeyLabel("catalog.toggle", "CATALOG"), () => Scene.Dispatch("catalog.toggle"));
        }
        ImmediateActions();
        if (Scene.Choosing) PlannerOptions();
    }

    private void PlacesList()
    {
        var rows = Scene.Places;
        int index = Scene.PlaceIndex;
        int first = Math.Clamp(Scene.ListStart, 0, Math.Max(0, rows.Length - RowsPerPage));
        if (index >= 0) first = Math.Clamp(first, Math.Max(0, index - RowsPerPage + 1), index);
        Scene.ListStart = first;
        float y = 106;
        if (rows.Length == 0) Text(63, 165, T("EMPTY"), 19, Soft, false, 390);
        for (int i = first; i < Math.Min(rows.Length, first + RowsPerPage); i++)
        {
            var row = rows[i];
            if (i == first || rows[i - 1].Group != row.Group)
            {
                Styled(63, y + 22, T("GROUP_" + row.Group.ToString().ToUpperInvariant()), TextRole.Diagnostics, Aqua, 395);
                y += 30;
            }
            bool selected = !Scene.ActiveRoute && i == index;
            var rect = new Rect2(41, y, RailEnd - 42, 56);
            if (selected)
            {
                DrawRect(rect, new Color("133633"));
                DrawRect(new Rect2(41, y, 4, 56), Aqua);
                if (Scene.Field == PlanField.Target) DrawRect(rect.Grow(-2), Aqua, false);
            }
            Text(75, y + 23, PlaceName(row), 19, selected ? Aqua : White, true, 370);
            string note = row.Missing ? row.Id : Intent(Scene.IntentFor(row));
            Text(75, y + 44, note, 15, Soft, false, 370);
            if (row.Pinned) DrawCircle(new(59, y + 18), 4, Aqua);
            int k = i;
            _buttons.Add((rect, () => Scene.PickPlace(k)));
            y += 56;
        }
        if (rows.Length > RowsPerPage)
        {
            float unit = 472f / rows.Length;
            DrawRect(new Rect2(478, 116 + first * unit, 3, Math.Max(7, unit * RowsPerPage)), Aqua);
        }
        Line(41, 598, RailEnd, 598, Frame);
        ButtonAt(63, 601, 398, KeyLabel("nav.itinerary", Flight.CanEditStops ? "KEY_NAV_ITINERARY" : "KEY_EDIT_HISTORY"),
            () => Scene.Dispatch("nav.itinerary"), false, 32);
        ButtonAt(63, 635, 398, KeyLabel("catalog.toggle", "ADD_CATALOG"), () => Scene.Dispatch("catalog.toggle"), false, 36);
    }

    private void FieldButton(PlanField field, float x, float y, float w, string label, bool primary = false)
    {
        bool focus = Scene.Field == field;
        bool disabled = primary && !Scene.CanPreview;
        var rect = new Rect2(x, y, w, primary ? 44 : 36);
        DrawRect(rect, primary && !disabled ? Aqua : TravelBox);
        DrawRect(rect, focus ? Aqua : Frame, false, focus ? 2 : 1);
        if (primary && focus) DrawRect(rect.Grow(-4), Ink, false);
        bool dropdown = Scene.OptionCount(field) > 0;
        Text(x + 13, y + (primary ? 28 : 24), label, primary ? 19 : 16,
            disabled ? Soft : primary ? Ink : White, primary, w - (dropdown ? 45 : 26),
            primary ? HorizontalAlignment.Center : HorizontalAlignment.Left);
        if (dropdown) Text(x + w - 28, y + 23, "⌄", 18, Aqua);
        _buttons.Add((rect, () => Scene.ActivateField(field)));
    }

    private void PlaceDetails(TravelPlace place)
    {
        string category = place.Missing ? "TARGET_MISSING" : place.Body?.Category.ToString().ToUpperInvariant() ?? "STATION";
        Styled(DetailX, 124, (place.Group == PlaceSource.Selected ? T("SELECTED_PLACE") + "   /   " : "") +
            T(category), TextRole.HudLabel, Aqua, 534);
        Text(DetailX, 164, PlaceName(place), 34, White, true, 540);
        if (place.Body != null) DrawBody(place.Body);
        if (!place.Missing)
            ButtonAt(DetailX, 177, 174, KeyLabel("info.toggle", "INFO"), () => Scene.Dispatch("info.toggle"), false, 32);
        ButtonAt(696, 177, 339, KeyLabel("nav.pin", place.Missing ? "REMOVE_PLACE" : place.Pinned ? "UNPIN_PLACE" : "ADD_VISIT"),
            () => Scene.Dispatch("nav.pin"), false, 32);
        if (place.Missing) { Text(DetailX, 267, place.Id, 18, Soft, false, DetailWidth); return; }
        Styled(DetailX, 236, T("PURPOSE"), TextRole.HudLabel, Soft);
        if (Scene.Fields().Contains(PlanField.Mode)) FieldButton(PlanField.Mode, DetailX, 246, Scene.CanSeeRoute ? 385 : DetailWidth, Intent(Scene.Purpose));
        else Text(DetailX, 270, Intent(Scene.Purpose), 19, White, true, Scene.CanSeeRoute ? 390 : DetailWidth);
        if (Scene.CanSeeRoute)
            ButtonAt(910, 246, 302, T("ACTIVE_ROUTE"), Scene.ShowActiveRoute, false, 36);

        string end = Scene.LandingBody is { } id ? LandingName(id) : Scene.DraftOrbit is { } orbit ? OrbitLabel(orbit) + "   ·   " + FormatRange(orbit.Altitude) :
            Scene.DraftStation is { } station ? Station(station) + (Scene.ManualPort is { } p ? " / " + p.Code : "") : "";
        string note = Scene.LandingBody != null ? T("SURFACE_PROFILE") : Scene.DraftOrbit != null ? OrbitData(place.Body!) : Scene.Here ? T("ALREADY_HERE") :
            (Scene.ManualPort == null ? T("ASSIGN_AUTO") + "   ·   " : "") + T(Scene.Hold ? "STOP" : "DIRECT");
        Styled(536, 310, T("ENDPOINT"), TextRole.HudLabel, Aqua);
        DrawCircle(new(518, 305), 5, Aqua);
        Text(536, 336, end, 20, White, true, 666);
        Text(536, 358, note, 15, Soft, false, 666);
        if (Scene.DraftOrbit is { } goal)
            Styled(536, 388, Clock(goal.Period) + "     /     " + Number(goal.Speed, 2) + " m/s", TextRole.Telemetry, Aqua, 666);
        if (Scene.CanEdit)
        {
            Line(DetailX, 404, 1212, 404, Frame);
            FieldButton(PlanField.Parameters, DetailX, 411, DetailWidth, (Scene.Expanded ? "−   " : "+   ") + T("PARAMETERS"));
            if (Scene.Expanded)
            {
                int i = 0;
                var fields = Scene.Parameters().ToArray();
                foreach (var field in fields)
                {
                    // Keep the station, port and altitude controls wide. Only the last row needs three cells.
                    bool compact = fields.Length > 6 && i >= 4;
                    float width = compact ? 228 : 346;
                    float x = DetailX + (compact ? i - 4 : i % 2) * (width + 8);
                    float y = 449 + (compact ? 2 : i / 2) * 38;
                    if (field == PlanField.Height)
                    {
                        ButtonAt(x, y, 38, "−", () => Scene.Dispatch("orbit.lower"), false, 36);
                        FieldButton(field, x + 43, y, width - 86, ParameterLabel(field, true));
                        ButtonAt(x + width - 38, y, 38, "+", () => Scene.Dispatch("orbit.raise"), false, 36);
                    }
                    else FieldButton(field, x, y, width, ParameterLabel(field));
                    i++;
                }
            }
            else
            {
                string summary = string.Join("    ·    ", Scene.Parameters().Where(f => f is PlanField.Review or PlanField.Return or PlanField.Duration or PlanField.Height)
                    .Select(f => ParameterLabel(f, true)));
                Text(DetailX, 477, summary, 16, Soft, false, DetailWidth);
            }
        }
        if ((Scene.Notice ?? Scene.BlockReason) is { } warning)
            Text(DetailX, 619, T(warning), 16, Warn, true, DetailWidth);
        if (Scene.CanEdit) FieldButton(PlanField.Preview, DetailX, 625, DetailWidth,
            T("PREVIEW") + "      " + Shortcut("nav.activate") + "  /  " + Shortcut("nav.preview"), true);
    }

    private void ImmediateActions()
    {
        var commands = Scene.Fields().Where(f => f is PlanField.Clearance or PlanField.CancelReturn or PlanField.CancelRoute).ToArray();
        if (commands.Length == 0) return;
        float y = Scene.ActiveRoute ? 614 : 565;
        Styled(DetailX, y + 23, T(Scene.ActiveRoute ? "OPERATIONS" : "LIVE_ACTION"), TextRole.Diagnostics, Warn, 142);
        for (int i = 0; i < commands.Length; i++)
        {
            float w = 555f / commands.Length;
            var command = commands[i];
            FieldButton(command, 658 + i * w, y, w - 5, ParameterLabel(command));
        }
    }

    private void PlannerOptions()
    {
        _buttons.Clear();
        var field = Scene.Field;
        int count = Scene.OptionCount(field);
        int start = Math.Clamp(Scene.Option - 4, 0, Math.Max(0, count - 9));
        float y = 242;
        DrawRect(new Rect2(493, 213, 740, 466), TravelBg);
        Styled(DetailX, 234, T(field == PlanField.Mode ? "PURPOSE" : "PARAMETERS"), TextRole.HudLabel, Aqua);
        for (int i = start; i < Math.Min(count, start + 9); i++)
        {
            int k = i;
            ButtonAt(DetailX, y, DetailWidth, ValueLabel(field, i), () => Scene.SelectOption(k), i == Scene.Option, 38);
            y += 40;
        }
        ButtonAt(DetailX, y, 337, KeyLabel("ui.back", "BACK"), () => Scene.Dispatch("ui.back"), false, 36);
        if (count > 9)
        {
            ButtonAt(861, y, 170, "↑", () => Scene.Dispatch("nav.port_up"), false, 36);
            ButtonAt(1042, y, 170, "↓", () => Scene.Dispatch("nav.port_down"), false, 36);
        }
        _buttons.Add((new(0, 0, 1280, 720), () => Scene.Dispatch("ui.back")));
    }

    private void CurrentFlight()
    {
        Styled(DetailX, 136, T("ACTIVE_ROUTE"), TextRole.HudLabel, Aqua);
        if (Flight.LocalGuidance || Flight.Route.FirstOrDefault()?.Phase == StationLeg.Depart)
            Styled(697, 136, Id(Flight.Origin) + "   →", TextRole.Telemetry, Soft, 506, HorizontalAlignment.Right);
        Text(DetailX, 182, FlightEndpoint, 30, White, true, DetailWidth);
        string status = Flight.Review ? T("REVIEW") : Leg(Flight.Leg);
        Text(DetailX, 223, status + "   ·   " + T(Flight.Automatic ? "AUTO" : "MANUAL"), 19, Aqua, true, DetailWidth);
        if (Flight.LocalGuidance && Flight.ArrivalEstimate is { } eta)
            Text(DetailX, 268, T("EDIT_ETA") + "   " + Clock((eta - Flight.Tick) / (double)Flight.Rate), 19, White);
        float y = 266;
        long start = Flight.Review ? Flight.Route[Flight.ArcIndex].Start : Flight.Tick;
        for (int i = Flight.ArcIndex; i < Flight.Route.Length; i++)
        {
            var arc = Flight.Route[i];
            bool review = Flight.ReviewCapture && (arc.Phase == StationLeg.Correction || arc.Phase == StationLeg.Capture && !Flight.SurfaceDestination);
            Text(534, y, PhaseName(arc.Phase, Flight.SurfaceDestination, i == Flight.Route.Length - 1), 17, i == Flight.ArcIndex ? Aqua : White, false, 410);
            if (!Flight.ManualRoute) Styled(962, y, "+" + Clock((arc.End - start) / (double)Flight.Rate), TextRole.Telemetry, Soft, 235, HorizontalAlignment.Right);
            DrawCircle(new(518, y - 6), 4, i == Flight.ArcIndex ? Aqua : Soft);
            y += 30;
            if (review) { Text(534, y, T("REVIEW"), 17, Warn); break; }
        }
        if (Flight.Review)
            Text(DetailX, 511, KeyLabel("ui.back", "REVIEW"), 17, Aqua);
        else if (Flight.Orbit == null && !Flight.SurfaceDestination)
            Text(DetailX, 511, T(Flight.Target == Flight.Closed ? "ROUTE_CLOSED" :
                Flight.StopBeforeDocking || Flight.Leg == StationLeg.Hold ? "STOP" : "DIRECT"), 17, Soft, false, DetailWidth);
        Text(DetailX, 558, T(Flight.CanDivert ? "CAN_REDIRECT" : "LOCKED"), 17, Soft, false, DetailWidth);
        if (Scene.Notice != null) Text(DetailX, 589, T(Scene.Notice), 16, Warn, false, DetailWidth);
        else if (Flight.CanCancelRoute)
            Text(DetailX, 589, T(Scene.TimeControl == TimeMode.Manual ? "CANCEL_MANUAL" : "CANCEL_EFFECT"), 16, Warn, false, DetailWidth);
    }

    private void PreviewPanel()
    {
        Panel(90, 43, 1100, 634);
        Text(130, 102, T("PREVIEW"), 28, White, true, 430);
        ButtonAt(958, 70, 190, KeyLabel("ui.back", "BACK"), () => Scene.Dispatch("ui.back"));
        Line(130, 129, 1148, 129, Frame);
        Styled(130, 158, FlightLocation, TextRole.Telemetry, Soft, 445);
        Text(130, 193, PlaceName(Scene.Place!) + "   ·   " + Intent(Scene.Purpose), 21, White, true, 445);
        Styled(130, 228, T("ENDPOINT"), TextRole.HudLabel, Aqua);
        string destination = Scene.LandingBody is { } id ? LandingName(id) : Scene.DraftOrbit is { } orbit ? OrbitLabel(orbit) + "   ·   " + FormatRange(orbit.Altitude) :
            Scene.Plan?.Destination is { } port ? Id(port) : Station(Scene.DraftStation!);
        Text(130, 255, destination, 20, Aqua, true, 445);
        float row = 287;
        foreach (var field in Scene.Parameters().Where(f => f is not (PlanField.Berth or PlanField.Station or PlanField.Orbit)))
        {
            Text(130, row, ParameterLabel(field, true), 17, White, false, 445);
            row += 27;
        }
        if (Scene.DraftOrbit != null)
            Text(130, row, OrbitData(Scene.Place!.Body!), 16, Soft, false, 444);
        if (Flight.Attached != null) Text(130, 515, T("AUTO_RELEASE"), 16, Warn, true, 445);
        else if (Flight.ReturnPort != null) Text(130, 515, T("DIVERT_EFFECT"), 16, Warn, true, 445);
        Line(591, 155, 591, 554, Frame);
        if (Scene.Plan is { } plan)
        {
            float pitch = Math.Min(38, 372f / plan.Events.Length);
            int i = 0;
            foreach (var step in plan.Events)
            {
                float y = 172 + pitch * i++;
                DrawCircle(new(623, y - 6), 4, Aqua);
                if (i < plan.Events.Length) Line(623, y, 623, y + pitch - 12, Frame, 2);
                Styled(643, y, PhaseName(step.Leg, Scene.LandingBody != null, i == plan.Events.Length - 1), TextRole.Body, White, 340);
                Styled(988, y, "+" + Clock((step.Tick - plan.DepartureTick) / (double)Flight.Rate), TextRole.Telemetry, Soft, 160, HorizontalAlignment.Right);
            }
            Styled(130, 553, "Δv    " + (plan.DeltaV >= 10000 ? Number(plan.DeltaV / 1000, 1) + " km/s" : Number(plan.DeltaV, 1) + " m/s"), TextRole.Telemetry, Aqua, 444);
            ButtonAt(610, 588, 538, KeyLabel("nav.commit", "CONFIRM_FLIGHT"), () => Scene.Dispatch("nav.commit"), true, 48);
        }
        else Text(620, 189, T("COMPUTING"), 21, Soft);
        Text(130, 619, T(Scene.Paused ? "PAUSED" : "READY_LIVE"), 16, Soft, true, 440);
    }

    // A north-up atlas thumbnail with a fixed key light for comparison, even on the night side.
    private string? _globeId;
    private ImageTexture? _globe;

    private void DrawBody(CatalogBody body)
    {
        if (_globeId != body.Id)
        {
            _globeId = body.Id;
            var map = PlanetMaps.Get(body.Instrument).Pixels;
            var terrain = PlanetRelief.For(body.Instrument);
            using var image = Image.CreateEmpty(224, 224, false, Image.Format.Rgba8);
            var light = new Vector3(-.72f, -.55f, .43f).Normalized();
            for (int y = 0; y < 224; y++)
                for (int x = 0; x < 224; x++)
                {
                    float u = (x - 111.5f) / 111, v = (y - 111.5f) / 111;
                    float r = u * u + v * v;
                    if (r >= 1) continue;
                    float z = MathF.Sqrt(1 - r);
                    float longitude = MathF.Atan2(u, z) / MathF.Tau + .5f;
                    float latitude = MathF.Asin(v) / MathF.PI + .5f;
                    var tint = map.GetPixel((int)(longitude * map.GetWidth()), (int)(latitude * map.GetHeight()));
                    var normal = new Vector3(u, v, z);
                    if (terrain != null)
                    {
                        var slope = terrain.Slope((int)(longitude * PlanetRelief.Width), (int)(latitude * PlanetRelief.Height));
                        var east = new Vector3(z, 0, -u).Normalized();
                        normal = (normal - east * (float)slope.East - normal.Cross(east) * (float)slope.South).Normalized();
                    }
                    float value = body.Instrument == "sun" ? 1 : .38f + .78f * Math.Max(0, light.Dot(normal));
                    image.SetPixel(x, y, new Color(tint * value, Math.Min(1, z * 9)));
                }
            image.GenerateMipmaps();
            _globe?.Dispose();
            _globe = ImageTexture.CreateFromImage(image);
        }
        DrawTextureRect(_globe, new(1087, 106, 125, 125), false);
    }
}
