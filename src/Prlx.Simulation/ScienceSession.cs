// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>A received message. The metadata string contains one character per completed integration.</summary>
public sealed record ScienceReport(int Order, ScienceResult Result, double Sent, double Received, long Tick,
    int Sequence = 0, SciencePlate? Plate = null, string? Blocker = null, string Metadata = "")
{
    public override string ToString() => $"#{Order}/{Sequence} {Result} {Sent:R} → {Received:R} ({Tick}) {Plate?.Site}";
}

public sealed partial class FlightSession
{
    // All state is copy-on-write. A flight forecast can share the original queue safely.
    private enum ScienceAction { Receive, Cancel, Local, Expose, Fetch }
    private sealed record TaskEvent(int Id, ScienceAction Action, double When, int Sequence = 0, Vec3? Sender = null);
    private sealed record Transmission(int Id, ScienceResult Result, double Sent, Vec3 Origin, int Sequence,
        SciencePlate? Plate, string? Blocker, string Metadata);
    private sealed record Experiment(SciencePlan Plan, string Metadata, SciencePlate[] Buffer, SciencePlate[] Protected,
        int? Trigger = null, int? Stop = null, bool Reserved = true);
    private sealed record ScienceState(int Version, Experiment[] Orders, TaskEvent[] Tasks, Transmission[] Downlinks,
        ScienceReport[] Reports);

    private ScienceState? _science;
    private ScienceState State => _science ?? new(1, [], [], [], []);
    private const int MaxOrders = 96;
    private const int MaxFetches = 16;

    partial void AddObservingSites(List<string> ids);
    partial void GetObservingSite(string id, double seconds, ref Body? observer, ref string? label);

    public IReadOnlyList<string> ObservingSites
    {
        get
        {
            var sites = new List<string> { ScienceRequest.Atlas };
            AddObservingSites(sites);
            return sites;
        }
    }

    private Body? ScienceSite(string id, double seconds, out string? name)
    {
        name = null;
        if (id == ScienceRequest.Atlas)
        {
            name = "Atlas A · OPT-01";
            var body = EarthStations.At(EarthStations.A, seconds);
            Vec3 offset = -Vec3.Up * 120;
            return body with
            {
                Position = body.Position + body.Attitude.Apply(offset),
                Velocity = body.Velocity + body.Attitude.Apply(body.Omega.Cross(offset))
            };
        }
        Body? site = null;
        GetObservingSite(id, seconds, ref site, ref name);
        return site;
    }

    public string ObservingName(string id)
    {
        ScienceSite(id, Seconds, out var name);
        return name ?? id;
    }

    public int ScienceOrders => _science?.Orders.Length ?? 0;
    public int ScienceReportCount => _science?.Reports.Length ?? 0;
    public SciencePlan ScienceOrder(int id) => State.Orders[id - 1].Plan;
    public IReadOnlyList<ScienceReport> ScienceReports => Array.AsReadOnly(State.Reports);
    private int ReservedReadings => _science?.Orders.Count(o => o.Reserved) ?? 0;
    public bool CanRecordScience => _log.Length + ReservedReadings < 500;

    private Vec3 PredictedShip(double time)
    {
        long tick = (long)Math.Round(time * Rate);
        Vec3 position;
        if (Review) position = ParkingAt(tick).Position;
        else if (Orbiting) position = Orbit!.At(time).Position;
        else if (Attached is { } berth) position = AtBerth(berth, time, 0, _roll).Position;
        else if (Landed) position = RestingShip(time).Position;
        else if (Automatic && Powered && Route.Skip(ArcIndex).FirstOrDefault(a => tick >= a.Start && tick <= a.End) is { } arc)
            position = arc.Sample(tick, Rate, out _).Position;
        else position = Ship.Position + Ship.Velocity * (time - Seconds);
        return RadioWave.Solar(position, time);
    }

    private double? Uplink(string site)
    {
        if (FarSide || Failed || EndOfData || ScienceSite(site, Seconds, out _) == null) return null;
        Vec3 At(double t) => RadioWave.Solar(ScienceSite(site, t, out _)!.Value.Position, t);
        return RadioWave.Arrival(Seconds, RadioWave.Solar(Ship.Position, Seconds), At);
    }

    private double? ForecastReturn(string site, double sent)
    {
        if (sent > World.Duration || ScienceSite(site, sent, out _) is not { } mount) return null;
        var origin = RadioWave.Solar(mount.Position, sent);
        return RadioWave.Arrival(sent, origin, PredictedShip);
    }

    // The pilot can change course while a result is in flight. Forecast using the current trajectory.
    public double? NextScienceReturn(int id)
    {
        if (id < 1 || id > ScienceOrders || FarSide || EndOfData || Failed) return null;
        var plan = ScienceOrder(id);
        var history = State.Reports.Where(r => r.Order == id).ToArray();
        if (history.Any(r => r.Result is ScienceResult.Complete or ScienceResult.Canceled or ScienceResult.Offline or ScienceResult.Late))
            return null;
        bool first = !history.Any(r => r.Plate is { Local: false } || r.Result == ScienceResult.Blocked);
        if (!first && plan.Request.Count == 1) return null;
        double sent = (first ? plan.End : plan.LastEnd) + ScienceRequest.Processing;
        if (ScienceSite(plan.Request.Site, sent, out _) is not { } site) return null;
        return RadioWave.Arrival(sent, RadioWave.Solar(site.Position, sent), PredictedShip, earliest: Seconds);
    }

    private static bool Valid(ScienceRequest request) =>
        !string.IsNullOrWhiteSpace(request.Site) && request.Site.Length <= 80 && ScienceOptics.Supports(request.Target) &&
        Enum.IsDefined(request.Mode) && request.Ev is >= -3 and <= 3 && request.Field is >= .01 and <= 95 &&
        (request.Start == null || request.Start is >= 0 and <= World.Duration);

    public SciencePlan PreviewScience(ScienceRequest request)
    {
        var sender = RadioWave.Solar(Ship.Position, Seconds);
        SciencePlan Refuse(ScienceResult result) => new(request, Seconds, sender, 0, 0, 0, 0, 0, null, result);
        if (!Valid(request)) return Refuse(ScienceResult.Invalid);
        if (!CanRecordScience || ScienceOrders >= MaxOrders) return Refuse(ScienceResult.Full);
        if (EndOfData) return Refuse(ScienceResult.Coverage);
        if (FarSide || Failed || ScienceSite(request.Site, Seconds, out _) == null) return Refuse(ScienceResult.Offline);
        if (Uplink(request.Site) is not double command) return Refuse(ScienceResult.Coverage);
        double earliest = command + ScienceRequest.Setup;
        double start = request.Start ?? earliest;
        double end = start + request.Exposure;
        double last = end + (request.Count - 1) * request.Cadence;
        if (start < Seconds || ForecastReturn(request.Site, end + ScienceRequest.Processing) is not double expected ||
            ForecastReturn(request.Site, last + ScienceRequest.Processing) is not double lastReturn)
            return Refuse(ScienceResult.Coverage);

        bool late = start < earliest;
        double deadline = Seconds;
        if (!late && start > earliest)
        {
            double at = start - ScienceRequest.Setup;
            var receiver = RadioWave.Solar(ScienceSite(request.Site, at, out _)!.Value.Position, at);
            double hi = at;
            for (int i = 0; i < 60; i++)
            {
                double mid = (deadline + hi) / 2;
                if ((receiver - PredictedShip(mid)).Length <= RadioWave.C * (at - mid)) deadline = mid;
                else hi = mid;
            }
        }

        // Use the pilot's list of bookings. A cancellation frees the slot after confirmation.
        bool booked = State.Orders.Select((order, i) => (order.Plan, Id: i + 1)).Any(x =>
            x.Plan.Request.Site == request.Site && x.Plan.Start < last + ScienceRequest.Setup &&
            start < x.Plan.LastEnd + ScienceRequest.Setup &&
            !State.Reports.Any(r => r.Order == x.Id && r.Result is ScienceResult.Canceled or ScienceResult.Late or ScienceResult.Offline));
        string? blocker = BlockedDuring(request, start);
        var status = booked ? ScienceResult.Conflict : late ? ScienceResult.Late :
            blocker != null ? ScienceResult.Blocked : ScienceResult.Sent;
        return new(request, Seconds, sender, command, start, deadline, expected, lastReturn, blocker, status);
    }

    private string? BlockedDuring(ScienceRequest request, double start)
    {
        foreach (double t in new[] { start, start + request.Exposure * .5, start + request.Exposure })
        {
            if (ScienceSite(request.Site, t, out _) is not { } site) continue;
            if (ScienceOptics.Blocker(request.Target, site.Position, t) is { } body) return body;
        }
        return null;
    }

    public int SendScience(ScienceRequest request)
    {
        var plan = PreviewScience(request);
        if (!plan.CanSend) return 0;
        var state = State;
        int id = state.Orders.Length + 1;
        _science = state with { Orders = [.. state.Orders, new(plan, "", [], [])] };
        Message(new(id, ScienceResult.Sent, Seconds, Seconds, Tick));
        ScheduleScience(new(id, ScienceAction.Receive, plan.Command, Sender: plan.Sender));
        return id;
    }

    public bool CancelScience(int id) => SendFollowUp(id, null);
    public bool RetrieveScience(int id, int sequence) => SendFollowUp(id, sequence);
    private bool SendFollowUp(int id, int? sequence)
    {
        if (id < 1 || id > ScienceOrders) return false;
        var plan = ScienceOrder(id);
        if (sequence is < 0 || sequence >= plan.Request.Count ||
            State.Reports.Count(r => r.Order == id && r.Result == ScienceResult.FetchSent) >= MaxFetches && sequence != null ||
            sequence == null && State.Reports.Any(r => r.Order == id && r.Result == ScienceResult.CancelSent) ||
            Uplink(plan.Request.Site) is not double arrival || ForecastReturn(plan.Request.Site, arrival) == null)
            return false;
        Message(new(id, sequence == null ? ScienceResult.CancelSent : ScienceResult.FetchSent,
            Seconds, Seconds, Tick, sequence ?? 0));
        ScheduleScience(new(id, sequence == null ? ScienceAction.Cancel : ScienceAction.Fetch, arrival, sequence ?? 0,
            RadioWave.Solar(Ship.Position, Seconds)));
        return true;
    }

    public bool RecordScope(string target, Rotation pose, double field, int ev)
    {
        if (!ScienceOptics.Supports(target)) return Observe(target);
        var request = new ScienceRequest(VehicleId, target, Field: field, Ev: ev);
        if (!Valid(request) || !(Math.Abs(pose.Norm - 1) < 1e-8) ||
            !ScienceOptics.InField(pose, Bearing(target), field) || !Observe(target)) return false;
        // A paused onboard snapshot keeps the geometric camera pointing and the gain.
        var plate = ScienceOptics.Capture(0, _log.Length, request, Seconds, Ship, true, pose, instant: true)
            with
        { Direction = Bearing(target), Emission = null };
        Message(new(0, ScienceResult.Recorded, Seconds, Seconds, Tick, plate.Sequence, plate));
        return true;
    }

    private void ScheduleScience(TaskEvent task) =>
        _science = State with { Tasks = [.. State.Tasks.Append(task).OrderBy(t => t.When).ThenBy(t => t.Id)] };

    private void Message(ScienceReport report) =>
        _science = State with { Reports = [.. State.Reports, report] };

    private void UpdateOrder(int id, Experiment order)
    {
        var entries = (Experiment[])State.Orders.Clone();
        entries[id - 1] = order;
        _science = State with { Orders = entries };
    }

    private long AdvanceWithScience(long requested, Command pilot)
    {
        if (_science == null || _science.Downlinks.Length == 0 &&
            (_science.Tasks.Length == 0 || _science.Tasks[0].When > Seconds + (double)requested / Rate + 1e-7))
            return AdvanceCore(requested, pilot);
        // Keep the original motion step intact. Sample the segment only at optical epochs and intercepts.
        var before = CopyForPlanning();
        long advanced = AdvanceCore(requested, pilot);
        if (advanced > 0) ProcessScience(before, pilot);
        return advanced;
    }

    private void ProcessScience(FlightSession before, Command pilot)
    {
        Body AtTick(long tick)
        {
            if (tick <= before.Tick) return before.Ship;
            if (tick >= Tick) return Ship;
            var copy = before.CopyForPlanning();
            copy.AdvanceCore(tick - before.Tick, pilot);
            return copy.Ship;
        }
        Body At(double t)
        {
            double ticks = t * Rate;
            long left = (long)Math.Floor(ticks);
            var a = AtTick(left);
            if (left == ticks) return a;
            var b = AtTick(left + 1);
            return a with
            {
                Position = a.Position.Lerp(b.Position, ticks - left),
                Velocity = a.Velocity.Lerp(b.Velocity, ticks - left),
                Attitude = a.Attitude.Interpolate(b.Attitude, ticks - left)
            };
        }

        while (State.Tasks.Length > 0 && State.Tasks[0].When <= Seconds)
        {
            var task = State.Tasks[0];
            _science = State with { Tasks = State.Tasks[1..] };
            Execute(task, At);
        }

        if (FarSide || State.Downlinks.Length == 0) return;
        Vec3 Receiver(double t) => RadioWave.Solar(At(t).Position, t);
        List<Transmission> waiting = [];
        List<ScienceReport> arrivals = [];
        foreach (var packet in State.Downlinks)
        {
            double? receipt = packet.Plate?.Local == true || packet.Result == ScienceResult.LocalBlocked ? packet.Sent :
                RadioWave.Arrival(packet.Sent, packet.Origin, Receiver, Seconds, before.Seconds);
            if (receipt == null || receipt > Seconds) { waiting.Add(packet); continue; }
            long tick = (long)Math.Ceiling(receipt.Value * Rate);
            if (tick > Tick) tick = Tick;
            arrivals.Add(new(packet.Id, packet.Result, packet.Sent, receipt.Value, tick,
                packet.Sequence, packet.Plate, packet.Blocker, packet.Metadata));
        }
        if (arrivals.Count == 0) return;
        _science = State with { Downlinks = [.. waiting] };
        foreach (var report in arrivals.OrderBy(r => r.Received).ThenBy(r => r.Order))
        {
            Message(report);
            if (report.Plate?.Local == true || report.Result is ScienceResult.LocalBlocked or ScienceResult.Accepted or ScienceResult.TooLate or
                ScienceResult.Missing or ScienceResult.Expired or ScienceResult.Preserved) continue;
            var order = State.Orders[report.Order - 1];
            if (!order.Reserved) continue;
            if (report.Plate is { } plate)
                _log = [.. _log, new((long)Math.Ceiling(plate.Epoch * Rate), plate.Target, plate.Observer.Position, plate.Direction)];
            UpdateOrder(report.Order, order with { Reserved = false });
        }
    }

    private void Execute(TaskEvent task, Func<double, Body> ship)
    {
        int id = task.Id;
        var order = State.Orders[id - 1];
        var plan = order.Plan;
        var request = plan.Request;
        int i = task.Sequence;
        double start = plan.Start + i * request.Cadence;
        double mid = start + request.Exposure * .5;
        double end = start + request.Exposure;
        void Reply(ScienceResult result, SciencePlate? plate = null, string? blocker = null,
            double? sent = null, string metadata = "")
        {
            double t = sent ?? task.When;
            Vec3 origin = ScienceSite(request.Site, t, out _) is { } mount
                ? RadioWave.Solar(mount.Position, t) : RadioWave.Solar(ship(task.When).Position, task.When);
            var packet = new Transmission(id, result, t, origin, i, plate, blocker, metadata);
            _science = State with { Downlinks = [.. State.Downlinks, packet] };
        }
        if (task.Action == ScienceAction.Local)
        {
            if (!FarSide)
            {
                var body = ship(mid);
                if (ScienceOptics.Blocker(request.Target, body.Position, mid) is { } obstacle)
                    Reply(ScienceResult.LocalBlocked, blocker: obstacle, sent: end);
                else Reply(ScienceResult.Recorded, ScienceOptics.Capture(id, 0, request, start, body, true), sent: end);
            }
            return;
        }
        if (ScienceSite(request.Site, task.When, out _) == null)
        {
            Reply(ScienceResult.Offline);
            return;
        }
        switch (task.Action)
        {
            case ScienceAction.Receive:
                if (task.When + ScienceRequest.Setup > plan.Start) { Reply(ScienceResult.Late); return; }
                Reply(ScienceResult.Accepted);
                if (request.Joint) ScheduleScience(new(id, ScienceAction.Local, mid));
                ScheduleScience(new(id, ScienceAction.Expose, end));
                break;
            case ScienceAction.Cancel:
                // Cancellation must arrive strictly before the next integration starts.
                int stop = order.Metadata.Length;
                while (stop < request.Count && plan.Start + stop * request.Cadence <= task.When) stop++;
                if (stop == request.Count) { Reply(ScienceResult.TooLate); return; }
                UpdateOrder(id, order with { Stop = stop });
                if (stop == 0) _science = State with { Tasks = State.Tasks.Where(t => t.Id != id || t.Action != ScienceAction.Local).ToArray() };
                Reply(ScienceResult.Canceled, metadata: order.Metadata);
                break;
            case ScienceAction.Fetch:
                var record = order.Protected.FirstOrDefault(x => x.Sequence == i);
                if (record == null && i < order.Metadata.Length && order.Metadata[i] != '-' &&
                    task.When >= end + request.Retention) { Reply(ScienceResult.Expired); return; }
                record ??= order.Buffer.FirstOrDefault(x => x.Sequence == i);
                if (record == null)
                {
                    Reply(i < order.Metadata.Length && order.Metadata[i] == '-' ? ScienceResult.Blocked : ScienceResult.Missing);
                    return;
                }
                if (!order.Protected.Contains(record)) UpdateOrder(id, order with { Protected = [.. order.Protected, record] });
                Reply(ScienceResult.Preserved, record);
                break;
            case ScienceAction.Expose:
                if (i >= order.Stop) return;
                string? blocked = BlockedDuring(request, start);
                if (ScienceSite(request.Site, mid, out _) is not { } site) { Reply(ScienceResult.Offline); return; }
                var frame = blocked == null ? ScienceOptics.Capture(id, i, request, start, site, false) : null;
                string metadata = order.Metadata + (blocked != null ? '-' : frame!.Flash ? '*' : '.');
                bool alert = frame?.Flash == true && order.Trigger == null && request.Count > 1;
                var buffer = order.Buffer.Where(p => p.End + request.Retention > end).ToList();
                if (frame != null) buffer.Add(frame);
                var keep = order.Protected;
                if (alert) keep = [.. keep, .. buffer.Where(p => p.Sequence >= i - 1 && !keep.Contains(p))];
                else if (order.Trigger == i - 1 && frame != null) keep = [.. keep, frame];
                UpdateOrder(id, order with
                {
                    Buffer = [.. buffer],
                    Protected = keep,
                    Trigger = alert ? i : order.Trigger,
                    Metadata = metadata
                });
                double sent = end + ScienceRequest.Processing;
                if (i == 0 || alert)
                    Reply(alert ? ScienceResult.Alert : frame == null ? ScienceResult.Blocked : ScienceResult.Recorded,
                        frame, blocked, sent, metadata);
                if (i + 1 < (order.Stop ?? request.Count))
                    ScheduleScience(new(id, ScienceAction.Expose, plan.Start + (i + 1) * request.Cadence + request.Exposure, i + 1));
                else if (request.Count > 1) Reply(ScienceResult.Complete, sent: sent, metadata: metadata);
                break;
        }
    }
}
