// SPDX-License-Identifier: MIT
using System.Text.Json;
using Xunit;

namespace Prlx.Simulation.Tests;

public class ImageReceiverTests
{
    private static readonly Scenario Basis = Scenario.Read(JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "m1.json"))));

    [Theory]
    [InlineData(HullType.Kepler)]
    [InlineData(HullType.Polaris)]
    [InlineData(HullType.Manta)]
    [InlineData(HullType.Gemini)]
    public void DeliveryUsesFlightTicksWithoutChangingFlight(HullType hull)
    {
        var f = new FlightSession(Basis, hull);
        var control = f.CopyForPlanning();
        var images = new ImageReceiver();
        Assert.True(images.RequestAtlas(f));
        Assert.False(images.RequestAtlas(f));
        Assert.Null(images.Last);
        // Both light paths are shorter than one tick, but neither is instantaneous.
        f.Advance(4 * f.Rate + 1);
        images.Update(f, control);
        Assert.Null(images.Last);
        var before = f.CopyForPlanning();
        f.Advance(60 * f.Rate);
        images.Update(f, before);
        var plate = Assert.IsType<ReceivedImage>(images.Last);
        Assert.Equal(3 * f.Rate + 1, plate.Acquisition);
        Assert.Equal(4 * f.Rate + 2, plate.Receipt);
        Assert.Equal("earth", plate.Target);
        Assert.True(images.RequestAtlas(f));
        before = f.CopyForPlanning();
        f.Advance(3 * f.Rate);
        images.Update(f, before);
        Assert.Same(plate, images.Last);
        before = f.CopyForPlanning();
        f.Advance(3 * f.Rate);
        images.Update(f, before);
        Assert.False(images.Pending);
        Assert.True(images.Last!.Receipt > plate.Receipt);
        Assert.NotEqual(plate.Eye, images.Last.Eye);
        control.Advance(f.Tick);
        Assert.Equal(control.Ship, f.Ship);
        Assert.Equal(control.Target, f.Target);
        Assert.Equal(control.Automatic, f.Automatic);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(172800)]
    [InlineData(237648)] // Using the exposure position for transmission costs a tick here.
    public void AtlasSignalsReachMovingEndpointsOnTheFirstPossibleTick(int waitSeconds)
    {
        var request = new FlightSession(Basis, HullType.Kepler);
        Assert.True(request.StartOrbit(new("primary/mars", OrbitKind.Polar)));
        while (request.Cycling || request.Powered) Assert.True(request.Advance(long.MaxValue) > 0);
        Assert.True(request.Orbiting);
        int rate = request.Rate;
        if (waitSeconds > 0) request.Advance((long)waitSeconds * rate);

        var images = new ImageReceiver();
        Assert.True(images.RequestAtlas(request));
        var after = request.CopyForPlanning();
        after.Advance(4000L * rate);
        images.Update(after, request);
        var image = Assert.IsType<ReceivedImage>(images.Last);

        Vec3 Atlas(long tick)
        {
            var station = EarthStations.At(EarthStations.A, tick / (double)rate);
            return station.Position + station.Attitude.Apply(-Vec3.Up * 120);
        }
        FlightSession Ship(long tick)
        {
            var sample = request.CopyForPlanning();
            Assert.Equal(tick - request.Tick, sample.Advance(tick - request.Tick));
            return sample;
        }
        // Check the wavefront on both sides of each arrival using Earth's displacement.
        bool Reached(long start, Vec3 origin, long end, Vec3 destination)
        {
            var earthShift = World.Sun(start / (double)rate).Position - World.Sun(end / (double)rate).Position;
            return (destination - origin + earthShift).Length <= (end - start) * 299792458.0 / rate;
        }

        long command = image.Acquisition - 3L * rate;
        Assert.False(Reached(request.Tick, request.Ship.Position, command - 1, Atlas(command - 1)));
        Assert.True(Reached(request.Tick, request.Ship.Position, command, Atlas(command)));
        Assert.Equal(Atlas(image.Acquisition), image.Eye);
        long transmit = image.Acquisition + rate;
        var before = Ship(image.Receipt - 1);
        var onTime = Ship(image.Receipt);
        Assert.False(Reached(transmit, Atlas(transmit), before.Tick, before.Ship.Position));
        Assert.True(Reached(transmit, Atlas(transmit), onTime.Tick, onTime.Ship.Position));

        var stepped = new ImageReceiver();
        Assert.True(stepped.RequestAtlas(request));
        stepped.Update(before, request);
        Assert.Null(stepped.Last);
        stepped.Update(onTime, before);
        Assert.Equal(image, stepped.Last);
    }

    [Fact]
    public void VisibilityUsesLoggedObserverAndNamesEarthDuringOccultation()
    {
        var f = new FlightSession(Basis, HullType.Polaris);
        bool seen = false, hidden = false;
        for (int i = 0; i < 100 && !(seen && hidden); i++)
        {
            if (f.Visible(World.Moon))
            {
                Assert.Null(f.Occluder(World.Moon));
                Assert.True(f.Observe(World.Moon));
                Assert.Equal(f.Ship.Position, f.Log[^1].Observer);
                Assert.Equal(f.Bearing(World.Moon), f.Log[^1].Bearing);
                seen = true;
            }
            else
            {
                Assert.Equal("earth", f.Occluder(World.Moon));
                Assert.False(f.Observe(World.Moon));
                hidden = true;
            }
            f.Advance(60 * f.Rate);
        }
        Assert.True(seen && hidden);
    }
}
