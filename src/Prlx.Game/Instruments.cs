// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;
using FlightMode = Prlx.Simulation.Mode;

namespace Prlx.Game;

public partial class Instruments : DockingPanel
{
    private Exercise _flight = null!;
    private FlightClock _clock = null!;
    private Snapshot _frame;
    private int _camera;
    private bool _help;
    private bool _fine;

    public void UpdateFrame(Snapshot frame, Exercise flight, FlightClock clock, int camera, bool fine, bool help)
    {
        _frame = frame;
        _flight = flight;
        _clock = clock;
        _camera = camera;
        _fine = fine;
        _help = help;
        SetReadings(frame.Measure(flight.Scenario), flight.Scenario.Limits, flight.Mode == FlightMode.Docked);
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_flight is null) return;
        if (_camera == 1) Canopy();
        if (_camera <= 2) Reticle();
        Header();
        if (_flight.Mode == FlightMode.Ready)
        {
            Panel(487, 89, 306, 40);
            Centered(115, "F7    /    " + Tr("FIELD_MENU"), 17, Aqua, true, 292);
        }
        Motion();
        Alignment();
        if (_flight.Mode == FlightMode.Approach) Thrusters(_flight.Scenario.Craft, _flight.LastCommand);
        Footer();
        if (_flight.Mode == FlightMode.Rejected) Rejection();
        if (_help) HelpPanel();
        Keycap(257, 24, 36, "F2");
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
        Identity("M1.1", _flight.Scenario.Id);
        Color color = _flight.Mode == FlightMode.Rejected ? Fault : _clock.Paused ? Warn : Aqua;
        Centered(29, Status(), 16, color, true);
        string objective = _flight.LastContact is Contact contact
            ? string.Format(Tr("CONTACT"), Number(contact.Seconds, 2), Number(contact.Readings.Closing, 3),
                Number(contact.Readings.Lateral, 3))
            : _flight.Departing ? Tr("REARM") : string.Format(Tr("MISSION"), Number(Thresholds.Closing));
        Centered(55, objective, 17, White, false, 486);
        Text(1010, 32, Tr("EARTH"), 13, Soft);
        Reading(1010, 56, 125, Number(_frame.Ship.Velocity.Length / 1000, 3), "km/s", White);
        Line(1136, 20, 1136, 54, Frame);
        long tenths = (long)(_frame.Seconds * 10);
        Text(1160, 32, "T +", 13, Soft);
        string elapsed = string.Create(Culture, $"{tenths / 600:00}:{tenths % 600 / 10.0:00.0}");
        Styled(1160, 56, elapsed, TextRole.Telemetry, White, 100);
        string? note = _clock.Paused || !_flight.Running ? null : _clock.Slow ? "SLOW" :
            _fine && !_flight.Autopilot ? "FINE" : null;
        if (note != null)
        {
            DrawRect(new(485, 84, 310, 29), Ink);
            Centered(104, Tr(note), 14, Warn, true);
        }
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
            Centered(671, "Enter   /   " + Tr("MANUAL") + "      P   /   " + Tr("AUTO_START") +
                "      F3   /   " + Tr("ATLAS") + "      F4   /   " + Tr("FREE_FLIGHT") +
                "      F6   /   " + Tr("MOON"), 17, Aqua, true, 682);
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
            string hint = _flight.Departing ? "DEPART_HINT" : Readout.Closing < 0 ? "FREE" :
                Readout.Drift > Thresholds.Drift ? "BRAKE" : Readout.X > Thresholds.Lateral ? (Readout.Gap > 0.65 ? "READY_HINT" : "HINT") :
                Violations != ContactResult.Captured ? "WARN" : "COAST";
            Centered(671, "P   /   " + Tr("AUTO_START"), 18, Aqua, true);
            Centered(699, Tr(hint), 15, White, false, 668);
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
