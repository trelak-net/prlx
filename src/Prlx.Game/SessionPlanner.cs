// SPDX-License-Identifier: MIT
using Prlx.Simulation;

namespace Prlx.Game;

internal enum PlanField { Target, Mode, Orbit, Review, Duration, Height, Hold, Return, Preview, Clearance, CancelReturn }

public partial class SessionScene
{
    private sealed class RouteDraft(FlightSession flight)
    {
        public Berth Port = flight.Target;
        public CatalogOrbit? Orbit;
        public bool Hold, Return;
        public bool Review = flight.ReviewCapture;
        public int Duration = flight.DurationPercent, Height = flight.OrbitOffsetKm;
        public int Revision;
        public PlanField Field;
    }

    private sealed record PreviewRequest(long Id, int Revision, long Tick, Berth? Closed, Berth? Return,
        Task<(StationPreview? Plan, RouteIssue Issue)> Work);
    private RouteDraft? _draft;
    private PreviewRequest? _preview;
    private long _nextRequest;
    internal StationPreview? Plan { get; private set; }
    internal Berth Draft => _draft?.Port ?? Flight.Target;
    internal CatalogOrbit? DraftOrbit => _draft?.Orbit;
    internal int Duration => _draft!.Duration;
    internal int Height => _draft!.Height;
    internal bool Hold => _draft!.Hold;
    internal bool RoundTrip => _draft!.Return;
    internal bool ReviewRoute => _draft!.Review;
    internal PlanField Field => _draft!.Field;
    internal bool WaitingPlanner => _layers.Any(l => l.Page == Screen.Navigation);
    internal bool CanOpenNavigation => !Flight.Cycling && Flight.Cargo == null && Flight.Control == Activity.Cabin && !Flight.Landed;
    internal bool CanEdit => Flight.CanPlan || Flight.CanDivert;
    internal bool Redirecting => Flight.CanDivert && Draft != Flight.Target;
    internal bool LocalRoute => DraftOrbit == null && Flight.Attached is { } origin && origin != Draft &&
        IsEarth(origin.StationId) && IsEarth(Draft.StationId);
    private static bool IsEarth(string id) => id is EarthStations.A or EarthStations.B;
    private static CatalogBody? StationBody(string station) => IsEarth(station) ? Instruments["earth"] : Instruments.GetValueOrDefault(station);
    internal CatalogBody? DraftBody => DraftOrbit != null ? BodyCatalog.Find(DraftOrbit.BodyId) :
        StationBody(Draft.StationId);
    internal bool CanPreview => CanEdit && (DraftOrbit != null || Draft != Flight.Attached && Draft != Flight.Closed &&
        (Flight.CanPlan || Redirecting));

    internal IEnumerable<PlanField> Fields()
    {
        if (CanEdit)
        {
            yield return PlanField.Target;
            if (Flight.CanPlan && !Flight.FarSide && DraftBody?.Destination != null) yield return PlanField.Mode;
            if (DraftOrbit != null)
            {
                yield return PlanField.Orbit;
                yield return PlanField.Duration;
            }
            else
            {
                if (Flight.CanPlan && Draft.StationId is not (World.Far or World.Relay))
                {
                    yield return PlanField.Review;
                    if (!LocalRoute || ReviewRoute)
                    {
                        yield return PlanField.Duration;
                        yield return PlanField.Height;
                    }
                }
                yield return PlanField.Hold;
                if (LocalRoute && Flight.ReturnPort == null) yield return PlanField.Return;
            }
            yield return PlanField.Preview;
        }
        if (DraftOrbit == null && !Redirecting && Flight.CanChangeClearance(Draft)) yield return PlanField.Clearance;
        if (Flight.ReturnPort != null) yield return PlanField.CancelReturn;
    }

    private void OpenPlanner()
    {
        if (!CanOpenNavigation) { Notice = "ROUTE_DEPARTURE"; return; }
        if (_draft == null)
        {
            _draft = new(Flight);
            if (Flight.Target == Flight.Attached)
                _draft.Port = Flight.FarSide ? new(World.Relay, 1) :
                    Flight.Target.StationId == World.Relay && Flight.Identified ? new(World.Far, 1) :
                    Flight.Target.StationId == EarthStations.A ? EarthStations.Outpost : EarthStations.Home;
        }
        Open(Screen.Navigation);
        if (!Fields().Contains(Field)) _draft.Field = Fields().FirstOrDefault();
    }

    private string? SourceStation => Top.SelectedId == "K27" ? World.Relay : SourceBody?.Destination;

    private string? TransferIssue(bool forceOrbit)
    {
        var site = SourceStation;
        bool orbit = forceOrbit || site == null;
        if (Flight.EndOfData) return "ROUTE_TIMELIMIT";
        if (orbit && SourceBody == null || !orbit && !Flight.CanVisit(new(site!, 1))) return "NO_ROUTE";
        if (!CanOpenNavigation || Flight.FarSide || !Flight.CanPlan &&
            !(Flight.CanDivert && !orbit && IsEarth(site!))) return "ROUTE_DEPARTURE";
        return null;
    }

    private void TransferTarget(bool forceOrbit)
    {
        if (TransferIssue(forceOrbit) is { } issue) { Notice = issue; return; }
        var body = SourceBody;
        var site = SourceStation;
        bool orbit = forceOrbit || site == null;

        if (WaitingPlanner) while (Page != Screen.Navigation) Back();
        else OpenPlanner();
        if (orbit) ChooseOrbit(body!);
        else Choose(new(site!, 1));
    }

    internal void Choose(Berth berth, PlanField focus = PlanField.Target)
    {
        if (Page != Screen.Navigation || !CanEdit || !Flight.CanVisit(berth) ||
            Flight.CanDivert && !IsEarth(berth.StationId)) { Notice = "ROUTE_DEPARTURE"; return; }
        var d = _draft!;
        d.Port = berth;
        d.Orbit = null;
        if (!LocalRoute) d.Return = false;
        if (berth.StationId is World.Relay or World.Far) d.Review = false;
        if (LocalRoute && !d.Review || berth.StationId is World.Relay or World.Far)
        { d.Duration = 100; d.Height = 120; }
        Edit(focus);
    }

    private void ChooseOrbit(CatalogBody body, PlanField focus = PlanField.Target)
    {
        var d = _draft!;
        var kind = d.Orbit is { } prior && body.OrbitKinds.Contains(prior.Kind) ? prior.Kind : body.OrbitKinds[0];
        if (body.Destination is { } dock && StationBody(d.Port.StationId) != body) d.Port = new(dock, 1);
        d.Orbit = new(body.Id, kind);
        d.Hold = d.Return = d.Review = false;
        d.Height = 120;
        Edit(focus);
    }

    private void Edit(PlanField field)
    {
        var d = _draft!;
        d.Revision++;
        Notice = null;
        Plan = null;
        if (!Fields().Contains(field)) field = Fields().FirstOrDefault();
        if (field != d.Field) SuspendInput();
        d.Field = field;
    }

    internal void ActivateField(PlanField field)
    {
        if (!Fields().Contains(field)) return;
        _draft!.Field = field;
        Dispatch("nav.activate");
    }

    internal void ChangeField(PlanField field, int delta = 1, bool retainFocus = false)
    {
        if (Page != Screen.Navigation || !Fields().Contains(field)) return;
        var d = _draft!;
        switch (field)
        {
            case PlanField.Target:
                string[] stations = Flight.CanDivert ? [EarthStations.A, EarthStations.B] : [.. Flight.AvailableStations];
                if (stations.Length == 0) return;
                int i = Array.IndexOf(stations, DraftOrbit == null ? Draft.StationId : DraftBody?.Destination);
                Choose(new(stations[(i + delta + stations.Length) % stations.Length], 1));
                return;
            case PlanField.Mode:
                if (DraftOrbit == null) ChooseOrbit(DraftBody!, field);
                else Choose(StationBody(Draft.StationId) == DraftBody ? Draft : new(DraftBody!.Destination!, 1), field);
                return;
            case PlanField.Orbit:
                var kinds = DraftBody!.OrbitKinds.ToList();
                d.Orbit = DraftOrbit! with { Kind = kinds[(kinds.IndexOf(DraftOrbit.Kind) + delta + kinds.Count) % kinds.Count] };
                break;
            case PlanField.Review:
                d.Review = !d.Review;
                if (LocalRoute) { d.Height = d.Review ? 20 : 120; if (!d.Review) d.Duration = 100; }
                break;
            case PlanField.Duration: d.Duration = 80 + (d.Duration - 80 + 100 + delta * 20) % 100; break;
            case PlanField.Height: d.Height = Math.Clamp(d.Height + delta * 25, 20, 500); break;
            case PlanField.Hold: d.Hold = !d.Hold; break;
            case PlanField.Return: d.Return = !d.Return; break;
            case PlanField.Clearance: Flight.ChangeClearance(Draft); break;
            case PlanField.CancelReturn: Flight.CancelReturn(); break;
            case PlanField.Preview: Preview(); return;
        }
        Edit(retainFocus ? Field : field);
    }

    private void Navigate(string id)
    {
        switch (id)
        {
            case "ui.focus_next" or "ui.focus_previous":
                var fields = Fields().ToList();
                if (fields.Count == 0) return;
                _draft!.Field = fields[(fields.IndexOf(Field) + fields.Count + (id == "ui.focus_next" ? 1 : -1)) % fields.Count];
                SuspendInput();
                break;
            case "nav.left" or "nav.right":
                if (Field is not (PlanField.Clearance or PlanField.CancelReturn or PlanField.Preview))
                    ChangeField(Field, id == "nav.right" ? 1 : -1);
                break;
            case "nav.port_up" or "nav.port_down":
                if (Field != PlanField.Target || DraftOrbit != null) return;
                var ports = Flight.Berths(Draft.StationId);
                Choose(ports[(Array.IndexOf(ports, Draft) + ports.Length + (id == "nav.port_down" ? 1 : -1)) % ports.Length]);
                break;
            case "nav.activate":
                if (Field == PlanField.Target) Preview();
                else ChangeField(Field);
                break;
            case "nav.preview": Preview(); break;
            default:
                if (ShortcutField(id) is { } field) ChangeField(field, id == "orbit.lower" ? -1 : 1, true);
                break;
        }
    }

    private PlanField? ShortcutField(string id) => id switch
    {
        "nav.hold" => PlanField.Hold,
        "nav.duration" => PlanField.Duration,
        "nav.review" => PlanField.Review,
        "nav.return" => Flight.ReturnPort != null ? PlanField.CancelReturn : PlanField.Return,
        "nav.port" => PlanField.Clearance,
        "orbit.raise" or "orbit.lower" => PlanField.Height,
        _ => null
    };

    private FlightSession? Candidate()
    {
        var copy = Flight.CopyForPlanning();
        if (Flight.CanDivert) return Redirecting ? copy : null;
        if (!copy.CanPlan || DraftOrbit == null && !copy.Select(Draft)) return null;
        return copy.Configure(Height, Duration, ReviewRoute) ? copy : null;
    }

    private void Preview()
    {
        if (!CanPreview || Candidate() is not { } candidate)
        { Notice = Draft == Flight.Closed ? "CLOSED" : Draft == Flight.Attached ? "SAME" : "ROUTE_DEPARTURE"; return; }
        Plan = null;
        _preview = new(++_nextRequest, _draft!.Revision, Flight.Tick, Flight.Closed, Flight.ReturnPort,
            candidate.PreviewAsync(Redirecting ? Draft : null, DraftOrbit, Hold));
        Open(Screen.Preview);
        Notice = "COMPUTING";
    }

    private bool Current(PreviewRequest request) => request.Id == _nextRequest && request.Revision == _draft?.Revision &&
        request.Tick == Flight.Tick && request.Closed == Flight.Closed && request.Return == Flight.ReturnPort;

    private void PollPreview()
    {
        if (Page != Screen.Preview || _preview is not { Work.IsCompleted: true } request || Plan != null) return;
        if (!Current(request)) { Reject("STALE"); return; }
        if (!request.Work.IsCompletedSuccessfully) { Godot.GD.PushWarning(request.Work.Exception?.Message ?? "Cancelled preview."); Reject("NO_ROUTE"); return; }
        var result = request.Work.Result;
        if (result.Plan == null) { Reject(RouteFailure(result.Issue)); return; }
        Plan = result.Plan;
        Notice = null;
    }

    private void Reject(string reason)
    {
        Back();
        Notice = reason;
    }

    private void CommitPreview()
    {
        if (Plan == null || _preview == null) return;
        if (!Current(_preview) || !CanPreview || Candidate() is not { } copy) { Reject("STALE"); return; }
        if (!(DraftOrbit is { } goal ? copy.StartOrbit(goal) : Redirecting ? copy.Divert(Draft, Hold) : copy.StartTrip(Hold, RoundTrip)))
        { Reject(RouteFailure(copy.Issue)); return; }
        Flight = copy;
        Camera = 4;
        _scale = Flight.Powered ? 5 : 1;
        _budget = 0;
        Reset(Screen.Flight);
    }
}
