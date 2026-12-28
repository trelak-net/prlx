// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public enum LandingStage { Orbit, Descent, Final, Landed, Walking, Ascent, Returned, HardLanding, OutsideSite, Expired }

public static partial class LandingSite
{
    public const int Cell = 3, Extent = 384;

    // Local east, up, north. A smooth central floor gives way to crater rims.
    public static double Node(double x, double z)
    {
        double r = Math.Sqrt(x * x + z * z);
        if (r < 27) return 0;
        double scale = Math.Min(1, (r - 27) / 45);
        double h = 8 * Math.Sin(x * .044) + 5 * Math.Cos(z * .064) + 2 * Math.Sin(.15 * x + .21 * z) + .8 * Math.Cos(x * 2 + z);
        double Bowl(double a, double b, double radius)
        {
            double q = Math.Sqrt((x - a) * (x - a) + (z - b) * (z - b)) / radius;
            return radius * (.15 * Math.Exp(-40 * (q - 1) * (q - 1)) - .36 * Math.Max(0, 1 - q * q));
        }
        return scale * (h + Bowl(-65, -95, 54) + Bowl(109, 28, 66) + Bowl(-12, -44, 14) + r * .058);
    }

    public static double Height(double x, double z)
    {
        double a = Math.Floor(x / Cell) * Cell, b = Math.Floor(z / Cell) * Cell;
        double u = (x - a) / Cell, v = (z - b) / Cell;
        double left = Node(a, b + Cell), right = Node(a + Cell, b);
        return u + v <= 1 ? Node(a, b) * (1 - u - v) + left * v + right * u :
            Node(a + Cell, b + Cell) * (u + v - 1) + left * (1 - u) + right * (1 - v);
    }
}

public sealed class LunarLanding
{
    private const double Period = 300, Dt = 1.0 / 120, Spin = 2.6617e-6;
    public const double Gear = 2.2, OrbitHeight = 100000, AccelerationLimit = 18;
    private static double Radius => LunarSystem.MoonRadius;
    private static double Circular => Math.Sqrt(LunarSystem.MoonGM / (Radius + OrbitHeight));
    private static readonly Craft Drive = new(10000, new(45000, 45000, 45000), new(180000, 180000, 180000), new(6000, 6000, 6000), .1);
    public static readonly Vec3 SamplePoint = new(11, 0, 0);
    public LandingStage Stage { get; private set; }
    public Body Ship { get; private set; } = new(new(0, Radius + OrbitHeight, 0), Vec3.Right * Circular, Rotation.Identity, -Vec3.Back * (Circular / (Radius + OrbitHeight)));
    public long Tick { get; private set; }
    public double Seconds => Tick * Dt;
    public bool Guided { get; private set; }
    public bool Collected { get; private set; }
    public Vec3 Walker { get; private set; }
    public Vec3 Pace { get; private set; }
    public double Odometer { get; private set; }
    public double Thrust { get; private set; }
    public double ContactSpeed { get; private set; }
    public double ContactTime { get; private set; }
    private double _longitude;
    private long _launch;
    private Vec3 _pad;
    private Rotation _rest = Rotation.Identity;
    public Rotation SiteFrame => Rotation.FromRadians(-Vec3.Back * (_longitude + Spin * Seconds));
    public Vec3 Local => SiteFrame.Inverse.Apply(Ship.Position) - Vec3.Up * Radius;
    public Vec3 Surface(Vec3 local) => SiteFrame.Apply(local + Vec3.Up * Radius);
    public Vec3 Hatch => new(_pad.X + 3.4, 0, _pad.Z);
    public double Altitude => Ship.Position.Length - Radius;
    public double Climb => Ship.Velocity.Dot(Ship.Position.Unit());
    public double Horizontal => Ship.Velocity.Dot(Ship.Position.Unit().Cross(Vec3.Back)) - Spin * Ship.Position.Length;
    public bool OnGround => Stage is LandingStage.Landed or LandingStage.Walking;
    public bool Finished => Stage is LandingStage.HardLanding or LandingStage.OutsideSite or LandingStage.Expired;
    public double Gap => Stage is LandingStage.Orbit or LandingStage.Descent or LandingStage.Returned or LandingStage.Ascent ? Altitude - Gear : Clearance(Ship, SiteFrame);

    public void Begin()
    {
        if (Stage == LandingStage.Orbit) Stage = LandingStage.Descent;
        else if (Stage == LandingStage.Landed) { Stage = LandingStage.Ascent; _launch = Tick; }
    }

    public void Assist() => Guided = Stage == LandingStage.Final && !Guided;

    public bool Airlock()
    {
        if (Stage == LandingStage.Landed)
        {
            Walker = Hatch;
            Pace = default;
            Stage = LandingStage.Walking;
            return true;
        }
        if (Stage != LandingStage.Walking || (Walker - Hatch).Length > 1.3) return false;
        Stage = LandingStage.Landed;
        return true;
    }

    public bool Sample()
    {
        if (Stage != LandingStage.Walking || (Walker - SamplePoint).Length > 1.7) return false;
        return Collected = true;
    }

    private void Walk(Vec3 input)
    {
        Vec3 target = input.Length > 1 ? input.Unit() : input;
        Vec3 d = target * 1.65 - Pace;
        Pace += d / Math.Max(1, d.Length / (Dt * 2.6));
        Vec3 p = Walker + Pace * Dt;
        if (Math.Abs(p.X) > 310 || Math.Abs(p.Z) > 310 || Math.Pow(p.X - _pad.X, 2) + Math.Pow(p.Z - _pad.Z, 2) < 8)
        { Pace = default; return; }
        Walker = new(p.X, LandingSite.Height(p.X, p.Z), p.Z);
        Odometer += Pace.Length * Dt;
    }

    // Follow a cubic altitude and tangential speed profile using bounded acceleration.
    private Vec3 PoweredArc()
    {
        bool ascent = Stage == LandingStage.Ascent;
        double u = Math.Min(1, (Tick - (ascent ? _launch : 0)) * Dt / Period);
        double w = u * u * (3 - 2 * u), dw = 6 * u * (1 - u) / Period, ddw = (6 - 12 * u) / (Period * Period);
        double low = ascent ? Gear : Gear + 30;
        double delta = ascent ? OrbitHeight - low : low - OrbitHeight;
        double target = (ascent ? low : OrbitHeight) + delta * w;
        double start = Spin * (Radius + low);
        double dv = ascent ? Circular - start : start - Circular;
        double speed = (ascent ? start : Circular) + dv * w;
        Vec3 radial = Ship.Position.Unit();
        double r = Ship.Position.Length, vt = Horizontal + Spin * r;
        double ar = delta * ddw + .14 * (target - Altitude) + .8 * (delta * dw - Climb);
        double ax = dv * dw + .85 * (speed - vt);
        return radial * (ar + LunarSystem.MoonGM / (r * r) - vt * vt / r) + radial.Cross(Vec3.Back) * (ax + Climb * vt / r);
    }

    private static double Clearance(Body ship, Rotation frame)
    {
        Vec3 p = frame.Inverse.Apply(ship.Position) - Vec3.Up * Radius;
        Rotation q = frame.Inverse * ship.Attitude;
        double gap = double.PositiveInfinity;
        for (int i = 0; i < 4; i++)
        {
            var foot = p + q.Apply(new Vec3(i % 2 == 0 ? 2 : -2, -Gear, i < 2 ? 2 : -2));
            gap = Math.Min(gap, foot.Y - LandingSite.Height(foot.X, foot.Z));
        }
        return gap;
    }

    private void Touchdown(Body before)
    {
        double lo = 0, hi = 1;
        for (int i = 0; i < 32; i++)
        {
            double f = (lo + hi) * .5;
            var frame = Rotation.FromRadians(Vec3.Back * (Spin * Dt * (1 - f))) * SiteFrame;
            if (Clearance(before.Interpolate(Ship, f), frame) > 0) lo = f; else hi = f;
        }
        ContactTime = Seconds - Dt * (1 - hi);
        var hit = before.Interpolate(Ship, hi);
        var ground = Rotation.FromRadians(-Vec3.Back * (_longitude + Spin * ContactTime));
        _pad = ground.Inverse.Apply(hit.Position) - Vec3.Up * Radius;
        _rest = ground.Inverse * hit.Attitude;
        ContactSpeed = -hit.Velocity.Dot(hit.Position.Unit());
        bool soft = ContactSpeed <= 1.5 && Math.Abs(Horizontal) <= .65 && Math.Abs(_pad.X) < 21;
        Stage = soft ? LandingStage.Landed : LandingStage.HardLanding;
        Guided = false;
        Thrust = 0;
        Rest();
    }

    private void Rest()
    {
        var p = Surface(_pad);
        Ship = new(p, p.Cross(Vec3.Back) * Spin, SiteFrame * _rest, -Vec3.Back * Spin);
    }

    public void Step(Vec3 input = default)
    {
        if (Finished || Stage == LandingStage.Orbit) return;
        if (Tick >= LunarSystem.Duration * 120) { Stage = LandingStage.Expired; return; }
        if (OnGround)
        {
            if (Stage == LandingStage.Walking) Walk(new(input.X, 0, input.Z));
            Tick++;
            Rest();
            return;
        }
        var before = Ship;
        Vec3 radial = Ship.Position.Unit();
        Vec3 acceleration = default;
        if (Stage is LandingStage.Descent or LandingStage.Ascent) acceleration = PoweredArc();
        if (Stage == LandingStage.Final)
        {
            if (input != default) Guided = false;
            double ay = Guided ? (-Math.Clamp(Gap * .45, .32, 3) - Climb) * 1.8 : input.Y * 2;
            double ax = Guided ? Math.Clamp(-Local.X * .6, -2, 2) - Horizontal * 1.6 : input.X;
            acceleration = radial * (LunarSystem.MoonGM / Ship.Position.Dot(Ship.Position) + Math.Clamp(ay, -3, 3)) +
                radial.Cross(Vec3.Back) * Math.Clamp(ax, -2, 2);
        }
        acceleration /= Math.Max(1, acceleration.Length / AccelerationLimit);
        Thrust = acceleration.Length * Drive.Mass;
        var target = Frames.Look(-Vec3.Back, radial);
        Vec3 torque = DockingAutopilot.AlignAttitude(Ship, Drive, target);
        Ship = Flight.Step(Ship, Drive, new(Ship.Attitude.Inverse.Apply(acceleration) * Drive.Mass, torque), LunarSystem.MoonGM, Dt);
        Tick++;
        if (Stage == LandingStage.Descent && Tick == Period * 120)
        {
            _longitude = Math.Atan2(Ship.Position.X, Ship.Position.Y) - Spin * Seconds;
            Stage = LandingStage.Final;
        }
        if (Stage == LandingStage.Final)
        {
            if (Math.Abs(Local.X) > 310) Stage = LandingStage.OutsideSite;
            else if (Gap <= 0) Touchdown(before);
        }
        if (Stage == LandingStage.Ascent && Tick - _launch == Period * 120) Stage = LandingStage.Returned;
    }

    private sealed record Data(int Version, LandingStage Stage, Body Ship, long Tick, bool Guided, bool Collected, Vec3 Walker,
        Vec3 Pace, double Odometer, double Thrust, double ContactSpeed, double ContactTime, double Longitude, long Launch, Vec3 Pad, Rotation Rest);
    public void Save(string path) => FlightFile.Write(path, new Data(1, Stage, Ship, Tick, Guided, Collected, Walker, Pace, Odometer, Thrust, ContactSpeed, ContactTime, _longitude, _launch, _pad, _rest));
    public static LunarLanding Load(string path)
    {
        var d = FlightFile.Read<Data>(path);
        if (d.Version != 1 || !Enum.IsDefined(d.Stage) || d.Tick is < 0 or > LunarSystem.Duration * 120 || !Frames.Valid(d.Ship) ||
            !(d.Ship.Position.Length > Radius - 500) || !double.IsFinite(d.Walker.Length + d.Pace.Length + d.Pad.Length) ||
            !(Math.Abs(d.Rest.Norm - 1) < 1e-8) || d.Launch < 0 || d.Launch > d.Tick ||
            d.Stage == LandingStage.Descent && d.Tick >= Period * 120 || d.Stage == LandingStage.Ascent && d.Tick - d.Launch >= Period * 120)
            throw new InvalidDataException("Invalid landing record.");
        return new()
        {
            Stage = d.Stage,
            Ship = d.Ship,
            Tick = d.Tick,
            Guided = d.Guided,
            Collected = d.Collected,
            Walker = d.Walker,
            Pace = d.Pace,
            Odometer = d.Odometer,
            Thrust = d.Thrust,
            ContactSpeed = d.ContactSpeed,
            ContactTime = d.ContactTime,
            _longitude = d.Longitude,
            _launch = d.Launch,
            _pad = d.Pad,
            _rest = d.Rest
        };
    }
}
