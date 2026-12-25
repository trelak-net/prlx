// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public sealed partial class LunarTransfer
{
    // The scenario and data revision identify the epoch, burn tables and both prescribed orbits.
    private sealed record SaveData(int Format, string ScenarioId, int HardwareVersion, string Frame,
        int Window, long Tick, TransferPhase Phase, Body Ship, bool SkippedCorrection,
        bool LookingBack, bool Autopilot, Command LastCommand, Contact? Contact);

    private const string Frame = "399/J2000 2027-01-01 TDB, DE440s, prlx-01, leo-01, luna-01";

    public void Save(string path)
    {
        if (Finished) throw new InvalidOperationException("The transfer has ended.");
        FlightFile.Write(path, new SaveData(1, Scenario.Id, Scenario.Version, Frame, Window, Tick,
            Phase, Ship, SkippedCorrection, LookingBack, Autopilot, LastCommand, Contact));
    }

    public static LunarTransfer Load(Scenario basis, string path)
    {
        var data = FlightFile.Read<SaveData>(path);
        var flight = new LunarTransfer(basis)
        {
            Window = data.Window,
            Tick = data.Tick,
            Phase = data.Phase,
            Ship = data.Ship,
            SkippedCorrection = data.SkippedCorrection,
            LookingBack = data.LookingBack,
            Autopilot = data.Autopilot,
            LastCommand = data.LastCommand,
            Contact = data.Contact
        };
        if (data.Format != 1 || data.ScenarioId != flight.Scenario.Id || data.HardwareVersion != basis.Version ||
            data.Frame != Frame || (uint)data.Window >= TransferPlan.Windows.Count ||
            data.Tick is < 0 or >= LunarSystem.Duration * Rate || !flight.ValidPhase())
            throw new InvalidDataException("Incompatible transfer save.");

        var ship = flight.Ship;
        if (!double.IsFinite(ship.Position.Length) || ship.Position.Length <= LunarSystem.EarthRadius ||
            (ship.Position - LunarSystem.At(flight.Seconds).Moon).Length <= LunarSystem.MoonRadius ||
            !double.IsFinite(ship.Velocity.Length) || !double.IsFinite(ship.Omega.Length) ||
            !(Math.Abs(ship.Attitude.Norm - 1) < 1e-10) ||
            data.LastCommand.Force.Clamp(flight.Drive.ForceLimit) != data.LastCommand.Force ||
            data.LastCommand.Torque.Clamp(flight.Drive.TorqueLimit) != data.LastCommand.Torque ||
            (flight.Phase == TransferPhase.Joined) != (data.Contact != null) ||
            data.Contact is { } hit && (hit.Result != ContactResult.Captured || hit.Seconds > flight.Seconds ||
                hit.Seconds < flight.Plan.Arrival || basis.Limits.Check(hit.Readings) != hit.Result) ||
            flight.Phase is TransferPhase.EarthDocked or TransferPhase.Joined &&
                flight.Ship != flight.Locked(flight.Station, ship.Attitude))
            throw new InvalidDataException("Invalid transfer state.");
        return flight;
    }

    private bool ValidPhase()
    {
        const int trimDecision = TransferPlan.Trim - TransferPlan.TurnDuration;
        const int trimEnd = TransferPlan.Trim + TransferPlan.TrimDuration;
        int brakeDecision = Plan.BrakeStart - TransferPlan.TurnDuration;
        int brakeEnd = Plan.BrakeStart + TransferPlan.BrakeDuration;
        if ((LookingBack && !Cruising) || (Autopilot && Phase != TransferPhase.Approach) ||
            (SkippedCorrection && Phase < TransferPhase.Inbound) || (Cruising && Tick % Rate != 0)) return false;
        return Phase switch
        {
            TransferPhase.EarthDocked => Tick == 0,
            TransferPhase.Release => Seconds < 30,
            TransferPhase.Plan => Seconds == 30,
            TransferPhase.Departure => Seconds is >= 30 and < TransferPlan.Injection + TransferPlan.InjectionDuration,
            TransferPhase.Outbound => Seconds is >= TransferPlan.Injection + TransferPlan.InjectionDuration and < trimDecision,
            TransferPhase.Correct => Seconds == trimDecision,
            TransferPhase.Correction => Seconds is >= trimDecision and < trimEnd,
            TransferPhase.Inbound => Seconds >= (SkippedCorrection ? trimDecision : trimEnd) && Seconds < brakeDecision,
            TransferPhase.Brake => Seconds == brakeDecision,
            TransferPhase.Braking => Seconds >= brakeDecision && Seconds < brakeEnd,
            TransferPhase.Align => Seconds >= brakeEnd && Seconds < Plan.Arrival,
            TransferPhase.Approach or TransferPhase.Joined => Seconds >= Plan.Arrival,
            _ => false
        };
    }
}
