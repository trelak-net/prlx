// SPDX-License-Identifier: MIT
using Prlx.Simulation;

namespace Prlx.Game;

/// <summary>Resolve the chosen player affiliation or the repeatable finish of an older save.</summary>
internal static class FleetFinish
{
    internal readonly record struct Paint(string Preset, string Badge);
    private static readonly Paint[] Paints =
    [
        new("helios", "eu"), new("kopernik", "pl"), new("meridian", "us"),
        new("asterion", "asterion"), new("prlx", "prlx"), new("tethys", "tethys")
    ];
    private static readonly string[] Operators = ["eu", "usa", "helix", "vector"];

    internal static readonly PlayerAffiliation[] Choices =
    [
        PlayerAffiliation.Esa, PlayerAffiliation.Nasa, PlayerAffiliation.Polsa,
        PlayerAffiliation.Asterion, PlayerAffiliation.Tethys, PlayerAffiliation.Independent
    ];

    internal static Paint ForAffiliation(PlayerAffiliation affiliation) => affiliation switch
    {
        PlayerAffiliation.Esa => Paints[0],
        PlayerAffiliation.Nasa => Paints[2],
        PlayerAffiliation.Polsa => Paints[1],
        PlayerAffiliation.Asterion => Paints[3],
        PlayerAffiliation.Tethys => Paints[5],
        PlayerAffiliation.Independent => Paints[4],
        _ => throw new ArgumentOutOfRangeException(nameof(affiliation))
    };

    internal static Paint Ship(int playthrough, HullType hull, PlayerAffiliation affiliation = PlayerAffiliation.Legacy, ExteriorOptions options = default)
    {
        if (affiliation != PlayerAffiliation.Legacy)
            return new(ForAffiliation(options.Paint == PlayerAffiliation.Legacy ? affiliation : options.Paint).Preset,
                ForAffiliation(options.Mark == PlayerAffiliation.Legacy ? affiliation : options.Mark).Badge);

        // Preserve the historical rotating paint and Gemini flag only for older saves.
        uint offset = unchecked((uint)(playthrough - 1) * 2654435761u) % (uint)Paints.Length;
        var paint = Paints[(offset + (uint)hull - 1) % Paints.Length];
        return hull == HullType.Gemini ? paint with { Badge = "eu" } : paint;
    }

    internal static string Operator(int playthrough, string stationId, ExteriorOptions options = default)
    {
        if (options.Operator(stationId) is { } choice && choice != StationOperator.Automatic)
            return Operators[(int)choice - 1];
        // String.GetHashCode changes between processes.
        uint hash = (uint)playthrough;
        foreach (char c in stationId) hash = unchecked(hash * 31 + c);
        return Operators[hash % Operators.Length];
    }
}
