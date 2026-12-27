// SPDX-License-Identifier: MIT
using System.Text.Json;
using Xunit;

namespace Prlx.Simulation.Tests;

public class ManualFlightTests
{
    private static readonly Scenario Basis = Scenario.Read(JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "m1.json"))));

    private static FlightSession Depart(HullType hull = HullType.Kepler, bool automatic = false)
    {
        var f = new FlightSession(Basis, hull);
        Assert.False(f.Stabilize());
        Assert.False(f.ToggleFlightAssist());
        Assert.True(f.Release(automatic));
        Assert.False(f.Stabilize());
        f.Advance(long.MaxValue);
        Assert.True(f.CanStabilize);
        return f;
    }

    private static void Run(FlightSession f, int ticks, Command pilot = default)
    {
        long end = f.Tick + ticks;
        for (int i = 0; i < ticks; i++) f.Step(pilot);
        Assert.Equal(end, f.Tick);
        Assert.False(f.Failed);
    }

    private static FlightSession Reload(FlightSession flight)
    {
        string path = Path.GetTempFileName();
        try
        {
            flight.Save(path);
            return FlightSession.Load(Basis, path);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(HullType.Kepler)]
    [InlineData(HullType.Polaris)]
    [InlineData(HullType.Manta)]
    [InlineData(HullType.Gemini)]
    public void OneStopUsesFiniteThrustersThenReturnsToInertialControl(HullType hull)
    {
        var f = Depart(hull);
        Run(f, 12 * f.Rate);
        Run(f, 60, f.Craft.Input(Vec3.Right, Vec3.Up, false));
        var ship = f.Ship;
        Assert.True(f.Stabilize());
        Assert.Equal(ship, f.Ship);
        f.Step();
        Assert.True(f.Stabilizing);
        Assert.True(f.LastCommand.Force.X < 0 && f.LastCommand.Torque.Y < 0);
        Assert.Equal(f.LastCommand.Force, f.LastCommand.Force.Clamp(f.Craft.ForceLimit));
        Assert.Equal(f.LastCommand.Torque, f.LastCommand.Torque.Clamp(f.Craft.TorqueLimit));
        f = Reload(f);
        for (int i = 0; i < 2 * f.Rate && f.Stabilizing; i++) f.Step();
        Assert.False(f.Stabilizing || f.FlightAssist || f.Automatic);
        Assert.Equal(EarthStations.A, f.Motion.Station);
        Assert.InRange(f.Motion.Velocity.Length, 0, 1e-5);
        Assert.InRange(f.Motion.AngularRate.Length, 0, 1e-7);
        Assert.True(f.Ship.Velocity.Length > 7600);
        Assert.True(f.Ship.Omega.Length > .001);
        f.Step();
        Assert.Equal(default, f.LastCommand);
    }

    [Fact]
    public void AssistedFlightBrakesOnlyTheReleasedAxesAndTracksTheStation()
    {
        var f = Depart();
        Run(f, 20 * f.Rate);
        Assert.True(f.ToggleFlightAssist());
        Run(f, 2 * f.Rate);
        var all = f.Craft.Input(new(1, -1, 1), new(-1, 1, -1), false);
        Run(f, 50, all);
        var some = f.Craft.Input(Vec3.Right, Vec3.Up, true);
        f.Step(some);
        Assert.Equal(some.Force.X, f.LastCommand.Force.X);
        Assert.Equal(some.Torque.Y, f.LastCommand.Torque.Y);
        Assert.True(f.LastCommand.Force.Y > 0 && f.LastCommand.Force.Z < 0);
        Assert.True(f.LastCommand.Torque.X > 0 && f.LastCommand.Torque.Z > 0);
        f = Reload(f);
        Assert.True(f.FlightAssist);
        Run(f, 2 * f.Rate);
        var distance = f.Distance;
        Run(f, 30 * f.Rate);
        Assert.InRange(Math.Abs(f.Distance - distance), 0, .001);
        Assert.InRange(f.Motion.Velocity.Length, 0, 1e-6);
        Assert.InRange(f.Motion.AngularRate.Length, 0, 1e-7);
        Assert.True(f.ToggleFlightAssist());
        Run(f, 10, some);
        f.Step();
        Assert.Equal(default, f.LastCommand);
        Assert.True(f.Motion.AngularRate.Length > .0001);
    }

    private static FlightSession StartAtRest()
    {
        var f = Depart();
        Run(f, 25 * f.Rate);
        Assert.True(f.Stabilize());
        for (int i = 0; i < 2 * f.Rate && f.Stabilizing; i++) f.Step();
        Assert.False(f.Stabilizing);
        return f;
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    public void DirectionChangeStopsForTwoFullSecondsOrUntilANewPress(bool forward, bool assisted, bool fine)
    {
        var f = StartAtRest();
        int sign = forward ? -1 : 1;
        bool Held(FlightSession flight) => forward ? flight.ForwardHeld : flight.ReverseHeld;
        if (assisted) Assert.True(f.ToggleFlightAssist());
        Run(f, 37, f.Craft.Input(-Vec3.Back * sign, default, false));
        Assert.True(f.Motion.Velocity.Z * sign < -.1);
        var brake = f.Craft.Input(Vec3.Back * sign, default, fine);
        for (int i = 0; i < 5 * f.Rate && !Held(f); i++)
        {
            f.Step(brake);
            Assert.True(f.Motion.Velocity.Z * sign < 1e-7);
        }
        Assert.True(Held(f));
        Assert.NotEqual(f.ForwardHeld, f.ReverseHeld);
        Assert.InRange(Math.Abs(f.Motion.Velocity.Z), 0, 1e-7);
        var copy = f.CopyForPlanning();
        if (forward) copy.ReleaseForward();
        else copy.ReleaseReverse();
        copy.Step(brake);
        Assert.False(Held(copy));
        Assert.True(copy.Motion.Velocity.Z * sign > .0001);
        var delayed = f.CopyForPlanning();
        Run(delayed, f.Rate / 4);
        delayed.Step(brake);
        Assert.False(Held(delayed));
        Assert.True(delayed.Motion.Velocity.Z * sign > .0001);
        var loaded = Reload(f);
        Assert.False(loaded.ForwardHeld || loaded.ReverseHeld);
        for (int i = 0; i < 2 * f.Rate; i++)
        {
            f.Step(brake);
            Assert.True(Held(f));
            Assert.InRange(Math.Abs(f.Motion.Velocity.Z), 0, 1e-7);
        }
        f.Step(brake);
        Assert.False(Held(f));
        Assert.True(f.Motion.Velocity.Z * sign > .0001);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void LongitudinalBrakingKeepsLateralDriftAndTurnInManualMode(int sign)
    {
        var f = StartAtRest();
        Run(f, 140, f.Craft.Input(Vec3.Right - Vec3.Back * sign, Vec3.Up, false));
        var brake = f.Craft.Input(Vec3.Back * sign, default, false);
        for (int i = 0; i < 2 * f.Rate && !(f.ForwardHeld || f.ReverseHeld); i++) f.Step(brake);
        Assert.True(sign < 0 ? f.ForwardHeld : f.ReverseHeld);
        Run(f, f.Rate, brake);
        Assert.InRange(Math.Abs(f.Motion.Velocity.Z), 0, 1e-6);
        Assert.True(f.Motion.Velocity.X > .4);
        Assert.True(f.Motion.AngularRate.Y > .04);
        Assert.Equal(0, f.LastCommand.Force.X);
        Assert.Equal(default, f.LastCommand.Torque);
    }

    [Fact]
    public void NearestStationCanDifferFromTheRouteAndGuidanceRetakesControl()
    {
        var f = Depart(automatic: true);
        Assert.Equal(EarthStations.B, f.Target.StationId);
        Assert.Equal(EarthStations.A, f.Motion.Station);
        Assert.True(f.ToggleFlightAssist());
        Assert.False(f.Automatic);
        Assert.Equal(EarthStations.Outpost, f.Reserved);
        Assert.True(f.ResumeGuidance());
        Assert.True(f.Automatic);
        Assert.False(f.FlightAssist);
        Assert.True(f.Stabilize());
        f.Step(f.Craft.Input(default, Vec3.Up, false));
        Assert.False(f.Stabilizing);
        Assert.True(f.LastCommand.Torque.Y > 0);
    }

    [Fact]
    public void AssistWorksInTheTranslatingStationFrameAndDockingStillCompletes()
    {
        var f = new FlightSession(Basis, HullType.Manta);
        Assert.True(f.Select(new(World.Moon, 1)));
        Assert.True(f.Release(true, true));
        while (f.Cycling || f.Powered) Assert.True(f.Advance(long.MaxValue) > 0);
        Assert.Equal(StationLeg.Hold, f.Leg);
        Assert.True(f.ToggleFlightAssist());
        Run(f, 30, f.Craft.Input(Vec3.Back, Vec3.Right, false));
        Run(f, 3 * f.Rate);
        Assert.Equal(World.Moon, f.Motion.Station);
        Assert.InRange(f.Motion.Velocity.Length, 0, 1e-6);
        Assert.InRange(f.Motion.AngularRate.Length, 0, 1e-7);
        Assert.True(f.ResumeGuidance());
        for (int i = 0; i < 160 * f.Rate && f.Attached == null; i++) f.Step();
        Assert.Equal(World.Moon, f.Attached?.StationId);
        Assert.False(f.FlightAssist);
    }

    [Fact]
    public void FreeFallBrakesManualImpulseWithoutBrakingTheInterplanetaryTrajectory()
    {
        var f = new FlightSession(Basis, HullType.Kepler);
        Assert.True(f.Select(new(World.Mars, 1)));
        Assert.True(f.Release(true));
        while (f.Leg != StationLeg.Transfer) Assert.True(f.Advance(long.MaxValue) > 0);
        f.Advance(f.UntilEvent / 2);
        Assert.False(f.ToggleFlightAssist());
        Assert.True(f.CancelRoute());
        Assert.Null(f.Motion.Station);
        var coast = f.CopyForPlanning();
        Run(f, 55, f.Craft.Input(-Vec3.Back, Vec3.Right, false));
        f = Reload(f);
        Assert.True(f.Motion.Velocity.Length > .2);
        Assert.True(f.Stabilize());
        Run(f, 2 * f.Rate);
        Run(coast, 55 + 2 * f.Rate);
        Assert.InRange((f.Ship.Velocity - coast.Ship.Velocity).Length, 0, .0001);
        Assert.InRange(f.Motion.Velocity.Length, 0, 1e-6);
        Assert.InRange(f.Ship.Omega.Length, 0, 1e-7);
        Assert.False(f.Stabilizing);
    }
}
