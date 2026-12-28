// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

public sealed partial class FlightSession
{
    private string? ProbeRegion => null;
    private Body ProbeAt(FieldDevice device, double seconds) => FreeProbeAt(device, seconds);
    partial void AddObservingSites(List<string> ids);
    partial void GetObservingSite(string id, double seconds, ref Body? observer, ref string? label);
}
