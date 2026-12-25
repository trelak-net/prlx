// SPDX-License-Identifier: MIT
using Xunit;

namespace Prlx.Simulation.Tests;

public class AtlasTests
{
    [Theory]
    [InlineData(0, "Incorrect size")]
    [InlineData(64 * 257 * 257 * sizeof(float), "Checksum mismatch")]
    public void RejectsIncompleteOrCorruptTilesBeforeSampling(int length, string reason)
    {
        var directory = Directory.CreateTempSubdirectory("prlx-atlas-");
        try
        {
            File.WriteAllText(Path.Combine(directory.FullName, "manifest.json"), """
                {"version":1,"radius_m":1737400,"latitude_deg":46.41561636,"longitude_deg":44.34571911,
                 "files":{"local.f32":"invalid"}}
                """);
            using (var file = File.Create(Path.Combine(directory.FullName, "local.f32"))) file.SetLength(length);
            var error = Assert.Throws<InvalidDataException>(() => new AtlasSurface(directory.FullName));
            Assert.StartsWith(reason, error.Message);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private sealed class WithAtlasDataAttribute : FactAttribute
    {
        public WithAtlasDataAttribute()
        {
            if (Environment.GetEnvironmentVariable("PRLX_ATLAS_DATA") == null)
                Skip = "Use tools/check.sh --atlas with the measured data pack.";
        }
    }

    [WithAtlasData]
    public void MeasuredHeightsShareTheLunarDatumAndThePathCrossesSmoothly()
    {
        var surface = new AtlasSurface(Environment.GetEnvironmentVariable("PRLX_ATLAS_DATA")!);
        // Independent source samples at zero-based raster pixel centers.
        Assert.Equal(-2061.89599609375, surface.Height(0, 0), 8);
        double At(double lat, double lon) => surface.Height(
            (lon - surface.Longitude) * AtlasSurface.LongitudeScale / AtlasSurface.Degrees,
            (surface.Latitude - lat) * AtlasSurface.Radius / AtlasSurface.Degrees);
        Assert.Equal(-2817.9938793182373, At(60 - 3600.5 / 256, 11400.5 / 256), 3);
        Assert.Equal(-2759.5, At(90 - 910.5 / 16, 3268.5 / 16 - 180), 6);
        foreach (int edge in new[] { -80000, -70000, -2048, -1536, -512, 0, 512, 1536, 2048, 70000, 80000 })
        {
            Assert.InRange((surface.Point(edge - 0.0001, 0) - surface.Point(edge + 0.0001, 0)).Length, 0, 0.001);
            Assert.InRange((surface.Point(0, edge - 0.0001) - surface.Point(0, edge + 0.0001)).Length, 0, 0.001);
        }
        Vec3 CheckClearance(AtlasTrack sample)
        {
            Vec3 eye = surface.Point(sample.East, sample.South, sample.Clearance);
            double radius = (eye + Vec3.Up * AtlasSurface.Radius).Length;
            double expected = AtlasSurface.Radius + surface.Height(sample.East, sample.South) + sample.Clearance;
            // Compare the actual error, including when a value lies on a decimal rounding boundary.
            Assert.InRange(Math.Abs(radius - expected), 0, 5e-9);
            return eye;
        }
        Vec3 previous = CheckClearance(AtlasTrack.Ridge(0));
        for (int i = 0; i <= 120 * AtlasTrack.Duration; i++)
        {
            CheckClearance(AtlasTrack.At(i / 120.0));
            Vec3 eye = CheckClearance(AtlasTrack.Ridge(i / 120.0));
            // The camera must also move smoothly as it enters and leaves the crop.
            Assert.InRange((eye - previous).Length, 0, 1.5);
            previous = eye;
        }
    }

    [Fact]
    public void RidgePassCrossesBothBlendBandsAndLooksAlongThePath()
    {
        var first = AtlasTrack.Ridge(0);
        var last = AtlasTrack.Ridge(AtlasTrack.Duration);
        Assert.Equal(first, AtlasTrack.Ridge(-1));
        Assert.Equal(last, AtlasTrack.Ridge(AtlasTrack.Duration + 1));
        Assert.True(first.South > AtlasSurface.LocalEdge && first.East < -512);
        Assert.True(last.South < -AtlasSurface.LocalEdge && last.East > 512);
        var center = AtlasTrack.Ridge(AtlasTrack.Duration / 2);
        Assert.Equal(0, center.MapDistance);
        Assert.Equal(20, center.Clearance);
        var previous = first;
        for (int i = 1; i <= 120 * AtlasTrack.Duration; i++)
        {
            var next = AtlasTrack.Ridge(i / 120.0);
            Assert.InRange(next.Clearance, 20, 463);
            Assert.InRange(previous.South - next.South, 0.8, 0.9);
            Assert.True(next.East > previous.East);
            double heading = Math.Atan2(previous.East - next.East, previous.South - next.South) * AtlasSurface.Degrees;
            Assert.InRange(Math.Abs(heading - next.YawDegrees), 0, 0.03);
            previous = next;
        }
    }

    [Theory]
    [InlineData(0, 5000000)]
    [InlineData(8, 100000)]
    [InlineData(16, 10000)]
    [InlineData(24, 1000)]
    [InlineData(32, 20)]
    public void TrackReachesInspectionHeights(int seconds, double metres) =>
        Assert.Equal(metres, AtlasTrack.At(seconds).Clearance, 6);

    [Fact]
    public void LowPassCrossesTileEdgeAtConstantClearance()
    {
        var previous = AtlasTrack.At(0);
        for (int i = 1; i <= 120 * AtlasTrack.Duration; i++)
        {
            var next = AtlasTrack.At(i / 120.0);
            Assert.InRange(next.Clearance, 20 - 1e-10, previous.Clearance + 1e-10);
            Assert.InRange(Math.Abs(next.South - previous.South), 0, 0.301);
            previous = next;
        }
        Assert.True(AtlasTrack.At(32).South > 0);
        Assert.True(previous.South < 0);
    }
}
