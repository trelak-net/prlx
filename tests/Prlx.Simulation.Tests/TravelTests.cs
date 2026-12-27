// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace Prlx.Simulation.Tests;

public class TravelTests
{
    private static readonly Scenario Basis = Scenario.Read(JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "m1.json"))));
    private const string Mars = "primary/mars", Deimos = "sat/mars-II";
    private static FlightSession Start() => new(Basis, HullType.Kepler);
    private static DockRequest Dock(string id) => new(id, null, false, false, false, 120, 100);

    private static FlightSession Reload(FlightSession flight, Action<JsonNode>? edit = null)
    {
        string path = Path.GetTempFileName();
        try
        {
            flight.Save(path);
            if (edit != null)
            {
                var json = JsonNode.Parse(File.ReadAllText(path))!;
                edit(json);
                File.WriteAllText(path, json.ToJsonString());
            }
            return FlightSession.Load(Basis, path);
        }
        finally { File.Delete(path); }
    }

    private static void Arrive(FlightSession flight)
    {
        for (int i = 0; i < 250000 && !flight.Orbiting && flight.Attached == null; i++)
            Assert.True(flight.Advance(long.MaxValue) > 0);
        Assert.True(flight.Orbiting || flight.Attached != null);
    }

    [Fact]
    public void PinsArePerSaveAndUnresolvedIdsAreRemovable()
    {
        var f = Start();
        var zenith = TravelPlace.Terminal(EarthStations.B);
        Assert.True(f.Pin(zenith));
        Assert.False(f.Pin(zenith));
        Assert.False(f.Pin(TravelPlace.Terminal(World.Far)));
        Assert.True(f.Pin(Deimos));
        Assert.True(f.Pin(Mars));
        var row = Assert.Single(f.TravelPlaces(), p => p.Id == zenith);
        Assert.Equal(PlaceSource.Nearby | PlaceSource.Pinned, row.Sources);
        var copy = Reload(f);
        Assert.False(copy.HasChanges);
        copy.Unpin(zenith);
        Assert.True(copy.HasChanges);
        Assert.Equal(PlaceSource.Nearby, Assert.Single(copy.TravelPlaces(), p => p.Id == zenith).Sources);
        Assert.Equal([Deimos, Mars], copy.Pins);
        Assert.Equal([zenith, Deimos, Mars], f.Pins);
        var old = Reload(f, json => { json.AsObject().Remove("Pins"); json.AsObject().Remove("Recent"); });
        Assert.Empty(old.Pins);
        Assert.Empty(old.Recent);
        var lost = Reload(f, json => json["Pins"] = new JsonArray("lost/123", "station/centauri"));
        Assert.DoesNotContain(lost.TravelPlaces(), p => p.Id == TravelPlace.Terminal(World.Far));
        var missing = Assert.Single(lost.TravelPlaces(), p => p.Missing);
        Assert.Empty(missing.Purposes);
        lost.Unpin(missing.Id);
        Assert.DoesNotContain("lost/123", lost.Pins);
    }

    [Fact]
    public void LandingIsASeparateActionAfterDocking()
    {
        var f = Start();
        var place = f.ResolvePlace(Mars)!;
        Assert.Equal([VisitPurpose.Land, VisitPurpose.Dock, VisitPurpose.Orbit], place.Purposes);
        var request = Dock(Assert.Single(place.Stations));
        var plan = f.PlanTravel(request).Plan!;
        Assert.Equal(new Berth(World.Mars, 1), plan.Destination);
        Assert.DoesNotContain(plan.Events, e => e.Leg == StationLeg.Landing);
        Assert.Empty(f.Recent);
        var trip = f.StartTravel(request, plan)!;
        Assert.True(trip.Cycling);
        Assert.False(trip.CanNavigate);
        Assert.Empty(trip.Recent);
        Arrive(trip);
        Assert.Equal(plan.Destination, trip.Attached);
        Assert.Equal([TravelPlace.Terminal(World.Mars)], trip.Recent);
        Assert.False(trip.Landing);
        Assert.True(trip.SurfaceFlight());
        ArriveOnSurface(trip);
        Assert.Equal(Mars, trip.Recent[0]);
    }

    private static void ArriveOnSurface(FlightSession trip)
    {
        while (trip.Powered) Assert.True(trip.Advance(long.MaxValue) > 0);
        Assert.True(trip.Landed);
    }

    [Fact]
    public void ApproveOnlyTheOfferedPort()
    {
        var f = Start();
        var request = Dock(World.Mars) with { Hold = true, Duration = 120 };
        var first = f.PlanTravel(request).Plan!;
        var d1 = first.Destination!.Value;
        Assert.Null(f.StartTravel(request with { Hold = false }, first));
        Assert.Null(f.StartTravel(request with { Duration = 100 }, first));
        Assert.Null(f.Reserved);
        Assert.True(f.ChangeClearance(d1));
        Assert.Null(f.StartTravel(request, first));
        Assert.Null(f.Reserved);
        Assert.Null(f.PlanTravel(request with { Manual = d1 }).Plan);
        Assert.Null(f.PlanTravel(request with { Manual = new(World.Mars, 7) }).Plan);
        Assert.Null(f.PlanTravel(request with { Manual = EarthStations.Outpost }).Plan);
        Assert.Null(f.PlanTravel(Dock(EarthStations.A) with { Manual = EarthStations.Home }).Plan);
        var extended = new Berth(World.Mars, -1);
        Assert.Equal(extended, f.PlanTravel(request with { Manual = extended }).Plan!.Destination);
        var replacement = f.PlanTravel(request).Plan!;
        Assert.Equal(new Berth(World.Mars, 2), replacement.Destination);
        Assert.Equal(StationLeg.Hold, replacement.Events[^1].Leg);
        var started = f.StartTravel(request, replacement)!;
        Assert.Equal(replacement.Destination, started.Reserved);
        Assert.Equal(120, started.DurationPercent);
        Assert.True(started.StopBeforeDocking);
        Assert.Equal(EarthStations.Home, f.Attached);
        Assert.Null(f.Reserved);
        Assert.Empty(f.Recent);
    }

    [Fact]
    public void BodyOnlyTravelAndRealVisits()
    {
        var f = Start();
        Assert.Equal([VisitPurpose.Orbit], f.ResolvePlace(Deimos)!.Purposes);
        Assert.Null(f.PlanTravel(new OrbitRequest(new(Deimos, OrbitKind.Polar), 100)).Plan);
        Assert.False(new CatalogOrbit(Deimos, OrbitKind.Low) { RaiseSteps = -1 }.Valid);
        Assert.False(new CatalogOrbit(Mars, OrbitKind.Low) { RaiseSteps = CatalogOrbit.MaxRaise + 1 }.Valid);
        foreach (var target in new[] { Deimos, Mars, Deimos })
        {
            var goal = new CatalogOrbit(target, target == Mars ? OrbitKind.Polar : OrbitKind.Low) { RaiseSteps = 2 };
            var request = new OrbitRequest(goal, 80);
            var plan = f.PlanTravel(request).Plan!;
            Assert.Null(plan.Destination);
            Assert.Equal(goal, plan.Orbit);
            var trip = f.StartTravel(request, plan)!;
            Assert.Null(trip.Reserved);
            Assert.False(trip.StopBeforeDocking);
            Assert.Equal(f.Recent, trip.Recent);
            Arrive(trip);
            f = Reload(trip);
            Assert.Equal(goal, f.Orbit);
            Assert.InRange(Math.Abs(goal.Altitude - f.OrbitHeight), 0, .1);
            Assert.Null(f.PlanTravel(request).Plan);
            Assert.Equal(target, f.Recent[0]);
        }
        Assert.Equal([Deimos, Mars], f.Recent);
        Assert.True(f.Pin(Mars));
        Assert.Equal(PlaceSource.Pinned | PlaceSource.Recent, Assert.Single(f.TravelPlaces(), p => p.Id == Mars).Sources);
        f.Unpin(Mars);
        Assert.Equal(PlaceSource.Recent, Assert.Single(f.TravelPlaces(), p => p.Id == Mars).Group);
        var empty = Reload(f, json => json.AsObject().Remove("Recent"));
        Assert.Empty(empty.TravelPlaces());
        Assert.True(empty.Pin(Deimos));
        Assert.Single(empty.TravelPlaces());
    }

    [Fact]
    public void ManualReleaseIgnoresTheLastRouteAndOtherPortClosures()
    {
        var f = Start();
        Assert.True(f.Configure(120, 100, true));
        Assert.True(f.ChangeClearance(EarthStations.Outpost));
        Assert.True(f.CanUndock);
        Assert.True(f.Release());
        Assert.False(f.CanUndock);
        Assert.Null(f.Reserved);
        Assert.False(f.CancelRoute());
        f = Reload(f);
        f.Advance(long.MaxValue);
        Assert.True(f.FreeFlight);
        Assert.False(f.Automatic);
        Assert.Equal(EarthStations.Outpost, f.Closed);
        Assert.Null(f.Reserved);
        var orbit = new OrbitRequest(new(Deimos, OrbitKind.Low), 100);
        var preview = f.PlanTravel(orbit);
        Assert.True(preview.Plan != null, preview.Issue.ToString());
        Assert.DoesNotContain(preview.Plan.Events, e => e.Leg == StationLeg.Unlocking);
        var transfer = f.StartTravel(orbit, preview.Plan)!;
        Assert.Equal(f.Ship, transfer.Route[0].From);
        Assert.Equal(f.Tick, transfer.Route[0].Start);
        Arrive(transfer);
        Assert.Equal(orbit.Orbit, transfer.Orbit);
    }

    [Theory]
    [InlineData(World.Moon)]
    [InlineData(World.Mars)]
    [InlineData("neptune")]
    public void UndockAwayFromEarthAndChooseANewOrbit(string id)
    {
        var start = Start();
        var request = Dock(id);
        var f = start.StartTravel(request, start.PlanTravel(request).Plan!)!;
        Arrive(f);
        var berth = f.Attached!.Value;
        Assert.True(f.Release());
        f.Advance(f.Rate);
        f = Reload(f);
        f.Advance(long.MaxValue);
        Assert.True(f.FreeFlight);
        Assert.Null(f.Reserved);
        var port = f.PortAt(berth, f.Seconds);
        var receiver = f.Receiver.At(f.Ship);
        Assert.InRange((receiver.Velocity - port.Velocity).Dot(port.Normal), f.Limits.Release - .001, f.Limits.Release + .001);
        Assert.InRange((receiver.Spin - port.Spin).Length, 0, 1e-10);
        for (int i = 0; i < 15 * f.Rate; i++) f.Step();
        Assert.InRange(f.Distance, 5, 8);
        f = Reload(f);
        var divert = new OrbitRequest(new(Deimos, OrbitKind.Low), 100);
        var result = f.PlanTravel(divert);
        Assert.True(result.Plan != null, result.Issue.ToString());
        var next = f.StartTravel(divert, result.Plan)!;
        Assert.Equal(f.Tick, next.Tick);
        Assert.Equal(f.Ship, next.Ship);
        Assert.False(next.Cycling);
        Arrive(next);
        Assert.Equal(divert.Orbit, next.Orbit);
    }

    [Fact]
    public void ReplanDuringCruiseAndAfterCoastingWithoutRestartingTheFlight()
    {
        var start = Start();
        var outbound = Dock(World.Mars);
        var f = start.StartTravel(outbound, start.PlanTravel(outbound).Plan!)!;
        while (f.Leg != StationLeg.Transfer) Assert.True(f.Advance(long.MaxValue) > 0);
        f.Advance(f.UntilEvent / 2);
        var before = f.Ship;
        long tick = f.Tick;
        var newGoal = Dock(World.Moon);
        var preview = f.PlanTravel(newGoal);
        Assert.True(preview.Plan != null, preview.Issue.ToString());
        Assert.Equal(before, f.Ship);
        Assert.Equal(World.Mars, f.Reserved?.StationId);
        Assert.Equal(tick, preview.Plan.DepartureTick);
        Assert.DoesNotContain(preview.Plan.Events, e => e.Leg is StationLeg.Depart or StationLeg.Unlocking);
        var redirected = f.StartTravel(newGoal, preview.Plan)!;
        Assert.Equal(before, redirected.Route[0].From);
        Assert.Equal(tick, redirected.Route[0].Start);
        Assert.Equal(World.Moon, redirected.Reserved?.StationId);
        Arrive(redirected);
        Assert.Equal(World.Moon, redirected.Attached?.StationId);
        Assert.True(f.CancelRoute());
        Assert.Null(f.Reserved);
        Assert.False(f.Automatic);
        Assert.Empty(f.Route);
        Assert.Equal(before, f.Ship);
        Assert.Equal(tick, f.Tick);
        Assert.False(f.CancelRoute());
        f = Reload(f);
        f.Step();
        Assert.Equal(tick + 1, f.Tick);
        Assert.Equal(default, f.LastCommand);
        Assert.InRange((f.Ship.Position - before.Position - before.Velocity / f.Rate).Length, 0, .001);
        Assert.Null(f.StartTravel(newGoal, preview.Plan));
        var orbit = new OrbitRequest(new(Deimos, OrbitKind.Low), 120);
        var result = f.PlanTravel(orbit);
        Assert.True(result.Plan != null, result.Issue.ToString());
        var resumed = f.StartTravel(orbit, result.Plan)!;
        Assert.Equal(f.Ship, resumed.Route[0].From);
        Arrive(resumed);
        Assert.Equal(orbit.Orbit, resumed.Orbit);
    }

    [Fact]
    public void LookingAtADiversionPreservesTheReservationAndReturn()
    {
        var f = Start();
        var initial = Dock(EarthStations.B) with { Return = true, Hold = true };
        var trip = f.StartTravel(initial, f.PlanTravel(initial).Plan!)!;
        while (trip.Cycling) trip.Advance(100000);
        Assert.True(trip.CanDivert);
        var target = trip.Target;
        var request = Dock(EarthStations.A) with { Manual = new(EarthStations.A, 2) };
        var preview = trip.PlanTravel(request).Plan!;
        Assert.Equal(EarthStations.Home, trip.ReturnPort);
        Assert.Equal(target, trip.Reserved);
        Assert.Equal(target, trip.Target);
        Assert.False(trip.CanAssign(target));
        Assert.Empty(trip.Recent);
        var redirected = trip.StartTravel(request, preview)!;
        Assert.Equal(request.Manual, redirected.Target);
        Assert.Null(redirected.ReturnPort);
        Assert.Equal(EarthStations.Home, trip.ReturnPort);
        Assert.True(trip.CancelRoute());
        Assert.Null(trip.ReturnPort);
        Assert.Null(trip.Reserved);
        Assert.True(trip.FreeFlight);
        Assert.NotNull(trip.PlanTravel(Dock(EarthStations.B)).Plan);
    }
}
