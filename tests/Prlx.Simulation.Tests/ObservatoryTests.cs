// SPDX-License-Identifier: MIT
using Xunit;

namespace Prlx.Simulation.Tests;

public class ObservatoryTests
{
    [Fact]
    public void EquatorialDirectionAndFlux()
    {
        var sirius = Star.Catalog.Single(s => s.Hd == 48915);
        var vega = Star.Catalog.Single(s => s.Hd == 172167);
        Assert.InRange(Math.Atan2(sirius.Direction.Y, sirius.Direction.X) / Frames.Degrees, 101.28, 101.30);
        Assert.InRange(Math.Asin(sirius.Direction.Z) / Frames.Degrees, -16.73, -16.71);
        Assert.InRange(sirius.Flux / vega.Flux, 3.94, 3.96);
        Assert.True(Star.Catalog.Count > 5000);
        var centauri = Star.Catalog.Single(s => s.Hd == 128620);
        var other = Star.From(centauri.Direction * centauri.Parsecs!.Value).ToArray();
        Assert.DoesNotContain(other, s => s.Hd == 128620);
        Assert.True(other.Single(s => s.Name == "Sol").Direction.Dot(centauri.Direction) < -.99999);
    }

    [Fact]
    public void RecreateEclipseAtEveryTick()
    {
        var sun = Observatory.At(3600);
        Assert.InRange(sun.Visible, .45, .55);
        var frame = Observatory.Record(3600, Frames.Look(sun.Sun, Vec3.Back), 2.5, -1);
        Assert.Equal(1, frame.LightCurve[0]);
        Assert.Equal(0, frame.LightCurve[^1]);
        Assert.True(frame.LightCurve.SequenceEqual(frame.LightCurve.OrderDescending()));
        string path = Path.GetTempFileName();
        try
        {
            frame.Save(path);
            var copy = Observation.Load(path);
            Assert.Equal(frame with { LightCurve = copy.LightCurve }, copy);
            Assert.Equal(frame.LightCurve, copy.LightCurve);
            (frame with { Tick = 5 }).Save(path);
            Assert.Throws<InvalidDataException>(() => Observation.Load(path));
        }
        finally { File.Delete(path); }
    }
}
