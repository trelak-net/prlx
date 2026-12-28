// SPDX-License-Identifier: MIT
using System.Text.Json;
using Prlx.Game;
using Xunit;

namespace Prlx.Simulation.Tests;

public class DockingRequestTests
{
    private static readonly Scenario Basis = Scenario.Read(JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "m1.json"))));

    private static FlightSession Release()
    {
        FlightSession f = new(Basis, HullType.Kepler);
        Assert.True(f.Release());
        Assert.False(f.CanRequestDocking);
        f.Advance(1000);
        Assert.True(f.FreeFlight);
        return f;
    }

    private static FlightSession Reload(FlightSession f)
    {
        string path = Path.GetTempFileName();
        try
        {
            f.Save(path);
            return FlightSession.Load(Basis, path);
        }
        finally { File.Delete(path); }
    }

    private static void Arrive(FlightSession f, Berth port)
    {
        for (int i = 0; i < 220000 && !f.Failed && f.Attached == null; i++) f.Advance(long.MaxValue);
        Assert.Equal(port, f.Attached);
        Assert.Equal(ContactResult.Captured, f.LastContact!.Value.Result);
        Assert.False(f.RequestedDocking);
        Assert.Null(f.Reserved);
    }

    [Fact]
    public void ClearanceChangesDoNotMoveTheShip()
    {
        var map = new ControlMap();
        Assert.Equal("dock.request", map.Find("local", "Ctrl+KeyD")?.Id);
        Assert.Equal("dock.traffic", map.Find("ports", "KeyO")?.Id);
        var f = Release();
        var ship = f.Ship;
        Assert.Equal(14, f.NearbyPorts().Length);
        Berth next = new(EarthStations.A, 2), adjacent = new(EarthStations.A, 3);
        Assert.Equal(PortStatus.OutOfRange, f.RequestDocking(EarthStations.Outpost));
        Assert.Equal(PortStatus.Incompatible, f.RequestDocking(new(EarthStations.A, 20)));
        Assert.True(f.SetOccupied(adjacent, true));
        Assert.True(f.ChangeClearance(next));
        Assert.Equal(PortStatus.Closed, f.RequestDocking(next));
        Assert.Equal(PortStatus.Occupied, f.RequestDocking(adjacent));
        Assert.True(f.ChangeClearance(next));
        Assert.Equal(PortStatus.Reserved, f.RequestDocking(next));
        Assert.Equal(PortStatus.Occupied, f.RequestDocking(adjacent));
        f = Reload(f);
        Assert.Equal(next, f.Reserved);
        Assert.True(f.RequestedDocking);
        Assert.True(f.IsOccupied(adjacent));
        Assert.True(f.ChangeClearance(next));
        Assert.Null(f.Reserved);
        Assert.True(f.FreeFlight);
        Assert.Equal(ship, f.Ship);
        Assert.Equal(PortStatus.Reserved, f.RequestDocking(EarthStations.Home));
        Assert.Equal(ship, f.Ship);
        Assert.True(f.CancelRoute());
        Assert.Equal(ship, f.Ship);
        Assert.False(f.SetOccupied(EarthStations.Home, true));
        Assert.True(f.ChangeClearance(next));
        Assert.Equal(PortStatus.Reserved, f.RequestDocking(next));
        Assert.True(f.SetOccupied(next, true));
        Assert.True(f.FreeFlight);
        Assert.Null(f.Reserved);
    }

    [Fact]
    public void TrafficKeepsTheReservationThroughReleaseAndRestoresMidMotion()
    {
        var f = Release();
        var port = new Berth(EarthStations.A, 2);
        Assert.False(f.ToggleTraffic(EarthStations.Home));
        Assert.True(f.ToggleTraffic(port));
        Assert.False(f.ToggleTraffic(port));
        Assert.Equal(PortStatus.Occupied, f.RequestDocking(port));
        Assert.Equal(ShuttlePose.Corridor + Coupling.Stroke, f.TrafficAt(port)!.Value.Coupling.Gap);
        void Fly(int ticks)
        {
            for (int i = 0; i < ticks; i++) f.Step();
        }
        Fly(30 * f.Rate);
        var here = f.TrafficAt(port);
        Assert.InRange(here!.Value.Coupling.Gap, 60, 63);
        f = Reload(f);
        Assert.Equal(here, f.TrafficAt(port));
        Fly((ShuttlePose.Duration - 30) * f.Rate);
        Assert.Equal(TrafficPhase.Docked, f.TrafficAt(port)!.Value.Phase);
        Assert.True(f.ToggleTraffic(port));
        Assert.False(f.SetOccupied(port, false));
        Fly(3 * f.Rate);
        Assert.Equal(TrafficPhase.Leaving, f.TrafficAt(port)!.Value.Phase);
        f = Reload(f);
        Fly((ShuttlePose.Duration - 3) * f.Rate - 1);
        Assert.True(f.IsOccupied(port));
        Assert.Null(f.Reserved);
        f.Step();
        Assert.Null(f.TrafficAt(port));
        Assert.False(f.IsOccupied(port));
        Assert.Equal(PortStatus.Reserved, f.RequestDocking(port));
    }

    [Fact]
    public void CrossAnOccupiedAxisAndCompareWithAnEmptyBerth()
    {
        var f = Release();
        var next = new Berth(EarthStations.A, 2);
        Assert.True(f.ToggleFlightAssist());
        var clear = f.CopyForPlanning();
        Assert.True(f.SetOccupied(next, true));
        var input = f.Craft.Input(new(-1, .58, 0), default, false);
        for (int i = 0; i < 17 * f.Rate && !f.Failed; i++)
        {
            f.Step(input);
            clear.Step(input);
        }
        Assert.Equal(StationLeg.Impact, f.Leg);
        Assert.True(clear.FreeFlight);
        Assert.Equal(clear.Tick, f.Tick);
        Assert.Equal(clear.Ship, f.Ship);
    }

    [Fact]
    public void ManualApproachToD02WithDiscreteThrustersAndDamping()
    {
        var f = Release();
        Berth next = new(EarthStations.A, 2);
        Assert.Equal(PortStatus.Reserved, f.RequestDocking(next));
        Assert.True(f.ToggleFlightAssist());
        // Fly Kepler between parallel docking axes with full digital thrust pulses.
        static double Pulse(double error, double drift)
        {
            if (Math.Abs(error) < .001 && Math.Abs(drift) < .005) return 0;
            var target = -Math.CopySign(Math.Min(Math.Abs(error), Math.Sqrt(.6 * Math.Abs(error))), error);
            return Math.Sign(target - drift);
        }
        for (int i = 0; i < 24000 && !f.Cycling && !f.Failed; i++)
        {
            var r = f.Approach;
            double normal = i < 360 ? 1 : r.Lateral > .003 ? 0 : r.Closing < .16 ? -1 : 1;
            f.Step(f.Craft.Input(new(Pulse(r.X, r.Vx), Pulse(r.Y, r.Vy), normal), default, false));
            Assert.False(f.Automatic);
        }
        Assert.Equal(StationLeg.Locking, f.Leg);
        Arrive(f, next);
    }

    [Fact]
    public void LunarReleaseAndCheckedHandover()
    {
        FlightSession f = new(Basis, HullType.Kepler);
        Berth luna = new(World.Moon, 1);
        Assert.True(f.Select(luna));
        Assert.True(f.Release(true));
        Arrive(f, luna);
        Assert.True(f.Release());
        f.Advance(1000);
        for (int i = 0; i < 1400; i++) f.Step();
        Assert.Equal(PortStatus.Reserved, f.RequestDocking(luna));
        f = Reload(f);
        Assert.False(f.Automatic);
        Assert.True(f.ResumeGuidance());
        Arrive(f, luna);
    }

    [Fact]
    public void RejectedContactRequiresSeparationAndFreshClearance()
    {
        var f = Release();
        for (int i = 0; i < 600; i++) f.Step();
        for (int i = 0; i < 900 && !f.Failed; i++) f.Step(f.Craft.Input(-Vec3.Back, default, false));
        Assert.True(f.LastContact!.Value.Result.HasFlag(ContactResult.NotCleared));
        Assert.True(f.Separate());
        Assert.True(f.FreeFlight);
        Assert.Null(f.Reserved);
        Assert.False(f.Separate());
        Assert.True(f.Approach.Closing < 0);
        for (int i = 0; i < 600; i++) f.Step();
        Assert.Equal(PortStatus.Reserved, f.RequestDocking(EarthStations.Home));
        Assert.True(f.ResumeGuidance());
        Arrive(f, EarthStations.Home);
    }

    [Fact]
    public void RerouteAroundOccupiedPortAndWithdrawInFlight()
    {
        var f = Release();
        Berth next = new(EarthStations.A, 2);
        Assert.Equal(PortStatus.Reserved, f.RequestDocking(next));
        Assert.True(f.ResumeGuidance());
        for (int i = 0; i < 300; i++) f.Step();
        Assert.True(f.ChangeClearance());
        Assert.True(f.FreeFlight);
        Assert.True(f.SetOccupied(new(EarthStations.A, 3), true));
        Assert.Equal(PortStatus.Reserved, f.RequestDocking(new(EarthStations.A, 4)));
        Assert.True(f.ResumeGuidance());
        Arrive(f, new(EarthStations.A, 4));
    }
}
