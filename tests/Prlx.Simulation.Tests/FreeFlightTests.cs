// SPDX-License-Identifier: MIT
using System.Text.Json;
using Xunit;
using Xunit.Abstractions;

namespace Prlx.Simulation.Tests;

public class FreeFlightTests(ITestOutputHelper log)
{
    internal static readonly Scenario Case = FreeFlight.Training(Scenario.Read(
        JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "m1.json")))));

    internal static Pulse Burn(int start, int duration) =>
        new(start * Case.Rate, (start + duration) * Case.Rate, Case.Craft.Input(-Vec3.Back, default, false));

    [Fact]
    public void TurningAndSwitchingOriginsPreserveTheOrbit()
    {
        var initial = Case.Ship with { Omega = Vec3.Up * Math.PI };
        var turning = new FreeFlight(Case with { Ship = initial }) { Assist = false };
        var straight = new FreeFlight(Case);
        for (int i = 0; i < Case.Rate; i++)
        {
            turning.Step();
            straight.Step();
        }
        var original = Navigation.Read(straight.Current, FlightReference.Earth);
        var earth = Navigation.Read(turning.Current, FlightReference.Earth);
        var relative = Navigation.Read(turning.Current, FlightReference.Station);
        Assert.Equal(original.Position, earth.Position);
        Assert.Equal(original.Velocity, earth.Velocity);
        Assert.True((earth.Nose + original.Nose).Length < 1e-12);
        Assert.Equal(earth.Nose, relative.Nose);
        Assert.Equal(earth.Velocity - turning.Current.Station.Velocity, relative.Velocity);
        Assert.InRange(relative.Position.Length, 1200, 1400);
    }

    [Fact]
    public void AssistBrakesIdleAxesWithinMotorLimitsAndLeavesTranslationAlone()
    {
        var scenario = Case with { Ship = Case.Ship with { Omega = new(0.13, -0.21, 0.18) } };
        var flight = new FreeFlight(scenario);
        var manual = new FreeFlight(scenario) { Assist = false };
        for (int i = 0; i < 10 * Case.Rate; i++)
        {
            flight.Step();
            manual.Step();
            Command applied = flight.LastCommand;
            Assert.Equal(applied.Torque.Clamp(Case.Craft.TorqueLimit), applied.Torque);
            Assert.Equal(default, applied.Force);
            Assert.Equal(manual.Current.Ship.Position, flight.Current.Ship.Position);
            Assert.Equal(manual.Current.Ship.Velocity, flight.Current.Ship.Velocity);
        }
        Assert.InRange(flight.Current.Ship.Omega.Length, 0, 1e-10);
        Assert.True(manual.Current.Ship.Omega.Length > 0.2);
        var input = Case.Craft.Input(Vec3.Up, Vec3.Right, true);
        flight.Step(input);
        Assert.Equal(input.Force, flight.LastCommand.Force);
        Assert.Equal(input.Torque.X, flight.LastCommand.Torque.X);
    }

    [Fact]
    public void ScrubbingAndDiscardingAnHourLeavesAllLiveStateUntouched()
    {
        var flight = new FreeFlight(Case);
        var clock = new NavigationClock(flight);
        var pending = Burn(600, 4);
        Assert.True(flight.Schedule(pending));
        var state = flight.Current;
        var path = FlightForecast.Predict(flight);
        var preview = FlightForecast.Predict(flight, Burn(60, 2));
        Assert.Equal(3601, preview.Samples.Count);
        Assert.NotEqual(path.Samples[3600].Ship.Position, preview.Samples[3600].Ship.Position);
        Assert.Equal(60, preview.Samples[60].Seconds);
        Assert.Equal(path.Samples[60], preview.Samples[60]);
        Assert.NotEqual(path.Closest, preview.Closest);
        clock.Advance(100);
        Assert.True(clock.Paused);
        Assert.Equal(0, flight.Tick);
        Assert.Equal(state, flight.Current);
        Assert.Equal(pending, Assert.Single(flight.Burns));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(100)]
    public void ForecastMatchesFlownBurnAtFiveTimes(int speed)
    {
        var flight = new FreeFlight(Case);
        var clock = new NavigationClock(flight) { Paused = false };
        var burn = Burn(180, 8);
        var forecast = FlightForecast.Predict(flight, burn, 600);
        Assert.True(flight.Schedule(burn));
        clock.SetSpeed(speed);
        foreach (int seconds in new[] { 120, 183, 240, 360, 600 })
        {
            long target = seconds * Case.Rate;
            while (flight.Tick < target)
            {
                if (flight.Tick > burn.Until && clock.Speed != speed) clock.SetSpeed(speed);
                clock.Advance(Math.Min(0.05, (target - flight.Tick) / (double)(clock.Speed * Case.Rate)));
                Assert.False(clock.Paused);
            }
            Assert.Equal(target, flight.Tick);
            var expected = forecast.Samples[seconds].Ship;
            var actual = flight.Current.Ship;
            double distance = (actual.Position - expected.Position).Length;
            double velocity = (actual.Velocity - expected.Velocity).Length;
            log.WriteLine($"x{speed} at {seconds} s: {distance:R} m, {velocity:R} m/s");
            Assert.InRange(distance, 0, 0.01);
            Assert.InRange(velocity, 0, 0.001);
            Assert.Equal(expected.Attitude, actual.Attitude);
        }
        Assert.Empty(flight.Burns);
    }

    [Fact]
    public void IndependentCircularSolutionBoundsCoastError()
    {
        var flight = new FreeFlight(Case);
        for (int i = 0; i < 600 * Case.Rate; i++) flight.Step();
        double radius = Case.Ship.Position.Length;
        double phase = Math.Atan2(Case.Ship.Position.Y, Case.Ship.Position.X) + 600 * Math.Sqrt(Case.Mu / Math.Pow(radius, 3));
        var (s, c) = Math.SinCos(phase);
        double distance = (flight.Current.Ship.Position - new Vec3(c, s, 0) * radius).Length;
        double velocity = (flight.Current.Ship.Velocity - new Vec3(-s, c, 0) * Math.Sqrt(Case.Mu / radius)).Length;
        log.WriteLine($"Circular orbit at 600 s: {distance:R} m, {velocity:R} m/s");
        Assert.InRange(distance, 0, 0.01);
        Assert.InRange(velocity, 0, 0.001);
    }

    [Fact]
    public void WarpStopsBeforeBurnAndRemainsLockedUntilItsLastTick()
    {
        var flight = new FreeFlight(Case);
        var clock = new NavigationClock(flight) { Paused = false };
        var burn = Burn(12, 1);
        Assert.True(flight.Schedule(burn));
        Assert.False(flight.Schedule(Burn(11, 2)));
        clock.SetSpeed(100);
        clock.Advance(0.1);
        Assert.Equal(7 * Case.Rate, flight.Tick);
        Assert.Equal(FlightHazard.Burn, clock.Limit);
        Assert.Equal(1, clock.Speed);
        while (flight.Tick < burn.Until)
        {
            clock.SetSpeed(10);
            Assert.Equal(1, clock.Speed);
            clock.Advance(Case.StepSeconds);
            Assert.Equal(flight.Tick > burn.From ? burn.Command : default, flight.LastCommand);
        }
        clock.SetSpeed(100);
        Assert.Equal(100, clock.Speed);
        clock.Advance(Case.StepSeconds, Case.Craft.Input(Vec3.Up, default, true));
        Assert.Equal(1, clock.Speed);
        Assert.Equal(burn.Until + 1, flight.Tick);
    }

    [Fact]
    public void StopsBeforeInteriorFlybyWithBothEndpointsOutside()
    {
        var ship = Case.Ship with
        {
            Position = Case.Station.Position + new Vec3(75, 0, -6033),
            Velocity = Case.Station.Velocity + Vec3.Back * 1000
        };
        var flight = new FreeFlight(Case with { Ship = ship });
        var forecast = FlightForecast.Predict(flight, seconds: 10);
        foreach (int i in new[] { 0, 10 })
            Assert.True(Navigation.Read(forecast.Samples[i], FlightReference.Station).Position.Length > FreeFlight.ProtectedRadius);
        Assert.InRange(forecast.Closest.Distance, 74, 76);
        Assert.InRange(forecast.Closest.Seconds, 6.032, 6.034);
        Assert.InRange(forecast.Closest.Speed, 999, 1001);
        var clock = new NavigationClock(flight) { Paused = false };
        clock.SetSpeed(100);
        clock.Advance(0.1);
        Assert.Equal(1, clock.Speed);
        Assert.Equal(FlightHazard.Station, clock.Limit);
        Assert.InRange(flight.Current.Seconds, 0.5, 1.1);
        Assert.True(Navigation.Read(flight.Current, FlightReference.Station).Position.Length > FreeFlight.ProtectedRadius);
    }

    [Fact]
    public void DefaultBurnReachesThePredictedStationFlybyAndBothSafetyStops()
    {
        var flight = new FreeFlight(Case);
        var clock = new NavigationClock(flight) { Paused = false };
        var burn = Burn(60, 2);
        var forecast = FlightForecast.Predict(flight, burn, 800);
        Assert.InRange(forecast.Closest.Distance, 188, 189);
        Assert.True(flight.Schedule(burn));
        clock.SetSpeed(100);
        for (int i = 0; i < 6; i++) clock.Advance(0.1);
        Assert.Equal(FlightHazard.Burn, clock.Limit);
        Assert.Equal(55 * Case.Rate, flight.Tick);
        for (int i = 0; i < 70; i++) clock.Advance(0.1);
        Assert.Equal(forecast.Samples[62], flight.Current);
        Assert.Empty(flight.Burns);
        clock.SetSpeed(100);
        for (int i = 0; i < 80 && clock.Speed > 1; i++) clock.Advance(0.1);
        Assert.Equal(FlightHazard.Station, clock.Limit);
        Assert.Equal(1, clock.Speed);
        Assert.True(Navigation.Read(flight.Current, FlightReference.Station).Position.Length > FreeFlight.ProtectedRadius);
        Assert.True(flight.Current.Seconds < forecast.Closest.Seconds);
        long closestTick = (long)Math.Round(forecast.Closest.Seconds * Case.Rate);
        for (long i = flight.Tick; i < closestTick; i++) clock.Advance(Case.StepSeconds);
        var near = Navigation.Read(flight.Current, FlightReference.Station);
        Assert.InRange(Math.Abs(near.Position.Length - forecast.Closest.Distance), 0, 0.001);
        Assert.InRange(Math.Abs(near.Velocity.Length - forecast.Closest.Speed), 0, 0.001);
    }

    [Fact]
    public void LowAltitudeLocksWarpAndTheSurfaceEndsBothPaths()
    {
        var ship = Case.Ship with { Position = Vec3.Right * (Case.Radius + 10), Velocity = -Vec3.Right * 30 };
        var flight = new FreeFlight(Case with { Ship = ship });
        var clock = new NavigationClock(flight) { Paused = false };
        clock.SetSpeed(100);
        Assert.Equal(1, clock.Speed);
        Assert.Equal(FlightHazard.Earth, clock.Limit);
        var forecast = FlightForecast.Predict(flight);
        Assert.Equal(FlightHazard.Earth, forecast.Impact);
        for (int i = 0; i < 5; i++) clock.Advance(0.1);
        Assert.True(clock.Paused);
        Assert.Equal(FlightHazard.Earth, flight.Impact);
        Assert.Equal(forecast.Samples[^1], flight.Current);
    }

    [Fact]
    public void DetectsImpactInsideOneTickAndStopsTheClock()
    {
        var ship = Case.Ship with
        {
            Position = Case.Station.Position - Vec3.Back * 30,
            Velocity = Case.Station.Velocity + Vec3.Back * 7200
        };
        var flight = new FreeFlight(Case with { Ship = ship });
        var clock = new NavigationClock(flight) { Paused = false };
        clock.SetSpeed(100);
        Assert.Equal(1, clock.Speed);
        var path = FlightForecast.Predict(flight);
        Assert.Equal(FlightHazard.Station, path.Impact);
        Assert.InRange(path.Closest.Distance, 0, 1e-6);
        clock.Advance(0.1);
        Assert.Equal(FlightHazard.Station, flight.Impact);
        Assert.Equal(1, flight.Tick);
        Assert.True(clock.Paused);
        Assert.Equal(path.Samples[^1], flight.Current);
    }
}
