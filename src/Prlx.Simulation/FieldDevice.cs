// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public enum DeviceSite { Rack, Station, Surface, Space }
public enum FieldWork { None, Collect, Install, Commission, Service, Stow }
public enum DeviceIssue { None, Remote, Drift, Station, Hull, Exhaust, Occupied, Orbit, Outside }

/// <summary>Generated instrument parameters. Dimensions in metres, angles in degrees and time in seconds.</summary>
public readonly record struct DeviceSpec(Vec3 Folded, Vec3 Deployed, double Field, double ResolutionArcsec,
    double LimitingMagnitude, double PointingArcsec, double Exposure, double Cadence, int BandMinNm, int BandMaxNm);

/// <summary>Station coordinates, surface coordinates at release, or inertial SI state after separation.</summary>
public sealed record FieldDevice(string Id, string Name, DeviceSite Site, string HostId, bool Commissioned,
    Body Anchor, long ReleasedTick, Vec3 DeltaV = default, long[]? Calibrations = null, int Port = 0,
    double? CorrectionTime = null, Vec3 Correction = default)
{
    public DeviceSpec Spec => Id == "camera-01" ?
        new(new(.44, .25, .3), new(.82, 1, .6), 70, 120, 8, 60, .01, 1, 400, 750) :
        new(new(.62, .32, .42), new(1.6, .84, 1.15), 2, 1.5, 16, .6, 8, 15, 400, 850);
}

public sealed partial class FlightSession
{
    private static FieldDevice Stowed(string id, string name) =>
        new(id, name, DeviceSite.Rack, VehicleId, false, new(default, default, Rotation.Identity, default), 0);
    private FieldDevice[] _devices = [Stowed("optics-01", "Lyra"), Stowed("camera-01", "Pavo")];
    public IReadOnlyList<FieldDevice> Devices => Array.AsReadOnly(_devices);
    public FieldWork Work { get; private set; }
    public FieldDevice? Equipment => Work == FieldWork.None ? null : _devices[_slot];
    private int _slot;

    private void UpdateDevice(FieldDevice device)
    {
        int index = Array.FindIndex(_devices, d => d.Id == device.Id);
        if (index < 0) throw new ArgumentOutOfRangeException(nameof(device));
        _devices = [.. _devices];
        _devices[index] = device;
    }

    partial void AddObservingSites(List<string> ids)
    {
        foreach (var device in _devices)
            if (device.Commissioned) ids.Add(device.Id);
    }

    partial void GetObservingSite(string id, double seconds, ref Body? observer, ref string? label)
    {
        if (Array.Find(_devices, d => d.Id == id && d.Commissioned) is not { } device ||
            seconds < device.ReleasedTick / (double)Rate || seconds > World.Duration) return;
        observer = DeviceAt(id, seconds);
        label = device.Name;
    }

    private static bool ValidName(string name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length <= 24 && name.All(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_');

    public bool RenameDevice(string name)
    {
        if (Equipment is not { } d || !ValidName(name) || _devices.Any(other => other.Id != d.Id && other.Name == name.Trim())) return false;
        UpdateDevice(d with { Name = name.Trim() });
        return true;
    }

    private double Elapsed(FieldDevice d, double time) => time - d.ReleasedTick / (double)Rate;
    private static double SurfaceSpin(string id) => id == World.Mars ? Atmosphere.RotationRate : 2.6617e-6;
    private Rotation DeviceFrame(FieldDevice d, double time) =>
        Rotation.FromRadians(TransferPlan.Pole * (Elapsed(d, time) * SurfaceSpin(d.HostId))) * d.Anchor.Attitude;

    private Body SurfaceInstrument(FieldDevice d, double time)
    {
        var site = World.Host(d.HostId);
        var frame = DeviceFrame(d, time);
        var radius = frame.Apply(Vec3.Up * site.Radius + d.Anchor.Position);
        var spin = TransferPlan.Pole * SurfaceSpin(d.HostId);
        return World.Add(World.Center(site, time), new(radius, spin.Cross(radius), frame, frame.Inverse.Apply(spin)));
    }

    private bool RevisitSurface()
    {
        if (_devices.FirstOrDefault(d => d.Site == DeviceSite.Surface && d.HostId == SurfaceBody.Id) is { } deployed)
        {
            _site = DeviceFrame(deployed, _siteTime);
            return true;
        }
        return false;
    }

    public Body DeviceAt(string id, double seconds)
    {
        var d = Array.Find(_devices, x => x.Id == id) ?? throw new ArgumentOutOfRangeException(nameof(id));
        if (d.Site != DeviceSite.Rack && (seconds < d.ReleasedTick / (double)Rate || seconds > World.Duration))
            throw new ArgumentOutOfRangeException(nameof(seconds));
        return d.Site switch
        {
            DeviceSite.Station => MarsSystem.Attach(World.Station(d.HostId, seconds), d.Anchor.Position, d.Anchor.Attitude),
            DeviceSite.Surface => SurfaceInstrument(d, seconds),
            DeviceSite.Space => ProbeAt(d, seconds),
            _ => MarsSystem.Attach(Ship, RackOffset(d), Rotation.Identity)
        };
    }

    public Vec3 RackOffset(FieldDevice d) =>
        Profile is { } h ? new(h.Min.X + .45, h.Hatch.Y + .25, h.Hatch.Z + (d.Id == "camera-01" ? 3.2 : 2.2)) : default;

    private Vec3 RackPoint => Landed ? Ramp : Exit with { Z = RackOffset(_devices[_slot]).Z };

    private Vec3 NewMount
    {
        get
        {
            // Reserve the area alongside the port, clear of the receiver and the engine plane.
            if (Landed)
                return OnGround(new(Profile!.Min.X - 10, 0, Profile.Hatch.Z + _slot * 3)) + Vec3.Up * .5;
            if (Attached != null)
                return Receiver.Offset - Receiver.Normal * 4 - Vec3.Right * 22 + Receiver.Up * (_slot * 3);
            return Exit - Vec3.Right * 6 + Vec3.Back * (3 * _slot);
        }
    }

    private Vec3 LocalDevice(FieldDevice d)
    {
        var p = DeviceAt(d.Id, Seconds).Position;
        return Landed ? SurfaceFrame.Inverse.Apply(p - SurfaceOrigin) : Ship.Attitude.Inverse.Apply(p - Ship.Position);
    }

    private Vec3 DevicePoint
    {
        get
        {
            if (Work is FieldWork.Collect or FieldWork.Stow) return RackPoint;
            Vec3 p = Work == FieldWork.Install ? NewMount : LocalDevice(_devices[_slot]);
            if (Landed)
            {
                p += Vec3.Right * 1.25;
                return p with { Y = GroundAt(p.X, p.Z) };
            }
            return p + Vec3.Right * 1.25;
        }
    }

    private Vec3 DeviceVelocity
    {
        get
        {
            if (Equipment is not { Site: DeviceSite.Space } d || Returning) return default;
            var p = DeviceAt(d.Id, Seconds);
            return Ship.Attitude.Inverse.Apply(p.Velocity - Ship.Velocity) -
                Ship.Omega.Cross(Ship.Attitude.Inverse.Apply(p.Position - Ship.Position));
        }
    }

    public DeviceIssue SelectDevice(string id)
    {
        if (Lock != LockStep.Outside || Returning || Profile == null || Work is FieldWork.Install or FieldWork.Stow || FarSide)
            return DeviceIssue.Outside;
        int index = Array.FindIndex(_devices, d => d.Id == id);
        if (index < 0) return DeviceIssue.Remote;
        var d = _devices[index];
        if (d.Site != DeviceSite.Rack)
        {
            if (d.Site == DeviceSite.Station && Attached != new Berth(d.HostId, d.Port) ||
                d.Site == DeviceSite.Surface && (!Landed || d.HostId != Target.StationId) ||
                d.Site == DeviceSite.Space && !FreeFlight && !Orbiting ||
                (DeviceAt(d.Id, Seconds).Position - Ship.Position).Length > (Landed ? 150 : 100))
                return DeviceIssue.Remote;
            if (d.Site == DeviceSite.Space && (DeviceAt(d.Id, Seconds).Velocity - Ship.Velocity).Length > .3)
                return DeviceIssue.Drift;
        }
        _slot = index;
        Work = d.Site == DeviceSite.Rack ? FieldWork.Collect : d.Commissioned ? FieldWork.Service : FieldWork.Commission;
        Assist = true;
        return DeviceIssue.None;
    }

    public DeviceIssue SelectNextDevice()
    {
        int start = Work == FieldWork.None ? 0 : _slot + 1;
        var result = SelectDevice(_devices[start % _devices.Length].Id);
        return result == DeviceIssue.Remote && Work == FieldWork.None ? SelectDevice(_devices[1].Id) : result;
    }

    public bool Carrying => Work is FieldWork.Install or FieldWork.Stow;

    public DeviceIssue HandleDevice(bool recover = false)
    {
        if (Equipment is not { } d || !ReadyForTask || Returning || recover && Work is not (FieldWork.Service or FieldWork.Commission))
            return DeviceIssue.Outside;
        if (recover)
        {
            var issue = DeviceClearance(LocalDevice(d), false);
            if (issue != DeviceIssue.None) return issue;
            UpdateDevice(Stowed(d.Id, d.Name) with { Calibrations = d.Calibrations });
            Work = FieldWork.Stow;
        }
        else switch (Work)
            {
                case FieldWork.Collect:
                    var reason = DeviceClearance(NewMount, true);
                    if (reason != DeviceIssue.None) return reason;
                    Work = FieldWork.Install;
                    break;
                case FieldWork.Install:
                    reason = DeviceClearance(NewMount, true);
                    if (reason != DeviceIssue.None) return reason;
                    var deployed = Deploy(d);
                    if (deployed.Site == DeviceSite.Space && ProbeRegion == null && !SafeOrbit(deployed)) return DeviceIssue.Orbit;
                    UpdateDevice(deployed);
                    Work = FieldWork.Commission;
                    break;
                case FieldWork.Commission:
                case FieldWork.Service:
                    UpdateDevice(d with { Commissioned = true, Calibrations = [.. (d.Calibrations ?? []).TakeLast(63), Tick] });
                    Work = FieldWork.Service;
                    break;
                case FieldWork.Stow:
                    Work = FieldWork.None;
                    ReturnToHatch();
                    break;
            }
        Assist = true;
        return DeviceIssue.None;
    }

    private FieldDevice Deploy(FieldDevice d)
    {
        var point = NewMount;
        var device = d with { ReleasedTick = Tick };
        if (Landed)
            return device with { Site = DeviceSite.Surface, HostId = Target.StationId, Anchor = new(point, default, SurfaceFrame, default) };
        var body = MarsSystem.Attach(Ship, point, Rotation.Identity);
        if (Attached is { } berth)
        {
            var station = berth.StationAt(Seconds);
            var inverse = station.Attitude.Inverse;
            return device with
            {
                Site = DeviceSite.Station,
                HostId = berth.StationId,
                Port = berth.Number,
                Anchor = new(inverse.Apply(body.Position - station.Position), default, inverse * body.Attitude, default)
            };
        }
        var impulse = Ship.Attitude.Apply(-Vec3.Right * .04);
        return device with
        {
            Site = DeviceSite.Space,
            HostId = ProbeRegion ?? Orbit?.BodyId ?? "primary/" + World.Host(Target.StationId).Id,
            Anchor = body with { Velocity = body.Velocity + impulse },
            DeltaV = impulse
        };
    }
}
