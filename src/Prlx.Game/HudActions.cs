// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

internal readonly record struct HudAction(Key Key, string Label, bool Primary = false);

public partial class SessionScene
{
    internal bool CanOpenNavigation => !Flight.Cycling && Flight.Cargo == null && Flight.Control == Activity.Cabin && !Flight.Landed;

    // Both the quick actions and the operations list dispatch the same keys as the pilot.
    internal IEnumerable<HudAction> Operations()
    {
        if (Flight.Cycling || Flight.Failed || Flight.EndOfData) yield break;
        if (Flight.Control != Activity.Cabin)
        {
            if (Flight.ReadyForTask)
                yield return new(Key.G, Flight.Returning ? "EMBARK" : Flight.Control == Activity.Walk ? "COLLECT" : "INSPECT", true);
            yield return new(Key.P, Flight.Assist ? "ASSIST_OFF" : "ASSIST_ON");
            yield break;
        }

        if (Flight.Cargo is { } cargo)
        {
            yield return new(Key.J, cargo.Direction == 0 ? "RESUME" : "BRAKE", true);
            yield return new(Key.K, "REVERSE", true);
            yield break;
        }

        if (Flight.ReturnPort != null)
            yield return new(Key.Y, "CANCEL_TRIP", Flight.DepartureTick != null);

        if (Flight.Review)
        {
            yield return new(Key.P, "CONTINUE_DOCK", true);
            if (Flight.OrbitOffsetKm > 20) yield return new(Key.Pagedown, "LOWER");
            if (Flight.OrbitOffsetKm < 500) yield return new(Key.Pageup, "RAISE");
            yield return new(Key.Enter, "CORRECTION");
        }
        if (Flight.Landed || Flight.Attached != null)
        {
            bool scan = Flight.Attached?.StationId == World.Relay && Flight.Located && !Flight.Identified;
            yield return new(Key.G, scan ? "SCAN" : Flight.Landed ? "EXIT" : "SUIT", scan || Flight.Landed);
            if (Flight.AtGate) yield return new(Key.J, "CARGO", true);
            if (Flight.Attached != null && Flight.Closed != Flight.Target && !Flight.LongRoute(Flight.Target))
                yield return new(Key.U, "RELEASE");
        }
        if (Flight.Review || Flight.Landed || Flight.Attached != null)
        {
            if ((Flight.Attached?.StationId ?? Flight.Target.StationId) is World.Moon or World.Mars
                && Flight.Seconds + 12000 <= World.Duration)
                yield return new(Key.L, Flight.Landed ? "LIFT_OFF" : "LAND_NOW", true);
            yield break;
        }

        if (Flight.Orbiting) yield break;
        if (Flight.Powered)
            yield return new(Key.P, Paused ? "RESUME" : "PAUSE_FLIGHT");
        else if (Flight.Leg == StationLeg.Hold)
        {
            if (Flight.Closed != Flight.Target) yield return new(Key.P, "CONTINUE_DOCK", true);
        }
        else yield return new(Key.P, Flight.Automatic ? "TAKE_OVER" : "ENABLE_AUTO", true);
        if (Flight.Orbit == null) yield return new(Key.V, Relative ? "HIDE_SPEED" : "SHOW_SPEED");
    }
}
