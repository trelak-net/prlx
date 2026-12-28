// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>A guided test cylinder on the gate axis. Speed and acceleration are relative to the rim.</summary>
public sealed record CargoTransit(TransitHull Hull, double Z, double Speed, int Direction, bool FromFar)
{
    public const double Limit = 2, Acceleration = .25;
    public bool Occupied => Hull.Occupies(Z);
    public bool Complete => !Occupied && Direction != 0 && Z * Direction > Hull.Extent + TransitHull.HalfDepth;
    public double Fraction => Hull.Across(Z);
    public CargoTransit Step(double dt)
    {
        double next = Speed + Math.Clamp(Direction * Limit - Speed, -Acceleration * dt, Acceleration * dt);
        return this with { Speed = next, Z = Z + (Speed + next) * .5 * dt };
    }
}

public sealed partial class FlightSession
{
    public CargoTransit? Cargo { get; private set; }
    public bool AtGate => Identified && Attached?.StationId is World.Relay or World.Far;
    public bool OpenTransit(TransitHull hull, bool exitFree = true)
    {
        if (!AtGate || Cargo != null || Control != Activity.Cabin || !hull.Fits || !exitFree ||
            !double.IsFinite(hull.Extent) || hull.Length > 10000 || EndOfData) return false;
        if (!PassageAvailable(2 * hull.Extent + TransitHull.HalfDepth + 12)) return false;
        Cargo = new(hull, hull.Extent + TransitHull.HalfDepth + 12, 0, -1, FarSide);
        return true;
    }

    public bool CargoDirection(int direction)
    {
        if (Cargo == null || direction is < -1 or > 1) return false;
        Cargo = Cargo with { Direction = direction };
        return true;
    }

    public bool Disconnect()
    {
        if (Cargo == null || Cargo.Occupied) return false;
        Cargo = null;
        return true;
    }

    private void StepCargo()
    {
        if (Cargo == null) return;
        Cargo = Cargo.Step(1.0 / Rate);
        if (Cargo.Complete)
        {
            Record(Cargo.Z < 0 ? "DELIVERED" : "WITHDRAWN");
            Cargo = null;
        }
    }
}
