// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public enum Activity { Cabin, Suit, Walk }

public sealed partial class FlightSession
{
    private World.Site SurfaceBody => World.Host(Target.StationId);
    private double Spin => SurfaceBody.Id == World.Mars ? Atmosphere.RotationRate : 2.6617e-6;
    public double DynamicPressure
    {
        get
        {
            if (!OnSite || SurfaceBody.Id != World.Mars) return 0;
            Atmosphere.Sample(Ship, Seconds, Craft.Mass, out var pressure);
            return pressure;
        }
    }
    public Activity Control { get; private set; }
    public Body Pilot { get; private set; } = new(default, default, Rotation.Identity, default);
    public Command PackCommand { get; private set; }
    public bool Assist { get; private set; }
    public bool Returning { get; private set; }
    public bool Landed => Leg == StationLeg.Landed;
    public bool SurfaceDestination => Powered && Route[^1].Phase == StationLeg.Landing;
    public bool Landing => SurfaceDestination && !Review && ArcIndex >= Route.Length - 3;
    public long UntilTouchdown => Landing && Automatic ? Route[^1].End - Tick : 0;
    public double GearClearance => ClearanceAt(Ship, Seconds);
    public (double Vertical, double Horizontal) SurfaceSpeed
    {
        get
        {
            var motion = SurfaceMotion;
            return (motion.Vertical, motion.Drift.Length);
        }
    }

    /// <summary>Surface-relative motion in m/s. Drift uses the ship axes with the radial component removed.</summary>
    public (double Vertical, Vec3 Drift, double Tilt, double Spin) SurfaceMotion
    {
        get
        {
            var center = World.Center(SurfaceBody, Seconds);
            var radius = Ship.Position - center.Position;
            var up = radius.Unit();
            var velocity = Ship.Velocity - center.Velocity - TransferPlan.Pole.Cross(radius) * Spin;
            double vertical = velocity.Dot(up);
            var inverse = Ship.Attitude.Inverse;
            double tilt = Math.Acos(Math.Clamp(inverse.Apply(up).Y, -1, 1));
            return (vertical, inverse.Apply(velocity - up * vertical), tilt,
                (Ship.Omega - inverse.Apply(TransferPlan.Pole * Spin)).Length);
        }
    }
    public bool OnSite => Landed || Landing || Ascending;
    private Rotation _site = Rotation.Identity;
    private double _siteTime;
    public Rotation SurfaceFrame => SurfacePose(Seconds);
    private Rotation SurfacePose(double t) => Rotation.FromRadians(TransferPlan.Pole * ((t - _siteTime) * Spin)) * _site;
    public Vec3 SurfaceOrigin => World.Center(SurfaceBody, Seconds).Position + SurfaceFrame.Apply(Vec3.Up * SurfaceBody.Radius);
    public double SurfaceHeight => (Ship.Position - World.Center(SurfaceBody, Seconds).Position).Length - SurfaceBody.Radius;
    private Vec3 Exit => Profile == null ? Spacewalk.Hatch : Profile.Hatch with { X = Profile.Min.X - 2 };
    private Vec3 Service => Profile == null ? Spacewalk.Nozzle : Hull == HullType.Polaris ?
        Profile.Nozzle with { Y = Profile.Min.Y - 2 } : Profile.Nozzle with { Z = Profile.Max.Z + 2 };
    private Vec3 Ramp => OnGround(Profile == null ? new(4, 0, 0) : new(Profile.Min.X - 2, 0, Profile.Hatch.Z));
    public Vec3 TaskPoint => Control == Activity.Walk ? Returning ? Ramp : OnGround(Profile == null ? LunarLanding.SamplePoint : new(Profile.Min.X - 10, 0, Profile.Hatch.Z)) :
        Returning ? Exit : Service;
    public double TaskDistance => (TaskPoint - Pilot.Position).Length;
    public bool ReadyForTask => TaskDistance < .42 && Pilot.Velocity.Length < .18;

    public bool Airlock()
    {
        if (Cargo != null || EndOfData || Failed || (Attached == null && !Landed)) return false;
        if (Control == Activity.Cabin)
        {
            Control = Landed ? Activity.Walk : Activity.Suit;
            Pilot = new(Landed ? Ramp : Exit, default, Rotation.Identity, default);
            Assist = true;
            Returning = false;
            return true;
        }
        if (!ReadyForTask) return false;
        if (!Returning)
        {
            Record(Control == Activity.Walk ? "SAMPLE" : "NOZZLE");
            Returning = true;
            Assist = true;
        }
        else
        {
            Control = Activity.Cabin;
            PackCommand = default;
            Returning = Assist = false;
        }
        return true;
    }

    public void ToggleAssist() => Assist = !Assist;

    private void StepPilot(Command command)
    {
        if (command != default) Assist = false;
        Vec3 p = Pilot.Position;
        bool walk = Control == Activity.Walk;
        var goal = TaskPoint;
        if (!walk && Profile != null)
        {
            // Clear the hull before traversing the engine plane.
            var corner = Service with { X = Exit.X };
            bool clear = Hull == HullType.Polaris ? p.Y <= Service.Y + .25 : p.Z >= Service.Z - .25;
            if (Returning ? p.X > Exit.X + .25 : !clear) goal = corner;
        }
        else if (!walk && (Returning ? p.X < Spacewalk.Hatch.X - .05 : p.Z < Spacewalk.Nozzle.Z - .08))
            goal = new(Spacewalk.Hatch.X, 0, Spacewalk.Nozzle.Z);
        Vec3 to = goal - p;
        Vec3 input = command.Force / Spacewalk.Pack.ForceLimit;
        Vec3 wish = Assist ? to / Math.Max(1, to.Length / (walk ? 1.8 : .75)) : input;
        if (walk)
        {
            Vec3 v = Pilot.Velocity;
            v += (new Vec3(wish.X, 0, wish.Z) - v) * (.05);
            var q = p + v / Rate;
            Vec3 center = _rest?.Position ?? default;
            q = (center + (q - center).Clamp(new(160, 160, 160))).Clamp(new(GroundRange, 10000, GroundRange));
            var local = (_rest?.Attitude ?? Rotation.Identity).Inverse.Apply(q - center) with { Y = 0 };
            if (Profile == null ? Math.Abs(local.X) < 3.5 && Math.Abs(local.Z) < 4.5 : InsideHull(local)) q = p;
            Pilot = Pilot with { Position = q with { Y = GroundAt(q.X, q.Z) }, Velocity = v };
            return;
        }
        var pack = Spacewalk.Pack;
        PackCommand = Assist ? new((Pilot.Attitude.Inverse.Apply(wish - Pilot.Velocity) * (2 * pack.Mass)).Clamp(pack.ForceLimit),
            DockingAutopilot.AlignAttitude(Pilot, pack, Rotation.Identity).Clamp(pack.TorqueLimit)) : command;
        var next = Flight.Step(Pilot, pack, PackCommand, 0, 1.0 / Rate);
        var pos = next.Position;
        bool inside = Math.Abs(pos.X) < 3.12 && Math.Abs(pos.Y) < 2.29 && Math.Abs(pos.Z + .18) < 4.32;
        Pilot = pos.Length > 100 || (Profile == null ? inside || pos.Z < -3.4 : InsideHull(pos)) ? next with { Position = p, Velocity = default } : next;
    }

    private bool InsideHull(Vec3 p) => Profile is { } hull && p.X > hull.Min.X - .5 && p.X < hull.Max.X + .5 &&
        p.Y > hull.Min.Y - 1 && p.Y < hull.Max.Y + 1 && p.Z > hull.Min.Z - .5 && p.Z < hull.Max.Z + .5;

    private Body Pad(double t, double height)
    {
        Rotation frame = SurfacePose(t);
        var radius = frame.Apply(Vec3.Up * (SurfaceBody.Radius + height));
        return World.Add(World.Center(SurfaceBody, t), new(radius, TransferPlan.Pole.Cross(radius) * Spin, frame, frame.Inverse.Apply(TransferPlan.Pole * Spin)));
    }

    // Pick a site below the projected ground track. Its attitude then follows the local spin.
    private double GroundHeight => Profile == null ? 3.1 : -Profile.Min.Y;
    public bool SurfaceFlight() => Review && SurfaceDestination ? LeaveReview(false) : AfterRelease(PlanSurface);
    private bool PlanSurface()
    {
        if (Seconds + 12000 > World.Duration || Control != Activity.Cabin || (!Landed && !Review && Attached == null) || (Attached?.StationId ?? Target.StationId) is not (World.Moon or World.Mars)) return false;
        var basePort = Attached ?? Target;
        if (Profile == null) basePort = new(basePort.StationId, 1);
        SetTarget(basePort);
        bool mars = basePort.StationId == World.Mars;
        var list = new List<Arc>();
        long tick = Tick;
        Body from = Profile != null && Attached != null ? Ship with { Velocity = Ship.Velocity + PortAt(basePort, Seconds).Normal * Limits.Release } : Ship;
        void Add(StationLeg leg, int dt, Func<double, Body> goal)
        {
            long end = tick + (long)dt * Rate;
            var to = goal(end / (double)Rate);
            list.Add(new(leg, tick, end, from, to));
            from = to;
            tick = end;
        }
        if (!Landed)
        {
            int exitTime = Review ? 520 : 95;
            Add(Review ? StationLeg.Descend : StationLeg.Depart, exitTime, t => Ahead(basePort, t, 350));
            int descent = mars ? 720 : 440;
            _siteTime = Seconds + exitTime + 60 + descent;
            var pass = basePort.StationAt(Seconds + exitTime + (mars ? 315 : 200)).Position - World.Center(SurfaceBody, Seconds + exitTime + (mars ? 315 : 200)).Position;
            _site = Frames.Look(-TransferPlan.Pole, pass);
            Add(StationLeg.Landing, descent, t => Pad(t, 400));
            Add(StationLeg.Landing, 60, t => Pad(t, GroundHeight));
        }
        else
        {
            Add(StationLeg.Ascent, 600, t => Pad(t, 1000000));
            Add(StationLeg.Ascent, 1200, t => Pad(t, 1200000) with { Position = Pad(t, 1200000).Position + TransferPlan.Pole * 4000000 });
            Add(StationLeg.Ascent, 1200, t => Anchor(basePort, t, TransferPlan.Pole, AtBerth(basePort, t).Attitude));
            Add(StationLeg.Capture, LiftTime(basePort), t => Parking(basePort, t, 120000));
            Add(StationLeg.Descend, 520, t => Ahead(basePort, t, 350));
            Add(StationLeg.Rendezvous, 100, t => Ahead(basePort, t, HoldingGap));
        }
        if (tick > World.Duration * (long)Rate - 300 * Rate) return false;
        try { (Route, _) = CheckApproachRoute(list.ToArray()); }
        catch (InvalidDataException) { return false; }
        _rest = null;
        _origin = Target = basePort;
        _destination = _basis with { StationPort = Socket(basePort) };
        ArcIndex = 0;
        Attached = null;
        Review = ReviewCapture = StopBeforeDocking = false;
        LastContact = null;
        Leg = Route[0].Phase;
        Automatic = true;
        return true;
    }
}
