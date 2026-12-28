// SPDX-License-Identifier: MIT
namespace Prlx.Simulation;

[Flags]
public enum PlaceSource { Selected = 0, Nearby = 1, Pinned = 2, Recent = 4 }
public enum VisitPurpose { Dock, Land, Orbit }

/// <summary>Catalog IDs and station IDs have separate namespaces, even for the same host.</summary>
public sealed record TravelPlace(string Id, PlaceSource Sources, CatalogBody? Body, string[] Stations)
{
    public static string Terminal(string station) => "station/" + station;
    public bool Missing => Body == null && Stations.Length == 0;
    public bool Pinned => Sources.HasFlag(PlaceSource.Pinned);
    public PlaceSource Group => Sources.HasFlag(PlaceSource.Nearby) ? PlaceSource.Nearby :
        Pinned ? PlaceSource.Pinned : Sources;
    public VisitPurpose[] Purposes => Missing ? [] : Body == null ? [VisitPurpose.Dock] :
        Stations.Length == 0 ? [VisitPurpose.Orbit] :
        Body.Destination is World.Moon or World.Mars ? [VisitPurpose.Land, VisitPurpose.Dock, VisitPurpose.Orbit] :
        [VisitPurpose.Dock, VisitPurpose.Orbit];
}

public sealed partial class FlightSession
{
    // Replace arrays on write. Planning copies and saved snapshots can share unchanged arrays.
    private string[] _pins = [], _recent = [];
    public IReadOnlyList<string> Pins => Array.AsReadOnly(_pins);
    public IReadOnlyList<string> Recent => Array.AsReadOnly(_recent);

    private static string[] ReadPlaces(string[]? ids) => ids == null ? [] :
        [.. ids.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal)];

    public bool Pin(string id)
    {
        if (_pins.Contains(id) || ResolvePlace(id) is not { Missing: false }) return false;
        _pins = [.. _pins, id];
        return true;
    }

    public void Unpin(string id)
    {
        if (_pins.Contains(id)) _pins = [.. _pins.Where(x => x != id)];
        if (ResolvePlace(id) is { Missing: true } && _recent.Contains(id))
            _recent = [.. _recent.Where(x => x != id)];
    }

    private void Visit(string id) => _recent = [id, .. _recent.Where(x => x != id)];

    public TravelPlace? ResolvePlace(string id, PlaceSource sources = PlaceSource.Selected)
    {
        if (BodyCatalog.Find(id) is { } body)
        {
            string[] stations = body.Destination switch
            {
                EarthStations.A => [EarthStations.A, EarthStations.B],
                null => [],
                string station => [station]
            };
            return new(id, sources, body, stations);
        }
        if (id.StartsWith("station/", StringComparison.Ordinal) && World.Destinations.Contains(id[8..]))
        {
            string station = id[8..];
            if (station == World.Relay && !Located || station == World.Far && !Identified) return null;
            return new(id, sources, null, [station]);
        }
        return new(id, sources, null, []);
    }

    private IEnumerable<string> LocalPlaces()
    {
        string? at = Attached?.StationId;
        string? area = Orbiting ? Orbit!.Region == null ? Orbit.Body.Destination : null : at ?? Leg switch
        {
            StationLeg.Coast => Distance <= StationVicinity ? Origin.StationId : null,
            StationLeg.Depart => Origin.StationId,
            StationLeg.Hold or StationLeg.Approach or StationLeg.Rendezvous or StationLeg.Descend => Target.StationId,
            _ when CanDivert && !Powered => Target.StationId,
            _ => null
        };
        if (area is EarthStations.A or EarthStations.B)
        {
            foreach (string station in AvailableStations.Where(x => (x is EarthStations.A or EarthStations.B) && x != at))
                yield return TravelPlace.Terminal(station);
            yield return "primary/earth";
            yield return "primary/" + World.Moon;
        }
        else if (area != null && area != at && CanVisit(new(area, 1)))
            yield return TravelPlace.Terminal(area);
        if (at != null) yield return TravelPlace.Terminal(at);
        if (Located && at != World.Relay) yield return TravelPlace.Terminal(World.Relay);
        if (Identified && CanVisit(new(World.Far, 1))) yield return TravelPlace.Terminal(World.Far);
    }

    /// <summary>Stable group and insertion order. Resolve only the places in these three sources.</summary>
    public TravelPlace[] TravelPlaces()
    {
        var ids = new Dictionary<string, PlaceSource>(StringComparer.Ordinal);
        void Add(IEnumerable<string> source, PlaceSource flag)
        {
            foreach (string id in source) ids[id] = ids.GetValueOrDefault(id) | flag;
        }
        Add(LocalPlaces(), PlaceSource.Nearby);
        Add(_pins, PlaceSource.Pinned);
        Add(_recent, PlaceSource.Recent);
        return ids.Select(pair => ResolvePlace(pair.Key, pair.Value)).OfType<TravelPlace>().ToArray();
    }
}
