// SPDX-License-Identifier: MIT
using Xunit;

namespace Prlx.Simulation.Tests;

public class RegionalTerrainTests
{
    [Fact]
    public void ReadKnownPixelCentersAndWrapLongitude()
    {
        Assert.Equal(-1505, LandingSite.Elevation(World.Mars, .03125, .03125));
        Assert.Equal(-728.5, LandingSite.Elevation(World.Moon, .03125, .03125));
        Assert.Equal(-1497, LandingSite.Elevation(World.Mars, 360, .03125));
        Assert.Equal(2669.25, LandingSite.Elevation(World.Moon, -180, .03125));
        Assert.Throws<ArgumentOutOfRangeException>(() => LandingSite.Height("earth", 0, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => LandingSite.Elevation(World.Moon, 0, 3.01));
    }

    [Theory]
    [InlineData(World.Moon)]
    [InlineData(World.Mars)]
    public void HeightFollowsBothTrianglesAcrossExpandingRings(string id)
    {
        const int half = LandingSite.Inner + LandingSite.Outer;
        Assert.Throws<ArgumentOutOfRangeException>(() => LandingSite.Height(id, 64001, 0));
        Assert.Equal(0, LandingSite.Height(id, 0, 0));
        var rng = new Random(58);
        for (int ring = 1; ring <= half; ring++)
            foreach (int side in new[] { -ring, ring - 1 })
                foreach (int other in new[] { -ring, ring - 1, rng.Next(-ring, ring) })
                {
                    Cell(side, other);
                    Cell(other, side);
                }
        void Cell(int i, int j)
        {
            var a = LandingSite.Coordinates(i, j);
            var b = LandingSite.Coordinates(i + 1, j);
            var c = LandingSite.Coordinates(i, j + 1);
            var d = LandingSite.Coordinates(i + 1, j + 1);
            foreach (var p in new[] { a, d })
            {
                double y = LandingSite.Vertex(id, p.X, p.Z);
                Assert.Equal(y, LandingSite.Height(id, p.X, p.Z), 6);
                double expected = .3 * y + .5 * LandingSite.Vertex(id, b.X, b.Z) + .2 * LandingSite.Vertex(id, c.X, c.Z);
                double actual = LandingSite.Height(id, .3 * p.X + .5 * b.X + .2 * c.X, .3 * p.Z + .5 * b.Z + .2 * c.Z);
                Assert.Equal(expected, actual, 6);
            }
        }
    }
}

public class PlanetReliefTests
{
    [Theory]
    [InlineData(World.Moon, -195, -825)]
    [InlineData(World.Mars, -1940, -1255)]
    public void GlobalGridPreservesMeanElevationAndMeridian(string id, int first, int equatorial)
    {
        var grid = PlanetRelief.For(id)!;
        Assert.Equal(first, grid.Metres(0, 0));
        Assert.Equal(equatorial, grid.Metres(360, 179));
        for (int j = 0; j < PlanetRelief.Height; j++)
        {
            Assert.Equal(grid.Slope(-1, j), grid.Slope(719, j));
            Assert.True(double.IsFinite(grid.Slope(0, j).East));
        }
    }
}
