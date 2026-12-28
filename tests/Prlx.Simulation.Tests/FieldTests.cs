// SPDX-License-Identifier: MIT
using System.Text.Json;
using Xunit;

namespace Prlx.Simulation.Tests;

public class FieldTests
{
    private static readonly Scenario Basis = Scenario.Read(JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "m1.json"))));

    private static FlightSession Reload(FlightSession f)
    {
        string file = Path.GetTempFileName();
        try
        {
            f.Save(file);
            var copy = FlightSession.Load(Basis, file);
            Assert.Equal(f.Current, copy.Current);
            Assert.Equal(f.Lock, copy.Lock);
            Assert.Equal(f.Pilot, copy.Pilot);
            Assert.False(copy.HasChanges);
            return copy;
        }
        finally { File.Delete(file); }
    }

    private static void Work(FlightSession f, int seconds = 140)
    {
        for (int i = 0; i < f.Rate * seconds && !f.ReadyForTask; i++) f.Advance(100000);
        Assert.True(f.ReadyForTask, $"{f.Lock} {f.Pilot.Position}, target {f.TaskPoint} at {f.TaskDistance} m");
    }

    [Theory]
    [InlineData(HullType.Kepler)]
    [InlineData(HullType.Polaris)]
    [InlineData(HullType.Manta)]
    [InlineData(HullType.Gemini)]
    public void DriftAndReboardMovingShip(HullType hull)
    {
        var f = new FlightSession(Basis, hull);
        Assert.True(f.Release());
        f.Advance(10000);
        for (int i = 0; i < f.Rate * 5; i++) f.Step();
        var ship = f.CopyForPlanning();
        Assert.True(f.Airlock());
        Assert.Equal(LockStep.Vent, f.Lock);
        Assert.False(f.CanNavigate);
        var velocity = f.Ship.Velocity + f.Ship.Attitude.Apply(f.Ship.Omega.Cross(f.HatchPoint));
        Assert.Equal(velocity, f.InertialPilot.Velocity);
        for (int i = 0; i < 13 * f.Rate; i++)
        {
            f.Step(i < 7 * f.Rate ? Spacewalk.Pack.Input(-Vec3.Right, default, false) : default);
            ship.Step();
            Assert.Equal(ship.Ship, f.Ship);
            if (i == f.Rate) f = Reload(f);
        }
        Assert.False(f.Assist);
        Assert.True((f.Pilot.Position - f.HatchPoint).Length > 9);
        f = Reload(f);
        Assert.True(f.ReturnToHatch());
        Work(f);
        Assert.Equal(LockStep.Board, f.Lock);
        Assert.Equal(0, f.OuterDoor);
        Assert.True(Reload(f).Airlock());
    }

    private static void Exit(FlightSession f, string id)
    {
        Assert.True(f.Airlock());
        for (int i = 0; i < 4 * f.Rate; i++) f.Step();
        Assert.Equal(DeviceIssue.None, f.SelectDevice(id));
        Work(f);
    }

    private static void Install(FlightSession f, string id)
    {
        Exit(f, id);
        Assert.True(f.RenameDevice("Alfa 7"));
        Assert.Equal(DeviceIssue.None, f.HandleDevice());
        Assert.Equal(FieldWork.Install, f.Work);
        Work(f);
        Assert.Equal(DeviceIssue.None, f.HandleDevice());
        Assert.Equal(FieldWork.Commission, f.Work);
        Work(f);
        Assert.Equal(DeviceIssue.None, f.HandleDevice());
        Assert.True(f.Equipment!.Commissioned);
    }

    private static void Recover(FlightSession f)
    {
        Work(f);
        Assert.Equal(DeviceIssue.None, f.HandleDevice());
        Assert.Equal(DeviceIssue.None, f.HandleDevice(recover: true));
        Assert.True(f.Carrying);
        Work(f);
        Assert.Equal(DeviceIssue.None, f.HandleDevice());
        Work(f);
        Assert.True(f.Airlock());
        Assert.Equal(Activity.Cabin, f.Control);
        Assert.Contains(f.Devices, d => d.Name == "Alfa 7" && d.Site == DeviceSite.Rack && d.Calibrations?.Length == 2);
    }

    private static void Travel(FlightSession f, StationLeg destination)
    {
        for (int i = 0; i < 200000 && f.Leg != destination && !f.Failed; i++) f.Advance(100000000);
        Assert.Equal(destination, f.Leg);
    }

    [Theory]
    [InlineData(HullType.Kepler)]
    [InlineData(HullType.Polaris)]
    [InlineData(HullType.Manta)]
    [InlineData(HullType.Gemini)]
    public void TelescopeFollowsRotatingStation(HullType hull)
    {
        var f = new FlightSession(Basis, hull);
        var occupied = f.Berths(EarthStations.A).Except([EarthStations.Home]).ToArray();
        Assert.True(f.ApproachClear(EarthStations.Home, occupied));
        Assert.False(f.ApproachClear(EarthStations.Home, EarthStations.Home));
        Install(f, "optics-01");
        var first = f.DeviceAt("optics-01", f.Seconds);
        Assert.True(f.ReturnToHatch());
        Work(f);
        Assert.True(f.Airlock());
        f.Advance(90L * 86400 * f.Rate);
        f = Reload(f);
        var moved = f.DeviceAt("optics-01", f.Seconds);
        Assert.True((moved.Position - first.Position).Length > 10000);
        Exit(f, "optics-01");
        Recover(f);
    }

    [Fact]
    public void UnsafeMotionsLeaveTheRackIntact()
    {
        var f = new FlightSession(Basis, HullType.Kepler);
        Exit(f, "optics-01");
        Assert.Equal(DeviceIssue.Hull, f.DeviceClearance(default, true));
        Assert.Equal(DeviceIssue.Exhaust, f.DeviceClearance(f.Profile!.Nozzle + Vec3.Back, true));
        Assert.Equal(DeviceIssue.Station, f.DeviceClearance(new(-22, 0, -30), true));
        Assert.Equal(DeviceSite.Rack, f.Equipment!.Site);
        Assert.True(f.Airlock());
        Assert.True(f.ReturnToHatch());
        Work(f);
        Assert.True(f.Airlock());
        Work(f);
        Assert.True(f.Airlock());
        Assert.All(f.Devices, d => Assert.Equal(DeviceSite.Rack, d.Site));
    }

    [Fact]
    public void FreeProbeInheritsRotationAndSeparationImpulse()
    {
        var f = new FlightSession(Basis, HullType.Kepler);
        Assert.True(f.Release());
        Travel(f, StationLeg.Coast);
        Install(f, "optics-01");
        var d = f.Equipment!;
        var body = d.Anchor;
        Assert.Equal(DeviceSite.Space, d.Site);
        Assert.Equal(body, f.DeviceAt(d.Id, d.ReleasedTick / (double)f.Rate));
        Assert.Equal(.04, d.DeltaV.Length, 8);
        var omega = f.Ship.Attitude.Apply(f.Ship.Omega);
        var attachment = f.Ship.Velocity + omega.Cross(body.Position - f.Ship.Position);
        Assert.InRange((attachment + d.DeltaV - body.Velocity).Length, 0, 1e-8);
        var later = f.DeviceAt(d.Id, f.Seconds + 300);
        Assert.True((later.Position - body.Position).Length > 100000);
        Assert.Equal(later, Reload(f).DeviceAt(d.Id, f.Seconds + 300));
        Recover(f);
    }

    [Theory]
    [InlineData(World.Moon)]
    [InlineData(World.Mars)]
    public void SurfaceCameraRecordsAscentAndCanBeRetrieved(string id)
    {
        var f = new FlightSession(Basis, HullType.Kepler);
        var request = new LandingRequest(id, 120, 100);
        f = f.StartTravel(request, f.PlanTravel(request).Plan!)!;
        Travel(f, StationLeg.Landed);
        Install(f, "camera-01");
        Assert.True(f.ReturnToHatch());
        Work(f);
        Assert.True(f.Airlock());
        Assert.True(f.SurfaceFlight());
        var slow = f.CopyForPlanning();
        for (int i = 0; i < 31 * slow.Rate; i++) slow.Step();
        Travel(f, StationLeg.Docked);
        Assert.Equal(31, f.AscentFrames.Count);
        Assert.Equal(slow.AscentFrames, f.AscentFrames);
        f.Advance(30L * 86400 * f.Rate);
        f = Reload(f);
        Assert.Equal(slow.AscentFrames, f.AscentFrames);
        f = f.StartTravel(request, f.PlanTravel(request).Plan!)!;
        Travel(f, StationLeg.Landed);
        Exit(f, "camera-01");
        Recover(f);
        Assert.Equal(slow.AscentFrames, Reload(f).AscentFrames);
    }

    [Fact]
    public void RevisitAfterRemoteTrim()
    {
        FlightSession f = new(Basis, HullType.Gemini);
        void Fly(LibrationTarget target)
        {
            var request = new OrbitRequest(target.Destination(), 100);
            var (plan, issue) = f.PlanTravel(request);
            Assert.True(plan != null, issue.ToString());
            f = f.StartTravel(request, plan)!;
            while (f.Cycling || f.Powered) Assert.True(f.Advance(long.MaxValue) > 0);
            Assert.True(f.Orbiting);
        }
        Fly(new("em", 2));
        Install(f, "optics-01");
        Assert.True(f.ReturnToHatch());
        Work(f);
        Assert.True(f.Airlock());
        Fly(new("se", 2));
        var track = Assert.Single(f.ProbeDestinations());
        Assert.Equal("em/L2", track.Id);
        var probe = track.Probe!;
        double elapsed = f.Seconds - probe.Epoch;
        Assert.InRange(probe.Drift.Length, .0399, .0401);
        Assert.True(elapsed * probe.Drift.Length > 100);
        double sent = f.Seconds;
        var sender = RadioWave.Solar(f.Ship.Position, sent);
        Assert.True(f.TrimProbe(probe.Id));
        int order = f.SendScience(new(probe.Id, "neptune", Joint: false));
        Assert.Equal(1, order);
        Assert.False(f.TrimProbe(probe.Id));
        f = Reload(f);
        var corrected = Assert.Single(f.ProbeDestinations());
        double arrival = corrected.Probe!.CorrectionTime!.Value;
        Assert.True(arrival > f.Seconds);
        var aim = f.DeviceAt(probe.Id, arrival);
        Assert.InRange(Math.Abs((RadioWave.Solar(aim.Position, arrival) - sender).Length / RadioWave.C - (arrival - sent)), 0, 1e-6);
        Assert.InRange((aim.Velocity - track.System.At(2, arrival).Velocity).Length, 0, .00001);
        Assert.Equal(f.ScienceOrder(order).Command, arrival, 6);
        Fly(corrected);
        f = Reload(f);
        var plate = Assert.Single(f.ScienceReports, r => r.Order == order && r.Plate != null).Plate!;
        Assert.Equal(probe.Id, plate.Site);
        Assert.Equal(f.DeviceAt(probe.Id, plate.Epoch), plate.Observer);
        var device = f.DeviceAt(probe.Id, f.Seconds);
        Assert.InRange((f.Ship.Position - device.Position).Length, 34.99, 35.01);
        Assert.Equal(device.Velocity, f.Ship.Velocity);
        Exit(f, probe.Id);
        Recover(f);
        f = Reload(f);
        Assert.Empty(f.ProbeDestinations());
        Assert.DoesNotContain(probe.Id, f.ObservingSites);
        Assert.Contains(f.ScienceReports, r => r.Plate == plate);
    }
}
