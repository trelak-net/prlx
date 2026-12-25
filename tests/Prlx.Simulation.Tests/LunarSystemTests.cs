// SPDX-License-Identifier: MIT
using System.Text.Json;
using Xunit;

namespace Prlx.Simulation.Tests;

public class LunarSystemTests
{
    [Fact]
    public void InterpolationMatchesDirectSpiceSamples()
    {
        using var json = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "m3-sky-check.json")));
        for (int i = 0; i < 5; i++)
        {
            var sky = LunarSystem.At(450 + 81000 * i);
            void Compare(string id, Vec3 p, Vec3 v)
            {
                var state = json.RootElement.GetProperty(id)[i];
                Vec3 Sample(int k) => new(state[k].GetDouble(), state[k + 1].GetDouble(), state[k + 2].GetDouble());
                Assert.InRange((p - Sample(0)).Length, 0, 0.001);
                Assert.InRange((v - Sample(3)).Length, 0, 0.000001);
            }
            Compare("301", sky.Moon, sky.MoonVelocity);
            Compare("10", sky.Sun, sky.SunVelocity);
            Assert.Equal(1, sky.MoonFixed.Norm, 12);
            Assert.Equal(1, sky.EarthFixed.Norm, 12);
        }
    }

    [Fact]
    public void RejectsExtrapolationAndUsesDifferentialGravity()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => LunarSystem.At(-0.001));
        Assert.Throws<ArgumentOutOfRangeException>(() => LunarSystem.At(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => LunarSystem.At(LunarSystem.Duration + 0.001));
        double r = LunarSystem.EarthRadius + 400000;
        Vec3 tides = LunarSystem.Acceleration(LunarSystem.Duration, Vec3.Right * r)
            + Vec3.Right * (LunarSystem.EarthGM / (r * r));
        Assert.InRange(tides.Length, 1e-8, 3e-6);
    }
}
