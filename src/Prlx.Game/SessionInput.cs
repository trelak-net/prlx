// SPDX-License-Identifier: MIT
using System.Text;
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

public partial class SessionScene
{
    private readonly InputOwner _owner = new();
    private (string Context, bool Paused) _previous;
    private static readonly InputAction Search = new("text.insert", [], ["catalog"], "repeat");

    internal string WorldContext => Flight.Control == Activity.Suit ? "eva" : Flight.Control == Activity.Walk ? "walk" :
        Flight.Cargo != null ? "transport" : Flight.Cycling ? "coupling" : Flight.Review ? _correction == null ? "review" : "adjust" :
        Flight.Orbiting ? "orbit" : Flight.Landed ? "landed" : Flight.OnSite ? "vertical" :
        Flight.Attached != null ? "docked" : Flight.Powered ? "transfer" : Flight.Leg == StationLeg.Hold ? "hold" : "local";
    internal string Context => Page switch
    {
        Screen.Flight => _panel.HudContext ?? WorldContext,
        Screen.Title => "main",
        Screen.Hangar => "hangar",
        Screen.Navigation => "nav",
        Screen.Preview => "preview",
        Screen.Ports => "ports",
        Screen.Itinerary => "itinerary",
        Screen.News => "news",
        Screen.Information => "info",
        Screen.Catalog => "catalog",
        Screen.Telescope => "scope",
        Screen.Science => "science",
        Screen.Help => "help",
        Screen.Settings => "settings",
        Screen.Menu => "menu",
        Screen.Library => "library",
        Screen.Regions => "regions",
        Screen.Load or Screen.Save or Screen.Bindings => "slots",
        _ => "confirm"
    };
    internal string HelpContext => Top.HelpContext;
    internal bool HelpInactive(string id) => Top.Inactive.Contains(id);

    // Evaluate before pushing Help so the source selection and field still own context.
    private bool Enabled(string id)
    {
        if (id.StartsWith("axis.") && Flight.Powered) return Flight.ManualRoute;
        if (Page == Screen.Navigation && ShortcutField(id) is { } field) return Applicable(field);
        if (Context == WorldContext && id.Split('.')[0] is "world" or "dock" or "flight" or "orbit" or "pilot" or "suit" or "transit")
            return Operations().Any(a => a.Id == id);
        return id switch
        {
            "camera.mount" => Flight.Profile != null && Flight.Control == Activity.Cabin,
            "camera.destination" => Flight.ScopeDestination != null,
            "camera.atlas" => Flight.Control == Activity.Cabin && (!Flight.FarSide || Images.Last != null),
            "clock.faster" or "clock.slower" => CanChangeSpeed,
            "clock.pause" => !Flight.Failed && !Flight.EndOfData,
            "nav.toggle" => CanOpenNavigation,
            "nav.target" or "nav.orbit_target" => TransferIssue(id == "nav.orbit_target") == null,
            "nav.preview" => CanPreview,
            "nav.commit" => Plan != null,
            "nav.pin" => Page == Screen.Navigation ? Place != null && !ActiveRoute : CanOpenNavigation && SourcePlace != null,
            "scope.previous" or "scope.next" => Articles.Length > 1,
            "scope.open" => !Flight.FarSide && (Page == Screen.Information || !Categories && Selected?.CanPoint == true),
            "scope.record" => Flight.Visible(Article) && Flight.CanRecordScience && TargetInField,
            _ => true
        };
    }

    internal bool Running => (Page == Screen.Flight && !Paused || Page == Screen.Telescope && Top.Tracking) &&
        !Flight.Failed && !Flight.EndOfData;
    private bool PilotEnabled => Page == Screen.Flight && Running && _panel.HudContext == null && (!Flight.Powered || Flight.ManualRoute);

    private void CheckOwner()
    {
        var current = (Context, Paused);
        if (_previous != current)
        {
            _previous = current;
            SuspendInput();
        }
    }

    internal Command PilotCommand()
    {
        if (!PilotEnabled) return default;
        int Axis(string positive, string negative) => (_owner.Held(positive) ? 1 : 0) - (_owner.Held(negative) ? 1 : 0);
        Vec3 translation = new(Axis("axis.right", "axis.left"), Axis("axis.up", "axis.down"), Axis("axis.backward", "axis.forward"));
        Vec3 rotation = new(Axis("axis.pitch_up", "axis.pitch_down"), Axis("axis.yaw_left", "axis.yaw_right"), Axis("axis.roll_left", "axis.roll_right"));
        bool fine = _owner.Held("axis.precision");
        return Flight.Control == Activity.Cabin ? Flight.PilotInput(translation, rotation, fine) :
            Spacewalk.Pack.Input(translation, rotation, fine);
    }

    private static readonly Dictionary<Key, string> Positions = KeyboardPositions();
    private static Dictionary<Key, string> KeyboardPositions()
    {
        Dictionary<Key, string> map = new()
        {
            [Key.Up] = "ArrowUp",
            [Key.Down] = "ArrowDown",
            [Key.Left] = "ArrowLeft",
            [Key.Right] = "ArrowRight",
            [Key.Pageup] = "PageUp",
            [Key.Pagedown] = "PageDown",
            [Key.Escape] = "Escape",
            [Key.Enter] = "Enter",
            [Key.KpEnter] = "Enter",
            [Key.Tab] = "Tab",
            [Key.Home] = "Home",
            [Key.End] = "End",
            [Key.Space] = "Space",
            [Key.Backspace] = "Backspace",
            [Key.Delete] = "Delete",
            [Key.Insert] = "Insert",
            [Key.Shift] = "Shift",
            [Key.Comma] = "Comma",
            [Key.Period] = "Period",
            [Key.Slash] = "Slash",
            [Key.Semicolon] = "Semicolon",
            [Key.Apostrophe] = "Quote",
            [Key.Quoteleft] = "Backquote",
            [Key.Bracketleft] = "BracketLeft",
            [Key.Bracketright] = "BracketRight",
            [Key.Backslash] = "Backslash",
            [Key.Minus] = "Minus",
            [Key.Equal] = "Equal"
        };
        for (Key key = Key.A; key <= Key.Z; key++) map.Add(key, "Key" + key);
        for (int i = 0; i <= 9; i++) map.Add(Key.Key0 + i, "Digit" + i);
        for (int i = 0; i < 12; i++) map.Add(Key.F1 + i, "F" + (1 + i));
        return map;
    }

    private static string? Chord(InputEventKey key)
    {
        if (!Positions.TryGetValue(key.PhysicalKeycode, out string? name)) return null;
        return (key.CtrlPressed ? "Ctrl+" : "") + (key.AltPressed ? "Alt+" : "") +
            (key.ShiftPressed && name != "Shift" ? "Shift+" : "") + (key.MetaPressed ? "Meta+" : "") + name;
    }

    private static string Code(InputEventKey key) => key.PhysicalKeycode == Key.Shift ?
        "Shift" + key.Location : key.PhysicalKeycode.ToString();

    public override void _Input(InputEvent input)
    {
        // A GUI field may consume a release before _UnhandledInput.
        if (input is InputEventKey { Pressed: false } key)
        {
            _owner.Release(Code(key));
            if (!_owner.Held("axis.forward")) Flight.ReleaseForward();
            if (!_owner.Held("axis.backward")) Flight.ReleaseReverse();
            if (Capturing && key.PhysicalKeycode == Key.Shift && _shiftCandidate) Capture("Shift");
        }
    }

    public override void _UnhandledInput(InputEvent input)
    {
        CheckOwner();
        if (Page == Screen.Flight && Camera == 8 && _panel.HudContext == null && View.AdjustMount(input))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (input is InputEventMouseMotion motion && Page == Screen.Flight) _panel.HoverHud(motion.Position);
        if (Page == Screen.Telescope && input is InputEventMouseButton { Pressed: true } scopeWheel &&
            scopeWheel.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp)
        {
            Top.ScopeField = Math.Clamp(Top.ScopeField * (scopeWheel.ButtonIndex == MouseButton.WheelUp ? .8 : 1.25), .01, 95);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!Capturing && (Page is Screen.Bindings or Screen.Load or Screen.Save or Screen.Library or Screen.Catalog or Screen.Ports or Screen.Itinerary or Screen.News) &&
            input is InputEventMouseButton { Pressed: true } scroll && scroll.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp)
        {
            bool down = scroll.ButtonIndex == MouseButton.WheelDown;
            Dispatch(Page == Screen.Catalog ? down ? "catalog.down" : "catalog.up" : down ? "ui.next" : "ui.previous");
            GetViewport().SetInputAsHandled();
            return;
        }
        if (Page == Screen.Navigation && input is InputEventMouseButton { Pressed: true } wheel &&
            wheel.ButtonIndex is MouseButton.WheelDown or MouseButton.WheelUp)
        {
            int delta = wheel.ButtonIndex == MouseButton.WheelDown ? 1 : -1;
            if (Choosing) PlannerLayer(delta > 0 ? "nav.port_down" : "nav.port_up");
            else MovePlace(delta);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
        {
            if (_panel.Click(click)) GetViewport().SetInputAsHandled();
            CheckOwner();
            return;
        }
        if (input is not InputEventKey { Pressed: true } key || key.AltPressed && key.PhysicalKeycode == Key.F4) return;
        if (EditDeviceName(key)) { GetViewport().SetInputAsHandled(); return; }
        string context = Context;
        string? chord = Chord(key);
        if (_capturing && Page == Screen.Bindings)
        {
            if (!key.Echo && chord != null)
            {
                _shiftCandidate = chord == "Shift";
                if (!_shiftCandidate) Capture(chord);
            }
            GetViewport().SetInputAsHandled();
            return;
        }
        bool text = context is "catalog" or "regions" && !key.MetaPressed && (!key.CtrlPressed || key.AltPressed) &&
            Rune.IsValid((int)key.Unicode) && !Rune.IsControl(new Rune((int)key.Unicode));
        var action = text ? Search : chord == null ? null : Controls.Find(context, chord);
        if (!_owner.Accept(Code(key), action, key.Echo, PilotEnabled)) return;
        GetViewport().SetInputAsHandled();
        if (text)
        {
            if (Page == Screen.Regions)
            {
                if (RegionQuery.Length < 36) FindRegion(RegionQuery + char.ConvertFromUtf32((int)key.Unicode));
                return;
            }
            CategoryFocus(false);
            if (Query.EnumerateRunes().Count() < Controls.Spec.Keyboard.MaxSearchLength)
                Filter(Query + char.ConvertFromUtf32((int)key.Unicode));
        }
        else if (action!.Trigger != "hold") Dispatch(action.Id);
    }

    internal void Dispatch(string id)
    {
        string context = Context;
        if (!Controls.Applies(id, context)) return;
        if (id == "ui.menu") Open(Screen.Menu);
        else if (id == "nav.regions") OpenRegions();
        else if (Page == Screen.Navigation && PlannerLayer(id)) { }
        else if (id == "ui.help")
        {
            if (Page == Screen.Help) Back();
            else Open(Screen.Help);
        }
        else if (id == "clock.pause")
        {
            _waitUntil = null;
            if (!Flight.Failed && !Flight.EndOfData) Paused = !Paused;
        }
        else if (context is "hud" or "list" || id is "hud.next" or "hud.previous") _panel.HandleHud(id);
        else if (id is "ui.back" or "ui.menu_back")
        {
            if (id == "ui.menu_back" && !_playing) return;
            if (Page == Screen.Flight) { _correction = null; Notice = null; }
            else if (Page == Screen.Library && LinkIndex >= 0) { LinkIndex = -1; return; }
            else if (Page == Screen.Confirm) CancelQuit();
            else Back();
        }
        else if (Page == Screen.Regions) RegionAction(id);
        else if (Page == Screen.News || id == "info.news") NewsAction(id);
        else if (id == "nav.itinerary") OpenItinerary();
        else if (Page == Screen.Itinerary) ItineraryAction(id);
        else if (Page == Screen.Ports) PortAction(id);
        else if (id == "science.open") OpenScience();
        else if (Page == Screen.Science) ScienceAction(id);
        else if (id == "info.library") OpenLibrary();
        else if (Page == Screen.Library) LibraryAction(id);
        else if (id == "info.toggle") Information();
        else if (id == "catalog.toggle") Catalog();
        else if (id == "nav.toggle")
        {
            if (Page == Screen.Navigation) Back();
            else OpenPlanner();
        }
        else if (id == "nav.pin" && Page == Screen.Catalog) TransferTarget(false, true);
        else if (id is "nav.target" or "nav.orbit_target") TransferTarget(id == "nav.orbit_target");
        else if (id == "scope.open" || Page is Screen.Information or Screen.Telescope) SourceAction(id);
        else if (Page == Screen.Catalog) CatalogAction(id);
        else if (Page == Screen.Navigation) Navigate(id);
        else if (id == "nav.commit") CommitPreview();
        else if (Page is Screen.DeviceName or Screen.AscentFrames) ReviewFieldWork(id);
        else if (Page == Screen.Flight) WorldAction(id);
        else MenuAction(id);
        CheckOwner();
    }

    internal void SelectRow(int index, bool activate)
    {
        if (Page == Screen.Hangar && Choice != index) InspectionSeconds = 0;
        Choice = index;
        Notice = null;
        if (activate) Dispatch("ui.activate");
    }

    private void MenuAction(string id)
    {
        bool binding = Page == Screen.Bindings;
        if (Page is Screen.Load or Screen.Save || binding)
        {
            if (id == "ui.activate")
            {
                if (binding) ToggleBinding();
                else PickSlot(Choice + (Page == Screen.Save ? 1 : 0));
                return;
            }
            int last = binding ? BindingRows.Count - 1 : SaveSlots.Count - (Page == Screen.Save ? 1 : 0);
            Choice = Math.Clamp(id switch
            {
                "ui.first" => 0,
                "ui.last" => last,
                "ui.next" => Choice + 1,
                "ui.previous" => Choice - 1,
                "ui.page_up" => Choice - 10,
                "ui.page_down" => Choice + 10,
                _ => Choice
            }, 0, last);
            Notice = null;
            return;
        }
        if (Page == Screen.Hangar && id is "hangar.paint" or "hangar.mark" or "hangar.operator")
        {
            PlayerAffiliation Next(PlayerAffiliation choice)
            {
                var finishes = FleetFinish.Choices;
                int index = Array.IndexOf(finishes, choice == PlayerAffiliation.Legacy ? SelectedAffiliation : choice);
                var next = finishes[(index + 1) % finishes.Length];
                return next == SelectedAffiliation ? PlayerAffiliation.Legacy : next;
            }
            Finish = id switch
            {
                "hangar.paint" => Finish with { Paint = Next(Finish.Paint) },
                "hangar.mark" => Finish with { Mark = Next(Finish.Mark) },
                _ => Finish with { Atlas = (StationOperator)(((int)Finish.Atlas + 1) % Enum.GetValues<StationOperator>().Length) }
            };
            return;
        }
        if (Page == Screen.Hangar && (id is "hangar.affiliation_previous" or "hangar.affiliation_next"))
        {
            var choices = FleetFinish.Choices;
            int index = Array.IndexOf(choices, SelectedAffiliation);
            int step = id == "hangar.affiliation_next" ? 1 : -1;
            SelectedAffiliation = choices[(index + choices.Length + step) % choices.Length];
            return;
        }
        if (id.StartsWith("hangar.ship_")) { SelectRow(id[^1] - '1', false); return; }
        string[] options = Options;
        int count = Page == Screen.Interaction ? Top.Interactions.Length : options.Length;
        if (count == 0) return;
        if (id is "settings.decrease" or "settings.increase")
        {
            int direction = id == "settings.decrease" ? -1 : 1;
            if (options[Choice] == "TIME_CONTROL") ChangeTimeControl(direction);
            else if (CabinAudio.Channels.Contains(options[Choice])) Adjust(options[Choice], direction * 10);
            else if (options[Choice] is "LANGUAGE" or "DISPLAY" or "LIGHTS") Activate(options[Choice]);
            return;
        }
        if (id == "ui.activate")
        {
            if (Page == Screen.Interaction)
            {
                var operation = Top.Interactions[Choice];
                Back();
                RunOperation(operation);
            }
            else Activate(options[Choice]);
            return;
        }
        int move = id is "ui.next" or "hangar.next" ? 1 : -1;
        do { SelectRow((Choice + count + move) % count, false); }
        while (Page != Screen.Interaction && !Available(options[Choice]));
    }
}
