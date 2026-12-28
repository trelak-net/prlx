// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>Camera and vehicle poses allow the client to render a recorded exposure on demand.</summary>
public readonly record struct AscentFrame(long Tick, string Site, Body Camera, Body Carrier, Rotation Surface, Command Drive);

public sealed partial class FlightSession
{
    private AscentFrame[] _ascentFrames = [];
    public IReadOnlyList<AscentFrame> AscentFrames => Array.AsReadOnly(_ascentFrames);

    private void CaptureAscent(Arc arc, long end)
    {
        if (arc != Route[0] || _devices[1] is not { Site: DeviceSite.Surface, Commissioned: true } d ||
            d.HostId != Target.StationId) return;
        if (Tick > arc.Start + 30L * Rate ||
            (arc.From.Position - SurfaceInstrument(d, arc.Start / (double)Rate).Position).Length > 200) return;
        long first = Tick == arc.Start ? Tick : arc.Start + ((Tick - arc.Start) / Rate + 1) * Rate;
        long last = Math.Min(end, arc.Start + 30L * Rate);
        for (long tick = first; tick <= last; tick += Rate)
        {
            var camera = SurfaceInstrument(d, tick / (double)Rate);
            var drive = DriveCommand(arc, tick, out var carrier);
            var line = carrier.Position - camera.Position;
            var pose = Frames.Look(line, camera.Attitude.Apply(Vec3.Up));
            camera = camera with { Attitude = pose, Omega = default };
            _ascentFrames = [.. _ascentFrames.TakeLast(123), new(tick, d.HostId, camera, carrier, SurfacePose(tick / (double)Rate), drive)];
        }
    }

    private sealed record FieldState(FieldDevice[] Devices, int Slot, FieldWork Work, AscentFrame[] Frames);
    private void RestoreEquipment(FieldState? state)
    {
        if (state == null) return;
        bool outside = Control != Activity.Cabin;
        if (state.Devices is not { Length: 2 } || state.Slot is < 0 or > 1 || !Enum.IsDefined(state.Work) ||
            state.Work != FieldWork.None && (!outside || Returning || _lockStart != null || Profile == null) ||
            state.Frames == null || state.Frames.Length > 124 ||
            state.Frames.Any(f => f.Tick < 0 || f.Tick > Tick || f.Site is not (World.Moon or World.Mars) ||
            !Frames.Valid(f.Camera) || !Frames.Valid(f.Carrier) || !(Math.Abs(f.Surface.Norm - 1) < 1e-8) ||
                !(f.Drive.Force.Length <= DriveAcceleration * Craft.Mass)))
            throw new InvalidDataException("Invalid equipment state.");
        for (int i = 0; i < state.Devices.Length; i++)
        {
            var d = state.Devices[i];
            if (d == null || d.Id != _devices[i].Id || !ValidName(d.Name) || !Enum.IsDefined(d.Site) ||
                string.IsNullOrEmpty(d.HostId) || !Frames.Valid(d.Anchor) || d.ReleasedTick < 0 || d.ReleasedTick > Tick ||
                d.Calibrations is { Length: > 64 } || d.Calibrations?.Any(t => t < 0 || t > Tick) == true ||
                d.Commissioned && d.Calibrations is not { Length: > 0 } ||
                !double.IsFinite(d.DeltaV.Length + d.Correction.Length) || d.DeltaV.Length > .05 ||
                d.CorrectionTime is double time && !(time >= d.ReleasedTick / (double)Rate && time <= World.Duration) ||
                d.Site == DeviceSite.Rack && (d.HostId != VehicleId || d.Commissioned) ||
                d.Site == DeviceSite.Station && !ValidBerth(new(d.HostId, d.Port)) ||
                d.Site == DeviceSite.Surface && (d.HostId is not (World.Moon or World.Mars) ||
                    Math.Max(Math.Abs(d.Anchor.Position.X), Math.Abs(d.Anchor.Position.Z)) > GroundRange) ||
                (d.CorrectionTime.HasValue || d.Correction != default) && (d.Site != DeviceSite.Space || LibrationTarget.Parse(d.HostId) == null) ||
                d.Site == DeviceSite.Space && (ProbeDestination(d) is { } forecast ? !forecast.Valid : !SafeOrbit(d)))
                throw new InvalidDataException("Invalid field device.");
        }
        var active = state.Devices[state.Slot];
        if (state.Work != FieldWork.None && ((state.Work is FieldWork.Collect or FieldWork.Stow or FieldWork.Install) !=
            (active.Site == DeviceSite.Rack) || active.Commissioned != (state.Work == FieldWork.Service)))
            throw new InvalidDataException("Invalid instrument operation.");
        if (state.Work is FieldWork.Service or FieldWork.Commission &&
            (active.Site == DeviceSite.Station && Attached != new Berth(active.HostId, active.Port) ||
             active.Site == DeviceSite.Surface && (!Landed || Target.StationId != active.HostId) ||
             active.Site == DeviceSite.Space && !FreeFlight && !Orbiting))
            throw new InvalidDataException("Invalid instrument site.");
        _devices = state.Devices;
        _slot = state.Slot;
        Work = state.Work;
        _ascentFrames = state.Frames;
    }
}
