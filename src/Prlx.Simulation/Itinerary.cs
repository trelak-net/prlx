// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public enum ManeuverKind { Burn, Turn, Coast }
public enum ShipAxis { Forward, Aft, Left, Right, Up, Down }

/// <summary>Seconds from release or in-flight approval. Magnitude is thrust percent or degrees.</summary>
public readonly record struct Maneuver(ManeuverKind Kind, int Start, int Duration, ShipAxis Axis, int Magnitude)
{
    internal Vec3 Direction => Axis switch
    {
        ShipAxis.Forward => -Vec3.Back,
        ShipAxis.Aft => Vec3.Back,
        ShipAxis.Left => -Vec3.Right,
        ShipAxis.Right => Vec3.Right,
        ShipAxis.Up => Vec3.Up,
        _ => -Vec3.Up
    };
}

public sealed record StationStop(Berth Destination, int StaySeconds, Maneuver[] Edits);
public readonly record struct TracePoint(long Tick, StationLeg Leg, Berth Port, Body Ship,
    long? Expected, ManeuverKind? Action = null, int Index = 0, bool End = false);
public sealed class ItineraryPreview
{
    internal ItineraryPreview(StationPreview[] legs, Func<FlightSession, FlightSession?> approve) =>
        (Legs, Approve) = (Array.AsReadOnly(legs), approve);
    public IReadOnlyList<StationPreview> Legs { get; }
    internal Func<FlightSession, FlightSession?> Approve { get; }
}

public sealed partial class FlightSession
{
    public const int MaxStops = 24, MaxManeuvers = 16;
    private StationStop[] _pendingStops = [];
    private Maneuver[] _edits = [];
    private long _editEpoch;
    private int _nextEdit;
    private Rotation? _turn;
    private RouteEvent[] _forecast = [];
    private TracePoint[] _trace = [];

    public long? ArrivalEstimate => _forecast.Length > 0 && Automatic && !Blocked(Target) &&
        _forecast[^1].Tick > Tick ? _forecast[^1].Tick : null;
    public IReadOnlyList<TracePoint> History => Array.AsReadOnly(_trace);
    public StationStop[] PendingStops => _pendingStops.Select(CloneStop).ToArray();
    public Maneuver[] FutureManeuvers => _edits.Skip(_nextEdit)
        .Where(m => _editEpoch + (long)m.Start * Rate >= Tick)
        .Select(m => m with { Start = (int)Math.Ceiling((_editEpoch + (long)m.Start * Rate - Tick) / (double)Rate) }).ToArray();
    public bool CanEditStops => CanNavigate && !EndOfData && !FarSide && (Attached != null || LocalGuidance);
    private static StationStop CloneStop(StationStop stop) => stop with { Edits = [.. stop.Edits] };

    private bool ValidStop(StationStop stop)
    {
        if (stop == null || !ValidBerth(stop.Destination) || stop.Destination.StationId is World.Relay or World.Far ||
            stop.StaySeconds is < 1 or > 86400 || stop.Edits == null || stop.Edits.Length > MaxManeuvers) return false;
        int next = 0;
        foreach (var m in stop.Edits)
        {
            if (!Enum.IsDefined(m.Kind) || !Enum.IsDefined(m.Axis) || m.Start < next || m.Start > 1700 ||
                m.Duration is < 1 or > 100 || m.Magnitude is < 1 or > 100) return false;
            next = m.Start + m.Duration;
        }
        return true;
    }

    private void Trace(ManeuverKind? action = null, bool end = false)
    {
        var port = Attached ?? Target;
        long? expected = null;
        if (action.HasValue)
        {
            var m = _edits[_nextEdit];
            expected = _editEpoch + (long)(m.Start + (end ? m.Duration : 0)) * Rate;
        }
        else
            foreach (var e in _forecast)
                if (e.Leg == Leg) { expected = e.Tick; break; }
        var point = new TracePoint(Tick, Leg, port, Ship, expected, action, action == null ? 0 : _nextEdit + 1, end);
        if (_trace.Length > 0 && _trace[^1] == point) return;
        _trace = [.. _trace.AsSpan(Math.Max(0, _trace.Length - 511)), point];
        if (Attached != null || Failed) ClearEdits();
    }

    private void ClearEdits()
    {
        _forecast = [];
        _edits = [];
        _turn = null;
        _nextEdit = 0;
        _editEpoch = 0;
    }

    // Overrides own complete ticks. No autopilot correction can cancel a commanded coast or burn.
    private Command? EditedCommand(Vec3 externalTorque)
    {
        if (_nextEdit >= _edits.Length) return null;
        var m = _edits[_nextEdit];
        long start = _editEpoch + (long)m.Start * Rate;
        if (Tick < start) return null;
        if (Tick == start)
        {
            Trace(m.Kind);
            if (m.Kind == ManeuverKind.Turn)
                _turn = Ship.Attitude * Rotation.FromRadians(m.Direction * (m.Magnitude * Frames.Degrees));
        }
        return m.Kind switch
        {
            ManeuverKind.Burn => Craft.Input(m.Direction * (.01 * m.Magnitude), default, false),
            ManeuverKind.Turn => new(default, (DockingAutopilot.AlignAttitude(Ship, Craft, _turn!.Value) - externalTorque).Clamp(Craft.TorqueLimit)),
            _ => new Command()
        };
    }

    private void FinishEdit()
    {
        if (_nextEdit >= _edits.Length) return;
        var m = _edits[_nextEdit];
        if (Tick != _editEpoch + (long)(m.Start + m.Duration) * Rate) return;
        Trace(m.Kind, true);
        _nextEdit++;
        _turn = null;
    }

    private bool BeginStop(StationStop stop)
    {
        if (!CanEditStops || !ValidStop(stop) || Blocked(stop.Destination)) return false;
        if (stop.Edits.Length > 0 && (!IsEarth(stop.Destination) || Attached is { } from && !IsEarth(from))) return false;
        CancelReturn();
        ClearEdits();
        Configure(120, 100, false);
        if (Attached != null)
        {
            if (!Select(stop.Destination) || !Release(true)) return false;
        }
        else if (stop.Destination == Reserved)
        {
            if (!Automatic && !ResumeGuidance()) return false;
            RequestedDocking = StopBeforeDocking = false;
            if (Leg == StationLeg.Hold) Leg = StationLeg.Approach;
        }
        else if (!Redirect(stop.Destination, false)) return false;
        _edits = stop.Edits;
        _editEpoch = Tick + (Cycling ? CycleTicks : 0);
        return true;
    }

    private StationPreview? PredictStop(StationStop stop, CancellationToken token)
    {
        if (!BeginStop(stop)) return null;
        // A locked interval must finish before the final approach or contact.
        long until = _edits.Length == 0 ? 0 : _editEpoch + (long)(_edits[^1].Start + _edits[^1].Duration) * Rate;
        bool local = !Powered;
        _trace = [];
        Trace();
        var result = local ? LocalPreview(token) : LongPreview();
        if (result == null || Attached != stop.Destination ||
            until > 0 && result.Events.Any(e => e.Leg == StationLeg.Approach && e.Tick < until)) return null;
        return local ? result with { Boundaries = _trace } : result;
    }

    private bool InstallStop(StationStop[] stops, StationPreview first)
    {
        if (!BeginStop(stops[0])) return false;
        _forecast = [.. first.Events];
        _pendingStops = stops[1..];
        if (_pendingStops.Length > 0) ReturnPort = _pendingStops[0].Destination;
        _stay = stops[0].StaySeconds;
        Trace();
        return true;
    }

    /// <summary>Fly each leg on a private copy. Keep the approved commands separate from forecast output.</summary>
    public (ItineraryPreview? Plan, int FailedStop, RouteIssue Issue) PlanItinerary(
        IReadOnlyList<StationStop> draft, CancellationToken cancellation = default)
    {
        if (!CanEditStops || draft.Count is < 1 or > MaxStops) return (null, 1, RouteIssue.Departure);
        var source = Capture();
        var copy = CopyForPlanning();
        var steps = new StationStop[draft.Count];
        var legs = new StationPreview[draft.Count];
        for (int i = 0; i < draft.Count; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            if (!ValidStop(draft[i])) return (null, i + 1, RouteIssue.Drive);
            var stop = steps[i] = CloneStop(draft[i]);
            if (copy.Blocked(stop.Destination)) return (null, i + 1, RouteIssue.Closed);
            if (copy.PredictStop(stop, cancellation) is not { } leg)
                return (null, i + 1, copy.Issue == RouteIssue.None ? RouteIssue.Approach : copy.Issue);
            legs[i] = leg;
            if (i + 1 < draft.Count && copy.Advance((long)stop.StaySeconds * Rate) != (long)stop.StaySeconds * Rate)
                return (null, i + 1, RouteIssue.TimeLimit);
        }
        var approved = CopyForPlanning();
        if (!approved.InstallStop(steps, legs[0])) return (null, 1, RouteIssue.Departure);
        return (new(legs, current => source == current.Capture() ? approved.CopyForPlanning() : null), 0, RouteIssue.None);
    }

    public FlightSession? StartItinerary(ItineraryPreview preview) => preview.Approve(this);

    private int _stay = StopoverSeconds;
    private void DepartForNextStop()
    {
        var stops = _pendingStops;
        var first = stops[0];
        CancelReturn();
        if (Control == Activity.Cabin && Target == first.Destination &&
            CopyForPlanning().PredictStop(first, default) is { } plan && InstallStop(stops, plan))
            Record("DEPARTED");
        else Record("DELAYED");
    }

    private sealed record Schedule(StationStop[] Pending, int Stay, Maneuver[] Edits, long Epoch, int Next, Rotation? Aim,
        RouteEvent[] Forecast, TracePoint[] Trace);

    private Schedule SaveSchedule() => new(_pendingStops, _stay, _edits, _editEpoch, _nextEdit, _turn, _forecast, _trace);

    private void RestoreSchedule(Schedule? saved)
    {
        if (saved == null) return;
        if (saved.Pending.Length >= MaxStops || saved.Pending.Any(s => !ValidStop(s)) ||
            saved.Pending.Length > 0 && saved.Pending[0].Destination != ReturnPort ||
            !ValidStop(new(EarthStations.Home, saved.Stay, saved.Edits)) ||
            saved.Next < 0 || saved.Next > saved.Edits.Length || saved.Epoch < 0 || saved.Epoch > Tick + CycleTicks ||
            saved.Aim is { } aim && (!double.IsFinite(aim.Norm) || Math.Abs(aim.Norm - 1) > 1e-8) ||
            saved.Forecast.Length > 64 || saved.Forecast.Any(e => !Enum.IsDefined(e.Leg) || e.Tick < 0 || e.Tick > World.Duration * (long)Rate) ||
            saved.Trace.Length > 512 || saved.Trace.Any(e => e.Tick < 0 || e.Tick > Tick || !Enum.IsDefined(e.Leg) ||
                !ValidBerth(e.Port) || !Frames.Valid(e.Ship) || e.Action.HasValue && !Enum.IsDefined(e.Action.Value)))
            throw new InvalidDataException("Invalid itinerary.");
        if (saved.Next < saved.Edits.Length)
        {
            var m = saved.Edits[saved.Next];
            long start = saved.Epoch + (long)m.Start * Rate;
            if (Powered || !Automatic || Attached != null || Tick >= start + m.Duration * Rate ||
                saved.Aim.HasValue != (Tick > start && m.Kind == ManeuverKind.Turn))
                throw new InvalidDataException("Invalid maneuver progress.");
        }
        _pendingStops = saved.Pending;
        _stay = saved.Stay;
        _edits = saved.Edits;
        _editEpoch = saved.Epoch;
        _nextEdit = saved.Next;
        _turn = saved.Aim;
        _forecast = saved.Forecast;
        _trace = saved.Trace;
    }
}
