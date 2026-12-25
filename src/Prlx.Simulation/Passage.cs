// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>One construction specification for every endpoint. Units are kg and m.</summary>
public sealed record RingSpec(double Mass = 8e8, double Radius = 11, double Width = 3);

public static class Passage
{
    public static Body Map(Body a, Body b, Body body)
    {
        Vec3 ra = body.Position - a.Position;
        Rotation transfer = b.Attitude * a.Attitude.Inverse;
        Vec3 rb = transfer.Apply(ra);
        Vec3 wa = a.Attitude.Apply(a.Omega);
        Vec3 wb = b.Attitude.Apply(b.Omega);
        Vec3 velocity = b.Velocity + wb.Cross(rb) + transfer.Apply(body.Velocity - a.Velocity - wa.Cross(ra));
        Rotation attitude = (transfer * body.Attitude).Unit();
        Vec3 spin = wb + transfer.Apply(body.Attitude.Apply(body.Omega) - wa);
        return new(b.Position + rb, velocity, attitude, attitude.Inverse.Apply(spin));
    }

    public static Vec3 Local(Body gate, Vec3 point) => gate.Attitude.Inverse.Apply(point - gate.Position);

    public static bool Clear(RingSpec ring, Vec3 center, double radius, bool exitFree) =>
        exitFree && Math.Sqrt(center.X * center.X + center.Y * center.Y) + radius < ring.Radius;
}

/// <summary>Star positions come from the catalog. Remote planets and ring orbits are generated.</summary>
public sealed record SystemSite(int Id, string Name, Vec3 Parsecs, double GM, double Radius,
    double OrbitRadius, Rotation Plane, double Phase, Vec3 Sun, string Tint)
{
    internal static readonly SystemSite Mars = new(0, "Sol", default, MarsSystem.GM, MarsSystem.Radius, 0,
        Rotation.Identity, 0, default, "dc6039");
    internal static readonly SystemSite First = Companion();
    private static SystemSite Companion()
    {
        Star star = Star.Catalog.Single(s => s.Hd == 128620);
        return new(star.Hd, star.Name, star.Direction * star.Parsecs!.Value, 2.45e14, 5100000,
            12900000, Rotation.FromRadians(new(.22, 1.6, -.25)), .68, new(-.4, .44, -.87), "32becc");
    }

    internal Body Gate(double time)
    {
        var orbit = MarsSystem.Orbit(GM, OrbitRadius, Plane, Phase, time);
        return MarsSystem.Attach(orbit, default, Frames.Look(new(-1, .32, .14), Vec3.Back));
    }
}

public sealed record Connection(int From, int To, int Side, bool Open = false, bool Flying = false,
    bool Backing = false, Body? Probe = null, bool ProbeAcross = false);

public sealed partial class Voyage
{
    public const double HullHalfLength = 4.5;
    public RingSpec Ring { get; }
    public Connection? Link { get; private set; }
    public int CurrentId { get; private set; }
    public int Side { get; private set; } = 1;
    public bool Open => Link is { Open: true };
    public bool Flying => Link is { Flying: true };
    public bool Testing => Link is { Probe: { } probe } link && (!link.ProbeAcross ||
        Passage.Local(Gate(link.To), probe.Position).Z * link.Side > -.9);
    public bool Occupied => Flying && Math.Abs(Local.Z) <= HullHalfLength;
    public SystemSite Site(int id) => id == 0 ? SystemSite.Mars : id == SystemSite.First.Id ?
        SystemSite.First : throw new ArgumentOutOfRangeException(nameof(id));
    public SystemSite Current => Site(CurrentId);
    public Body Gate(int id) => id == 0 ? MarsSystem.Attach(Sky.Phobos,
        Fix ?? throw new InvalidOperationException(), Facing) : Site(id).Gate(Seconds);
    public Body Contact => Gate(CurrentId);
    public Vec3 Local => Passage.Local(Contact, Ship.Position);
    public double AxialSpeed
    {
        get
        {
            var gate = Contact;
            return (gate.Attitude.Inverse.Apply(Ship.Velocity - gate.Velocity) - gate.Omega.Cross(Local)).Z;
        }
    }

    public bool Inspect()
    {
        if (Fix == null || !Ready || Link != null) return false;
        int other = CurrentId == 0 ? SystemSite.First.Id : 0;
        Link = new(CurrentId, other, Side);
        Guided = true;
        return true;
    }

    /// <summary>Coast for one minute from a nominal center crossing at 2 m/s.</summary>
    public double ExitHeight()
    {
        var link = Link!;
        var remote = Site(link.To);
        var gate = Gate(link.To);
        var body = gate with { Velocity = gate.Velocity - gate.Attitude.Apply(Vec3.Back * (2 * Side)) };
        for (int i = 0; i < 60; i++) body = Flight.Coast(body, remote.GM, 1);
        return body.Position.Length - remote.Radius;
    }

    public bool Toggle(bool exitFree = true)
    {
        if (Link == null || Flying || Testing) return false;
        if (Open) { Link = new(CurrentId, Link.To, Side); return true; }
        if (!Ready || !Passage.Clear(Ring, Local, 3.2, exitFree) || ExitHeight() <= 0) return false;
        Link = Link with { Open = true };
        Guided = true;
        return true;
    }

    public bool Launch()
    {
        if (Link is not { Open: true, Flying: false, Probe: null } || !Ready ||
            Ship.Attitude.Apply(Vec3.Back).Dot(Contact.Attitude.Apply(Vec3.Back)) < .999) return false;
        var probe = MarsSystem.Attach(Ship, new(1, 0, -Side * 5), Rotation.Identity);
        probe = probe with { Velocity = probe.Velocity + Contact.Attitude.Apply(new(.75, 0, -Side * 4)) };
        Link = Link with { Probe = probe };
        return true;
    }

    public bool Depart()
    {
        if (!Open || Flying || Testing || !Ready || !Passage.Clear(Ring, Local, 3.2, true)) return false;
        Link = Link! with { Flying = true };
        return true;
    }

    public bool Reverse()
    {
        if (!Flying) return false;
        Link = Link! with { Backing = !Link.Backing };
        return true;
    }

    private Vec3 Acceleration(int id, Vec3 p) => id == 0 ? Sky.Acceleration(p)
        : p * (-Site(id).GM / (p.Dot(p) * p.Length));

    private void Transit(Body? probe, Vec3 half, double dt)
    {
        if (Link is not { Open: true } link) return;
        if (probe is { } craft)
        {
            int id = link.ProbeAcross ? link.To : link.From;
            var p = craft.Position + half * dt;
            craft = craft with
            {
                Position = p,
                Velocity = half + Acceleration(id, p) * (dt * .5),
                Attitude = (craft.Attitude * Rotation.FromRadians(craft.Omega * dt)).Unit()
            };
            if (!link.ProbeAcross && Passage.Local(Gate(id), p).Z * link.Side <= 0)
            {
                craft = Passage.Map(Gate(link.From), Gate(link.To), craft);
                link = link with { ProbeAcross = true };
            }
            Link = link = link with { Probe = craft };
        }
        if (!link.Flying) return;
        int next = Local.Z * link.Side < 0 ? link.To : link.From;
        if (next != CurrentId)
        {
            Ship = Passage.Map(Contact, Gate(next), Ship);
            CurrentId = next;
        }
        if (Ready)
        {
            if (CurrentId == link.To) Side = -Side;
            Link = null;
        }
    }

    private void ValidateConnection()
    {
        static bool Known(int id) => id == 0 || id == SystemSite.First.Id;
        if (!Known(CurrentId) || Side is not (1 or -1) ||
            (Fix == null && (Link != null || CurrentId != 0 || Side != 1)) ||
            (Link is { } l && (!Known(l.From) || !Known(l.To) || l.From == l.To || l.Side != Side ||
                (CurrentId != l.From && (!l.Flying || CurrentId != l.To)) ||
                (!l.Open && (l.Flying || l.Probe.HasValue)) || (l.Open && !Guided) ||
                (l.Backing && !l.Flying) || (l.ProbeAcross && l.Probe == null) ||
                (l.Probe is { } p && !Frames.Valid(p)))))
            throw new InvalidDataException("Invalid connection.");
    }
}
