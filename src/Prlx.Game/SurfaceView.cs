// SPDX-License-Identifier: MIT
using Prlx.Simulation;

namespace Prlx.Game;

/// <summary>Camera 4 follows the hull at a constant distance. No frame history is needed after a reload.</summary>
internal static class SurfaceView
{
    private static readonly Vec3 CruiseOffset = new Vec3(1, 0, .34).Unit() * Math.Cos(30 * Frames.Degrees) + Vec3.Up * .5;

    // Stop exactly at each speed change, even when a long frame spans the boundary.
    internal static (int Limit, long Ticks) Warp(FlightSession f)
    {
        if (f.ManualRoute) return (1, long.MaxValue);
        long left = f.UntilTouchdown;
        if (left > 240 * f.Rate) return (100, left - 240 * f.Rate);
        if (left > 15 * f.Rate) return (10, left - 15 * f.Rate);
        return (1, left);
    }

    internal static double Ease(double value)
    {
        double u = Math.Clamp(value, 0, 1);
        return u * u * (3 - 2 * u);
    }

    internal static (Vec3 Eye, Rotation Pose) Chase(FlightSession f)
    {
        var ship = f.Ship;
        bool modern = f.Profile != null;
        var port = f.Receiver.At(ship);
        var offset = modern ? -port.Normal * 53 + port.Right * 36 + port.Up * 20 :
            ship.Attitude.Apply(new(4, 5, 15));
        var external = Frames.Look(-offset, modern ? port.Up : ship.Attitude.Apply(Vec3.Up));
        if (!f.OnSite || f.Cycling || !f.Landing && !f.Landed && f.ArcIndex > 0)
            return (ship.Position + offset, external);

        // Orient the camera along the ground track, then look down as the site comes under the ship.
        // Level out for touchdown. Interpolate the camera rotation, never the offset through the hull.
        var body = World.Host(f.Target.StationId);
        Rotation Horizon(Body state, double t) =>
            Frames.Look(-TransferPlan.Pole, state.Position - World.Center(body, t).Position);
        var frame = Horizon(ship, f.Seconds);
        double height = f.SurfaceHeight;
        double pitch = (18 + 37 * Ease(height / 1600) - 25 * Ease(height / 85000)) * Frames.Degrees;
        Vec3 aft = new Vec3(1, 0, .34).Unit() * Math.Cos(pitch) + Vec3.Up * Math.Sin(pitch);
        var local = Frames.Look(-aft, Vec3.Up);
        if (!f.Landed && f.ArcIndex == (f.Landing ? f.Route.Length - 3 : 0))
        {
            var first = f.Route[f.ArcIndex];
            if (f.Landing)
            {
                // Use a fixed start orientation so a rolling vehicle cannot flip the interpolation arc.
                var initial = Horizon(first.From, first.Start / (double)f.Rate).Inverse *
                    first.From.Attitude * ship.Attitude.Inverse * external;
                double blend = Ease((f.Tick - first.Start) / (double)(first.End - first.Start));
                local = initial.Interpolate(Frames.Look(-CruiseOffset, Vec3.Up), blend);
            }
            else
            {
                double blend = Ease((height - 100000) / 300000);
                local = local.Interpolate(frame.Inverse * external, blend);
            }
        }
        var pose = frame * local;
        return (ship.Position + pose.Apply(Vec3.Back * offset.Length), pose);
    }
}
