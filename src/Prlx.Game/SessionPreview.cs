// SPDX-License-Identifier: MIT
using Prlx.Simulation;

namespace Prlx.Game;

public partial class SessionScene
{
    private sealed record PreviewRequest(long Id, int Revision, FlightSession Source, long Tick,
        StationLeg Leg, Berth? Closed, Berth? Return, TravelRequest Request, CancellationTokenSource Cancellation,
        Task<(StationPreview? Plan, RouteIssue Issue)> Work);

    private PreviewRequest? _preview;
    private long _nextRequest;
    internal StationPreview? Plan { get; private set; }

    private TravelRequest Request() => DraftOrbit is { } orbit ? new OrbitRequest(orbit, Duration) :
        LandingBody is { } id ? new LandingRequest(id, Height, Duration, ReviewRoute) :
        new DockRequest(DraftStation!, ManualPort, Hold, RoundTrip, ReviewRoute,
            Timed ? Height : 120, Timed ? Duration : 100);

    private void Preview()
    {
        if (Page != Screen.Navigation || _preview != null) return;
        if (BlockReason is { } reason) { Notice = reason; return; }
        var copy = Flight.CopyForPlanning();
        var request = Request();
        var cancel = new CancellationTokenSource();
        var token = cancel.Token;
        _preview = new(++_nextRequest, Editor.Revision, Flight, Flight.Tick, Flight.Leg,
            Flight.Closed, Flight.ReturnPort, request, cancel, Task.Run(() => copy.PlanTravel(request, token), token));
        Open(Screen.Preview);
        Notice = "COMPUTING";
    }

    private bool Current(PreviewRequest request) =>
        request.Id == _nextRequest && request.Revision == _draft?.Revision && request.Source == Flight &&
        request.Tick == Flight.Tick && request.Leg == Flight.Leg && request.Closed == Flight.Closed &&
        request.Return == Flight.ReturnPort && request.Request == Request();

    private void PollPreview()
    {
        if (Page != Screen.Preview || _preview is not { } request) return;
        if (!Current(request)) { Reject("STALE"); return; }
        if (!request.Work.IsCompleted || Plan != null) return;
        if (!request.Work.IsCompletedSuccessfully)
        {
            Godot.GD.PushWarning(request.Work.Exception?.Message ?? "Cancelled preview.");
            Reject("NO_ROUTE");
            return;
        }
        var result = request.Work.Result;
        if (result.Plan == null) { Reject(RouteFailure(result.Issue)); return; }
        Plan = result.Plan;
        Notice = null;
    }

    private void CancelPreview()
    {
        _preview?.Cancellation.Cancel();
        _preview?.Cancellation.Dispose();
        _preview = null;
        Plan = null;
    }

    private void Reject(string reason)
    {
        Back();
        Notice = reason;
    }

    private void CommitPreview()
    {
        if (Page != Screen.Preview || Plan == null || _preview is not { } pending) return;
        if (!Current(pending) || !CanPreview) { Reject("STALE"); return; }
        var plan = Plan;
        CancelPreview();
        var started = Flight.StartTravel(pending.Request, plan);
        if (started == null) { Reject("STALE"); return; }
        Flight = started;
        SetFlightSpeed(Flight.Powered ? 100000 : 10);
        _budget = 0;
        Reset(Screen.Flight);
    }
}
