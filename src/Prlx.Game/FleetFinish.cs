// SPDX-License-Identifier: MIT
using Prlx.Simulation;

namespace Prlx.Game;

/// <summary>Derive repeatable defaults from the identifiers already stored in the save.</summary>
internal static class FleetFinish
{
    internal readonly record struct Paint(string Preset, string Badge);
    private static readonly Paint[] Paints =
    [
        new("helios", "eu"), new("kopernik", "pl"), new("meridian", "us"),
        new("asterion", "asterion"), new("prlx", "prlx"), new("tethys", "tethys")
    ];
    private static readonly string[] Operators = ["eu", "usa", "helix", "vector"];

    internal static Paint Ship(int playthrough, HullType hull)
    {
        // Rotate the paint schemes together. Gemini keeps the EU flag with every scheme.
        uint offset = unchecked((uint)(playthrough - 1) * 2654435761u) % (uint)Paints.Length;
        var paint = Paints[(offset + (uint)hull - 1) % Paints.Length];
        return hull == HullType.Gemini ? paint with { Badge = "eu" } : paint;
    }

    internal static string Operator(int playthrough, string stationId)
    {
        // String.GetHashCode changes between processes.
        uint hash = (uint)playthrough;
        foreach (char c in stationId) hash = unchecked(hash * 31 + c);
        return Operators[hash % Operators.Length];
    }
}
