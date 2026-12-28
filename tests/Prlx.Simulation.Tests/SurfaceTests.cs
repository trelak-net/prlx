// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.Json.Nodes;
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
    [InlineData(World.Moon)]
    [InlineData(World.Mars)]
    public void SurfaceTripStartsInCatalogOrbitWithoutRelease(string id)
    {
        var f = new FlightSession(Basis, HullType.Gemini);
        Assert.True(f.StartOrbit(new("primary/" + id, OrbitKind.Low)));
        while (!f.Orbiting) Assert.True(f.Advance(100000000) > 0);
        var request = new LandingRequest(id, 120, 100);
        var (plan, issue) = f.PlanTravel(request);
        Assert.True(plan != null, issue.ToString());
        var trip = f.StartTravel(request, plan)!;
        Assert.False(trip.Cycling);
        Assert.Null(trip.Reserved);
        Assert.Equal(f.Ship, trip.Ship);
        while (!trip.Landed) Assert.True(trip.Advance(100000000) > 0, trip.Leg.ToString());
    }

    private static FlightSession ToSurface(string id)
    {
        var f = new FlightSession(Basis, HullType.Kepler);
        var request = new LandingRequest(id, 120, 100, true);
        var (plan, issue) = f.PlanTravel(request);
        Assert.True(plan != null, issue.ToString());
        f = f.StartTravel(request, plan)!;
        while (!f.Review) Assert.True(f.Advance(100000000) > 0);
        return f;
    }

    [Theory]
    [InlineData(World.Moon)]
    [InlineData(World.Mars)]
    public void PilotFliesFromOrbitToContact(string id)
    {
        var f = ToSurface(id);
        var site = World.Host(id);
        var initial = f.Ship;
        f.TakeControl();
        Assert.True(f.ManualRoute && f.Landing);
        Assert.Equal(initial, f.Ship);
        double start = f.Seconds;
        double spin = id == World.Mars ? Atmosphere.RotationRate : 2.6617e-6;
        double travel = id == World.Mars ? 1250 : 1020;
        // A test pilot uses range, radial velocity and the local vertical.
        // Never sample the route or call guidance after handover. Pulse the
        // same discrete jets as the keyboard, including attitude control.
        Vec3 impulse = default, turn = default;
        static Vec3 Pulse(ref Vec3 remainder, Vec3 fraction)
        {
            remainder += fraction.Clamp(new(1, 1, 1));
            var pulse = new Vec3(Math.Round(remainder.X), Math.Round(remainder.Y), Math.Round(remainder.Z)).Clamp(new(1, 1, 1));
            remainder -= pulse;
            return pulse;
        }
        while (!f.Landed && !f.Failed && f.Seconds < start + travel + 80)
        {
            var ship = f.Ship;
            var center = World.Center(site, f.Seconds);
            Vec3 radius = ship.Position - center.Position;
            Vec3 up = radius.Unit();
            Vec3 velocity = ship.Velocity - center.Velocity - TransferPlan.Pole.Cross(radius) * spin;
            double vertical = up.Dot(velocity);
            Vec3 horizontal = velocity - up * vertical;
            Vec3 direction = f.SurfaceFrame.Apply((Vec3.Up * site.Radius + Vec3.Right * 75).Unit());
            Vec3 tangent = direction - up * direction.Dot(up);
            double distance = radius.Length * Math.Atan2(tangent.Length, up.Dot(direction));
            double left = Math.Max(10, travel - (f.Seconds - start));
            double clearance = f.GearClearance;
            var lateral = tangent / Math.Max(1e-14, tangent.Length) * (6 * distance / (left * left)) - horizontal * (4 / left);
            double lift = -6 * clearance / (left * left) - 4 * vertical / left;
            if (left < 12)
            {
                lateral = (tangent * (.15 * radius.Length) - horizontal * .8).Clamp(new(2, 2, 2));
                double sink = distance > 1 || horizontal.Length > .3 ? Math.Clamp((clearance - 25) * .3, -2, 4) :
                    Math.Clamp(clearance * .35, .45, 4);
                lift = (-sink - vertical) * 2;
            }
            var inertial = ship.Velocity - center.Velocity;
            var request = lateral + up * (lift + site.GM / radius.Dot(radius) - inertial.Dot(inertial) / radius.Length);
            var inverse = ship.Attitude.Inverse;
            var correction = Vec3.Up.Cross(inverse.Apply(up)) * .2 - ship.Omega * .8;
            double limit = f.SurfaceHeight < 500 ? 8 : FlightSession.DriveAcceleration;
            var command = f.PilotInput(Pulse(ref impulse, inverse.Apply(request) / limit),
                Pulse(ref turn, correction * f.Craft.Inertia / f.Craft.TorqueLimit), false);
            f.Step(command);
            Assert.False(f.Automatic);
        }
        Assert.True(f.Landed, $"{f.Leg} after {f.Seconds - start} s at {f.SurfaceHeight} m, {f.SurfaceSpeed} m/s, {f.GearClearance} m gap");
        Assert.InRange(Math.Abs(f.GearClearance), 0, .001);
        Assert.Equal(f.Ship, Reload(f).Ship);
        f.Advance(100000);
        f = Reload(f);
        var position = f.SurfaceFrame.Inverse.Apply(f.Ship.Position - f.SurfaceOrigin);
        Assert.InRange(position.X, 74, 76);
        Assert.InRange(Math.Abs(f.GearClearance), 0, .001);
        Assert.True(f.Airlock());
        Assert.InRange(f.Pilot.Position.X, 55, 70);
        Assert.Equal(LandingSite.Height(id, f.Pilot.Position.X, f.Pilot.Position.Z), f.Pilot.Position.Y);
        CheckLegacyContact(f, site, spin);
        for (int i = 0; i < 2500 && !f.ReadyForTask; i++) f.Step();
        Assert.True(f.ReadyForTask && f.Airlock());
        for (int i = 0; i < 2500 && !f.ReadyForTask; i++) f.Step();
        Assert.True(f.ReadyForTask && f.Airlock());
        var atRest = f.Ship;
        Assert.True(f.SurfaceFlight());
        Assert.Equal(atRest, f.Route[0].From);
    }

    private static void CheckLegacyContact(FlightSession f, World.Site site, double spin)
    {
        string path = Path.GetTempFileName();
        try
        {
            f.Save(path);
            var data = JsonNode.Parse(File.ReadAllText(path))!;
            var op = data["Operations"]!.AsObject();
            op.Remove("Regional");
            var rest = op["Rest"]!.Deserialize<Body>();
            var hull = f.Profile!;
            var span = (hull.Max - hull.Min) * .28;
            double gap = double.PositiveInfinity;
            foreach (double x in new[] { -span.X, span.X })
                foreach (double z in new[] { -span.Z, span.Z })
                {
                    var foot = rest.Position + rest.Attitude.Apply(new(x, hull.Min.Y, z));
                    gap = Math.Min(gap, foot.Y - LandingSite.Height(foot.X, foot.Z));
                }
            var p = f.Pilot.Position;
            op["Pilot"]!["Position"]!["Y"] = LandingSite.Height(p.X, p.Z);
            void Write(double y)
            {
                var old = rest.Position with { Y = y };
                var radius = f.SurfaceFrame.Apply(old + Vec3.Up * site.Radius);
                var center = World.Center(site, f.Seconds);
                var options = new JsonSerializerOptions { IgnoreReadOnlyProperties = true };
                op["Rest"]!["Position"]!["Y"] = y;
                data["Ship"]!["Position"] = JsonSerializer.SerializeToNode(center.Position + radius, options);
                data["Ship"]!["Velocity"] = JsonSerializer.SerializeToNode(center.Velocity + (TransferPlan.Pole * spin).Cross(radius), options);
                File.WriteAllText(path, data.ToJsonString());
            }
            Write(rest.Position.Y - gap);
            var loaded = FlightSession.Load(Basis, path);
            Assert.Equal(f.Tick, loaded.Tick);
            Assert.Equal(p, loaded.Pilot.Position);
            Assert.InRange((loaded.Ship.Position - f.Ship.Position).Length, 0, .001);
            Assert.InRange(Math.Abs(loaded.GearClearance), 0, .001);
            Assert.Equal(loaded.Ship, Reload(loaded).Ship);
            Write(rest.Position.Y - gap + 1);
            Assert.Throws<InvalidDataException>(() => FlightSession.Load(Basis, path));
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(World.Moon)]
    [InlineData(World.Mars)]
    public void HardContactCannotBecomeAnAutomaticLanding(string id)
    {
        var f = ToSurface(id);
        Assert.True(f.ResumeGuidance());
        while (f.UntilTouchdown > 5 * f.Rate) f.Advance(f.UntilTouchdown - 5 * f.Rate);
        f.TakeControl();
        for (int i = 0; i < 10 * f.Rate && !f.Failed; i++) f.Step();
        Assert.Equal(StationLeg.Impact, f.Leg);
        Assert.False(f.Landed || f.ResumeGuidance());
    }

    [Fact]
    public void PilotEntersTheLocalApproachBeforeThePlannedEncounter()
    {
        var f = new FlightSession(Basis, HullType.Manta);
        Assert.True(f.Select(new(World.Moon, 1)) && f.Release(true));
        while (f.Leg != StationLeg.Rendezvous) Assert.True(f.Advance(100000000) > 0);
        f.Advance(f.UntilEvent - 2);
        // A pilot can enter the local approach before the scheduled encounter.
        var port = f.Reserved;
        f.TakeControl();
        f.Step();
        Assert.Equal(StationLeg.Approach, f.Leg);
        Assert.False(f.Automatic);
        Assert.Equal(port, f.Reserved);
        f = Reload(f);
        Assert.True(f.ResumeGuidance());
        for (int i = 0; i < 60000 && f.Attached == null; i++) f.Step();
        Assert.Equal(port, f.Attached);
    }

    [Fact]
    public void ManualTransferCanOutliveItsFirstWaypoint()
    {
        var f = new FlightSession(Basis, HullType.Manta);
        Assert.True(f.Select(new(World.Moon, 1)) && f.Release(true));
        while (f.Leg != StationLeg.Depart) Assert.True(f.Advance(100000000) > 0);
        f.Advance(f.UntilEvent - 2);
        f.TakeControl();
        for (int i = 0; i < 20; i++) f.Step();
        Assert.True(f.Tick > f.Route[f.ArcIndex].End);
        f = Reload(f);
        Assert.True(f.ManualRoute && f.UntilEvent == 0);
        var before = f.Ship;
        Assert.True(f.ResumeGuidance(), f.Issue.ToString());
        Assert.Equal(before, f.Ship);
        Assert.Equal(before, f.Route[f.ArcIndex].From);
    }

    [Theory]
    [InlineData(World.Moon)]
    [InlineData(World.Mars)]
    public void PilotTakesOverBrakingAndRecoversFromActualMotion(string id)
    {
        var f = ToSurface(id);
        Assert.True(f.ResumeGuidance());
        f.Advance(f.UntilEvent);
        f.Advance(f.UntilEvent / 2);
        Assert.Equal(StationLeg.Landing, f.Leg);
        Body initial = f.Ship;
        f.TakeControl();
        Assert.Equal(initial, f.Ship);
        var pulse = f.PilotInput(Vec3.Right, Vec3.Up, true);
        for (int i = 0; i < 15; i++) f.Step(pulse);
        Assert.NotEqual(initial.Omega, f.Ship.Omega);
        var saved = Reload(f);
        Assert.True(saved.ManualRoute);
        Assert.Equal(f.Ship, saved.Ship);
        Assert.True(saved.ResumeGuidance(), saved.Issue.ToString());
        Assert.Equal(f.Ship, saved.Ship);
        Assert.Equal(f.Ship, saved.Route[saved.ArcIndex].From);
        while (!saved.Landed) Assert.True(saved.Advance(1000000) > 0);
    }

    [Theory]
    [InlineData(StationLeg.Depart)]
    [InlineData(StationLeg.Climb)]
    [InlineData(StationLeg.Transfer)]
    [InlineData(StationLeg.Capture)]
    [InlineData(StationLeg.Descend)]
    [InlineData(StationLeg.Rendezvous)]
    [InlineData(StationLeg.Approach)]
    public void StationHandoverPreservesStateAndPort(StationLeg leg)
    {
        var f = new FlightSession(Basis, HullType.Manta);
        Assert.True(f.Select(new(World.Moon, 1)) && f.Release(true));
        while (f.Leg != leg) Assert.True(f.Advance(100000000) > 0);
        if (f.Powered) f.Advance(f.UntilEvent / 2);
        var initial = f.Ship;
        var target = f.Reserved;
        f.TakeControl();
        Assert.False(f.Automatic);
        Assert.Equal(initial, f.Ship);
        var pulse = f.PilotInput(Vec3.Right, Vec3.Up, true);
        for (int i = 0; i < 8; i++) f.Advance(1, pulse);
        Assert.NotEqual(initial.Omega, f.Ship.Omega);
        var saved = Reload(f);
        Assert.Equal(target, saved.Reserved);
        Assert.False(saved.Automatic);
        Assert.Equal(f.Ship, saved.Ship);
        Assert.True(saved.ResumeGuidance(), saved.Issue.ToString());
        Assert.Equal(f.Ship, saved.Ship);
        for (int i = 0; i < 60000 && saved.Attached == null; i++)
            Assert.True(saved.Advance(100000000) > 0, saved.Leg.ToString());
        Assert.Equal(target, saved.Attached);
    }

    [Theory]
    [InlineData(World.Moon, false)]
    [InlineData(World.Mars, false)]
    [InlineData(World.Moon, true)]
    [InlineData(World.Mars, true)]
    public void SurfaceTripUsesOrbitWithoutReservingAPort(string id, bool review)
    {
        var f = new FlightSession(Basis, HullType.Manta);
        Assert.True(f.ChangeClearance(new(id, 1)));
        var request = new LandingRequest(id, 120, 100, review);
        var (plan, issue) = f.PlanTravel(request);
        Assert.True(plan != null, issue.ToString());
        Assert.Null(plan.Destination);
        Assert.NotNull(f.Attached);
        var steps = plan.Events.Select(e => e.Leg).ToList();
        Assert.Contains(StationLeg.Capture, steps);
        Assert.True(steps.IndexOf(StationLeg.Correction) > steps.IndexOf(StationLeg.Capture));
        Assert.True(steps.IndexOf(StationLeg.Descend) > steps.IndexOf(StationLeg.Correction));
        Assert.DoesNotContain(StationLeg.Approach, steps);
        Assert.Equal(StationLeg.Landed, steps[^1]);
        f = f.StartTravel(request, plan)!;
        Assert.NotNull(f);
        bool reviewed = false;
        while (!f.Landed)
        {
            Assert.Null(f.Reserved);
            if (f.Review)
            {
                Assert.False(reviewed);
                reviewed = true;
                f = Reload(f);
                f.Advance(100);
                Assert.InRange(f.OrbitHeight, id == World.Mars ? 519999 : 219999, id == World.Mars ? 520001 : 220001);
                Assert.True(f.Configure(145, 100, true) && f.Correct());
                Assert.True(f.Advance(10000000) > 0 && f.Review);
                Assert.InRange(f.OrbitHeight, id == World.Mars ? 544999 : 244999, id == World.Mars ? 545001 : 245001);
                Assert.True(f.ResumeGuidance());
            }
            else Assert.True(f.Advance(100000000) > 0, f.Leg.ToString());
        }
        Assert.Equal(review, reviewed);
        Assert.Equal("primary/" + id, f.Recent[0]);
        Assert.Null(f.Attached);
        Assert.Equal(f.Ship, Reload(f).Ship);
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
