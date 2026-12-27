// SPDX-License-Identifier: MIT
using System.Text.Json;
using Prlx.Game;
using Xunit;

namespace Prlx.Simulation.Tests;

public class SurfaceTests
{
    private static readonly Scenario Basis = Scenario.Read(JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "m1.json"))));

    private static FlightSession Reload(FlightSession f)
    {
        string path = Path.GetTempFileName();
        try { f.Save(path); return FlightSession.Load(Basis, path); }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(World.Moon, HullType.Kepler, true)]
    [InlineData(World.Mars, HullType.Polaris, true)]
    [InlineData(World.Moon, HullType.Manta, false)]
    [InlineData(World.Mars, HullType.Gemini, false)]
    [InlineData(World.Moon, HullType.Legacy, true)]
    public void ContinuousChaseThroughBrakingAndTouchdown(string id, HullType hull, bool review)
    {
        var f = new FlightSession(Basis, hull);
        Assert.True(f.Configure(120, 100, review));
        Assert.True(f.Select(new(id, 1)));
        Assert.True(f.Release(true));
        while (!f.Review && f.Attached == null) Assert.True(f.Advance(100000000) > 0);
        Assert.True(f.SurfaceFlight());
        var previous = SurfaceView.Chase(f);
        var arm = previous.Eye - f.Ship.Position;
        double distance = arm.Length;
        var fast = Reload(f);
        bool crossed = false;
        while (f.Landing)
        {
            double height = f.SurfaceHeight;
            long step = height > 2000 ? f.Rate : f.Rate / 10;
            Assert.True(f.Advance(step) > 0);
            var view = SurfaceView.Chase(f);
            var offset = view.Eye - f.Ship.Position;
            Assert.InRange(Math.Abs(offset.Length - distance), 0, .0002);
            Assert.True((offset - arm).Length < distance * .1 * step / f.Rate);
            Assert.True((view.Pose.Apply(Vec3.Up) - previous.Pose.Apply(Vec3.Up)).Length < .1 * step / f.Rate);
            Assert.True(view.Pose.Apply(Vec3.Back).Dot(offset.Unit()) > .999999);
            Assert.True(f.GearClearance > -.001);
            if (height >= 500 && f.SurfaceHeight < 500)
            {
                crossed = true;
                while (fast.Tick < f.Tick) Assert.True(fast.Advance(f.Tick - fast.Tick) > 0);
                Assert.Equal(f.Ship, fast.Ship);
                fast = Reload(fast);
                Assert.Equal(view, SurfaceView.Chase(fast));
            }
            arm = offset;
            previous = view;
        }
        while (fast.Landing) Assert.True(fast.Advance(1000000) > 0);
        Assert.True(crossed && f.Landed);
        Assert.Equal(f.Ship, fast.Ship);
        Assert.Equal(f.Tick, fast.Tick);
        Assert.Equal(default, f.LastCommand);
        Assert.InRange(Math.Abs(f.GearClearance), 0, .001);
        Assert.InRange(Math.Abs(f.SurfaceSpeed.Vertical) + f.SurfaceSpeed.Horizontal, 0, .00001);
        Assert.Equal(previous, SurfaceView.Chase(Reload(f)));
        var spin = f.Ship.Omega;
        f.Advance(1);
        Assert.True((spin - f.Ship.Omega).Length < 1e-10);
        Assert.True((SurfaceView.Chase(f).Eye - f.Ship.Position - arm).Length < .001);
    }
}
