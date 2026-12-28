// SPDX-License-Identifier: MIT
using Prlx.Simulation;

namespace Prlx.Game;

public partial class SessionScene
{
    internal readonly record struct TimelineRow(int Stop, int Edit);
    private readonly List<StationStop> _stops = [];
    internal IReadOnlyList<StationStop> Stops => _stops;
    internal bool TraceVisible { get; private set; }
    internal int Column { get; private set; }
    internal int FailedStop { get; private set; }
    internal ItineraryPreview? SchedulePreview { get; private set; }
    private CancellationTokenSource? _scheduleCancellation;
    private Task<(ItineraryPreview? Plan, int FailedStop, RouteIssue Issue)>? _scheduleWork;
    internal TimelineRow[] TimelineRows => _stops.SelectMany((stop, index) =>
        Enumerable.Range(-1, stop.Edits.Length + 1).Select(edit => new TimelineRow(index, edit))).ToArray();

    private void OpenItinerary()
    {
        Open(Screen.Itinerary);
        _stops.Clear();
        var pending = Flight.PendingStops;
        if (Flight.DepartureTick == null || pending.Length == 0)
        {
            var destination = ActiveRoute ? Flight.Target : ProposedPort ?? Flight.Target;
            if (destination.StationId is World.Far or World.Relay || destination == Flight.Attached)
                destination = Flight.Attached == EarthStations.Outpost ? EarthStations.Home : EarthStations.Outpost;
            _stops.Add(new(destination, FlightSession.StopoverSeconds, ActiveRoute ? Flight.FutureManeuvers : []));
        }
        _stops.AddRange(pending);
        TraceVisible = !Flight.CanEditStops;
        Column = 0;
    }

    private void CancelSchedule()
    {
        _scheduleCancellation?.Cancel();
        _scheduleCancellation?.Dispose();
        _scheduleCancellation = null;
        _scheduleWork = null;
        SchedulePreview = null;
        FailedStop = 0;
    }

    private void PollSchedule()
    {
        if (Page != Screen.Itinerary || _scheduleWork is not { IsCompleted: true } work) return;
        _scheduleWork = null;
        if (!work.IsCompletedSuccessfully)
        {
            Godot.GD.PushWarning(work.Exception?.Message ?? "Cancelled itinerary.");
            Notice = "NO_ROUTE";
            return;
        }
        var result = work.Result;
        SchedulePreview = result.Plan;
        FailedStop = result.FailedStop;
        Notice = result.Plan != null ? null : result.Issue == RouteIssue.Drive ? "EDIT_INVALID" : RouteFailure(result.Issue);
    }

    internal void PickTimelineCell(int row, int field)
    {
        Choice = row;
        Column = field;
    }

    private void ItineraryAction(string id)
    {
        if (id == "edit.history" && Flight.CanEditStops)
        {
            TraceVisible = !TraceVisible;
            Choice = Column = 0;
            return;
        }
        var rows = TimelineRows;
        if (id is "ui.previous" or "ui.next")
        {
            int length = TraceVisible ? Flight.History.Count : rows.Length;
            Choice = Math.Clamp(Choice + (id == "ui.previous" ? -1 : 1), 0, Math.Max(0, length - 1));
            Column = 0;
            return;
        }
        if (TraceVisible) return;
        var (i, j) = rows[Choice];
        var stop = _stops[i];
        var edits = stop.Edits.ToList();
        if (id is "ui.focus_next" or "ui.focus_previous")
        {
            int count = j < 0 ? 3 : edits[j].Kind == ManeuverKind.Coast ? 3 : 5;
            Column = (Column + count + (id == "ui.focus_next" ? 1 : -1)) % count;
            return;
        }
        if (id == "ui.activate")
        {
            if (SchedulePreview == null) return;
            if (Flight.StartItinerary(SchedulePreview) is not { } started) { Notice = "STALE"; return; }
            Flight = started;
            _budget = 0;
            SetFlightSpeed(Flight.Powered ? 100000 : 10);
            Reset(Screen.Flight);
            return;
        }
        CancelSchedule();
        Notice = null;
        if (id == "edit.check")
        {
            var copy = Flight.CopyForPlanning();
            var draft = _stops.ToArray();
            _scheduleCancellation = new();
            var token = _scheduleCancellation.Token;
            _scheduleWork = Task.Run(() => copy.PlanItinerary(draft, token), token);
            Notice = "COMPUTING";
            return;
        }

        static int Wrap(int n, int size) => (n + size) % size;
        var port = stop.Destination;
        int direction = id == "edit.less" ? -1 : 1;
        switch (id)
        {
            case "edit.stop" when _stops.Count < FlightSession.MaxStops:
                var next = port.StationId == EarthStations.A ? EarthStations.Outpost : EarthStations.Home;
                _stops.Insert(i + 1, new(next, 600, []));
                Choice = Array.IndexOf(TimelineRows, new TimelineRow(i + 1, -1));
                Column = 0;
                return;
            case "edit.remove" when j == -1 && _stops.Count > 1:
                _stops.RemoveAt(i);
                Choice = Math.Min(Choice, TimelineRows.Length - 1);
                Column = 0;
                return;
            case "edit.remove" when j >= 0:
                edits.RemoveAt(j);
                Choice--;
                Column = 0;
                break;
            case "edit.maneuver" when edits.Count < FlightSession.MaxManeuvers:
                int start = j < 0 ? 20 : edits[j].Start + edits[j].Duration;
                edits.Insert(j + 1, new(ManeuverKind.Burn, start, 3, ShipAxis.Aft, 60));
                Choice++;
                Column = 0;
                break;
            case "edit.less" or "edit.more" when j < 0:
                if (Column == 0)
                {
                    var stations = Flight.AvailableStations.Where(x => x is not (World.Far or World.Relay)).ToArray();
                    var station = stations[Wrap(Array.IndexOf(stations, port.StationId) + direction, stations.Length)];
                    _stops[i] = stop with { Destination = new(station, 1) };
                }
                else if (Column == 1)
                {
                    var ports = Flight.Berths(port.StationId);
                    _stops[i] = stop with { Destination = ports[Wrap(Array.IndexOf(ports, port) + direction, ports.Length)] };
                }
                else _stops[i] = stop with { StaySeconds = Math.Clamp(stop.StaySeconds + direction * 60, 60, 86400) };
                return;
            case "edit.less" or "edit.more":
                var m = edits[j];
                edits[j] = Column switch
                {
                    0 => m with { Kind = (ManeuverKind)Wrap((int)m.Kind + direction, 3) },
                    1 => m with { Start = Math.Clamp(m.Start + 5 * direction, 0, 1700) },
                    2 => m with { Duration = Math.Clamp(m.Duration + direction, 1, 100) },
                    3 => m with { Axis = (ShipAxis)Wrap((int)m.Axis + direction, 6) },
                    _ => m with { Magnitude = Math.Clamp(m.Magnitude + direction * 5, 5, 100) }
                };
                break;
            default: Notice = "UNAVAILABLE"; return;
        }
        _stops[i] = stop with { Edits = edits.ToArray() };
    }
}
