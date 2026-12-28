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

public enum StationOperator { Automatic, Eu, Usa, Helix, Vector }

/// <summary>Legacy selects the player's default livery. An assigned terminal operator takes precedence.</summary>
public readonly record struct ExteriorOptions(PlayerAffiliation Paint = PlayerAffiliation.Legacy,
    PlayerAffiliation Mark = PlayerAffiliation.Legacy, StationOperator Atlas = StationOperator.Automatic)
{
    internal bool Valid => Enum.IsDefined(Paint) && Enum.IsDefined(Mark) && Enum.IsDefined(Atlas);

    public StationOperator Operator(string stationId, StationOperator assigned = StationOperator.Automatic) =>
        assigned != StationOperator.Automatic ? assigned :
        stationId == EarthStations.A ? Atlas : StationOperator.Automatic;
}

public sealed partial class FlightSession
{
    public ExteriorOptions Exterior { get; init; }
}
