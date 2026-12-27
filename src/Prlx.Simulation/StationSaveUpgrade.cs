// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public sealed partial class FlightSession
{
    private static bool FixedInSave(Berth berth, int format) => berth.StationId switch
    {
        World.Far or World.Relay => false,
        World.Moon => format < 3,
        _ => format < 6
    };

    // Validate the original attachment before moving any part of the assembly.
    private static Body SavedStation(Berth berth, double seconds, int format)
    {
        var station = berth.StationAt(seconds);
        if (!FixedInSave(berth, format)) return station;
        var attitude = berth.StationId switch
        {
            EarthStations.A => TransferPlan.EarthStation(0).Attitude,
            EarthStations.B => (TransferPlan.EarthStation(0).Attitude * Rotation.FromRadians(Vec3.Up * Math.PI)).Unit(),
            _ => Frames.Look(-TransferPlan.Pole, Vec3.Up)
        };
        return station with { Attitude = attitude, Omega = default };
    }

    private void UpgradeStationFrames(int format)
    {
        if (Connected is { } berth) Ship = CoupledPose(berth);
        if (Powered)
        {
            UpgradeStationArcs(format);
            return;
        }
        if (Connected != null || Orbiting || Landed) return;

        // Preserve the pilot's position, velocity and attitude relative to the nearby station.
        // Leave the inertial state alone during the crossing between the two Earth stations.
        if (Leg == StationLeg.Transfer) return;
        var anchor = Leg is StationLeg.Depart or StationLeg.Climb ? _origin : Target;
        if (!FixedInSave(anchor, format)) return;
        Body station = anchor.StationAt(Seconds);
        // A pilot can leave the station area in manual flight without changing phase.
        if (!Automatic && _relative == null && (Ship.Position - station.Position).Length > 1500) return;
        Body old = SavedStation(anchor, Seconds, format);
        Rotation turn = station.Attitude * old.Attitude.Inverse;
        Vec3 spin = station.Attitude.Apply(station.Omega);
        var local = _relative ?? Ship with { Position = Ship.Position - old.Position, Velocity = Ship.Velocity - old.Velocity };
        Vec3 arm = turn.Apply(local.Position);
        Rotation attitude = (turn * local.Attitude).Unit();
        var moved = new Body(arm, turn.Apply(local.Velocity) + spin.Cross(arm),
            attitude, local.Omega + attitude.Inverse.Apply(spin));
        if (_relative != null) _relative = moved;
        Ship = World.Add(station, moved);
    }

    private void UpgradeStationArcs(int format)
    {
        // Keep the approved times, cruise and orbit decisions. Recheck the terminal arcs
        // because a lateral waypoint for the old port can now be inside the station.
        if (ArcIndex <= 1 && Route[0].Phase == StationLeg.Depart && FixedInSave(_origin, format))
        {
            if (Route.Length < 2) throw new InvalidDataException("Missing departure route.");
            var departure = Route[0];
            var start = AtBerth(_origin, departure.Start / (double)Rate, ContactGap, _roll,
                Profile == null && Landing ? 0 : Limits.Release);
            var end = Ahead(_origin, departure.End / (double)Rate, 350);
            Route[0] = departure with { From = start, To = end };
            Route[1] = Route[1] with { From = end };
            Check([Route[0]]);
        }
        int descent = Array.FindIndex(Route, a => a.Phase == StationLeg.Descend);
        if (descent >= 0 && FixedInSave(Target, format))
        {
            int last = Array.FindLastIndex(Route, a => a.Phase == StationLeg.Descend);
            if (last + 1 >= Route.Length || Route[last + 1].Phase is not (StationLeg.Rendezvous or StationLeg.Landing))
                throw new InvalidDataException("Missing approach route.");
            var approach = Route[descent] with { End = Route[last].End, To = Ahead(Target, Route[last].End / (double)Rate, 350) };
            var next = Route[last + 1] with { From = approach.To };
            if (next.Phase == StationLeg.Rendezvous)
                next = next with { To = Ahead(Target, next.End / (double)Rate, HoldingGap) };
            var (checkedArcs, _) = CheckApproachRoute([approach, next]);
            Route = [.. Route[..descent], .. checkedArcs, .. Route[(last + 2)..]];
            if (ArcIndex >= descent) ArcIndex = Array.FindIndex(Route, a => a.End > Tick);
            if (Route.Length > 16 || ArcIndex < 0) throw new InvalidDataException("Invalid upgraded route.");
        }
        if (!Cycling && !Review && !InTransit) Ship = Route[ArcIndex].Sample(Tick, Rate, out _);
    }
}
