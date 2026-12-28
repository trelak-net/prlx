// SPDX-License-Identifier: MIT
using Prlx.Simulation;

namespace Prlx.Game;

internal enum PlanField { Target, Mode, Parameters, Station, Berth, Orbit, Review, Duration, Height, Hold, Return, Preview, Clearance, CancelReturn, CancelRoute }

public partial class SessionScene
{
    private sealed class PlaceSettings
    {
        public VisitPurpose Purpose;
        public string? Station;
        public Berth? Manual;
        public OrbitKind Kind;
        public bool Hold, Return, Review;
        public int Duration, Height, RaiseSteps;
    }

    private sealed class RouteDraft
    {
        public TravelPlace[] Rows = [];
        public TravelPlace? Place;
        public readonly Dictionary<string, PlaceSettings> Settings = [];
        public PlaceSettings Current = new() { Duration = 100, Height = 120 };
        public int Revision, Scroll, Option;
        public bool Expanded, Choosing, Active;
        public PlanField Field;
    }

    private RouteDraft? _draft;
    private RouteDraft Editor => _draft!;
    private PlaceSettings Settings => Editor.Current;
    internal TravelPlace[] Places => Editor.Rows;
    internal TravelPlace? Place => Editor.Place;
    internal int PlaceIndex => ActiveRoute ? -1 : Array.FindIndex(Places, x => x.Id == Place?.Id);
    internal int ListStart { get => Editor.Scroll; set => Editor.Scroll = value; }
    internal VisitPurpose Purpose => Settings.Purpose;
    internal VisitPurpose IntentFor(TravelPlace row) =>
        Editor.Settings.TryGetValue(row.Id, out var saved) ? saved.Purpose : row.Purposes[0];
    internal bool Expanded => Editor.Expanded;
    internal bool Choosing => Editor.Choosing;
    internal bool ActiveRoute => Editor.Active;
    internal int Option => Editor.Option;
    internal PlanField Field => Editor.Field;
    internal string? DraftStation => Purpose == VisitPurpose.Dock ? Settings.Station : null;
    internal string? LandingBody => Purpose == VisitPurpose.Land ? Place?.Body?.Destination : null;
    internal Berth? ManualPort => DraftStation == null ? null : Settings.Manual;
    internal Berth? ProposedPort => DraftStation is { } id ? ManualPort ?? Flight.SuggestedBerth(id) : null;
    internal CatalogOrbit? DraftOrbit => Purpose == VisitPurpose.Orbit && Place?.Body is { } body ? new(body.Id, Settings.Kind) { RaiseSteps = Settings.RaiseSteps } : null;
    internal int Duration => Settings.Duration;
    internal int Height => Settings.Height;
    internal bool Hold => DraftStation != null && Settings.Hold;
    internal bool RoundTrip => LocalRoute && Flight.ReturnPort == null && Settings.Return;
    internal bool ReviewRoute => CanReview && Settings.Review;
    internal bool WaitingPlanner => _layers.Any(l => l.Page == Screen.Navigation);
    internal bool CanOpenNavigation => Flight.CanNavigate;
    internal bool CanEdit => Flight.CanPlan || Flight.CanDivert;
    internal bool CanSeeRoute => !Flight.CanPlan && Flight.Attached == null && !Flight.FreeFlight;
    internal bool LocalRoute => Flight.Attached is { } origin && IsEarth(origin.StationId) && IsEarth(DraftStation);
    private static bool IsEarth(string? id) => id is EarthStations.A or EarthStations.B;
    private bool CanReview => CanEdit && (LandingBody != null || DraftStation is not (null or World.Relay or World.Far));
    private bool DirectEarthRoute => LocalRoute || Flight.LocalGuidance && IsEarth(DraftStation);
    private bool Timed => DraftOrbit != null || CanReview && (!DirectEarthRoute || ReviewRoute);
    internal bool Here => DraftOrbit != null && Flight.Orbiting && DraftOrbit == Flight.Orbit || ManualPort != null && ManualPort == Flight.Attached;

    internal Berth? OperationalPort => ActiveRoute ? Flight.Orbit == null && !Flight.SurfaceDestination ? Flight.Target : null :
        DraftStation == null || Flight.CanDivert || Here ? null : ManualPort ?? (Flight.Closed?.StationId == DraftStation ? Flight.Closed : ProposedPort);

    internal string? BlockReason
    {
        get
        {
            if (Place == null) return "ADD_PLACE";
            if (Place.Missing) return "TARGET_MISSING";
            if (Here) return "ALREADY_HERE";
            if (Flight.EndOfData) return "ROUTE_TIMELIMIT";
            if (ActiveRoute) return Flight.CanDivert ? "CAN_REDIRECT" : "LOCKED";
            if (!CanEdit) return "ROUTE_DEPARTURE";
            if (DraftOrbit != null || LandingBody != null) return !Flight.FarSide ? null : "ROUTE_DEPARTURE";
            if (DraftStation == null || !Flight.CanRouteTo(DraftStation)) return "ROUTE_DEPARTURE";
            if (ProposedPort is not { } berth) return "NO_BERTH";
            if (Flight.IsOccupied(berth) && berth != Flight.Attached) return "PORT_OCCUPIED";
            if (berth == Flight.Closed) return "ROUTE_CLOSED";
            if (Flight.CanDivert && berth == Flight.Reserved) return "CURRENT_BERTH";
            return Flight.CanAssign(berth) ? null : "NO_BERTH";
        }
    }

    internal bool CanPreview => BlockReason == null;
    internal IEnumerable<PlanField> Parameters()
    {
        if (DraftOrbit != null)
        {
            yield return PlanField.Orbit;
            yield return PlanField.Height;
        }
        else if (LandingBody != null)
        {
            yield return PlanField.Review;
            yield return PlanField.Height;
        }
        else if (DraftStation != null)
        {
            if (Place!.Stations.Length > 1) yield return PlanField.Station;
            if (Flight.Berths(DraftStation).Length > 1) yield return PlanField.Berth;
            if (CanReview) yield return PlanField.Review;
            if (Timed) yield return PlanField.Height;
            yield return PlanField.Hold;
            if (LocalRoute && Flight.ReturnPort == null) yield return PlanField.Return;
        }
        if (Timed) yield return PlanField.Duration;
    }

    internal IEnumerable<PlanField> Fields()
    {
        yield return PlanField.Target;
        if (!ActiveRoute && Place is { Missing: false } place && CanEdit)
        {
            if (place.Purposes.Length > 1) yield return PlanField.Mode;
            yield return PlanField.Parameters;
            if (Expanded)
                foreach (var field in Parameters()) yield return field;
            yield return PlanField.Preview;
        }
        if (ActiveRoute && Flight.CanCancelRoute) yield return PlanField.CancelRoute;
        if (OperationalPort is { } port && Flight.CanChangeClearance(port)) yield return PlanField.Clearance;
        if (Flight.ReturnPort != null) yield return PlanField.CancelReturn;
    }

    private void OpenPlanner()
    {
        if (!CanOpenNavigation) { Notice = "ROUTE_DEPARTURE"; return; }
        _draft ??= new();
        Open(Screen.Navigation);
        RefreshPlaces(Place?.Id);
        if (CanSeeRoute) ShowActiveRoute();
        if (!Fields().Contains(Field)) Editor.Field = PlanField.Target;
    }

    private void RefreshPlaces(string? id)
    {
        Editor.Rows = Flight.TravelPlaces();
        var selected = Places.FirstOrDefault(x => x.Id == id);
        if (selected == null && id != null && Flight.ResolvePlace(id) is { Missing: false } temporary)
            selected = temporary;
        selected ??= Places.FirstOrDefault(p => p.Stations.Any(id => id != Flight.Attached?.StationId && Flight.SuggestedBerth(id) != null)
            || p.Body != null && !Flight.FarSide && CanEdit && p.Id != Flight.Orbit?.BodyId) ??
            Places.FirstOrDefault(p => !p.Missing) ?? Places.FirstOrDefault();
        SelectPlace(selected);
    }

    private void SelectPlace(TravelPlace? place)
    {
        Editor.Place = place;
        if (place == null) return;
        if (!Editor.Settings.TryGetValue(place.Id, out var settings))
        {
            string? station = place.Stations.FirstOrDefault(x => x != Flight.Attached?.StationId) ?? place.Stations.FirstOrDefault();
            Editor.Settings[place.Id] = settings = new()
            {
                Purpose = place.Purposes.FirstOrDefault(),
                Station = station,
                Kind = place.Body?.OrbitKinds[0] ?? OrbitKind.Low,
                Duration = Settings.Duration,
                Height = 120
            };
        }
        Editor.Current = settings;
    }

    internal void ShowActiveRoute()
    {
        Editor.Active = true;
        Edit(PlanField.Target);
    }

    internal void PickPlace(int index)
    {
        if (Page != Screen.Navigation || index < 0 || index >= Places.Length) return;
        SelectPlace(Places[index]);
        Editor.Active = false;
        Edit(PlanField.Target);
    }

    private string? SourcePlace => Top.SelectedId == "K27" && Flight.Located
        ? TravelPlace.Terminal(World.Relay) : SourceBody?.Id;

    private string? TransferIssue(bool forceOrbit)
    {
        if (Flight.EndOfData) return "ROUTE_TIMELIMIT";
        if (!CanOpenNavigation || !CanEdit) return "ROUTE_DEPARTURE";
        if (SourcePlace == null || forceOrbit && SourceBody == null) return "NO_ROUTE";
        if (Flight.FarSide) return "ROUTE_DEPARTURE";
        return null;
    }

    private void TransferTarget(bool forceOrbit, bool pin = false)
    {
        if (pin && CanOpenNavigation && SourcePlace != null) Flight.Pin(SourcePlace);
        else if (TransferIssue(forceOrbit) is { } issue) { Notice = issue; return; }
        string id = SourcePlace!;
        if (WaitingPlanner) while (Page != Screen.Navigation) Back();
        else OpenPlanner();
        RefreshPlaces(id);
        Editor.Active = false;
        if (forceOrbit) Settings.Purpose = VisitPurpose.Orbit;
        Edit(PlanField.Target);
    }

    private void TogglePin()
    {
        if (Place is not { } place) return;
        if (ActiveRoute) return;
        if (place.Pinned || place.Missing) Flight.Unpin(place.Id);
        else Flight.Pin(place.Id);
        RefreshPlaces(place.Id);
        Edit(PlanField.Target);
    }

    private void Edit(PlanField field)
    {
        Editor.Revision++;
        Notice = null;
        Editor.Choosing = false;
        if (!Fields().Contains(field)) field = PlanField.Target;
        if (field != Field) SuspendInput();
        Editor.Field = field;
    }

    internal int FieldValue(PlanField field) => field switch
    {
        PlanField.Mode => Array.IndexOf(Place!.Purposes, Purpose),
        PlanField.Station => Array.IndexOf(Place!.Stations, DraftStation),
        PlanField.Berth => ManualPort is { } port ? 1 + Array.IndexOf(Flight.Berths(DraftStation!), port) : 0,
        PlanField.Orbit => Place!.Body!.OrbitKinds.ToList().IndexOf(Settings.Kind),
        PlanField.Duration => (Duration - 80) / 20,
        _ => 0
    };

    internal int OptionCount(PlanField field) => field switch
    {
        PlanField.Mode => Place!.Purposes.Length,
        PlanField.Station => Place!.Stations.Length,
        PlanField.Berth => 1 + Flight.Berths(DraftStation!).Length,
        PlanField.Orbit => Place!.Body!.OrbitKinds.Count,
        PlanField.Duration => 5,
        _ => 0
    };

    internal void SelectOption(int option)
    {
        if (Page != Screen.Navigation || option < 0 || option >= OptionCount(Field)) return;
        switch (Field)
        {
            case PlanField.Mode: Settings.Purpose = Place!.Purposes[option]; break;
            case PlanField.Station:
                if (DraftStation != Place!.Stations[option]) Settings.Manual = null;
                Settings.Station = Place.Stations[option];
                break;
            case PlanField.Berth: Settings.Manual = option == 0 ? null : Flight.Berths(DraftStation!)[option - 1]; break;
            case PlanField.Orbit: Settings.Kind = Place!.Body!.OrbitKinds[option]; break;
            case PlanField.Duration: Settings.Duration = 80 + option * 20; break;
        }
        Edit(Field);
    }

    internal void ActivateField(PlanField field)
    {
        if (Page != Screen.Navigation || !Fields().Contains(field)) return;
        Editor.Field = field;
        Dispatch("nav.activate");
    }

    private void ChangeField(PlanField field, int delta = 1)
    {
        if (field == PlanField.Target) { MovePlace(delta); return; }
        int count = OptionCount(field);
        if (count > 0)
        {
            if (Field == field) SelectOption((FieldValue(field) + delta + count) % count);
            else if (field == PlanField.Duration) { Settings.Duration = 80 + (Duration - 80 + 20) % 100; Edit(Field); }
            return;
        }
        switch (field)
        {
            case PlanField.Parameters: Editor.Expanded = !Expanded; break;
            case PlanField.Review:
                Settings.Review = !Settings.Review;
                if (LocalRoute) Settings.Height = ReviewRoute ? 20 : 120;
                break;
            case PlanField.Height:
                if (DraftOrbit != null) Settings.RaiseSteps = Math.Clamp(Settings.RaiseSteps + delta, 0, CatalogOrbit.MaxRaise);
                else Settings.Height = Math.Clamp(Height + delta * 25, 20, 500);
                break;
            case PlanField.Hold: Settings.Hold = !Settings.Hold; break;
            case PlanField.Return: Settings.Return = !Settings.Return; break;
            case PlanField.Clearance: Flight.ChangeClearance(OperationalPort!.Value); break;
            case PlanField.CancelReturn: Flight.CancelReturn(); break;
            case PlanField.CancelRoute:
                if (!ActiveRoute || !Flight.CancelRoute()) { Notice = "STALE"; return; }
                SetFlightSpeed(1);
                _budget = 0;
                Paused = false;
                Relative = false;
                Reset(Screen.Flight);
                return;
            case PlanField.Preview: Preview(); return;
        }
        Edit(Field);
    }

    private void MovePlace(int delta)
    {
        if (Places.Length == 0) return;
        int index = PlaceIndex;
        int next = index < 0 ? delta > 0 ? 0 : Places.Length - 1 :
            (index + delta + Places.Length) % Places.Length;
        PickPlace(next);
    }

    private void Navigate(string id)
    {
        int delta = id is "nav.port_up" or "nav.left" or "orbit.lower" ? -1 : 1;
        switch (id)
        {
            case "ui.focus_next" or "ui.focus_previous":
                var fields = Fields().ToList();
                Editor.Field = fields[(fields.IndexOf(Field) + fields.Count + (id == "ui.focus_next" ? 1 : -1)) % fields.Count];
                SuspendInput();
                break;
            case "nav.left" or "nav.right" or "nav.port_up" or "nav.port_down":
                if (Field is not (PlanField.Clearance or PlanField.CancelReturn or PlanField.CancelRoute or PlanField.Preview))
                    ChangeField(Field, delta);
                break;
            case "nav.activate":
                if (Field == PlanField.Target && (!CanEdit || ActiveRoute)) ShowActiveRoute();
                else if (Field == PlanField.Target) Preview();
                else if (OptionCount(Field) > 0) { Editor.Option = FieldValue(Field); Editor.Choosing = true; SuspendInput(); }
                else ChangeField(Field);
                break;
            case "nav.pin": TogglePin(); break;
            case "nav.preview": Preview(); break;
            default:
                if (ShortcutField(id) is { } field && Applicable(field)) ChangeField(field, delta);
                break;
        }
    }

    private bool Applicable(PlanField field) => Fields().Contains(field) ||
        !ActiveRoute && CanEdit && Place is { Missing: false } && Parameters().Contains(field);

    private bool PlannerLayer(string id)
    {
        if (Choosing)
        {
            if (id == "ui.back") Editor.Choosing = false;
            else if (id == "nav.activate") SelectOption(Option);
            else if (id is "nav.port_up" or "nav.port_down" or "nav.left" or "nav.right")
            {
                int count = OptionCount(Field);
                Editor.Option = (Option + count + (id is "nav.port_up" or "nav.left" ? -1 : 1)) % count;
            }
            return true;
        }
        if (id == "ui.back" && !Expanded && CanSeeRoute && !ActiveRoute)
        {
            ShowActiveRoute();
            return true;
        }
        if (id != "ui.back" || !Expanded) return false;
        Editor.Expanded = false;
        Edit(PlanField.Parameters);
        return true;
    }

    private PlanField? ShortcutField(string id) => id switch
    {
        "nav.hold" => PlanField.Hold,
        "nav.duration" => PlanField.Duration,
        "nav.review" => PlanField.Review,
        "nav.return" => Flight.ReturnPort != null ? PlanField.CancelReturn : PlanField.Return,
        "nav.port" => PlanField.Clearance,
        "orbit.raise" or "orbit.lower" => PlanField.Height,
        _ => null
    };
}
