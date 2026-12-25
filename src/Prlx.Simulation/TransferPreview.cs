// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public readonly record struct TransferPoint(double Seconds, Vec3 Position, Vec3 Moon);

/// <summary>Nominal thrust prediction from the live release state. The pilot can still skip the correction.</summary>
public sealed record TransferPreview(int Window, IReadOnlyList<TransferPoint> Path,
    double MinimumAltitude, double ClosestTime, double StationDistance, double RelativeSpeed);

public sealed partial class LunarTransfer
{
    public Task<TransferPreview> Predict(CancellationToken cancellation = default)
    {
        if (Phase != TransferPhase.Plan) throw new InvalidOperationException("Select a transfer first.");
        var copy = (LunarTransfer)MemberwiseClone();
        return Task.Run(() => copy.Preview(cancellation), cancellation);
    }

    private TransferPreview Preview(CancellationToken cancellation)
    {
        double closest = double.PositiveInfinity, when = 0;
        var path = new List<TransferPoint>();
        while (true)
        {
            if (Tick % Rate == 0)
            {
                cancellation.ThrowIfCancellationRequested();
                Vec3 moon = LunarSystem.At(Seconds).Moon;
                double altitude = (Ship.Position - moon).Length - LunarSystem.MoonRadius;
                if (altitude < closest) (closest, when) = (altitude, Seconds);
                if (path.Count == 0 || Seconds - path[^1].Seconds >= 600 ||
                    Seconds == TransferPlan.Trim || Seconds == Plan.Arrival)
                    path.Add(new(Seconds, Ship.Position, moon));
            }
            if (Seconds >= Plan.Arrival) break;
            if (Waiting) Confirm();
            // The preview assumes the drive tracks the requested vector exactly.
            int ticks = StepTicks;
            Ship = TransferPlan.Propagate(Ship, Seconds, ticks / (double)Rate, Plan.Thrust(Seconds));
            Tick += ticks;
            UpdatePhase();
            if (Finished) throw new InvalidOperationException("The plan misses the station.");
        }
        return new(Window, path.AsReadOnly(), closest, when,
            (Ship.Position - Station.Position).Length, (Ship.Velocity - Station.Velocity).Length);
    }
}
