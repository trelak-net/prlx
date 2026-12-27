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
    }
}
