// SPDX-License-Identifier: MIT
using Prlx.Simulation;

namespace Prlx.Game;

internal readonly record struct HudAction(string Id, string Label, bool Primary = false, string? Operation = null, Berth? Target = null);

public partial class SessionScene
{
    private int? _correction;
    internal int Proposed => _correction ?? Flight.OrbitOffsetKm;
    internal HudAction[] Interactions => Top.Interactions;

    // Include the concrete operation and target in the identity of a live HUD row.
    internal IEnumerable<HudAction> Operations()
    {
        if (Flight.CanSeparate) yield return new("dock.separate", "KEY_DOCK_SEPARATE", true);
        if (Flight.Cycling || Flight.Failed || Flight.EndOfData) yield break;
        var site = Flight.Attached ?? Flight.Target;
        if (Flight.Control != Activity.Cabin)
        {
            if (Flight.ReadyForTask)
                yield return Flight.Returning ? new("world.interact", "EMBARK", true, "ship.board", site) :
                    Flight.Equipment is { } d ? new("world.interact", WorkLabel(Flight.Work), true, d.Id, site) :
                    Flight.Control == Activity.Walk ? new("world.interact", "COLLECT", true, "sample.collect", site)
                    : new("world.interact", "INSPECT", true, "nozzle.inspect", site);
            foreach (var action in EquipmentActions()) yield return action;
            if (Flight.AscentFrames.Count > 0 && Flight.Equipment?.Id == "camera-01" && Flight.ReadyForTask)
                yield return new("suit.frames", "KEY_SUIT_FRAMES");
            if (Flight.Lock == LockStep.Outside && !Flight.Returning)
                yield return new("suit.return", "RETURN_SHIP");
            yield return new("suit.assist", Flight.Assist ? "ASSIST_OFF" : "ASSIST_ON", !Flight.ReadyForTask);
            yield break;
        }
        if (Flight.Cargo is { } cargo)
        {
            yield return new("transit.forward", cargo.Direction == 0 ? "FORWARD" : "BRAKE", true);
            yield return new("transit.reverse", "REVERSE", true);
            yield break;
        }
        if (Flight.ReturnPort != null)
            yield return new("flight.cancel_return", "CANCEL_TRIP", Flight.DepartureTick != null, Target: Flight.ReturnPort);
        if (Flight.CanPilotRoute && _correction == null)
            yield return new("pilot.assist", Flight.Automatic ? "TAKE_OVER" : "ENABLE_AUTO");
        if (Flight.Review)
        {
            yield return _correction == null ? new("orbit.continue", "KEEP_ORBIT", true) : new("orbit.apply", "APPLY_ORBIT", true);
            if (Proposed > 20) yield return new("orbit.lower", "LOWER");
            if (Proposed < 500) yield return new("orbit.raise", "RAISE");
            if (_correction != null) yield return new("ui.back", "UNDO");
        }
        if (Flight.Landed || Flight.Attached != null)
        {
            if (Flight.Attached?.StationId == World.Relay && Flight.Located && !Flight.Identified)
                yield return new("world.interact", "SCAN", true, "relay.scan", site);
            yield return new("world.interact", Flight.Landed ? "EXIT" : "SUIT", Flight.Landed, "ship.exit", site);
            if (Flight.AtGate) yield return new("transit.start", "CARGO", true, Target: site);
            if (Flight.CanUndock)
                yield return new("dock.undock", "RELEASE", Target: site);
        }
        if (Flight.Review || Flight.Landed || Flight.Attached != null)
        {
            if (_correction == null && site.StationId is World.Moon or World.Mars && Flight.Seconds + 12000 <= World.Duration)
                yield return Flight.Landed ? new("flight.ascent", "LIFT_OFF", true, Target: site) : new("flight.land", "LAND_NOW", true, Target: site);
            yield break;
        }
        if (Flight.CanExit)
            yield return new("world.interact", "SUIT", false, "ship.exit", site);
        if (Flight.Orbiting) yield break;
        if (Flight.CanRequestDocking)
            yield return new("dock.request", Flight.RequestedDocking ? "PORT_CHANGE" : "KEY_DOCK_REQUEST", true);
        if (Flight.RequestedDocking) yield return new("dock.separate", "PORT_RELEASE");
        if (WorldContext == "hold" && !Flight.Blocked(Flight.Target))
            yield return new("dock.proceed", "CONTINUE_DOCK", true, Target: Flight.Target);
        if (WorldContext == "local" && !Flight.FreeFlight) yield return new("pilot.assist", Flight.Automatic ? "TAKE_OVER" : "ENABLE_AUTO", true);
        if (Flight.CanStabilize)
        {
            yield return new("pilot.stop", "KEY_PILOT_STOP");
            yield return new("pilot.damping", Flight.FlightAssist ? "DAMPING_OFF" : "DAMPING_ON");
        }
        if (Flight.Orbit == null && !Flight.OnSite) yield return new("flight.relative_speed", Relative ? "HIDE_SPEED" : "SHOW_SPEED");
    }

    internal bool CanChangeSpeed => !Flight.Failed && !Flight.EndOfData && Flight.Control == Activity.Cabin &&
        (!Flight.Review || TimeControl != TimeMode.Automatic);

    private void WorldAction(string id)
    {
        if (id is "camera.mount" or "camera.atlas" && Flight.Control != Activity.Cabin) return;
        if (id.StartsWith("camera.") && Notice is "NO_DESTINATION" or "NO_POINTING") Notice = null;
        if (id == "camera.mount")
        {
            if (Flight.Profile == null) { Notice = "UNAVAILABLE"; return; }
            if (Camera == 8 || View.Mount < 0) View.ResetMount((View.Mount + 1) % 3);
            Camera = 8;
            return;
        }
        if (id == "camera.atlas")
        {
            Camera = 7;
            if (!Images.Pending && !Images.RequestAtlas(Flight)) Notice = "UNAVAILABLE";
            return;
        }
        if (id == "camera.destination")
        {
            if (!Flight.HasFlightTarget) { Notice = "NO_DESTINATION"; return; }
            if (Flight.ScopeDestination is not { } target) { Notice = "NO_POINTING"; return; }
            if (Flight.Orbit == null && !Flight.SurfaceDestination)
            {
                Information();
                if (!Articles.Contains(target)) Top.Targets = [target, .. Articles];
                SelectArticle(Array.IndexOf(Articles, target));
                Notice = "HOST_ONLY";
            }
            else
            {
                Open(Screen.Telescope);
                Top.Targets = [target];
                SelectArticle(0);
            }
            return;
        }
        if (id.StartsWith("camera.view_")) { Camera = id[^1] - '0'; return; }
        if (id is "clock.faster" or "clock.slower")
        {
            if (CanChangeSpeed)
            {
                int maximum = TimeControl == TimeMode.Automatic && Flight.Landing && !Flight.Cycling
                    ? Array.IndexOf(Scales, SpeedLimit) : Scales.Length - 1;
                int priorSpeed = Speed;
                _scale = Math.Clamp(Math.Min(_scale, maximum) + (id == "clock.faster" ? 1 : -1), 0, maximum);
                if (priorSpeed != Speed) _budget = 0;
            }
            return;
        }
        var actions = Operations().Where(a => a.Id == id).ToArray();
        if (actions.Length > 1)
        {
            Open(Screen.Interaction);
            Top.Interactions = actions;
        }
        else if (actions.Length == 1) RunOperation(actions[0]);
    }

    internal void RunOperation(HudAction action)
    {
        if (Page != Screen.Flight || !Controls.Applies(action.Id, WorldContext) || !Operations().Contains(action))
        { Notice = "TARGET_MISSING"; return; }
        Notice = null;
        switch (action.Id)
        {
            case "ui.back": _correction = null; break;
            case "pilot.stop":
                SuspendInput();
                Flight.Stabilize();
                SetFlightSpeed(1);
                break;
            case "pilot.damping":
                Flight.ToggleFlightAssist();
                SetFlightSpeed(1);
                break;
            case "pilot.assist":
                SuspendInput();
                _budget = 0;
                if (Flight.Automatic)
                {
                    Flight.TakeControl();
                    if (Flight.Automatic) Notice = RouteFailure(Flight.Issue);
                    else SetFlightSpeed(1);
                }
                else if (!Flight.ResumeGuidance()) Notice = RouteFailure(Flight.Issue);
                else if (Flight.Powered) SetFlightSpeed(Flight.Landing ? 10 : 100000);
                break;
            case "dock.proceed":
            case "orbit.continue":
                if (!Flight.ResumeGuidance()) Notice = RouteFailure(Flight.Issue);
                else if (TimeControl == TimeMode.Events) _scale = 0;
                break;
            case "world.interact" when Flight.Equipment != null:
            case "suit.instrument":
            case "suit.service":
            case "suit.recover":
            case "suit.rename":
            case "suit.frames": DeviceAction(action.Id); break;
            case "suit.return": Flight.ReturnToHatch(); break;
            case "suit.assist": Flight.ToggleAssist(); break;
            case "orbit.raise":
            case "orbit.lower":
                int height = Math.Clamp(Proposed + (action.Id == "orbit.raise" ? 25 : -25), 20, 500);
                _correction = height == Flight.OrbitOffsetKm ? null : height;
                break;
            case "orbit.apply":
                var copy = Flight.CopyForPlanning();
                if (copy.Configure(Proposed, Flight.DurationPercent, true) && copy.Correct())
                {
                    Flight = copy;
                    _correction = null;
                    if (TimeControl == TimeMode.Events) _scale = 0;
                }
                else Notice = RouteFailure(copy.Issue);
                break;
            case "flight.cancel_return": Flight.CancelReturn(); Notice = "DELAYED"; break;
            case "flight.relative_speed": Relative = !Relative; break;
            case "transit.start":
                if (Flight.OpenTransit(new TransitHull(1600, 3000, 0, 0))) { Camera = 3; Paused = false; SetFlightSpeed(100); }
                break;
            case "transit.forward":
            case "transit.reverse":
                Flight.CargoDirection(action.Id == "transit.reverse" ? 1 : Flight.Cargo!.Direction == 0 ? -1 : 0);
                Paused = false;
                SetFlightSpeed(100);
                break;
            case "world.interact" when action.Operation == "relay.scan":
                if (Flight.InspectRelay()) { Camera = 3; if (Store(_checkpoint)) Notice = "LINK"; }
                break;
            case "world.interact":
                if (Flight.Airlock())
                {
                    SetFlightSpeed(1);
                    Camera = 4;
                    if (Flight.Control == Activity.Cabin) Store(_checkpoint);
                    else Paused = false;
                }
                break;
            case "flight.land":
            case "flight.ascent":
                if (Flight.SurfaceFlight())
                {
                    _draft = null;
                    Paused = false;
                    _budget = 0;
                    SetFlightSpeed(Flight.Landing ? 10 : 100);
                }
                else Notice = "NO_ROUTE";
                break;
            case "dock.request": DockingRequest(); break;
            case "dock.separate":
                if (Flight.CanSeparate ? Flight.Separate() : Flight.CancelRoute())
                {
                    _budget = 0;
                    SetFlightSpeed(1);
                    Notice = "PORT_CANCEL";
                }
                break;
            case "dock.undock":
                if (Flight.Release()) { _draft = null; Paused = false; SetFlightSpeed(1); }
                else Notice = "ROUTE_DEPARTURE";
                break;
        }
        CheckOwner();
    }
}
