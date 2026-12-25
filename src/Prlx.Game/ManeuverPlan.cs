// SPDX-License-Identifier: MIT
using Prlx.Simulation;

namespace Prlx.Game;

/// <summary>Compute paths from a frozen copy. Each edit replaces only the candidate task.</summary>
internal sealed class ManeuverPlan : IDisposable
{
    private readonly FreeFlight _origin;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly Task<FlightForecast> _baseline;
    private CancellationTokenSource? _revision;
    private Task<FlightForecast>? _candidate;
    public FlightForecast? Baseline => _baseline.IsCompletedSuccessfully ? _baseline.Result : null;
    public FlightForecast? Candidate => _candidate?.IsCompletedSuccessfully == true ? _candidate.Result : null;
    public bool Conflict => _candidate == null;
    public bool Failed => _baseline.IsFaulted || _candidate?.IsFaulted == true;
    public bool Ready => Baseline != null && Candidate != null;
    public int Cursor { get; set; } = 1800;
    public int Plane { get; set; }
    public int Delay { get; private set; } = 60;
    public int Duration { get; private set; } = 2;
    public string Axis { get; private set; } = "W";
    public bool Fine { get; private set; }
    public Pulse Burn { get; private set; }
    public double DeltaV => Burn.Command.Force.Length * Duration / _origin.Scenario.Craft.Mass;

    public ManeuverPlan(FreeFlight flight)
    {
        _origin = flight.Copy();
        var token = _lifetime.Token;
        _baseline = Task.Run(() => FlightForecast.Predict(_origin, cancellation: token), token);
        Edit(Delay, Duration, Axis, Fine);
    }

    public void Edit(int delay, int duration, string axis, bool fine)
    {
        Duration = Math.Clamp(duration, 1, 120);
        Delay = Math.Clamp(delay, 0, FlightForecast.Horizon - Duration);
        Axis = axis;
        Fine = fine;
        var direction = axis switch
        {
            "W" => -Vec3.Back,
            "S" => Vec3.Back,
            "A" => -Vec3.Right,
            "D" => Vec3.Right,
            "F" => -Vec3.Up,
            "R" => Vec3.Up,
            _ => throw new ArgumentOutOfRangeException(nameof(axis))
        };
        long start = _origin.Tick + Delay * _origin.Scenario.Rate;
        var burn = new Pulse(start, start + Duration * _origin.Scenario.Rate,
            _origin.Scenario.Craft.Input(direction, default, Fine));
        if (burn == Burn) return;
        Burn = burn;
        _revision?.Cancel();
        _revision?.Dispose();
        _revision = null;
        _candidate = null;
        if (_origin.Burns.Any(b => b.From < burn.Until && burn.From < b.Until)) return;
        _revision = new CancellationTokenSource();
        var token = _revision.Token;
        _candidate = Task.Run(() => FlightForecast.Predict(_origin, burn, cancellation: token), token);
    }

    public void Dispose()
    {
        _lifetime.Cancel();
        _lifetime.Dispose();
        _revision?.Cancel();
        _revision?.Dispose();
    }
}
