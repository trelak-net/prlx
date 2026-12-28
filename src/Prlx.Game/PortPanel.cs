// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

public partial class SessionScene
{
    internal Berth[] Ports { get; private set; } = [];

    private void DockingRequest()
    {
        Ports = Flight.NearbyPorts();
        if (Ports.Length == 0) { Notice = "PORT_OUTOFRANGE"; return; }
        Open(Screen.Ports);
        Choice = Math.Max(0, Array.IndexOf(Ports, Flight.Reserved ?? Flight.Origin));
    }

    private void PortAction(string id)
    {
        Notice = null;
        var port = Ports[Choice];
        switch (id)
        {
            case "ui.previous": Choice = (Choice + Ports.Length - 1) % Ports.Length; break;
            case "ui.next": Choice = (Choice + 1) % Ports.Length; break;
            case "dock.close":
            case "dock.traffic":
                bool reserved = Flight.Reserved == port;
                bool changed = id == "dock.close" ? Flight.ChangeClearance(port) :
                    Flight.ToggleTraffic(port);
                if (!changed) Notice = id == "dock.traffic" && Flight.Closed != port ? "PORT_TRAFFIC_BUSY" : "UNAVAILABLE";
                else if (reserved) Notice = "PORT_WITHDRAWN";
                break;
            case "ui.activate":
                if (Flight.Reserved == port)
                {
                    if (Flight.CancelRoute()) { Back(); Notice = "PORT_CANCEL"; }
                    break;
                }
                var answer = Flight.RequestDocking(port);
                if (answer != PortStatus.Reserved) { Notice = PortMessage(answer); break; }
                Back();
                SetFlightSpeed(1);
                _budget = 0;
                _draft = null;
                break;
        }
    }

    internal static string PortMessage(PortStatus status) => "PORT_" + status.ToString().ToUpperInvariant();
}

internal partial class SessionPanel
{
    private void DockingPorts()
    {
        Panel(170, 35, 940, 650);
        var selected = Scene.Ports[Scene.Choice];
        Styled(202, 83, Station(selected.StationId), TextRole.PanelTitle, White, 640);
        ButtonAt(865, 53, 215, KeyLabel("ui.back", "CLOSE"), () => Scene.Dispatch("ui.back"));
        Text(202, 115, T("PORT_RULES"), 16, Soft, false, 875);
        for (int i = 0; i < Scene.Ports.Length; i++)
        {
            var port = Scene.Ports[i];
            int row = i;
            float y = 131 + i * 30;
            bool current = i == Scene.Choice;
            var state = Flight.CheckPort(port);
            Rect2 area = new(202, y, 876, 29);
            DrawRect(area, current ? TravelBox : TravelBg);
            if (current) DrawRect(area, Aqua, false);
            var color = state is PortStatus.Available or PortStatus.Reserved ? current ? Aqua : White : Warn;
            Text(216, y + 21, port.Code, 16, color, true);
            var status = Flight.TrafficAt(port)?.Phase switch
            {
                TrafficPhase.Arriving => "PORT_ARRIVING",
                TrafficPhase.Leaving => "PORT_LEAVING",
                _ => SessionScene.PortMessage(state)
            };
            Text(355, y + 21, T(status), 16, color, false, 485);
            Text(868, y + 21, FormatRange(Flight.RangeTo(port)), 16, color, true, 183, HorizontalAlignment.Right);
            _buttons.Add((area, () => Scene.SelectRow(row, false)));
        }
        if (Scene.Notice != null) Text(202, 579, T(Scene.Notice), 16, Warn, false, 875);
        ButtonAt(202, 596, 244, KeyLabel("dock.close", selected == Flight.Closed ? "REOPEN" : "CLOSE_PORT"),
            () => Scene.Dispatch("dock.close"));
        ButtonAt(455, 596, 244, KeyLabel("dock.traffic", Flight.IsOccupied(selected) ? "PORT_VACATE" : "PORT_OCCUPY"),
            () => Scene.Dispatch("dock.traffic"));
        ButtonAt(708, 596, 370, KeyLabel("ui.activate", selected == Flight.Reserved ? "PORT_RELEASE" : "KEY_DOCK_REQUEST"),
            () => Scene.Dispatch("ui.activate"), true);
        Text(202, 663, Pair("ui.previous", "ui.next") + "   " + T("BERTH") + "     " + KeyLabel("pilot.assist", "ENABLE_AUTO"), 15, Soft);
    }
}
