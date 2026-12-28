// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public sealed partial class FlightSession
{
    private string? ProbeRegion => Orbiting ? Orbit?.Region?.Id : null;

    private LibrationTarget? ProbeDestination(FieldDevice device)
    {
        if (device.Site != DeviceSite.Space || LibrationTarget.Parse(device.HostId) is not { } target) return null;
        double epoch = device.ReleasedTick / (double)Rate;
        var basis = target.System.At(target.Point, epoch);
        var track = new ProbeTrack(device.Id, epoch, device.Anchor.Position - basis.Position,
            device.Anchor.Velocity - basis.Velocity, device.CorrectionTime, device.Correction);
        return target with { Probe = track };
    }

    public IEnumerable<LibrationTarget> ProbeDestinations() => _devices.Select(ProbeDestination).OfType<LibrationTarget>();

    private Body ProbeAt(FieldDevice device, double seconds)
    {
        if (ProbeDestination(device) is not { Probe: { } track } target) return FreeProbeAt(device, seconds);
        var origin = target.System.At(target.Point, seconds);
        return track.Apply(origin, seconds) with { Attitude = device.Anchor.Attitude };
    }

    // One finite velocity correction per deployment. Freeze the command at transmission
    // and apply it when the outbound wave intercepts the moving probe.
    public bool TrimProbe(string id)
    {
        if (FarSide || Control != Activity.Cabin || Orbit?.Region?.Probe?.Id == id ||
            Array.Find(_devices, d => d.Id == id && d.Commissioned) is not { CorrectionTime: null } device ||
            ProbeDestination(device)?.Probe is not { } track || track.Drift.Length < 1e-6) return false;
        if (Uplink(id) is not double arrival) return false;
        var correction = -track.Drift.Unit() * Math.Min(track.Drift.Length, .1);
        UpdateDevice(device with { CorrectionTime = arrival, Correction = correction });
        return true;
    }
}
