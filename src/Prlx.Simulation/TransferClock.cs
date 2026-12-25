// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public sealed class TransferClock(LunarTransfer flight)
{
    private double _budget;
    public bool Paused { get; set; }
    public int CruiseSpeed { get; private set; } = 10000;
    public int Speed => flight.Phase is TransferPhase.Approach or TransferPhase.Joined ? 1 :
        flight.Cruising ? CruiseSpeed : Math.Min(10, CruiseSpeed);

    public void ChangeSpeed(bool faster)
    {
        CruiseSpeed = Math.Clamp(faster ? CruiseSpeed * 10 : CruiseSpeed / 10, 1, 10000);
        _budget = 0;
    }

    public void Advance(double elapsed, Command pilot = default)
    {
        if (Paused || flight.Waiting || flight.Finished || !(elapsed > 0)) return;
        _budget += Math.Min(elapsed, 0.1) * Speed * LunarTransfer.Rate;
        while (_budget >= flight.StepTicks)
        {
            var previous = flight.Phase;
            _budget -= flight.StepTicks;
            flight.Step(pilot);
            if (previous == flight.Phase) continue;
            // Do not carry accelerated time into a decision, the next maneuver or the approach.
            _budget = 0;
            if (flight.Phase == TransferPhase.Approach) Paused = true;
            break;
        }
    }
}
