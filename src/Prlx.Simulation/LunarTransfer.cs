// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public enum TransferPhase
{
    EarthDocked, Release, Plan, Departure, Outbound, Correct, Correction, Inbound, Brake,
    Braking, Align, Approach, Joined, Rejected, Missed, Impact, Expired
}

/// <summary>One ship and one 120 Hz time base throughout the voyage. Coasts use blocks of ticks.</summary>
public sealed partial class LunarTransfer
{
    public const int Rate = 120;
    public Scenario Scenario { get; }
    public Craft Drive { get; }
    public int Window { get; private set; } = 1;
    public TransferPlan Plan => TransferPlan.Windows[Window];
    public TransferPhase Phase { get; private set; } = TransferPhase.EarthDocked;
    public long Tick { get; private set; }
    public double Seconds => Tick / (double)Rate;
    public Body Ship { get; private set; }
    public bool SkippedCorrection { get; private set; }
    public bool LookingBack { get; private set; }
    public bool Autopilot { get; private set; }
    public Command LastCommand { get; private set; }
    public Contact? Contact { get; private set; }
    public bool Waiting => Phase is TransferPhase.EarthDocked or TransferPhase.Plan or TransferPhase.Correct or TransferPhase.Brake;
    public bool Finished => Phase is TransferPhase.Missed or TransferPhase.Rejected or TransferPhase.Impact or TransferPhase.Expired;
    public bool Cruising => Phase is TransferPhase.Outbound or TransferPhase.Inbound;
    public bool LunarTarget => Seconds >= TransferPlan.Trim - TransferPlan.TurnDuration;
    public Body Station => LunarTarget ? TransferPlan.MoonStation(Seconds) : TransferPlan.EarthStation(Seconds);
    public Snapshot Current => new(Seconds, Station, Ship);

    public LunarTransfer(Scenario basis)
    {
        Scenario = basis with { Id = "M3-LUNA-01" };
        Drive = basis.Craft with { ForceLimit = new(5000, 5000, 200000) };
        var station = TransferPlan.EarthStation(0);
        Ship = Locked(station, station.Attitude);
    }

    private Body Locked(Body station, Rotation attitude) =>
        new(Scenario.StationPort.At(station).Point - attitude.Apply(Scenario.ShipPort.Offset),
            station.Velocity, attitude, default);

    public void Select(int index)
    {
        if (Phase is not (TransferPhase.Plan or TransferPhase.EarthDocked)) return;
        if ((uint)index >= TransferPlan.Windows.Count) throw new ArgumentOutOfRangeException(nameof(index));
        Window = index;
    }

    public void Release()
    {
        if (Phase != TransferPhase.EarthDocked) return;
        var normal = Scenario.StationPort.At(Station).Normal;
        Ship = Ship with { Velocity = Ship.Velocity + normal * Scenario.Limits.Release };
        Phase = TransferPhase.Release;
    }

    public void Confirm()
    {
        Phase = Phase switch
        {
            TransferPhase.Plan => TransferPhase.Departure,
            TransferPhase.Correct => TransferPhase.Correction,
            TransferPhase.Brake => TransferPhase.Braking,
            _ => Phase
        };
    }

    public void SkipCorrection()
    {
        if (Phase != TransferPhase.Correct) return;
        SkippedCorrection = true;
        Phase = TransferPhase.Inbound;
    }

    public void ToggleLookBack()
    {
        if (Cruising) LookingBack = !LookingBack;
    }

    public void ToggleAutopilot()
    {
        if (Phase == TransferPhase.Approach) Autopilot = !Autopilot;
    }

    public int NextEvent => Phase switch
    {
        TransferPhase.Release => 30,
        TransferPhase.Plan or TransferPhase.Departure => Seconds < TransferPlan.Injection
            ? TransferPlan.Injection : TransferPlan.Injection + TransferPlan.InjectionDuration,
        TransferPhase.Outbound => TransferPlan.Trim - TransferPlan.TurnDuration,
        TransferPhase.Correct or TransferPhase.Correction => Seconds < TransferPlan.Trim
            ? TransferPlan.Trim : TransferPlan.Trim + TransferPlan.TrimDuration,
        TransferPhase.Inbound => Plan.BrakeStart - TransferPlan.TurnDuration,
        TransferPhase.Brake or TransferPhase.Braking => Seconds < Plan.BrakeStart
            ? Plan.BrakeStart : Plan.BrakeStart + TransferPlan.BrakeDuration,
        TransferPhase.Align => Plan.Arrival,
        _ => LunarSystem.Duration
    };

    // Choose the step from physical time alone. Identical commands follow the same steps at any warp.
    public int StepTicks
    {
        get
        {
            if (!Cruising) return 1;
            int seconds = Seconds < 3600 || Seconds >= Plan.Arrival - 3600 ? 1 : 5;
            return (int)Math.Min(seconds * Rate, NextEvent * Rate - Tick);
        }
    }

    private Rotation Aim(double time) => Phase switch
    {
        TransferPhase.Departure => TransferPlan.Aim(Plan.Departure),
        TransferPhase.Correction => TransferPlan.Aim(Plan.Correction),
        TransferPhase.Braking => TransferPlan.Aim(Plan.Braking),
        TransferPhase.Align => TransferPlan.MoonStation(time).Attitude,
        _ => Ship.Attitude
    };

    private Body CoastAttitude(Body body, double dt)
    {
        Rotation target = TransferPlan.Aim(LookingBack ? -body.Position : LunarSystem.At(Seconds).Moon - body.Position);
        Vec3 torque = default;
        for (int i = 0; i < dt * 4; i++)
        {
            torque = DockingAutopilot.AlignAttitude(body, Drive, target).Clamp(Drive.TorqueLimit);
            body = Flight.Rotate(body, Drive, torque, 0.25, out _);
        }
        LastCommand = new(default, torque);
        return body;
    }

    private Body Fly(double dt, Command pilot)
    {
        if (Cruising) return TransferPlan.Propagate(CoastAttitude(Ship, dt), Seconds, dt, default);
        bool final = Phase == TransferPhase.Approach;
        var craft = final ? Scenario.Craft : Drive;
        if (final)
        {
            if (pilot != default) Autopilot = false;
            if (Autopilot)
            {
                var state = Current;
                var phase = DockingAutopilot.Phase(state.Measure(Scenario), Scenario.Limits, false);
                pilot = DockingAutopilot.Guide(Scenario, state, phase);
            }
        }
        Vec3 torque = final ? pilot.Torque : DockingAutopilot.AlignAttitude(Ship, craft, Aim(Seconds));
        torque = torque.Clamp(craft.TorqueLimit);
        var rotated = Flight.Rotate(Ship, craft, torque, dt, out var mid);
        Vec3 requested = final ? pilot.Force : mid.Inverse.Apply(Plan.Thrust(Seconds, SkippedCorrection) * craft.Mass);
        LastCommand = new(requested.Clamp(craft.ForceLimit), torque);
        return TransferPlan.Propagate(rotated, Seconds, dt, mid.Apply(LastCommand.Force) / craft.Mass);
    }

    public void Step(Command pilot = default)
    {
        if (Waiting || Finished) return;
        if (Phase == TransferPhase.Joined)
        {
            Tick++;
            Ship = Locked(Station, Ship.Attitude);
            if (Seconds >= LunarSystem.Duration) Phase = TransferPhase.Expired;
            return;
        }

        int ticks = StepTicks;
        double time = Seconds;
        var before = Ship;
        Ship = Fly(ticks / (double)Rate, pilot);
        Tick += ticks;
        if (Phase == TransferPhase.Approach) CheckContact(new(time, TransferPlan.MoonStation(time), before));
        if (Seconds >= LunarSystem.Duration) { Phase = TransferPhase.Expired; return; }
        if (Phase is TransferPhase.Joined or TransferPhase.Rejected) return;

        if (Cruising || Phase is TransferPhase.Braking or TransferPhase.Approach)
        {
            var lunar = Ship.Position - LunarSystem.At(Seconds).Moon;
            if (Ship.Position.Length <= LunarSystem.EarthRadius || lunar.Length <= LunarSystem.MoonRadius)
            {
                Phase = TransferPhase.Impact;
                LastCommand = default;
                return;
            }
        }
        UpdatePhase();
    }

    private void UpdatePhase()
    {
        Phase = Phase switch
        {
            TransferPhase.Release when Tick == 30 * Rate => TransferPhase.Plan,
            TransferPhase.Departure when Seconds == TransferPlan.Injection + TransferPlan.InjectionDuration => TransferPhase.Outbound,
            TransferPhase.Outbound when Seconds == TransferPlan.Trim - TransferPlan.TurnDuration => TransferPhase.Correct,
            TransferPhase.Correction when Seconds == TransferPlan.Trim + TransferPlan.TrimDuration => TransferPhase.Inbound,
            TransferPhase.Inbound when Seconds == Plan.BrakeStart - TransferPlan.TurnDuration =>
                (Ship.Position - Station.Position).Length < 200000 ? TransferPhase.Brake : TransferPhase.Missed,
            TransferPhase.Braking when Seconds == Plan.BrakeStart + TransferPlan.BrakeDuration => TransferPhase.Align,
            TransferPhase.Align when Seconds == Plan.Arrival =>
                (Ship.Position - Station.Position).Length < 200 ? TransferPhase.Approach : TransferPhase.Missed,
            _ => Phase
        };
        if (!Cruising) LookingBack = false;
        if (Waiting || Finished) LastCommand = default;
    }

    private void CheckContact(Snapshot before)
    {
        var after = Current;
        if (before.Measure(Scenario).Gap <= 0 || after.Measure(Scenario).Gap > 0) return;
        double low = 0, high = 1;
        for (int i = 0; i < 32; i++)
        {
            double mid = (low + high) / 2;
            if (before.Interpolate(after, mid).Measure(Scenario).Gap > 0) low = mid;
            else high = mid;
        }
        var state = before.Interpolate(after, high);
        var readings = state.Measure(Scenario);
        var result = Scenario.Limits.Check(readings);
        Contact = new(state.Seconds, readings, result);
        LastCommand = default;
        Autopilot = false;
        if (result == ContactResult.Captured)
        {
            Ship = Locked(after.Station, state.Ship.Attitude);
            Phase = TransferPhase.Joined;
        }
        else Phase = TransferPhase.Rejected;
    }
}
