// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.Json.Nodes;
using Xunit;

namespace Prlx.Simulation.Tests;

public class ScienceTests
{
    private static readonly Scenario Basis = Scenario.Read(JsonSerializer.Deserialize<JsonElement>(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "m1.json"))));
    private const string Atlas = ScienceRequest.Atlas;
    private static FlightSession Flight() => new(Basis, HullType.Kepler);

    private static FlightSession Reload(FlightSession f)
    {
        string path = Path.GetTempFileName();
        try
        {
            f.Save(path);
            Assert.False(f.HasChanges);
            var copy = FlightSession.Load(Basis, path);
            Assert.False(copy.HasChanges);
            Assert.Equal(f.ScienceReports, copy.ScienceReports);
            return copy;
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(1, 499, 998)]
    [InlineData(5, 2495, 4990)]
    [InlineData(10, 4990, 9980)]
    [InlineData(30, 14970, 29940)]
    [InlineData(40, 19960, 39920)]
    [InlineData(100, 49900, 99801)]
    public void FixedRange(int au, int oneWay, int roundTrip)
    {
        Vec3 receiver = Vec3.Right * (au * 149597870700.0);
        double expected = au * 149597870700.0 / 299792458;
        double arrival = RadioWave.Arrival(0, default, _ => receiver)!.Value;
        Assert.Equal(expected, arrival, 9);
        Assert.Equal(oneWay, Math.Round(arrival));
        Assert.Equal(roundTrip, Math.Round(RadioWave.Arrival(arrival, receiver, _ => default)!.Value));
    }

    [Fact]
    public void MovingShipAndCoordinatedExposures()
    {
        const double c = 299792458;
        double receipt = RadioWave.Arrival(60, default, t => Vec3.Right * (c * (60 + .01 * t)))!.Value;
        Assert.Equal(120 / .99, receipt, 9);
        Assert.Equal(14546, Math.Ceiling(receipt * 120));
        Vec3[] sites = [.. new[] { 1, 10, 30 }.Select(r => Vec3.Right * (r * 149597870700.0))];
        foreach (var site in sites)
            Assert.True(RadioWave.Arrival(12 * 3600, default, _ => site) < 18 * 3600);
        Assert.Equal(2, sites.Count(s => RadioWave.Arrival(18 * 3600, s, _ => default) < 20 * 3600));
        Assert.True(RadioWave.Arrival(14 * 3600, default, _ => sites[2]) > 18 * 3600);
    }

    [Fact]
    public void PreviewQueueCancelAndRetry()
    {
        var f = Reload(Flight());
        var request = new ScienceRequest(Atlas, "earth", 15);
        var plan = f.PreviewScience(request);
        Assert.False(f.HasChanges);
        Assert.Equal(0, f.ScienceOrders);
        Assert.True(plan.Command > 0 && plan.Command < 1d / f.Rate);
        Assert.InRange(plan.Deadline, 12.99, 13);
        Assert.InRange(plan.Expected, 17, 17.01);
        int id = f.SendScience(request);
        Assert.Equal(1, id);
        Assert.Equal(0, f.SendScience(request));
        Assert.True(f.CancelScience(id));
        Assert.False(f.CancelScience(id));
        f = Reload(f);
        f.Advance(16 * f.Rate);
        Assert.Contains(f.ScienceReports, r => r.Result == ScienceResult.Canceled);
        Assert.Empty(f.Log);
        Assert.DoesNotContain(f.ScienceReports, r => r.Plate != null);
        int late = f.SendScience(request with { Start = 17 });
        f.Step();
        Assert.Contains(f.ScienceReports, r => r.Order == late && r.Result == ScienceResult.Late);
        int retry = f.SendScience(request with { Start = 21 });
        Assert.True(retry > late);
        f.Advance(21 * f.Rate - f.Tick);
        Assert.True(f.CancelScience(retry));
        f.Advance(2 * f.Rate);
        Assert.Empty(f.Log);
        Assert.Contains(f.ScienceReports, r => r.Result == ScienceResult.TooLate);
        Assert.Contains(f.ScienceReports, r => r.Plate?.Local == true);
        f = Reload(f);
        f.Step();
        Assert.Single(f.Log);
        var frame = Assert.Single(f.ScienceReports, r => r.Plate?.Local == false);
        Assert.Equal(21.5, frame.Plate!.Epoch);
        Assert.Equal(f.Tick, frame.Tick);
        Assert.Equal(frame.Plate.Observer.Position, f.Log[0].Observer);
        Assert.NotEqual(f.Ship.Position, f.Log[0].Observer);
    }

    [Fact]
    public void MarsCoastUsesActualInterceptAndLeavesRouteAlone()
    {
        var f = Flight();
        Assert.True(f.Select(new(World.Mars, 1)));
        Assert.True(f.Configure(120, 100, true));
        Assert.True(f.Release(true));
        while (f.Leg != StationLeg.Transfer) Assert.True(f.Advance(long.MaxValue) > 0);
        f.Advance(f.UntilEvent / 2);
        var control = f.CopyForPlanning();
        var request = new ScienceRequest(Atlas, "earth", Joint: false);
        Assert.Equal(1, f.SendScience(request));
        Assert.Equal(0, control.ScienceOrders);
        var before = Reload(f);
        var plan = f.ScienceOrder(1);
        Assert.True(plan.Command - f.Seconds > 10);
        long returnTick = (long)Math.Ceiling(plan.Expected * f.Rate);
        f.Advance((long)Math.Ceiling((plan.End + 2) * f.Rate) - f.Tick);
        f = Reload(f);
        Assert.Empty(f.Log);
        f.Advance(returnTick - f.Tick - 1);
        Assert.Empty(f.Log);
        f.Step();
        var report = Assert.Single(f.ScienceReports, r => r.Plate != null);
        var mount = EarthStations.At(EarthStations.A, report.Sent);
        var origin = mount.Position + mount.Attitude.Apply(-Vec3.Up * 120) - World.Sun(report.Sent).Position;
        bool Reached(long tick)
        {
            var sample = control.CopyForPlanning();
            sample.Advance(tick - sample.Tick);
            return (sample.Ship.Position - World.Sun(sample.Seconds).Position - origin).Length <=
                299792458 * (sample.Seconds - report.Sent);
        }
        Assert.False(Reached(report.Tick - 1));
        Assert.True(Reached(report.Tick));
        f = Reload(f);
        while (!f.Review) Assert.True(f.Advance(long.MaxValue) > 0);
        while (!before.Review) Assert.True(before.Advance(long.MaxValue) > 0);
        while (!control.Review) Assert.True(control.Advance(long.MaxValue) > 0);
        Assert.Equal(before.ScienceReports, f.ScienceReports);
        Assert.Equal(f.Tick, control.Tick);
        Assert.Equal(control.Ship, f.Ship);
        Assert.Equal(control.Leg, f.Leg);
        Assert.Single(f.Log);
    }

    [Fact]
    public void ManeuversChangeTheReturnButKeepTheOutgoingWaveCenteredAtTransmission()
    {
        var f = Flight();
        Assert.True(f.Select(new(World.Mars, 1)));
        Assert.True(f.Release(true));
        while (f.Leg != StationLeg.Transfer) Assert.True(f.Advance(long.MaxValue) > 0);
        f.Advance(f.UntilEvent / 2);
        var sender = f.Ship.Position - World.Sun(f.Seconds).Position;
        int id = f.SendScience(new(Atlas, "earth", Joint: false));
        var plan = f.ScienceOrder(id);
        f.TakeControl();
        var thrust = f.PilotInput(-Vec3.Back, default, false);
        for (int i = 0; i < 10 * f.Rate; i++) f.Step(thrust);
        Assert.Equal(sender, plan.Sender);
        Vec3 At(double t)
        {
            var station = EarthStations.At(EarthStations.A, t);
            return station.Position + station.Attitude.Apply(-Vec3.Up * 120) - World.Sun(t).Position;
        }
        Assert.InRange(Math.Abs((At(plan.Command) - sender).Length - (plan.Command - plan.Sent) * 299792458), 0, .1);
        while (f.Seconds < plan.End + 2 && !f.Failed) f.Step();
        Assert.False(f.Failed);
        var copy = Reload(f);
        double previous = f.Seconds;
        Vec3 prior = f.Ship.Position;
        for (int i = 0; i < 1200 * f.Rate && f.Log.Count == 0 && !f.Failed; i++)
        {
            prior = f.Ship.Position;
            previous = f.Seconds;
            f.Step(thrust);
            copy.Step(thrust);
        }
        var report = Assert.Single(f.ScienceReports, r => r.Plate != null);
        Assert.Equal(f.ScienceReports, copy.ScienceReports);
        Assert.NotEqual((long)Math.Ceiling(plan.Expected * f.Rate), report.Tick);
        Assert.True((prior - World.Sun(previous).Position - At(report.Sent)).Length > 299792458 * (previous - report.Sent));
        Assert.True((f.Ship.Position - World.Sun(f.Seconds).Position - At(report.Sent)).Length <=
            299792458 * (f.Seconds - report.Sent));
    }

    [Fact]
    public void SurveyDetectsSamePulseAtBothRatesAndPreservesOnlyRequestedSegments()
    {
        var fast = Flight();
        var request = new ScienceRequest(Atlas, "55CNC", Mode: SurveyMode.Burst);
        for (int attempts = 0; attempts < 120 && fast.PreviewScience(request).Blocker != null; attempts++)
            fast.Advance(60 * fast.Rate);
        Assert.Null(fast.PreviewScience(request).Blocker);
        int id = fast.SendScience(request);
        var slow = Reload(fast);
        fast.Advance(10 * fast.Rate);
        fast = Reload(fast);
        Assert.True(fast.RetrieveScience(id, 4));
        fast.Advance(40 * fast.Rate);
        Assert.True(fast.RetrieveScience(id, 4));
        Assert.True(fast.RetrieveScience(id, 20));
        Assert.True(fast.RetrieveScience(id, 10));
        fast.Step();
        slow.Advance(10 * slow.Rate);
        Assert.True(slow.RetrieveScience(id, 4));
        for (int i = 0; i < 40 * slow.Rate; i++) slow.Step();
        Assert.True(slow.RetrieveScience(id, 4));
        Assert.True(slow.RetrieveScience(id, 20));
        Assert.True(slow.RetrieveScience(id, 10));
        slow.Step();
        Assert.Equal(fast.ScienceReports, slow.ScienceReports);
        var alert = Assert.Single(fast.ScienceReports, r => r.Result == ScienceResult.Alert);
        Assert.True(alert.Plate!.Flash);
        var complete = Assert.Single(fast.ScienceReports, r => r.Result == ScienceResult.Complete);
        Assert.Equal(200, complete.Metadata.Length);
        Assert.Contains('*', complete.Metadata);
        Assert.Equal(2, fast.ScienceReports.Count(r => r.Sequence == 4 && r.Result == ScienceResult.Preserved));
        Assert.Contains(fast.ScienceReports, r => r.Sequence == alert.Sequence - 1 && r.Result == ScienceResult.Preserved);
        Assert.Contains(fast.ScienceReports, r => r.Sequence == 10 && r.Result == ScienceResult.Expired);
        Reload(fast);
    }

    [Fact]
    public void AngleResidualAndLightTimeUseMeasuredDirections()
    {
        var eye = new Vec3(10000000, 0, 0);
        double t = 450000;
        var (ray, emitted, range) = ScienceOptics.Apparent("mars", eye, t);
        Assert.True(emitted < t);
        var source = World.Center(World.Host("mars"), emitted!.Value);
        var delta = source.Position - World.Sun(emitted.Value).Position - eye + World.Sun(t).Position;
        Assert.InRange((delta.Unit() - ray).Length, 0, 1e-12);
        Assert.Equal(delta.Length, range, 3);
        Assert.InRange(Math.Abs(range - 299792458 * (t - emitted.Value)), 0, .1);
        var body = new Body(eye, default, Rotation.Identity, default);
        var aim = Star.Catalog.First(s => s.Hd == 75732).Direction;
        var transverse = aim.Cross(Vec3.Up).Unit();
        var candidate = (aim + transverse * .001).Unit();
        var a = new SciencePlate(1, 0, Atlas, "55CNC", t, t + 1, body, Frames.Look(aim, Vec3.Up),
            16d / 60, 0, aim, null, .1, candidate, false);
        var b = a with
        {
            Observer = body with { Position = eye + transverse * 1.2e9 },
            Candidate = (candidate - transverse * (42 * ScienceOptics.Arcsec)).Unit()
        };
        Assert.True(ScienceOptics.Compare(a, b)!.CatalogMatch);
        var fit = ScienceOptics.Compare(a, b, true)!;
        Assert.False(fit.CatalogMatch);
        Assert.True(fit.Resolved);
        Assert.InRange(fit.Range!.Value / World.Au, 39.3, 39.5);
        Assert.Null(ScienceOptics.Compare(a, b with { Candidate = null }, true));
        Assert.Null(ScienceOptics.Compare(a, a, true)!.Range);
        Assert.Equal(0, ScienceOptics.Projected(Vec3.Up * 1e9, Vec3.Up));
    }

    [Fact]
    public void LongSurveyReportsEveryIntegrationAndEachGapAtTheSameEpoch()
    {
        var f = Flight();
        var request = new ScienceRequest(Atlas, "neptune", Mode: SurveyMode.Long, Joint: false);
        Assert.Equal(1, f.SendScience(request));
        f.Advance(180L * 86400 * f.Rate);
        var summary = Assert.Single(f.ScienceReports, r => r.Result == ScienceResult.Complete);
        Assert.Equal(180 * 96, summary.Metadata.Length);
        Assert.Contains('-', summary.Metadata);
        Assert.Contains('.', summary.Metadata);
        Assert.Equal(f.ScienceOrder(1).LastEnd + 1, summary.Sent, 7);
        Reload(f);
    }

    [Fact]
    public void MissedExposureNamesTheBlockerAndLeavesThePilotFreeToSelectAnotherWindow()
    {
        var f = Flight();
        var request = new ScienceRequest(Atlas, World.Moon, Joint: false);
        for (int i = 0; i < 120 && f.PreviewScience(request).Blocker == null; i++) f.Advance(60 * f.Rate);
        Assert.Equal("earth", f.PreviewScience(request).Blocker);
        Assert.Equal(1, f.SendScience(request));
        f.Advance(10 * f.Rate);
        Assert.Equal(ScienceResult.Blocked, f.ScienceReports[^1].Result);
        Assert.Equal("earth", f.ScienceReports[^1].Blocker);
        Assert.Empty(f.Log);
        for (int i = 0; i < 120 && f.PreviewScience(request).Blocker != null; i++) f.Advance(60 * f.Rate);
        Assert.Null(f.PreviewScience(request).Blocker);
        Assert.Equal(2, f.SendScience(request));
        f.Advance(10 * f.Rate);
        Assert.Single(f.Log);
    }

    [Fact]
    public void LogReservationAndArchiveValidation()
    {
        var f = Flight();
        for (int i = 0; i < 499; i++) Assert.True(f.Observe("earth"));
        Assert.Equal(1, f.SendScience(new(Atlas, "earth")));
        Assert.False(f.Observe("earth"));
        Assert.Equal(ScienceResult.Full, f.PreviewScience(new(Atlas, "earth")).Status);
        f.Advance(12 * f.Rate);
        Assert.Equal(500, f.Log.Count);
        string file = Path.GetTempFileName();
        try
        {
            f.Save(file);
            var data = JsonNode.Parse(File.ReadAllText(file))!;
            data["Science"]!["Reports"]![0]!["Tick"] = 300000;
            File.WriteAllText(file, data.ToJsonString());
            Assert.Throws<InvalidDataException>(() => FlightSession.Load(Basis, file));
            data.AsObject().Remove("Science");
            File.WriteAllText(file, data.ToJsonString());
            Assert.Empty(FlightSession.Load(Basis, file).ScienceReports);
        }
        finally { File.Delete(file); }
        var nearEnd = Flight();
        nearEnd.Advance((long)(World.Duration - 2) * nearEnd.Rate);
        Assert.Equal(ScienceResult.Coverage, nearEnd.PreviewScience(new(Atlas, "earth")).Status);
    }
}
