// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>Earth-centered inertial flight. Inspection points are in the vehicle frame.</summary>
public sealed class Spacewalk
{
    public static readonly Vec3 Hatch = new(3.55, 0, .4), Nozzle = new(2.26, 0, 4.85);
    private static readonly Vec3 Corner = new(Hatch.X, 0, Nozzle.Z);
    public static readonly Craft Pack = new(175, new(34, 22, 32), new(85, 85, 100), new(8, 6, 8), .1);
    public Body Ship { get; private set; }
    public Body Suit { get; private set; }
    public bool Outside { get; private set; }
    public bool Inspected { get; private set; }
    public bool Guided { get; private set; }
    public bool Returning { get; private set; }
    public long Tick { get; private set; }
    public Command Last { get; private set; }
    public int Bumps { get; private set; }
    public bool Complete => Inspected && !Outside;
    public Body Target => Point(Returning ? Hatch : Nozzle);
    public Vec3 Local => Ship.Attitude.Inverse.Apply(Suit.Position - Ship.Position);
    public double Range => (Target.Position - Suit.Position).Length;
    public double Speed => (Target.Velocity - Suit.Velocity).Length;
    public bool Ready => Outside && Range < .42 && Speed < .18;
    public Craft Vehicle { get; }

    public Spacewalk(Craft craft)
    {
        Vehicle = craft;
        Ship = TransferPlan.EarthStation(0) with { Omega = new(0, 0, .009) };
        Suit = Point(Hatch);
    }

    public Body Point(Vec3 local) => new(Ship.Position + Ship.Attitude.Apply(local),
        Ship.Velocity + Ship.Attitude.Apply(Ship.Omega.Cross(local)), Ship.Attitude, Ship.Omega);

    public bool Airlock()
    {
        if (!Outside)
        {
            Suit = Point(Hatch);
            Outside = true;
            Returning = false;
            Inspected = false;
        }
        else
        {
            var hatch = Point(Hatch);
            if ((hatch.Position - Suit.Position).Length >= .42 || (hatch.Velocity - Suit.Velocity).Length >= .18) return false;
            Outside = false;
            Suit = hatch;
        }
        Last = default;
        Guided = false;
        return true;
    }

    public bool Inspect()
    {
        if (!Ready || Returning) return false;
        Returning = true;
        Inspected = true;
        Guided = false;
        return true;
    }

    public void Guide(bool home = false)
    {
        if (!Outside) return;
        if (home) Returning = true;
        Guided = home || !Guided;
    }

    private Command Guidance()
    {
        var p = Local;
        bool around = Returning ? p.X < Hatch.X - .1 && p.Z > Hatch.Z + 1 : p.Z < Nozzle.Z - .1 && p.X > Nozzle.X + .5;
        var goal = around ? Point(Corner) : Target;
        Vec3 error = goal.Position - Suit.Position;
        Vec3 velocity = goal.Velocity + error / Math.Max(1.0, error.Length / .78);
        Vec3 force = Suit.Attitude.Inverse.Apply(velocity - Suit.Velocity) * (2 * Pack.Mass);
        return new(force.Clamp(Pack.ForceLimit), DockingAutopilot.AlignAttitude(Suit, Pack, Ship.Attitude).Clamp(Pack.TorqueLimit));
    }

    private void KeepClear()
    {
        Vec3 p = Local;
        // A padded box protects the suit center from the hull and nozzle bells.
        var clearance = new Vec3(3.12 - Math.Abs(p.X), 2.29 - Math.Abs(p.Y), 4.32 - Math.Abs(p.Z + .18));
        double depth = Math.Min(clearance.X, Math.Min(clearance.Y, clearance.Z));
        if (depth <= 0) return;
        Vec3 normal = depth == clearance.X ? Vec3.Right * Math.CopySign(1, p.X) :
            depth == clearance.Y ? Vec3.Up * Math.CopySign(1, p.Y) : Vec3.Back * Math.CopySign(1, p.Z + .18);
        var outside = Point(p + normal * (depth + .001));
        Vec3 n = Ship.Attitude.Apply(normal);
        double speed = (Suit.Velocity - outside.Velocity).Dot(n);
        Suit = Suit with { Position = outside.Position, Velocity = Suit.Velocity - n * (1.15 * Math.Min(speed, 0)) };
        Bumps++;
    }

    public void Step(Command pilot = default)
    {
        if (pilot != default) Guided = false;
        Last = Guided ? Guidance() : pilot;
        Ship = Flight.Step(Ship, Vehicle, Outside ? default : Last, LunarSystem.EarthGM, 1.0 / 120);
        if (Outside)
        {
            Suit = Flight.Step(Suit, Pack, Last, LunarSystem.EarthGM, 1.0 / 120);
            KeepClear();
        }
        else Suit = Point(Hatch);
        Tick++;
    }

    private sealed record Data(int Version, long Tick, Body Ship, Body Suit, bool Outside, bool Inspected,
        bool Guided, bool Returning, int Bumps, Command Last);
    public void Save(string path) => FlightFile.Write(path, new Data(1, Tick, Ship, Suit, Outside, Inspected, Guided, Returning, Bumps, Last));
    public static Spacewalk Load(Craft craft, string path)
    {
        var s = FlightFile.Read<Data>(path);
        if (s.Version != 1 || s.Tick < 0 || !Frames.Valid(s.Ship) || !Frames.Valid(s.Suit) ||
            s.Ship.Position.Length <= 0 || s.Suit.Position.Length <= 0 || s.Guided && !s.Outside ||
            s.Inspected && !s.Returning || s.Bumps < 0) throw new InvalidDataException("Invalid spacewalk record.");
        return new(craft)
        {
            Tick = s.Tick,
            Ship = s.Ship,
            Suit = s.Suit,
            Outside = s.Outside,
            Inspected = s.Inspected,
            Guided = s.Guided,
            Returning = s.Returning,
            Bumps = s.Bumps,
            Last = s.Last
        };
    }
}
