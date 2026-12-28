// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

internal partial class SessionPanel
{
    private static readonly Color Snow = new("f4faff"), Muted = new("d2e3f0"), Accent = new("68fbe6"),
        Amber = new("ffca79"), Shadow = new("031019e0");
    private const float Margin = 32, RightEdge = 1280 - Margin, Bottom = 694, Step = 21;
    private static Font Digits => Typography.For(TextRole.Telemetry).Font;
    private static Font Labels => Typography.For(TextRole.HudLabel).Font;

    private static float Width(string text, Font? font = null, int size = 14) =>
        (font ?? Typography.SemiBold).GetStringSize(text, fontSize: size).X;

    private static string Fit(string text, float width, Font? font = null, int size = 14)
    {
        if (Width(text, font, size) <= width) return text;
        int n = text.Length;
        while (n > 0 && Width(text[..n] + "…", font, size) > width) n--;
        return text[..n] + "…";
    }

    private float Glyphs(float x, float y, string text, Font font, int size, Color ink, bool rightAlign = false)
    {
        float width = Width(text, font, size);
        Vector2 start = new(rightAlign ? x - width : x, y);
        DrawStringOutline(font, start, text, fontSize: size, size: 2, modulate: Shadow);
        DrawString(font, start, text, fontSize: size, modulate: ink);
        return start.X + width;
    }

    private float LabelAt(float x, float y, string text, Color ink, bool rightAlign = false) =>
        Glyphs(x, y, text, Typography.SemiBold, 14, ink, rightAlign);

    private float Mono(float x, float y, string text, Color ink, bool rightAlign = false) =>
        Glyphs(x, y, text, Digits, 14, ink, rightAlign);

    private float Caption(float x, float y, string text, Color ink, float width = 680) =>
        Glyphs(x, y, Fit(text.ToUpper(Culture), width, Labels, 12), Labels, 12, ink);

    private float Value(float right, float y, string value, string unit)
    {
        Mono(right, y, value, Snow, true);
        return Glyphs(right + (unit == "°" ? 1 : 5), y, unit, Digits, 12, Muted);
    }

    private void Metric(float x, string label, double number, string unit, int digits = 2, float field = 58)
    {
        Caption(x, Bottom - Step, T(label), Muted);
        Value(x + field, Bottom, double.IsFinite(number) ? Number(number, digits) : "—", unit);
    }

    internal static string ElapsedFlight(FlightSession flight)
    {
        long seconds = flight.Tick / flight.Rate;
        return FormattableString.Invariant($"{seconds / 3600}h{seconds / 60 % 60:00}'{seconds % 60:00}\"");
    }

    private void Hud()
    {
        _hints.Clear();
        _rows.Clear();
        if (!HasTask) CameraReadout();
        bool paused = Scene.Paused && !Flight.Failed && !Flight.EndOfData;
        if (!paused && !HasTask && Scene.Camera == 2)
            Reticle();
        if (HasTask)
        {
            if (Scene.View.Marker is { X: > 54 and < 1240, Y: > 94 and < 610 } p && Flight.Lock == LockStep.Outside)
                DrawArc(p, 10, 0, Mathf.Tau, 32, Flight.ReadyForTask ? Snow : Accent, 2, true);
        }
        else PortMarker(paused);
        ManualMotion? manual = Flight.CanStabilize && !Flight.Automatic ? Flight.Motion : null;
        FlightReadings(manual);
        FlightHints(manual);
        if (paused)
        {
            const int size = 30;
            string text = T("PAUSED");
            var font = Typography.SemiBold;
            Glyphs(Center.X - Width(text, font, size) / 2, Center.Y + (font.GetAscent(size) - font.GetDescent(size)) / 2,
                text, font, size, Amber);
        }
        HudMenu();
        Mono(RightEdge, 27, Flight.StoryTime.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture), Snow, true);
        Mono(RightEdge, 49, ElapsedFlight(Flight), Muted, true);
        if (Scene.Speed == 1) return;
        string multiplier = "×" + Scene.Speed;
        Color tint = Scene.Running ? Accent : Amber;
        Mono(RightEdge, 71, multiplier, tint, true);
        Vector2 center = new(RightEdge - Width(multiplier, Digits) - 17, 66);
        DrawCircle(center, 7, tint, false, 1.6f, true);
        DrawLine(center, center + new Vector2(3, -4), tint, 1.6f, true);
        DrawLine(center + new Vector2(-2, -10), center + new Vector2(2, -10), tint, 2);
        DrawLine(center + new Vector2(5, -5), center + new Vector2(7, -7), tint, 2);
    }

    private void CameraReadout()
    {
        int camera = Scene.Camera;
        if (camera == 1) Canopy();
        string ship = Flight.Profile == null ? FlightSession.VehicleId : Flight.Hull.ToString();
        string source = camera switch
        {
            1 or 2 => ship + " · " + T("CAM" + camera),
            3 or 4 or 5 => T("VIRTUAL"),
            7 => "Atlas A · OPT-01",
            _ => ship + " · " + T("MOUNT_" + Scene.View.Mount)
        };
        string subject = camera switch
        {
            1 => T("AHEAD"),
            2 => T("DOCK_AXIS"),
            3 when Scene.View.ViewedStation is { } station => Station(station),
            3 when Flight.AtGate || Flight.InTransit => T("K27"),
            4 when Flight.Leg == StationLeg.Locking => Id(Flight.Target),
            5 => NameOf(Flight.FarSide ? World.Far : World.Moon),
            7 => NameOf("earth"),
            _ => ship
        };
        int nextLine = Flight.HasFlightTarget ? 63 : 42;
        if (camera == 7)
        {
            DrawRect(new Rect2(0, 0, 1280, 720), Colors.Black);
            if (Scene.Images.Last is { } image)
            {
                source = image.Instrument;
                subject = NameOf(image.Target);
                if (Scene.View.Plate is { } plate) DrawTextureRect(plate, new Rect2(0, 0, 1280, 720), false);
                string Time(long ticks) => Clock(ticks / (double)Flight.Rate);
                Caption(398, nextLine, T("EXPOSED") + " " + Time(image.Acquisition) + "   " +
                    T("RECEIVED") + " " + Time(image.Receipt) + "   " + T("AGE") + " " + Time(Flight.Tick - image.Acquisition), Snow);
                nextLine += 21;
            }
            if (Scene.Images.Pending) Caption(398, nextLine, T("AWAIT_IMAGE"), Amber);
            else if (Scene.Images.Last == null) Caption(398, nextLine, T("UNAVAILABLE"), Amber);
        }
        Caption(398, 21, T("IMAGE_SOURCE") + "  " + source + "     /     " + T("SUBJECT") + "  " + subject, Snow);
        if (Flight.HasFlightTarget)
        {
            string destination = Flight.Orbit is { } orbit ? OrbitName(orbit) :
                Flight.SurfaceDestination ? LandingName(Flight.Target.StationId) : Id(Flight.Target);
            Caption(398, 42, T("FLIGHT_TARGET") + "  " + destination, Accent);
        }
        if (camera == 8 && _open == Group.Cameras) Caption(398, nextLine, T("AIM_HINT"), Muted);
    }

    private void PortMarker(bool paused)
    {
        if (Flight.SurfaceDestination || Flight.Cycling || Flight.FreeFlight || Flight.Orbit != null || Flight.Attached != null || Flight.OnSite || Flight.Failed || Flight.InTransit ||
            Scene.Camera is 5 or 7 || Scene.Camera == 3 && Scene.View.ViewedStation != Flight.Target.StationId ||
            Flight.Distance <= 5 || Scene.View.Marker is not { X: > 26 and < 1254, Y: > 22 and < 590 } p) return;
        if (p.X < 400 && p.Y < (_open == null ? 68 : 500) || p.X < 56 && p.Y < 286) return;
        if (paused && Math.Abs(p.X - Center.X) < 80 && Math.Abs(p.Y - Center.Y) < 54) return;

        DrawCircle(p, 14, Shadow, false, 4, true);
        DrawCircle(p, 14, Accent, false, 1.5f, true);
        var pose = Flight.PortAt(Flight.Target, Flight.Seconds);
        // Keep the model's own berth number legible at close range.
        if (Scene.View.Project(pose.Point + pose.Up) is { } up && up.DistanceTo(p) > 5) return;
        Mono(p.X - Width(Flight.Target.Code, Digits) / 2, p.Y + 33, Flight.Target.Code, Accent);
    }

    private string Location(Berth berth) => berth.StationId switch
    {
        EarthStations.A => "Atlas A",
        EarthStations.B => "Zenith B",
        _ => Station(berth.StationId)
    };

    private void Port(Berth berth, float y)
    {
        float end = LabelAt(Margin, y, Location(berth), Snow);
        Mono(end + 9, y, "/ " + berth.Code, Muted);
    }

    private string MotionReference(ManualMotion motion) => motion.Station switch
    {
        EarthStations.A => T("A"),
        EarthStations.B => T("B"),
        null => T("FREE_FRAME"),
        var id => Station(id)
    };

    private string ControlMode => T(Flight.Stabilizing ? "STOPPING" : Flight.FlightAssist ? "DAMPING" : "MANUAL");
    private Color ModeColor => Flight.Stabilizing || Flight.FlightAssist ? Accent : Muted;
    private static double ForwardSpeed(ManualMotion motion) => Math.Abs(motion.Velocity.Z) < .005 ? 0 : -motion.Velocity.Z;

    private void FlightReadings(ManualMotion? manual)
    {
        if (Flight.Cycling && Flight.Connected is { } dock)
        {
            var pose = Flight.Mechanism;
            Caption(Margin, Bottom - Step, Leg(Flight.Leg), Accent);
            Port(dock, Bottom);
            Metric(350, "LATCHES", Math.Min(1, pose.Grip / .76) * 100, "%", 0);
            Metric(466, "GAP", pose.Gap * 1000, "mm", 0);
            Metric(584, "HATCH", pose.Hatch * 100, "%", 0);
            return;
        }
        if (HasTask)
        {
            string target = Flight.Returning ? "HATCH" : Flight.Control == Activity.Walk ? "SAMPLE" : "THRUSTER";
            Caption(Margin, Bottom - Step, T(Flight.Assist ? "ASSIST" : "MANUAL"), Flight.Assist ? Accent : Muted);
            FieldReadout();
            float end = LabelAt(Margin, Bottom, Flight.Equipment == null ? T(target) : T("FIELD_DEVICE"), Snow);
            float unit = Value(end + 68, Bottom, Number(Flight.TaskDistance), "m");
            Metric(unit + 28, "DRIFT", Flight.Pilot.Velocity.Length, "m/s");
            if (!Flight.Returning && Flight.Lock == LockStep.Outside)
            {
                Caption(377, Bottom - Step, Shortcut("suit.return") + " / " + T("HATCH"), Muted);
                Value(445, Bottom, Number((Flight.HatchPoint - Flight.Pilot.Position).Length), "m");
            }
            return;
        }
        else if (Flight.Cargo is { } cargo)
        {
            float end = LabelAt(Margin, Bottom, T("CARGO"), Snow);
            Value(end + 66, Bottom, Number(cargo.Fraction * 100, 1), "%");
        }
        else if (Flight.Attached is { } berth)
        {
            Port(berth, Bottom);
            if (Scene.Camera is 1 or 2)
                Metric(350, "LATCHES", Math.Min(1, Flight.Mechanism.Grip / .76) * 100, "%", 0);
            if (Flight.DepartureTick is { } due)
            {
                float end = LabelAt(Margin, Bottom - Step, Id(Flight.Target), Muted);
                Mono(end + 10, Bottom - Step, "−" + Clock((due - Flight.Tick) / (double)Flight.Rate), Accent);
            }
        }
        else if (Flight.Landed)
            LabelAt(Margin, Bottom, NameOf(Flight.Target.StationId), Snow);
        else if (Flight.FreeFlight)
        {
            Caption(Margin, Bottom - Step, T("COAST"), Accent);
            if (manual is { } motion)
            {
                LabelAt(Margin, Bottom, ControlMode, ModeColor);
                Caption(235, Bottom - Step, T("MOTION_REFERENCE"), Muted);
                LabelAt(235, Bottom, Fit(MotionReference(motion), 275), Snow);
                Metric(530, "LONGITUDINAL", ForwardSpeed(motion), "m/s", field: 90);
                Metric(746, "DRIFT", motion.Velocity.Length, "m/s", field: 78);
                Metric(920, "SPIN", motion.AngularRate.Length * (180 / Math.PI), "°/s", field: 78);
            }
        }
        else if (Flight.Review)
            OrbitReview();
        else if (Flight.Orbiting && Flight.Orbit?.Region is { } region)
        {
            Caption(Margin, Bottom - Step, T(region.Probe == null ? "MAINTAINED_TRACK" : "PROBE_APPROACH"), Accent);
            LabelAt(Margin, Bottom, RegionName(region), Snow);
        }
        else if (Flight.Orbiting)
        {
            var orbit = Flight.Orbit!;
            Caption(Margin, Bottom - Step, T("MAINTAIN_ORBIT"), Accent);
            float end = LabelAt(Margin, Bottom, NameOf(orbit.BodyId), Snow);
            string[] parts = FormatRange(orbit.Altitude).Split(' ');
            Value(end + 12 + Width(parts[0], Digits), Bottom, parts[0], parts[1]);
        }
        else if (Flight.OnSite && (Flight.Landing || Flight.Leg == StationLeg.Ascent))
        {
            var speed = Flight.SurfaceSpeed;
            string phase = Flight.ManualRoute ? T("SURFACE_SITE") : !Flight.Landing ? Leg(Flight.Leg) :
                T(Flight.ArcIndex == Flight.Route.Length - 1 ? "FINAL_DESCENT" :
                    Flight.Leg == StationLeg.Landing ? "SURFACE_BRAKE" : "DEORBIT");
            float end = LabelAt(Margin, Bottom - 2 * Step, NameOf(Flight.Target.StationId) + " / " + phase, Snow);
            if (Flight.ManualRoute) LabelAt(end + 16, Bottom - 2 * Step, T("MANUAL"), Accent);
            else if (Flight.Landing)
            {
                end = LabelAt(end + 16, Bottom - 2 * Step, T("AUTO"), Accent);
                Mono(end + 12, Bottom - 2 * Step, "−" + Clock(Math.Ceiling(Flight.UntilTouchdown / (double)Flight.Rate)), Accent);
            }
            Metric(Margin, "ALT", Flight.SurfaceHeight, "m", 1, 100);
            Metric(180, "VERTICAL", speed.Vertical, "m/s", 2, 91);
            Metric(337, "GROUND_SPEED", speed.Horizontal, "m/s", 2, 91);
            if (Flight.Landing && (Flight.ManualRoute || Flight.ArcIndex == Flight.Route.Length - 1))
                Metric(510, "GEAR_GAP", Math.Max(0, Flight.GearClearance), "m", 2, 75);
            if (Flight.Target.StationId == World.Mars && Flight.DynamicPressure > 0)
            {
                Metric(670, "PRESSURE", Flight.DynamicPressure, "Pa", 1, 75);
                Metric(815, "HEAT", Flight.HeatFlux / 1000, "kW/m²", 1, 75);
            }
        }
        else if (Flight.Orbit == null && !Flight.Powered &&
            (!Flight.Automatic || Flight.Leg is StationLeg.Approach or StationLeg.Hold || Flight.Failed || Flight.ApproachAlarm != ContactResult.Captured))
            DockingReadings();
        else
        {
            if (Flight.Orbit is { } target) LabelAt(Margin, Bottom, OrbitName(target), Snow);
            else if (Flight.SurfaceDestination) LabelAt(Margin, Bottom, LandingName(Flight.Target.StationId), Snow);
            else Port(Flight.Target, Bottom);
            float end = Caption(Margin, Bottom - Step, Leg(Flight.Leg), Accent);
            if (Flight.ManualRoute) LabelAt(end + 12, Bottom - Step, T("MANUAL"), Accent);
            else if (Flight.Powered) Mono(end + 12, Bottom - Step, "−" + Clock(Flight.UntilEvent / (double)Flight.Rate), Snow);
            string[] range = (Flight.SurfaceDestination ? FormatRange(Flight.SurfaceHeight) : Flight.Orbit == null ? Range : OrbitRange(Flight.Orbit)).Split(' ');
            Caption(455, Bottom - Step, T("RANGE"), Muted);
            Value(545, Bottom, range[0], range[1]);
        }
        if (Scene.Relative && !Flight.SurfaceDestination && Flight.Orbit == null && !HasTask && Flight.Attached == null && !Flight.OnSite && !Flight.Review)
        {
            double speed = (Flight.InTargetFrame.Velocity - Flight.PortAt(Flight.Target, Flight.Seconds).Velocity).Length;
            Metric(Flight.FreeFlight ? 1100 : 690, "SPEED", speed, "m/s", 2, 90);
        }
    }

    private void OrbitReview()
    {
        var end = LabelAt(Margin, Bottom - 2 * Step, T("REVIEW") + " / " + NameOf(Flight.Target.StationId), Accent);
        Value(end + 85, Bottom - 2 * Step, Number(Flight.OrbitHeight / 1000, 1), "km");
        if (Flight.SurfaceDestination)
            LabelAt(Margin, Bottom - Step, LandingOrbit(Flight.Target.StationId, Scene.Proposed), Muted);
        else
        {
            end = Caption(Margin, Bottom - Step, T("HEIGHT"), Muted);
            Value(end + 60, Bottom - Step, "+" + Scene.Proposed, "km");
        }
        float x = Margin;
        foreach (var action in Scene.Operations())
            if (action.Id is "orbit.raise" or "orbit.lower" or "ui.back" && HudContext == null)
                x = Hint(x, Bottom, action) + 24;
    }

    private void DockingReadings()
    {
        var r = Flight.LastContact?.Readings ?? Flight.Approach;
        Port(Flight.Target, Bottom - 2 * Step);
        if (Flight.RequestedDocking)
            Mono(350, Bottom - 2 * Step, "X " + Number(r.X, 3, true) + "    Y " + Number(r.Y, 3, true) + " m", Accent);
        Metric(Margin, "GAP", r.Gap, "m", field: 78);
        Metric(144, "CLOSING", r.Closing, "m/s", field: 75);
        // A stationary hold has zero closing speed. Check alignment against the same
        // contact limits without asking the simulation to accept a stationary capture.
        if (Flight.Leg == StationLeg.Hold && Flight.Automatic && _open != Group.Operations &&
            Flight.ApproachAlarm == ContactResult.Captured && Math.Abs(r.Closing) <= Flight.Limits.Closing &&
            Flight.Limits.Check(r with { Closing = Flight.Limits.Closing }) == ContactResult.Captured) return;
        Metric(263, "LATERAL", r.Lateral, "m", field: 78);
        Metric(380, "DRIFT", r.Drift, "m/s", field: 67);
        Metric(494, "AXIS", r.Axis, "°");
        Metric(584, "ROLL", r.Roll, "°");
    }

    private IEnumerable<HudAction> PrimaryActions()
    {
        if (HudContext != null || Flight.Failed && !Flight.CanSeparate || Flight.EndOfData || Scene.Paused && !Flight.Review) yield break;
        var primary = Scene.Operations().Where(a => a.Primary).ToLookup(a => a.Id);
        foreach (var group in primary.Take(2))
            yield return group.Count() > 1 ? new(group.Key, "INTERACT_CHOICE", true) : group.First();
    }

    private float HintWidth(HudAction action) => Width(Shortcut(action.Id), Digits) + 9 + Width(ActionLabel(action));

    private float Hint(float x, float y, HudAction action)
    {
        float last = Mono(x, y, Shortcut(action.Id), Accent);
        Rect2 area = new(x - 5, y - 17, HintWidth(action) + 10, 23);
        _hints.Add((area, action));
        last = LabelAt(last + 9, y, ActionLabel(action), !_keyboard && _open == null && area.HasPoint(_pointer) ? Accent : Snow);
        return last;
    }

    private void FlightHints(ManualMotion? manual)
    {
        float x = RightEdge, y = Flight.FreeFlight ? Bottom - 2 * Step : Bottom;
        foreach (var action in PrimaryActions().Reverse())
        {
            float width = HintWidth(action);
            if (x - width < 870) { x = RightEdge; y -= Step + 4; }
            Hint(x - width, y, action);
            x -= width + 24;
        }
        if (x < RightEdge) y -= Step;
        void Status(string text, Color color)
        {
            if (RightEdge - Width(text) < 870) y = Math.Min(y, Bottom - 3 * Step);
            LabelAt(RightEdge, y, text, color, true);
            y -= Step;
        }

        if (HudContext != null && Scene.Running) Status(T("HUD_LIVE"), Accent);
        if (Flight.ManualRoute && Flight.Landing)
        {
            var surface = Flight.SurfaceMotion;
            Color color = Flight.GearClearance < 25 && !Flight.SafeLandingMotion ? Fault : Muted;
            Status(T("DRIFT_AXES") + "  " + Number(-surface.Drift.Z, 2, true) + " / " + Number(surface.Drift.X, 2, true) + " m/s", color);
            Status(T("TILT") + "  " + Number(surface.Tilt / Frames.Degrees, 1) + "°    " +
                T("SPIN") + "  " + Number(surface.Spin / Frames.Degrees, 1) + "°/s", color);
        }
        if (manual is { } motion)
        {
            if (!Flight.FreeFlight)
            {
                Status(ControlMode, ModeColor);
                Status(T("MOTION_REFERENCE") + " · " + MotionReference(motion), Muted);
                Status(T("LONGITUDINAL") + "  " + Number(ForwardSpeed(motion), 2) + " m/s", Snow);
            }
            if (Flight.ForwardHeld) Status(Shortcut("axis.forward") + "  " + T("FORWARD_HOLD"), Amber);
            else if (Flight.ReverseHeld) Status(Shortcut("axis.backward") + "  " + T("REVERSE_HOLD"), Amber);
        }
        else if (!Flight.Cycling && !Flight.Failed && !Flight.Review && Flight.Attached == null && Flight.Orbit == null &&
            !Flight.Powered && !Flight.Landed && !HasTask)
            Status(T(!Flight.Automatic ? "MANUAL" : Flight.Leg == StationLeg.Hold ? "HOLDING" : "AUTO"), Muted);
        if (Scene.Camera == 5 && !HasTask && Scene.View.MoonHidden && !Flight.FarSide)
        {
            Status(T("HIDDEN"), Snow);
            if (Scene.View.MoonClearAt is { } time)
                Status(T("CLEAR") + "  " + Clock(Math.Ceiling(time - Flight.Seconds)), Accent);
        }
        if (Scene.Notice != null) Status(T(Scene.Notice), Amber);
        else if (Scene.Sound.Alert == "UPCOMING" && Flight.Powered) Status(T("UPCOMING"), Amber);
        if (Flight.EndOfData) Status(T("END"), Amber);
        if (Flight.RequestedDocking) Status(T("PORT_GRANTED") + " · " + Flight.Target.Code, Accent);
        if (Flight.Failed) Status(Leg(Flight.Leg) + (Flight.CanSeparate ? "" : " · " + T("RETRY")), Fault);
        if (Flight.ApproachAlarm.HasFlag(ContactResult.NotCleared)) Status(T("PORT_DENIED"), Fault);
        if (Flight.IsOccupied(Flight.Target) && Flight.Connected == null) Status(T("PORT_OCCUPIED"), Fault);
        if (Flight.Orbit == null && !Flight.SurfaceDestination && Flight.Closed == Flight.Target) Status(T("CLOSED"), Fault);
        if (Flight.HeatFlux > .8 * Atmosphere.FluxLimit)
            Status(T("HEAT") + "  " + Number(Flight.HeatFlux / 1000, 1) + " / " + Number(Atmosphere.FluxLimit / 1000, 1) + " kW/m²", Fault);
        if (Flight.OnSite && !Flight.Landed && Flight.DynamicPressure > Atmosphere.PressureLimit)
            Status(T("PRESSURE") + "  " + Number(Flight.DynamicPressure, 1) + " / " + Number(Atmosphere.PressureLimit, 1) + " Pa", Fault);
        if (Flight.ApproachAlarm != ContactResult.Captured) DockingWarnings(y);
    }

    private void DockingWarnings(float y)
    {
        var flags = Flight.ApproachAlarm;
        var r = Flight.LastContact?.Readings ?? Flight.Approach;
        var limits = Flight.Limits;
        var crossing = r;
        if (!Flight.Failed && r.Closing > 0)
        {
            double seconds = (r.Gap - Flight.ContactGap) / r.Closing;
            crossing = r with { X = r.X + r.Vx * seconds, Y = r.Y + r.Vy * seconds };
        }

        void WarnIf(ContactResult flag, string message, double value, double limit, string unit)
        {
            if ((flags & flag) == 0) return;
            string reading = (double.IsFinite(value) ? Number(value) : "—") + " / " + Number(limit) + " " + unit;
            // Do not display two identical rounded values for an actual overshoot.
            if (value > limit && Number(value) == Number(limit)) reading = "> " + Number(limit) + " " + unit;
            float left = RightEdge - Width(reading, Digits) - 13;
            if (left - Width(T(message)) < 870) y = Math.Min(y, Bottom - 3 * Step);
            Mono(RightEdge, y, reading, Fault, true);
            LabelAt(left, y, T(message), Fault, true);
            y -= Step;
        }
        WarnIf(ContactResult.NotClosing, "NOT_CLOSING", r.Closing, 0, "m/s");
        WarnIf(ContactResult.TooFast, "TOO_FAST", r.Closing, limits.Closing, "m/s");
        WarnIf(ContactResult.Offset, Flight.Failed ? "LATERAL" : "PREDICTED_OFFSET", crossing.Lateral, limits.Lateral, "m");
        WarnIf(ContactResult.LateralSpeed, "DRIFT", r.Drift, limits.Drift, "m/s");
        WarnIf(ContactResult.Axis, "AXIS", r.Axis, limits.Axis, "°");
        WarnIf(ContactResult.Roll, "ROLL", r.Roll, limits.Roll, "°");
        WarnIf(ContactResult.Spin, "SPIN", r.Spin, limits.Spin, "°/s");
    }
}
