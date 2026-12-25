// SPDX-License-Identifier: MIT
using System.Text.Json;
using Xunit;

namespace Prlx.Simulation.Tests;

public class MarsTests
{
    [Fact]
    public void MidpointsMatchWithheldHorizonsVectors()
    {
        var rows = JsonSerializer.Deserialize<double[][]>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "phobos-check.json")))!;
        Assert.Equal(10, rows.Length);
        for (int i = 0; i < rows.Length; i++)
        {
            var moon = MarsSystem.At(120 + i * 17280).Phobos;
            var a = rows[i];
            Assert.InRange((moon.Position - new Vec3(a[0], a[1], a[2])).Length, 0, .26);
            Assert.InRange((moon.Velocity - new Vec3(a[3], a[4], a[5])).Length, 0, .000014);
        }
        Assert.Throws<ArgumentOutOfRangeException>(() => MarsSystem.At(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => MarsSystem.At(MarsSystem.Duration + .01));
        Assert.True(Frames.Valid(MarsSystem.At(MarsSystem.Duration).Phobos));
        Body station = MarsSystem.Station(500);
        Assert.InRange((Flight.Coast(station, MarsSystem.GM, .1).Position - MarsSystem.Station(500.1).Position).Length, 0, 1e-6);
    }

    internal static void Approach(Voyage f)
    {
        f.Guide(true);
        for (int i = 0; i < 120000 && !f.Ready; i++)
        {
            var previous = f.Ship;
            f.Step();
            if ((f.Ship.Position - previous.Position).Length > 30 || f.Last.Force.Length > 60000.00001)
                Assert.Fail("Discontinuous flight or excess thrust.");
        }
        Assert.True(f.Ready, $"Range {f.Range} m, relative speed {f.Speed} m/s at {f.Seconds} s");
    }

    [Fact]
    public void SurveyRequiresTwoDistinctRecords()
    {
        string path = Path.GetTempFileName();
        try
        {
            var f = new Voyage();
            Assert.False(f.Scan());
            f.Save(path);
            Assert.DoesNotContain("19500", File.ReadAllText(path));
            Assert.Null(f.Fix);
            Approach(f);
            Assert.True(f.Scan());
            Assert.False(f.Scan());
            Assert.Null(f.Fix);
            f.Save(path);
            var second = Voyage.Load(path);
            Assert.Equal(f.Ship, second.Ship);
            Assert.Equal(f.Records[0].Flux, second.Records[0].Flux);
            Approach(second);
            Assert.True(second.Scan());
            Assert.InRange((second.Fix!.Value - new Vec3(19500, 2200, 8000)).Length, 0, 1e-7);
            foreach (var scan in second.Records)
                Assert.Equal(2, scan.Flux.Zip(scan.Flux.Skip(1)).Count(pair => pair.First > .5 && pair.Second <= .5));
            Approach(second);
            Assert.InRange((second.Ship.Position - second.Contact.Position).Length, 31.7, 32.3);
        }
        finally { File.Delete(path); }
    }
}
