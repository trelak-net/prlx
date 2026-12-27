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
