// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

/// <summary>Organizational identity at the start of a playthrough, independent of the hull and flight state.</summary>
public enum PlayerAffiliation
{
    Legacy = 0, // A save created before the affiliation selector.
    Esa = 1,
    Nasa = 2,
    Polsa = 3,
    Asterion = 4,
    Tethys = 5,
    Independent = 6
}
