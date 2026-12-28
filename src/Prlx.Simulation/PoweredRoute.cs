// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>A powered arc in SI units. Boundary velocities are inertial, including the motion of the host.</summary>
public sealed partial record Arc(StationLeg Phase, long Start, long End, Body From, Body To)
{
    public Body Sample(long tick, int rate, out Vec3 acceleration) =>
        Sample(tick, rate, out acceleration, out _);

    internal Body Sample(long tick, int rate, out Vec3 acceleration, out Vec3 angularAcceleration)
    {
        double seconds = (End - Start) / (double)rate, u = (tick - Start) / (double)(End - Start);
        Vec3 slope = (To.Position - From.Position) / seconds;
        acceleration = ((slope * 3 - From.Velocity * 2 - To.Velocity) * 2 +
            (From.Velocity + To.Velocity - slope * 2) * (6 * u)) / seconds;
        Rotation q = From.Attitude.Inverse * To.Attitude;
        Vec3 a = new(q.X, q.Y, q.Z);
        double n = a.Length;
        Vec3 turn = n < 1e-14 ? default : a * (Math.CopySign(2 * Math.Atan2(n, Math.Abs(q.W)), q.W) / n);

        // Compose three rotations with cubic Hermite weights. The outer two carry
        // the actual body rates through release and rendezvous, including off-axis ports.
        double rest = 1 - u;
        Rotation first = Rotation.FromRadians(From.Omega * (seconds * u * rest * rest));
        Rotation main = Rotation.FromRadians(turn * (u * u * (3 - 2 * u)));
        Rotation last = Rotation.FromRadians(To.Omega * (-seconds * u * u * rest));
        Vec3 omega = From.Omega * (rest * (1 - 3 * u));
        Vec3 alpha = From.Omega * ((6 * u - 4) / seconds);
        void Append(Rotation rotation, Vec3 spin, Vec3 change)
        {
            var prior = rotation.Inverse.Apply(omega);
            alpha = rotation.Inverse.Apply(alpha) + prior.Cross(spin) + change;
            omega = prior + spin;
        }
        Append(main, turn * (6 * u * rest / seconds), turn * (6 * (1 - 2 * u) / (seconds * seconds)));
        Append(last, To.Omega * (u * (3 * u - 2)), To.Omega * ((6 * u - 2) / seconds));
        angularAcceleration = alpha;
        if (tick == End) return To;
        if (tick == Start) return From;
        Vec3 p = LunarSystem.Sample(u, From.Position, From.Velocity, To.Position, To.Velocity, out var v, seconds);
        return new(p, v, (From.Attitude * first * main * last).Unit(), omega);
    }
}

public sealed partial class FlightSession
{
    // Unlimited energy, finite vector thrust. The drive follows a smooth path using inverse dynamics.
    public const double DriveAcceleration = 48;
    public Arc[] Route { get; private set; } = [];
    public int ArcIndex { get; private set; }
    public bool Review { get; private set; }
    public bool ReviewCapture { get; private set; }
    public int OrbitOffsetKm { get; private set; } = 120;
    public int DurationPercent { get; private set; } = 100;
    public bool Powered => ArcIndex < Route.Length;
    public bool InTransit => Powered && Route[ArcIndex].Phase == StationLeg.Passage;
    public bool FarSide { get; private set; }
    public bool EndOfData => Tick >= World.Duration * (long)Rate;
    public long UntilEvent => Review || ManualRoute ? 0 : Cycling ? CycleTicks + _couplingStart - Tick : Powered ? Route[ArcIndex].End - Tick : DepartureTick - Tick ?? 0;
    public double OrbitHeight => Orbit is { } orbit
        ? (Ship.Position - orbit.Body.Center(Seconds).Position).Length - orbit.Body.Radius
        : (Ship.Position - World.Center(World.Host(Target.StationId), Seconds).Position).Length - World.Host(Target.StationId).Radius;
    public bool LongRoute(Berth destination) => Orbiting || Attached is { } at && (ReviewCapture || !IsEarth(at) || !IsEarth(destination));
    private static bool IsEarth(Berth b) => b.StationId is EarthStations.A or EarthStations.B;
    public bool Configure(int altitudeKm, int percent, bool review)
    {
        if (!CanPlan && !CanDivert || altitudeKm is < 20 or > 500 || percent is < 80 or > 160) return false;
        OrbitOffsetKm = altitudeKm;
        DurationPercent = percent;
        ReviewCapture = review;
        return true;
    }

    private static double Radius(Berth b) => b.StationId == World.Phobos ?
        MarsSystem.At(0).Phobos.Position.Length : World.Host(b.StationId).Orbit;

    private Body Ahead(Berth b, double t, double gap)
    {
        return AtBerth(b, t, gap);
    }

    private Body Parking(Berth b, double t, double extra)
    {
        World.Site host = World.Host(b.StationId);
        Body center = World.Center(host, t), station = b.StationAt(t);
        double r = Radius(b) + extra;
        return new(center.Position + (station.Position - center.Position).Unit() * r,
            center.Velocity + (station.Velocity - center.Velocity).Unit() * Math.Sqrt(host.GM / r),
            AtBerth(b, t).Attitude, default);
    }

    private static int LiftTime(Berth b)
    {
        if (b.StationId == World.Relay) return 3000;
        var site = World.Host(b.StationId);
        return (int)Math.Ceiling(3.9 * Math.Sqrt(Math.Pow(Radius(b), 3) / site.GM));
    }

    private static Body Anchor(Berth b, double t, Vec3 direction, Rotation pose)
    {
        var host = World.Host(b.StationId);
        var center = World.Center(host, t);
        if (b.StationId == World.Relay) return center with { Position = center.Position + Vec3.Right * 1e7, Attitude = pose };
        Body station = b.StationAt(t);
        var pole = (station.Position - center.Position).Cross(station.Velocity - center.Velocity).Unit();
        var sign = Math.CopySign(1, pole.Dot(direction));
        return center with { Position = center.Position + pole * (sign * 3 * Radius(b)), Attitude = pose };
    }

    private Arc[] Build(Berth from, Berth to, Body initial, bool correction = false)
    {
        var arcs = new List<Arc>();
        long tick = Tick;
        Body current = initial;
        void Add(StationLeg phase, int seconds, Func<double, Body> goal)
        {
            long end = tick + (long)seconds * Rate;
            if (end > (World.Duration - 300L) * Rate) throw new InvalidDataException("End of ephemeris.");
            Body next = goal(end / (double)Rate);
            arcs.Add(new(phase, tick, end, current, next));
            current = next;
            tick = end;
        }
        if (correction) Add(StationLeg.Correction, 600, t => Parking(to, t, OrbitOffsetKm * 1000));
        else if (!Review)
        {
            Add(StationLeg.Depart, 95, t => Ahead(from, t, 350));
            if (IsEarth(from) && IsEarth(to))
            {
                Add(StationLeg.Capture, 6 * DurationPercent, t => Parking(to, t, OrbitOffsetKm * 1000));
            }
            else if (from.StationId == World.Far || to.StationId == World.Far)
            {
                Add(StationLeg.Rendezvous, 180, t => GateApproach(from, t));
                Add(StationLeg.Passage, 180, t => GateApproach(to, t));
            }
            else
            {
                var delta = to.StationAt(Seconds).Position - initial.Position;
                int cruise = (int)Math.Ceiling(Math.Max(3000, Math.Sqrt(delta.Length * 2.2)) * DurationPercent / 100.0);
                Vec3 travel = delta.Unit();
                var facing = Frames.Look(travel, TransferPlan.Pole);
                Add(StationLeg.Climb, LiftTime(from), t => Anchor(from, t, travel, facing));
                var direction = World.Host(to.StationId) == World.Host(from.StationId) ? travel : -travel;
                Add(StationLeg.Transfer, cruise, t => Anchor(to, t, direction, facing));
                if (to.StationId != World.Relay)
                    Add(StationLeg.Capture, LiftTime(to), t => Parking(to, t, OrbitOffsetKm * 1000));
            }
        }
        Add(StationLeg.Descend, to.StationId == World.Relay ? 3200 : to.StationId == World.Far ? 180 : 520, t => Ahead(to, t, 350));
        Add(StationLeg.Rendezvous, 100, t => Ahead(to, t, HoldingGap));
        return arcs.ToArray();
    }

    private Command DriveCommand(Arc arc, long tick, out Body state, bool? remote = null)
    {
        state = arc.Sample(tick, Rate, out var a, out var alpha);
        double time = tick / (double)Rate;
        bool surface = arc.Phase is StationLeg.Landing or StationLeg.Ascent;
        if (surface)
        {
            if (ClearanceAt(state, time) < -.001)
                throw new InvalidDataException("Trajectory intersects the landing surface.");
        }
        if (!(remote ?? FarSide))
        {
            a -= Atmosphere.Sample(state, time, Craft.Mass, out var pressure, out var heat);
            if (heat > Atmosphere.FluxLimit) throw new InvalidDataException("Stagnation heating limit exceeded.");
            if (pressure > Atmosphere.PressureLimit) throw new InvalidDataException("Dynamic pressure limit exceeded.");
        }
        var gravity = World.Gravity(state, Craft.Inertia, time, remote ?? FarSide, out var gradientTorque,
            surface ? SurfaceBody.Id : null);
        var force = state.Attitude.Inverse.Apply(a - gravity) * Craft.Mass;
        Vec3 torque = Craft.Inertia * alpha + state.Omega.Cross(Craft.Inertia * state.Omega) - gradientTorque;
        if (!double.IsFinite(force.Length) || force.Length > Craft.Mass * DriveAcceleration ||
            torque.Clamp(Craft.TorqueLimit) != torque || state.Velocity.Length > 3e6)
            throw new InvalidDataException($"Infeasible drive request {arc.Phase} {force.Length / Craft.Mass} at {tick / Rate}.");
        return new(force, torque);
    }

    // A transfer can reach the back of a port. Try a lateral approach to the same
    // 350 m waypoint before rejecting the route. Keep its time and the 20 m hold fixed.
    private (Arc[] Arcs, double DeltaV) CheckApproachRoute(Arc[] arcs, CatalogOrbit? goal = null, CatalogOrbit? origin = null, Berth? reference = null)
    {
        try { return (arcs, Check(arcs, goal, origin, reference)); }
        catch (InvalidDataException ex) when (ex.Message == StationConflict && arcs.Length >= 2 &&
            arcs[^2].Phase == StationLeg.Descend && arcs[^1].Phase == StationLeg.Rendezvous)
        {
            var approach = arcs[^2];
            long tick = approach.End - 80L * Rate;
            if (tick <= approach.Start) throw;
            double seconds = tick / (double)Rate;
            var pose = PortAt(Target, seconds);
            var point = Ahead(Target, seconds, 350);
            foreach (var axis in new[] { pose.Right, -pose.Right, pose.Up, -pose.Up })
            {
                var offset = axis * 1200;
                var waypoint = point with { Position = point.Position + offset, Velocity = point.Velocity + pose.Spin.Cross(offset) };
                Arc[] candidate = [..arcs[..^2], approach with { End=tick,To=waypoint },
                    approach with { Start=tick,From=waypoint },arcs[^1]];
                try { return (candidate, Check(candidate, goal, origin, reference)); }
                catch (InvalidDataException) { /* Check the next side with the same limits. */ }
            }
            throw;
        }
    }

    private const string StationConflict = "Trajectory intersects a station.";

    private double Check(Arc[] arcs, CatalogOrbit? goal = null, CatalogOrbit? origin = null, Berth? reference = null)
    {
        double dv = 0; bool far = FarSide;
        foreach (var arc in arcs)
        {
            if (arc.Phase == StationLeg.Passage)
            {
                double size = Profile == null ? 6 : Math.Max(Profile.Receiver.Offset.Length,
                    new Vec3(Math.Max(Math.Abs(Profile.Min.X), Math.Abs(Profile.Max.X)),
                        Math.Max(Math.Abs(Profile.Min.Y), Math.Abs(Profile.Max.Y)),
                        Math.Max(Math.Abs(Profile.Min.Z), Math.Abs(Profile.Max.Z))).Length);
                if (size >= TransitHull.Opening || !PassageAvailable(PassageEdge + size))
                    throw new InvalidDataException("Trajectory intersects the passage corridor.");
                dv += 5;
                far = !far;
                continue;
            }
            // The final 20 m runs at the fixed contact step. Sweep the approach and
            // departure arcs here so time acceleration cannot skip a station structure.
            string? station = Profile == null ? null : arc.Phase switch
            {
                StationLeg.Depart => (Attached ?? reference ?? _origin).StationId,
                StationLeg.Rendezvous when arc == arcs[^1] => Target.StationId,
                StationLeg.Rendezvous => Attached?.StationId,
                StationLeg.Descend => Target.StationId,
                _ => null
            };
            if (!far && arc.Phase == StationLeg.Transfer)
            {
                // Short enough to follow the fast satellites even during a long cruise.
                int count = Math.Max(32, (int)Math.Ceiling((arc.End - arc.Start) / (1800.0 * Rate)));
                void Sweep(Func<double, Body> center, double radius)
                {
                    for (int j = 0; j < count; j++)
                    {
                        long a = arc.Start + (arc.End - arc.Start) * j / count;
                        long b = arc.Start + (arc.End - arc.Start) * (j + 1) / count;
                        if (arc.Intersects(a, b, Rate, center, radius))
                            throw new InvalidDataException("Trajectory intersects a moving body.");
                    }
                }
                Sweep(World.Sun, 7e8);
                Sweep(World.PhobosAt, MarsSystem.PhobosRadius);
                foreach (var site in World.Sites)
                    if (site.Spk > 0) Sweep(t => World.Center(site, t), site.Radius);
                if (goal != null) Sweep(goal.Body.Center, goal.Body.Radius);
                if (origin != null) Sweep(origin.Body.Center, origin.Body.Radius);
            }
            Body previous = arc.From;
            Body previousStation = station == null ? default : World.Station(station, arc.Start / (double)Rate);
            int steps = 256;
            for (int i = 0; i <= steps; i++)
            {
                long t = arc.Start + (arc.End - arc.Start) * i / steps;
                var command = DriveCommand(arc, t, out var state, far);
                if (station != null)
                {
                    var currentStation = World.Station(station, t / (double)Rate);
                    if (Fleet.Obstructed(station, Profile!, previousStation, currentStation, previous, state) ||
                        TrafficConflict(station, previousStation, currentStation, previous, state,
                            i == 0 ? t : arc.Start + (arc.End - arc.Start) * (i - 1) / steps, t))
                        throw new InvalidDataException(StationConflict);
                    previous = state;
                    previousStation = currentStation;
                }
                void Clearance(CatalogOrbit? orbit)
                {
                    if (orbit != null && (state.Position - orbit.Body.Center(t / (double)Rate).Position).Length <= orbit.Body.Radius)
                        throw new InvalidDataException("Trajectory intersects the catalog body.");
                }
                Clearance(goal);
                Clearance(origin);
                dv += command.Force.Length / Craft.Mass * (i == 0 || i == steps ? .5 : 1) * (arc.End - arc.Start) / (Rate * steps);
            }
        }
        return dv;
    }

    private bool Prepare(Berth from, Body initial, out double dv)
    {
        dv = 0;
        try
        {
            (Route, dv) = CheckApproachRoute(Build(from, Target, initial));
            ArcIndex = 0;
            return true;
        }
        catch (InvalidDataException ex) { Issue = Failure(ex); return false; }
    }

    public bool Correct() => LeaveReview(true);

    private bool LeaveReview(bool correction)
    {
        if (!Review) return false;
        try
        {
            if (SurfaceDestination) return ContinueLanding(correction);
            var (arcs, _) = CheckApproachRoute(Build(_origin, Target, Ship, correction));
            Route = arcs;
            ArcIndex = 0;
            Review = false;
            Leg = arcs[0].Phase;
            Issue = RouteIssue.None;
            return true;
        }
        catch (InvalidDataException ex) { Issue = Failure(ex); return false; }
    }

    private long Follow(long requested)
    {
        var arc = Route[ArcIndex];
        long count = Math.Min(requested, arc.End - Tick);
        if (arc.Phase == StationLeg.Passage) return CrossGate(count, arc);
        long end = Tick + count;
        try
        {
            LastCommand = DriveCommand(arc, end, out var state);
            if (arc.Phase == StationLeg.Ascent) CaptureAscent(arc, end);
            Ship = state;
        }
        catch (InvalidDataException)
        {
            Leg = StationLeg.Impact;
            LastCommand = default;
            Automatic = false;
            return 0;
        }
        Tick = end;
        if (Tick == arc.End) NextArc(arc);
        return count;
    }

    private void NextArc(Arc arc)
    {
        ArcIndex++;
        if (!Powered && Orbit != null)
        {
            Leg = StationLeg.Orbiting;
            if (Orbit.Region == null) Visit(Orbit.BodyId);
            Automatic = false;
            LastCommand = default;
            return;
        }
        Leg = Powered ? Route[ArcIndex].Phase : StopBeforeDocking || Blocked(Target) ? StationLeg.Hold : StationLeg.Approach;
        if (ReviewCapture && (arc.Phase == StationLeg.Correction || arc.Phase == StationLeg.Capture && !SurfaceDestination))
        {
            Review = true;
            Leg = arc.Phase;
            LastCommand = default;
        }
        if (!Powered && arc.Phase == StationLeg.Landing)
        {
            CheckGround(scheduled: true);
            return;
        }
        if (!Powered)
        {
            _cleared = true;
            BeginRelative();
        }
    }

    // The parking orbit starts at the end of capture or correction. Use that fixed
    // epoch for any elapsed time, including after a reload or a change of time scale.
    private Body ParkingAt(long tick)
    {
        var departure = Route[ArcIndex];
        var host = World.Host(Target.StationId);
        var origin = World.Center(host, departure.Start / (double)Rate);
        var radius = departure.From.Position - origin.Position;
        var pole = radius.Cross(departure.From.Velocity - origin.Velocity).Unit();
        double rate = Math.Sqrt(host.GM / Math.Pow(radius.Length, 3));
        var turn = Rotation.FromRadians(pole * (rate * (tick - departure.Start) / Rate));
        var position = turn.Apply(radius);
        return World.Add(World.Center(host, tick / (double)Rate),
            new(position, pole.Cross(position) * rate, departure.From.Attitude, default));
    }

    public long Advance(long requested, Command pilot = default)
    {
        var before = Leg;
        long count = AdvanceWithScience(requested, pilot);
        CompleteTraffic();
        if (before != Leg) Trace();
        return count;
    }

    private long AdvanceCore(long requested, Command pilot)
    {
        if (requested <= 0 || EndOfData || Failed) return 0;
        requested = Math.Min(requested, World.Duration * (long)Rate - Tick);
        if (Review)
        {
            Tick += requested;
            Ship = ParkingAt(Tick);
            return requested;
        }
        if (Orbiting && Control == Activity.Cabin)
        {
            Tick += requested;
            Ship = Orbit!.At(Seconds);
            return requested;
        }
        if (Landed && Control == Activity.Cabin)
        {
            Tick += requested;
            Ship = RestingShip(Seconds);
            return requested;
        }
        if (Cycling) return Cycle(requested);
        if (Powered && Automatic) return Follow(requested);
        if (Cargo == null && Control == Activity.Cabin && Attached is { } berth && requested > 1)
        {
            if (DepartureTick is long due) requested = Math.Min(requested, due - Tick);
            Tick += requested;
            Ship = AtBerth(berth, Seconds, 0, _roll);
            LeaveOnTime();
            return requested;
        }
        StepCore(pilot);
        return 1;
    }
}
