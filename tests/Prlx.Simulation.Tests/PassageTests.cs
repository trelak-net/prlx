// SPDX-License-Identifier: MIT
using Xunit;

namespace Prlx.Simulation.Tests;

public class PassageTests
{
    [Fact]
    public void MovingRotatingFramesPreservePointVelocityAndHandedness()
    {
        var a = new Body(new(46100, -60, 2000), new(-25, 45, 50), Rotation.FromRadians(new(.6, 1, -2)), new(1, -2, .5));
        var b = new Body(new(0, -9000000, 100400), new(1300, 500, -140), Rotation.FromRadians(new(-3, 0, .03)), new(0, .2, -.1));
        var body = new Body(a.Position + new Vec3(4, 8, 3), new(8, 7, 4), Rotation.FromRadians(new(1, 0, -3)), new(2, 1, 7));
        Body dest = Passage.Map(a, b, body);
        Body back = Passage.Map(b, a, dest);
        Assert.InRange((back.Position - body.Position).Length, 0, 2e-9);
        Assert.InRange((back.Velocity - body.Velocity).Length, 0, 4e-9);
        Assert.InRange((back.Omega - body.Omega).Length, 0, 1e-12);
        Assert.InRange(Math.Abs((back.Attitude.Inverse * body.Attitude).W - 1), 0, 1e-12);
        var q = dest.Attitude;
        Assert.InRange((q.Apply(Vec3.Right).Cross(q.Apply(Vec3.Up)) - q.Apply(Vec3.Back)).Length, 0, 1e-12);
        var r = new Vec3(4, 1, 7);
        var fixedPart = a with { Position = a.Position + a.Attitude.Apply(r), Velocity = a.Velocity + a.Attitude.Apply(a.Omega.Cross(r)) };
        var other = Passage.Map(a, b, fixedPart);
        Assert.InRange((other.Velocity - b.Velocity - b.Attitude.Apply(b.Omega.Cross(r))).Length, 0, 1e-10);
        Assert.InRange((other.Omega - b.Omega).Length, 0, 1e-12);
        var center = Passage.Map(a, b, a with { Velocity = a.Velocity - a.Attitude.Apply(Vec3.Back * 2) });
        Assert.InRange((center.Velocity - b.Velocity + b.Attitude.Apply(Vec3.Back * 2)).Length, 0, 1e-10);
        Assert.False(Passage.Clear(new(), Vec3.Up * 10, 3, true));
    }

    internal static Voyage Encounter()
    {
        var f = new Voyage();
        for (int i = 0; i < 2; i++) { MarsTests.Approach(f); Assert.True(f.Scan()); }
        MarsTests.Approach(f);
        Assert.True(f.Inspect());
        return f;
    }

    internal static void Finish(Voyage f)
    {
        for (int i = 0; i < 6000 && f.Flying; i++) f.Step();
        Assert.False(f.Open);
        Assert.True(f.Ready);
    }

    [Fact]
    public void ClearanceProbeReverseAndReturn()
    {
        var f = Encounter();
        var original = f.Gate(0);
        int far = f.Link!.To;
        var destination = f.Gate(far);
        Assert.False(f.Toggle(false));
        Assert.False(f.Depart());
        Assert.True(f.Toggle());
        Assert.True(f.Toggle());
        Assert.True(f.Toggle());
        Assert.True(f.Launch());
        Assert.False(f.Toggle());
        Assert.False(f.Depart());
        for (int i = 0; i < 1250 && !f.Link!.ProbeAcross; i++) f.Step();
        Assert.True(f.Testing);
        Assert.False(f.Toggle());
        for (int i = 0; i < 80 && f.Testing; i++) f.Step();
        Assert.True(f.Link!.ProbeAcross);
        Assert.True(f.Depart());
        for (int i = 0; i < 2500 && f.CurrentId == 0; i++) f.Step();
        Assert.True(f.Occupied);
        Assert.Equal(far, f.CurrentId);
        Assert.False(f.Toggle());
        Assert.InRange(f.AxialSpeed, -2.02, -1.98);
        string path = Path.GetTempFileName();
        try
        {
            f.Save(path);
            var resumed = Voyage.Load(path);
            for (int i = 0; i < 120; i++) { f.Step(); resumed.Step(); }
            Assert.Equal(f.Ship, resumed.Ship);
            Assert.Equal(f.Link, resumed.Link);
            Assert.True(resumed.Reverse());
            Finish(resumed);
            Assert.Equal(0, resumed.CurrentId);
            Assert.Equal(1, resumed.Side);
        }
        finally { File.Delete(path); }
        Finish(f);
        Assert.Equal(far, f.CurrentId);
        Assert.Equal(-1, f.Side);
        Assert.NotEqual(original, f.Gate(0));
        Assert.NotEqual(destination, f.Gate(far));
        Assert.True(f.Inspect() && f.Toggle() && f.Depart());
        Finish(f);
        Assert.Equal(0, f.CurrentId);
        Assert.Equal(1, f.Side);
    }
}
