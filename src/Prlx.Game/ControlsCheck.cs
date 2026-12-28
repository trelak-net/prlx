// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;
using static Godot.Key;

namespace Prlx.Game;

/// <summary>Exercise the session through the Godot viewport in a disposable user directory.</summary>
public partial class ControlsCheck : Node
{
    private SessionScene _game = null!;
    private FlightSession Flight => _game.Flight;
    private int _checks;

    public override async void _Ready()
    {
        try
        {
            string root = OS.GetEnvironment("PRLX_CHECK_DATA");
            string data = OS.GetUserDataDir();
            if (root.Length < 5 || !data.StartsWith(root + "/", StringComparison.Ordinal) ||
                Directory.EnumerateFiles(data, "*.json").Any() || Directory.EnumerateFiles(data, "*.cfg").Any())
                throw new InvalidOperationException("Run the control checks with fresh XDG_DATA_HOME and PRLX_CHECK_DATA.");
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            if (Graphics)
            {
                var window = GetWindow();
                GD.Print($"Test window {DisplayServer.GetName()} screen {window.CurrentScreen} " +
                    $"at {window.Position}, size {window.Size}, monitor {DisplayServer.ScreenGetSize(window.CurrentScreen)}");
            }
            _game = GD.Load<PackedScene>("res://Session.tscn").Instantiate<SessionScene>();
            if (OS.GetCmdlineUserArgs() is [var test, var body] && test is "--measure-landing" or "--measure-handover")
            {
                await MeasureLanding(body, Path.Combine(data, "earth-checkpoint.json"), test == "--measure-handover");
                await ExitGame();
                return;
            }
            AddChild(_game);
            if (OS.GetCmdlineUserArgs().Contains("--check-measurements"))
            {
                Keys(Enter, Enter);
                Check(_game.Running && Flight.Attached == EarthStations.Home, "Start instrument checks at Atlas");
                await CheckMeasurements();
                GD.Print($"Verified measurements. {_checks} assertions.");
                await ExitGame();
                return;
            }
            await CheckMenus(data);
            await CheckCockpits();
            if (Graphics) await CheckLandingSky();
            foreach (string id in new[] { "earth", World.Moon, World.Mars, "mercury", "venus", "jupiter",
                "saturn", "neptune", "uranus", "sat/saturn-I", "sat/saturn-II", "sat/saturn-III",
                "sat/saturn-IV", "sat/saturn-V", "sat/saturn-VIII", "vesta" })
            {
                var image = PlanetMaps.Get(id).Pixels;
                Check(image.GetWidth() >= 1024 && image.GetWidth() == 2 * image.GetHeight() &&
                    image.HasMipmaps(), $"Mapped surface and mip pyramid for {id}");
                if (id.StartsWith("sat/saturn-", StringComparison.Ordinal) || id == "vesta")
                    Check(Enumerable.Range(0, image.GetHeight()).All(y =>
                        image.GetPixel(0, y) == image.GetPixel(image.GetWidth() - 1, y)), $"Join the atlas edges for {id}");
            }
            CheckTelescopeForeground();
            if (Graphics && OS.GetCmdlineUserArgs().Contains("--capture-review")) await ReviewOrbits();
            await CheckSunlight();
            await CheckDestinations();
            await CheckTelescopeZoom();
            await CheckSources();
            await CheckFocus();
            CheckSaves(data);
            await CheckJourney();
            await CheckTimeModes(data);
            // The accelerated walk and ascent checks can consume a full frame.
            // Let the mixer see a normal frame before testing desktop exit.
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GD.Print($"Verified session controls. {_checks} assertions.");
            await ExitGame();
        }
        catch (Exception ex)
        {
            GD.PushError(ex.ToString());
            GetTree().Quit(1);
        }
    }

    private async Task ExitGame()
    {
        Keys(F10, Up, Enter, Up, Enter, Up, Enter, Up, Enter);
        await ToSignal(GetTree().CreateTimer(1), SceneTreeTimer.SignalName.Timeout);
        throw new InvalidOperationException("Desktop exit failed.");
    }

    private void Check(bool success, string reason)
    {
        if (!success) throw new InvalidOperationException($"{reason} at {_game.Page}, {_game.Context}, {_game.Choice}, {_game.Notice}.");
        _checks++;
    }

    private void Send(Key key, bool pressed, bool shift = false, bool ctrl = false, bool alt = false,
        uint unicode = 0, bool echo = false, KeyLocation location = KeyLocation.Unspecified)
    {
        using var e = new InputEventKey
        {
            PhysicalKeycode = key,
            Keycode = key,
            Pressed = pressed,
            ShiftPressed = shift,
            CtrlPressed = ctrl,
            AltPressed = alt,
            Unicode = unicode,
            Echo = echo,
            Location = location
        };
        GetViewport().PushInput(e, true);
    }

    private void Keys(params Key[] keys)
    {
        foreach (var key in keys) { Send(key, true); Send(key, false); }
    }

    private static bool Graphics => DisplayServer.GetName() != "headless";

    private async Task Click(int x, int y, bool doubleClick = false)
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        foreach (bool down in new[] { true, false })
        {
            using var mouse = new InputEventMouseButton
            {
                ButtonIndex = MouseButton.Left,
                Pressed = down,
                Position = new(x, y),
                DoubleClick = doubleClick && down
            };
            GetViewport().PushInput(mouse, true);
        }
    }

    private async Task Operate(Key key, string id)
    {
        if (!Graphics) { Keys(key); return; }
        await Click(32, 116);
        Check(_game.Context == "list", "Click operations icon");
        int row = Array.FindIndex(_game.Operations().ToArray(), item => item.Id == id);
        Check(row >= 0, "Visible operation " + id);
        await Click(94, 143 + row * 26);
        Check(_game.Context != "list", "Click operation " + id);
    }

    private void CheckShipFinish(PlayerAffiliation affiliation)
    {
        _game.UpdateFrame(0);
        var exterior = _game.FindChildren("Exterior", "Node", true, false).Single(n => n.GetParent<Node3D>().Visible);
        var hull = _game.Page == Screen.Hangar ? _game.Selection : Flight.Hull;
        var finish = FleetFinish.Ship(1, hull, affiliation);
        Check(exterior.Get("preset").AsString() == finish.Preset && exterior.Get("badge").AsString() == finish.Badge,
            "Visible ship uses chosen affiliation");
        var marks = new List<StandardMaterial3D>();
        foreach (MeshInstance3D mesh in exterior.GetParent().FindChildren("*", "MeshInstance3D", true, false))
            for (int i = 0; i < mesh.GetSurfaceOverrideMaterialCount(); i++)
                if (mesh.GetSurfaceOverrideMaterial(i) is StandardMaterial3D mat && mat.ResourceName.StartsWith("Badge_", StringComparison.Ordinal))
                    marks.Add(mat);
        Check(marks.Count > 0 && marks.All(mat => mat.AlbedoTexture.ResourcePath == $"res://marks/{finish.Badge}.png"),
            "All affiliation decals use the selected texture");
    }

    private async Task CheckMenus(string data)
    {
        Keys(Down, Enter, F10);
        Check(_game.Page == Screen.Settings, "Main menu settings ignore F10");
        if (Graphics)
        {
            int volume = _game.Sound.Level("MASTER");
            await Click(408, 317);
            Check(_game.Choice == 2 && _game.Sound.Level("MASTER") == volume, "First click selects the row");
            await Click(110, 317);
            Check(_game.Sound.Level("MASTER") == volume, "Label does not edit volume");
            await Click(408, 317);
            Check(_game.Sound.Level("MASTER") == volume - 10, "Decrease volume on the selected row");
            await Click(525, 317);
            Check(_game.Sound.Level("MASTER") == volume, "Restore volume");
            await Click(500, 457);
            await Click(118, 457);
            Check(_game.Choice == 6 && _game.TimeControl == TimeMode.Automatic, "Select Time without changing it");
            await Click(500, 457);
            Check(_game.TimeControl == TimeMode.Events, "Cycle Time from its value");
            await ReviewPair("settings");
            Keys(Left);
            await Click(500, 492);
            Check(!_game.SteadyLights, "Select Beacons without changing it");
            await Click(500, 492);
            Check(_game.SteadyLights, "Cycle Beacons from its value");
            Keys(Left, Down, Down, Down);
        }
        Keys(Up, Up, Up, Enter);
        var display = new ConfigFile();
        Check(_game.SteadyLights && display.Load("user://display.cfg") == Error.Ok &&
            display.GetValue("video", "steady_lights").AsBool(), "Store the steady beacon setting");
        Keys(Enter, Down, Enter);
        Check(_game.BindingRows.All(r => r.Id == null), "Start with collapsed contexts");
        Keys(Down, Enter);
        Check(_game.BindingRows.All(r => r.Id?.StartsWith("hangar.ship_") != true), "Hide direct ship bindings");
        Keys(Enter, Down, Enter, Pagedown, Home, Down, Down);
        for (int i = 0; i < 60 && _game.BindingId != "clock.pause"; i++) Keys(Down);
        Check(!_game.SteadyLights, "Restore pulsing beacons");
        Check(_game.BindingId == "clock.pause", "Profile paging");
        await ReviewPair("bindings");
        Keys(Enter, Enter, F2);
        Check(_game.Notice == "PROFILE_INVALID", "Reserved key");
        Keys(Enter, Enter, M);
        Check(_game.Shortcut("clock.pause") == "M" && _game.Controls.Find("docked", "Space") == null, "Replaced key and hint");
        Keys(Enter, Down, Down, Enter);
        Check(_game.Controls.Keys("clock.pause").Length == 0, "Remove all bindings");
        Keys(Enter, Down, Down, Down, Enter);
        Check(_game.Controls.Keys("clock.pause").Length == 2, "Inherit defaults again");
        Keys(Enter, Down, Enter, M);
        var profile = new ControlMap(InputProfile.Read(Path.Combine(data, "controls.json")));
        Check(profile.Find("local", "KeyM")?.Id == "clock.pause" && profile.Find("local", "Space") != null, "Persistent secondary key");
        Keys(Escape, Escape, Up, Enter, Key4, Left, Key1);
        Check(_game.Page == Screen.Hangar && _game.Choice == 0, "Select a ship before boarding");
        Check(FleetFinish.Ship(4, HullType.Gemini) == new FleetFinish.Paint("meridian", "eu") &&
            FleetFinish.Ship(1, HullType.Manta) == new FleetFinish.Paint("meridian", "us"),
            "Legacy Gemini overrides the Meridian flag");
        Check(_game.SelectedAffiliation == PlayerAffiliation.Esa, "New game has explicit default affiliation");
        Check(FleetFinish.Ship(1, HullType.Gemini, PlayerAffiliation.Nasa) == new FleetFinish.Paint("meridian", "us") &&
            FleetFinish.Ship(1, HullType.Gemini, PlayerAffiliation.Polsa) == new FleetFinish.Paint("kopernik", "pl"),
            "Explicit NASA and POLSA choices override the legacy Gemini flag");
        foreach (var affiliation in FleetFinish.Choices)
        {
            var expected = FleetFinish.Ship(1, HullType.Kepler, affiliation);
            Check(Enum.GetValues<HullType>().Where(h => h != HullType.Legacy)
                .All(h => FleetFinish.Ship(9, h, affiliation) == expected), "Affiliation is independent of hull and playthrough");
        }
        Keys(Key4, E);
        Check(_game.Selection == HullType.Gemini && _game.SelectedAffiliation == PlayerAffiliation.Nasa,
            "Select NASA for Gemini on the same screen");
        CheckShipFinish(PlayerAffiliation.Nasa);
        Keys(E);
        CheckShipFinish(PlayerAffiliation.Polsa);
        Keys(Q, Key1);
        Check(_game.SelectedAffiliation == PlayerAffiliation.Nasa, "Changing hull preserves affiliation");
        CheckShipFinish(PlayerAffiliation.Nasa);
        Keys(Q);
        CheckShipFinish(PlayerAffiliation.Esa);
        Keys(Q);
        Check(_game.SelectedAffiliation == PlayerAffiliation.Independent, "Wrap affiliation choices backward");
        Keys(E);
        Check(_game.SelectedAffiliation == PlayerAffiliation.Esa, "Wrap affiliation choices forward");
        Keys(C, M, M, O);
        Check(_game.FinishPreview == new FleetFinish.Paint("meridian", "pl") &&
            _game.AtlasOperator == "eu" && _game.SelectedAffiliation == PlayerAffiliation.Esa,
            "Paint, insignia and operator are independent of affiliation");
        // A pointer click resumes after drawing. ProcessFrame alone precedes the next update.
        _game.UpdateFrame(1.0 / 60);
        double elapsed = _game.InspectionSeconds;
        Keys(Key1);
        Check(elapsed > 0 && _game.InspectionSeconds == elapsed, "Keep typing when the same ship is selected");
        Keys(Key3);
        Check(_game.Selection == HullType.Manta && _game.InspectionSeconds == 0, "Restart the readout for Manta");
        Keys(E, Escape, Enter);
        Check(_game.Page == Screen.Hangar && _game.Selection == HullType.Kepler && _game.InspectionSeconds == 0,
            "Restart the hangar on entry");
        Check(_game.SelectedAffiliation == PlayerAffiliation.Esa && _game.Finish == default, "Leaving the hangar discards the draft");
        if (Graphics)
        {
            await Click(185, 324);
            Check(_game.Page == Screen.Hangar && _game.Choice == 1, "Click selects without boarding");
            await Click(185, 259);
            await Click(102, 523);
            Check(_game.SelectedAffiliation == PlayerAffiliation.Independent, "Left chevron wraps to Independent");
            await Click(380, 523);
            await Click(380, 523);
            Check(_game.Page == Screen.Hangar && _game.SelectedAffiliation == PlayerAffiliation.Nasa &&
                _game.Selection == HullType.Kepler, "Mouse chooses affiliation without boarding");
            await Click(1040, 636);
            Check(_game.Page == Screen.Hangar, "Ship data is not a boarding button");
            await Click(185, 259, doubleClick: true);
        }
        else Keys(E, KpEnter);
        Check(_game.Running && _game.Camera == 1 && _game.Speed == 1 && Flight.Attached == EarthStations.Home,
            "Board directly into the live cockpit");
        if (Graphics)
        {
            await CheckReticle(false, "Clear cockpit at Atlas");
            Keys(Key2);
            await CheckReticle(true, "Docking camera retains its axis at Atlas");
            Keys(Key1);
        }
        Check(Flight.Affiliation == PlayerAffiliation.Nasa && Flight.Hull == HullType.Kepler,
            "Board the chosen ship with the chosen affiliation");
        Check(FlightSession.Load(Main.LoadScenario(), Path.Combine(data, "earth-checkpoint.json")).Affiliation == PlayerAffiliation.Nasa,
            "Initial checkpoint preserves affiliation");
        Keys(F4);
        Send(L, true, ctrl: true);
        Send(L, false, ctrl: true);
        Check(_game.Page == Screen.Regions && _game.Regions.Length == 30, "Find all Lagrange destinations from F4");
        Send(L, true, unicode: 'l');
        Send(L, false);
        Send(Key2, true, unicode: '2');
        Send(Key2, false);
        Keys(Down, Enter);
        Check(_game.Regions.Length == 6 && _game.Region?.Id == "em/L2" && _game.RegionPreview != null,
            "Preview a filtered Earth-Moon L2 transfer");
        await ReviewPair("regions");
        Keys(Up);
        Check(_game.Region?.Id == "se/L2" && _game.RegionPreview == null, "Invalidate a forecast on selection change");
        Keys(Escape);
        Check(_game.Page == Screen.Navigation, "Return to F4 from Lagrange destinations");
        Keys(Escape);
        long start = Flight.Tick;
        _game.UpdateFrame(.1);
        Check(Flight.Tick > start, "Run the clock before the first flight input");
        Keys(F1);
        Check(_game.Page == Screen.Help && !_game.Running, "Open help on demand");
        Keys(F1, M);
        Check(_game.Paused, "Rebound pause key");
        Keys(M);
        Check(_game.Running, "Rebound resume key");
        Keys(F10, Escape);
        Check(_game.Running, "Menu preserves running clock");
        Keys(Space, F10, Enter);
        Check(_game.Paused && _game.Depth == 1, "Menu preserves paused clock");
        double played = Flight.PlaySeconds;
        long before = Flight.Tick;
        _game.UpdateFrame(.25);
        Check(Flight.PlaySeconds == played && Flight.Tick == before, "Pause freezes both clocks");
        Keys(Space, X);
        _game.UpdateFrame(.25);
        Check(Flight.Tick - before == Flight.Rate * 2.5 && Math.Abs(Flight.PlaySeconds - played - .25) < 1e-8,
            "At tenfold speed only the story clock accelerates");
        await ReviewPair("accelerated");
        if (Graphics && OS.GetCmdlineUserArgs().Contains("--capture-review"))
        {
            Keys(Space);
            await ReviewPair("paused");
            Keys(Space);
        }
        Keys(Z, Space);
        var ship = Flight.Ship;
        for (int i = 0; i < 3; i++)
        {
            Send(Key4, true, alt: true);
            Send(Key4, false);
            _game.UpdateFrame(0);
            Check(_game.Camera == 8 && _game.View.Mount == i && Flight.Ship == ship, "Inspect exterior without moving");
        }
        Send(Key3, true, alt: true);
        Send(Key3, false);
        Check(_game.Camera == 7 && _game.Images.Pending && _game.Images.Last == null, "Wait for Atlas");
        var beforeRequest = Flight.CopyForPlanning();
        Flight.Advance(5 * Flight.Rate);
        _game.Images.Update(Flight, beforeRequest);
        _game.UpdateFrame(0);
        Check(_game.View.Plate != null && _game.Images.Last != null, "Render received Atlas image");
        await ReviewPair("atlas");
        Keys(Key2, Key3);
        Check(Flight.ScopeDestination == null, "A suggested berth is not a route");
    }

    private async Task<Image> CaptureFrame()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        return GetViewport().GetTexture().GetImage();
    }

    private static void ReviewFrame(Image image, string name)
    {
        if (OS.GetCmdlineUserArgs().Contains("--capture-review"))
            image.SavePng(Path.Combine(OS.GetEnvironment("PRLX_CHECK_DATA"), name + ".png"));
    }

    private async Task ReviewPair(string name)
    {
        if (!Graphics || !OS.GetCmdlineUserArgs().Contains("--capture-review")) return;
        var panel = _game.FindChildren("*", "", true, false).OfType<SessionPanel>().Single();
        for (int i = 0; i < 2; i++)
        {
            using var image = await CaptureFrame();
            ReviewFrame(image, name + "-" + TranslationServer.GetLocale());
            panel.ToggleLanguage();
        }
    }

    private async Task CheckReticle(bool expected, string reason)
    {
        using var image = await CaptureFrame();
        Color center = image.GetPixelv(image.GetSize() / 2);
        bool aqua = center.R < .55f && center.G > .8f && center.B > .75f;
        Check(aqua == expected, reason);
    }

    private async Task CheckCockpits()
    {
        var basis = Main.LoadScenario();
        _game.SetProcess(false);
        try
        {
            foreach (var hull in Enum.GetValues<HullType>())
            {
                if (hull == HullType.Legacy) continue;
                var sample = new FlightSession(basis, hull);
                await CheckBow(sample);
                Check(sample.Release(), $"{hull} release from Atlas");
                sample.Advance(3 * sample.Rate);
                await CheckBow(sample);
                sample.Advance(long.MaxValue);
                Check(sample.FreeFlight, $"{hull} manual departure");
                for (int i = 0; i < 12 * sample.Rate; i++) sample.Step(sample.Craft.Input(Vec3.Back, default, false));
                await CheckBow(sample);

                var arrival = new FlightSession(basis, hull);
                Check(arrival.Release(true, true), $"{hull} depart for Zenith");
                long deadline = arrival.Tick + 1800L * arrival.Rate;
                while (arrival.Tick < deadline && arrival.Leg != StationLeg.Hold)
                    if (arrival.Advance(deadline - arrival.Tick) == 0) break;
                Check(arrival.Leg == StationLeg.Hold, $"{hull} hold at 20 m");
                await CheckBow(arrival);
            }
        }
        finally
        {
            _game.SetProcess(true);
            _game.UpdateFrame(0);
        }
    }

    private async Task CheckBow(FlightSession sample)
    {
        string state = $"{sample.Hull} {sample.Leg}";
        var camera = GetViewport().GetCamera3D();
        var ship = sample.Ship;
        long tick = sample.Tick;
        _game.View.Render(sample, 4);
        uint exterior = camera.CullMask;
        float near = camera.Near;
        _game.View.Render(sample, 1);
        var pose = camera.GlobalBasis;
        float cockpitNear = camera.Near;
        Check(camera.CullMask == exterior && pose.IsEqualApprox(SurveyView.Axes(ship.Attitude)),
            $"{state} look forward over the hull");
        _game.View.Render(sample, 2);
        uint adapter = camera.CullMask;
        var receiver = sample.Receiver.At(ship);
        Check(adapter != exterior && camera.Near == near && camera.Fov == 50 &&
            (-camera.GlobalBasis.Z).IsEqualApprox(SurveyView.Render(receiver.Normal)) &&
            camera.GlobalBasis.Y.IsEqualApprox(SurveyView.Render(receiver.Up)), $"{state} clear docking axis");
        _game.View.Render(sample, 1);
        Check(camera.CullMask == exterior && camera.Near == cockpitNear && camera.Fov == 70 &&
            camera.GlobalBasis.IsEqualApprox(pose), $"{state} restore cockpit");
        Check(sample.Tick == tick && sample.Ship == ship, $"{state} preserve ship motion");
        if (!Graphics) return;

        // Isolate the hull by removing only its layer from the same cockpit frame.
        using var cockpit = await CaptureFrame();
        camera.CullMask = adapter;
        using var clear = await CaptureFrame();
        camera.CullMask = exterior;
        float Coverage(int left, int top, int right, int bottom)
        {
            int changed = 0;
            var size = cockpit.GetSize();
            for (int y = top; y < bottom; y++)
                for (int x = left; x < right; x++)
                {
                    var point = new Vector2I(x, y) * size / 100;
                    var delta = cockpit.GetPixelv(point) - clear.GetPixelv(point);
                    if (Math.Abs(delta.R) + Math.Abs(delta.G) + Math.Abs(delta.B) > .04f) changed++;
                }
            return (float)changed / ((right - left) * (bottom - top));
        }
        float bow = Coverage(22, 68, 78, 89);
        float forward = Coverage(45, 33, 55, 52);
        Check(bow > .1f, $"{state} visible bow ({bow:P0})");
        Check(forward < .03f, $"{state} clear forward view ({forward:P0} obstructed)");
    }

    private static FlightSession LandingReview(string body)
    {
        var sample = new FlightSession(Main.LoadScenario(), HullType.Kepler);
        if (!sample.Configure(120, 100, true) || !sample.Select(new(body, 1)) || !sample.Release(true))
            throw new InvalidOperationException($"Cannot start the flight to {body}.");
        while (!sample.Review)
            if (sample.Advance(long.MaxValue) <= 0) throw new InvalidOperationException($"Cannot reach orbit at {body}.");
        return sample;
    }

    private async Task MeasureLanding(string body, string checkpoint, bool handover)
    {
        if (!Graphics || body is not (World.Moon or World.Mars))
            throw new ArgumentException("Use a graphical display and select luna or mars.");
        if (handover)
        {
            var start = new FlightSession(Main.LoadScenario(), HullType.Kepler);
            var request = new LandingRequest(body, 120, 100, true);
            var (plan, issue) = start.PlanTravel(request);
            if (plan == null || start.StartTravel(request, plan) is not { } trip)
                throw new InvalidOperationException($"Cannot start direct landing at {body} ({issue}).");
            while (!trip.Review) Check(trip.Advance(long.MaxValue) > 0, "Enter the site orbit");
            trip.Save(checkpoint);
        }
        else LandingReview(body).Save(checkpoint);
        AddChild(_game);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Keys(Enter, Key4, Space);
        Check(Flight.Review && Flight.Target.StationId == body && _game.Camera == 4, "Load the landing review");
        for (int i = 0; i < 45; i++)
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);

        Keys(Space);
        var frames = new List<ulong> { Time.GetTicksUsec() };
        Keys(L, X);
        GD.Print($"M15 start command {(Time.GetTicksUsec() - frames[0]) / 1000.0:F1} ms");
        Check(Flight.Landing && _game.Speed == 100, "Begin the accelerated descent");
        ulong longest = 0;
        long takeover = -1;
        bool resumed = false, pulsing = false;
        const ulong second = 1_000_000;
        do
        {
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            ulong now = Time.GetTicksUsec();
            if (now - frames[^1] >= 50000)
                GD.Print($"M15 frame {frames.Count}: {(now - frames[^1]) / 1000.0:F1} ms, tick {Flight.Tick}, phase {Flight.Leg}, height {Flight.SurfaceHeight:F1} m");
            longest = Math.Max(longest, now - frames[^1]);
            frames.Add(now);
            if (handover && takeover < 0 && Flight.UntilTouchdown <= 170 * Flight.Rate)
            {
                takeover = Flight.Tick;
                pulsing = true;
                Keys(P);
                Send(D, true);
                Check(Flight.ManualRoute && _game.Speed == 1, "Pilot controls powered braking");
            }
            else if (takeover >= 0 && !resumed && Flight.Tick - takeover >= 3 * Flight.Rate)
            {
                var state = Flight.Ship;
                Keys(P);
                Check(Flight.Automatic && Flight.Ship == state, "Recover the descent after manual thrust");
                resumed = true;
            }
            else if (pulsing && Flight.Tick - takeover >= Flight.Rate / 10)
            {
                Send(D, false);
                pulsing = false;
                Check(Flight.LastCommand.Force.X > 0, "Apply a lateral impulse during braking");
            }
        } while (Flight.Landing && frames[^1] - frames[0] < 90 * second);

        var saved = FlightSession.Load(Main.LoadScenario(), checkpoint);
        Check(!handover || resumed, "Complete the manual interval");
        Check(Flight.Landed && saved.Landed && saved.Tick == Flight.Tick && saved.Target.StationId == body,
            "Reach contact and save the landing");
        // The frame count in a rolling second can drop only when its left edge passes a frame.
        int minimum = int.MaxValue, end = 0;
        for (int i = 0; i < frames.Count && frames[i] + second <= frames[^1]; i++)
        {
            end = Math.Max(end, i);
            while (end + 1 < frames.Count && frames[end + 1] <= frames[i] + second) end++;
            minimum = Math.Min(minimum, end - i);
        }
        double mean = (frames.Count - 1) * 1e6 / (frames[^1] - frames[0]);
        GD.Print($"M15 {body} {RenderingServer.GetVideoAdapterName()} {GetWindow().Size} " +
            $"mean={mean:F1} min1s={minimum} maxFrame={longest / 1000.0:F1} ms contact={saved.Tick} handover={handover}");
        Check(minimum is >= 30 and < int.MaxValue, "Render at least 30 frames in each full second");
    }

    private async Task CheckLandingSky()
    {
        var sample = LandingReview(World.Mars);
        Check(sample.SurfaceFlight(), "Begin the Mars descent");
        while (sample.UntilTouchdown > 20 * sample.Rate)
            Check(sample.Advance(sample.UntilTouchdown - 20 * sample.Rate) > 0, "Reach the ridge at T-20");

        // The skyline depends on the relief. Probe the solid slope below it.
        // Disable disc masking on the stars only, so the mesh alone must occlude them.
        _game.SetProcess(false);
        _game.View.Render(sample, 4);
        var root = GetViewport().GetCamera3D().GetParent();
        var ground = (MeshInstance3D)root.FindChild("LandingSurface", true, false);
        var stars = root.GetChildren().OfType<MeshInstance3D>()
            .Where(node => node.Visible && node.MaterialOverride is ShaderMaterial { Shader.ResourcePath: "res://Stars.gdshader" }).ToArray();
        using (var frame = await CaptureFrame()) ReviewFrame(frame, "mars-descent");
        var points = (ShaderMaterial)stars.First().MaterialOverride;
        var planet = points.GetShaderParameter("planet");
        var satellite = points.GetShaderParameter("satellite");
        async Task<int> StarPixels(bool surface)
        {
            ground.Visible = surface;
            foreach (var node in stars) node.Visible = true;
            using var sky = await CaptureFrame();
            foreach (var node in stars) node.Visible = false;
            using var blank = await CaptureFrame();
            var size = sky.GetSize();
            int count = 0;
            for (int y = size.Y / 4; y < size.Y / 3; y++)
                for (int x = size.X / 8; x < 7 * size.X / 8; x++)
                    if (sky.GetPixel(x, y).V - blank.GetPixel(x, y).V > .15f) count++;
            return count;
        }
        try
        {
            points.SetShaderParameter("planet", Vector4.Zero);
            points.SetShaderParameter("satellite", Vector4.Zero);
            int exposed = await StarPixels(false);
            int hidden = await StarPixels(true);
            Check(exposed > 0 && hidden == 0, $"The ridge must hide the stars ({exposed} exposed, {hidden} through terrain)");
        }
        finally
        {
            points.SetShaderParameter("planet", planet);
            points.SetShaderParameter("satellite", satellite);
            ground.Visible = true;
            foreach (var node in stars) node.Visible = true;
            _game.SetProcess(true);
            _game.UpdateFrame(0);
        }
    }

    private void CheckTelescopeForeground()
    {
        var sample = new FlightSession(Main.LoadScenario(), HullType.Kepler);
        var orbit = new CatalogOrbit("sat/mars-II", OrbitKind.Low);
        Check(sample.StartOrbit(orbit), "Depart for Deimos");
        while (sample.Cycling || sample.Powered)
            Check(sample.Advance(long.MaxValue) > 0, "Enter low orbit around Deimos");
        Check(!sample.HasFlightTarget && sample.ScopeDestination == null, "Orbit insertion clears the flight destination");

        _game.View.Render(sample, 6, "earth");
        var sky = (ShaderMaterial)GetViewport().GetCamera3D().GetWorld3D().Environment.Sky.SkyMaterial;
        var moon = BodyCatalog.Get(orbit.BodyId);
        var disc = SurveyView.Disc(moon.Center(sample.Seconds).Position - sample.Ship.Position, moon.Radius);
        Check(sample.Occluder("earth") == moon.Id && sky.GetShaderParameter("planet").AsVector4().IsEqualApprox(disc),
            "The foreground telescope disc must be the same Deimos that prevents recording Earth");
        _game.View.Render(Flight, _game.Camera);
    }

    // A distant target may be unresolved or eclipsed at Atlas. Render each
    // body from a sunlit point on its own orbit with the telescope camera.
    private async Task ReviewOrbits()
    {
        var hud = _game.GetChildren().OfType<CanvasLayer>().Single();
        hud.Visible = false;
        _game.SetProcess(false);
        try
        {
            foreach (var id in new[] { "primary/earth", "primary/luna", "primary/mars", "sat/saturn-I", "minor/20000004" })
            {
                var body = BodyCatalog.Get(id);
                var orbit = new CatalogOrbit(id, OrbitKind.High);
                var sample = new FlightSession(Main.LoadScenario(), HullType.Kepler);
                Check(sample.StartOrbit(orbit), "Depart for " + body.Name);
                while (sample.Cycling || sample.Powered)
                    Check(sample.Advance(long.MaxValue) > 0, "Enter orbit around " + body.Name);
                for (int step = 0; step < 32 && sample.Bearing(body.Instrument).Dot(sample.Bearing("sun")) > -.8; step++)
                    sample.Advance((long)(orbit.Period * sample.Rate / 32));
                _game.View.Render(sample, 6, body.Instrument, scopeField: 85);
                using var frame = await CaptureFrame();
                ReviewFrame(frame, body.Name + "-orbit");
            }
            if (OS.GetCmdlineUserArgs().Contains("--capture-descent"))
                foreach (string id in new[] { World.Moon, World.Mars })
                {
                    var flight = LandingReview(id);
                    Check(flight.SurfaceFlight(), "Begin the descent at " + id);
                    async Task Capture(string phase)
                    {
                        _game.View.Render(flight, 4);
                        using var frame = await CaptureFrame();
                        ReviewFrame(frame, id + "-" + phase);
                    }
                    // Capture both sides of the old camera cut and the final burn.
                    foreach (int seconds in new[] { 70, 68, 66, 61, 59, 20, 1, 0 })
                    {
                        long target = seconds * (long)flight.Rate;
                        while (flight.UntilTouchdown > target)
                            Check(flight.Advance(flight.UntilTouchdown - target) > 0, "Seek to T-" + seconds);
                        await Capture("t" + seconds);
                    }
                    Check(flight.Landed && flight.SurfaceFlight(), "Lift off from " + id);
                    flight.Advance(10 * flight.Rate);
                    await Capture("ascent");
                }
        }
        finally
        {
            hud.Visible = true;
            _game.SetProcess(true);
            _game.UpdateFrame(0);
        }
    }

    private async Task CheckSunlight()
    {
        var sample = Flight.CopyForPlanning();
        var camera = GetViewport().GetCamera3D();
        var sky = (ShaderMaterial)camera.GetWorld3D().Environment.Sky.SkyMaterial;
        _game.View.Render(sample, 1);
        Check(sky.GetShaderParameter("visible").AsSingle() == 0, "Earth eclipses the Sun at the initial berth");
        sample.Advance(1748L * sample.Rate - sample.Tick);
        _game.View.Render(sample, 1);
        Check(sky.GetShaderParameter("visible").AsSingle() is > 0 and < 1, "Sunrise passes through partial coverage");
        sample.Advance(2000L * sample.Rate - sample.Tick);
        _game.View.Render(sample, 1);
        Check(sky.GetShaderParameter("visible").AsSingle() == 1, "Atlas reaches daylight");
        if (!Graphics)
        {
            _game.View.Render(Flight, _game.Camera);
            return;
        }

        Check(sample.Release(), "Release for the sunlight check");
        sample.Advance(long.MaxValue);
        for (int i = 0; i < 12 * sample.Rate; i++) sample.Step(sample.Craft.Input(Vec3.Back, default, false));
        Check(sample.ToggleFlightAssist(), "Assist the turn toward the Sun");
        for (int i = 0; i < 12 * sample.Rate; i++)
            sample.Step(i < 5.7 * sample.Rate ? sample.Craft.Input(default, Vec3.Up, false) : default);

        // Keep this pose fixed while comparing the same sky patch with and without a foreground object.
        _game.SetProcess(false);
        _game.View.Render(sample, 1);
        var sun = SurveyView.Render(sample.Bearing("sun"));
        var pixel = camera.UnprojectPosition(sun);
        var size = GetViewport().GetVisibleRect().Size;
        Check(pixel.DistanceTo(size / 2) < size.Y * .25f, "Face the Sun after yawing left");
        async Task<float> Brightness()
        {
            using var image = await CaptureFrame();
            var probe = (Vector2I)((pixel + Vector2.Right * size.Y * .09f) / size * image.GetSize());
            float sum = 0;
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                    sum += image.GetPixel(probe.X + x, probe.Y + y).Luminance;
            return sum / 64;
        }
        float exposed = await Brightness();
        var shield = new MeshInstance3D { Mesh = new BoxMesh { Size = Vector3.One * .5f }, Position = sun * 6 };
        AddChild(shield);
        float shaded = await Brightness();
        shield.QueueFree();
        float restored = await Brightness();
        Check(exposed > shaded + .2f && restored > shaded + .2f, "Block and restore glare at the solar disc");
        _game.SetProcess(true);
        _game.UpdateFrame(0);
    }

    private async Task CheckDestinations()
    {
        if (Graphics) await Click(32, 81);
        else Keys(F4);
        Check(_game.Page == Screen.Navigation && _game.Place?.Id == TravelPlace.Terminal(EarthStations.B) &&
            _game.Places.All(p => p.Group == PlaceSource.Nearby) && !_game.Expanded, "Open local destinations");
        Keys(Insert, F10, Enter);
        Check(Flight.Pins.Count == 1 && _game.Place!.Pinned && _game.Paused, "Pin survives F10");
        Keys(Insert);
        Check(Flight.Pins.Count == 0 && _game.Place?.Group == PlaceSource.Nearby, "Remove only the pin");
        if (Graphics) await Click(195, 652);
        else Keys(F3);
        Keys(Right, Down, Down, Down, Down, Right, Down, Down);
        if (Graphics) await Click(891, 626);
        else Keys(Insert);
        Check(_game.Place?.Id == "sat/mars-II" && _game.Place.Pinned && _game.DraftStation == null &&
            _game.Parameters().SequenceEqual([PlanField.Orbit, PlanField.Height, PlanField.Duration]), "Add Deimos from catalog");
        Keys(Tab, Enter, Tab, Enter, Down, F10, Enter);
        Check(_game.Expanded && _game.Choosing && _game.Option == 1 && _game.DraftOrbit?.Kind == OrbitKind.Low,
            "Menu preserves the open orbit selector");
        Keys(Escape, Escape);
        Check(!_game.Choosing && !_game.Expanded && _game.DraftOrbit?.Kind == OrbitKind.Low, "Escape closes one layer");
        Keys(T, Pageup, B, Escape);
        Check(_game.Plan == null && _game.DraftOrbit?.RaiseSteps == 1 && _game.Duration == 120, "Cancel pending orbit preview");
        Keys(Pagedown, Insert);
        Check(_game.Place?.Group == PlaceSource.Selected && Flight.Pins.Count == 0, "Keep temporary selection");
        Keys(Down, Down, Tab, Tab, Enter, Tab, Tab, Right);
        Check(_game.ManualPort == EarthStations.Outpost, "Select a manual port from Earth");
        Send(Tab, true, shift: true); Send(Tab, false);
        Keys(Right);
        Check(_game.DraftStation == EarthStations.A && _game.ManualPort == null, "Drop the port when the station changes");
        Keys(Escape, Tab, Tab, Tab, Up, F4, Space, F4, F10, Enter);
        Check(!_game.Paused && !_game.Running && _game.Page == Screen.Navigation, "Menu restores live clock intent");
        Keys(Enter, F10, Enter);
        Check(_game.Page == Screen.Preview && !_game.Paused, "Preview returns from menu");
        Keys(Escape, F4, Space);
        Check(_game.Paused && Flight.Attached == EarthStations.Home, "Back to paused ship without launch");
    }

    private async Task CheckTelescopeZoom()
    {
        var camera = GetViewport().GetCamera3D();
        void Wheel(MouseButton button, int steps = 1)
        {
            using var mouse = new InputEventMouseButton { ButtonIndex = button, Position = new(640, 360) };
            for (int i = 0; i < steps; i++)
            {
                mouse.Pressed = true;
                GetViewport().PushInput(mouse, true);
                mouse.Pressed = false;
                GetViewport().PushInput(mouse, true);
            }
        }
        void Field(float degrees)
        {
            _game.UpdateFrame(0);
            Check(_game.Page == Screen.Telescope && Mathf.IsEqualApprox(camera.Fov, degrees) &&
                Mathf.IsEqualApprox((float)_game.ScopeField, degrees), $"Set the telescope field to {degrees} degrees");
        }

        long start = Flight.Tick;
        var mount = _game.View.MountAim;
        if (Graphics && OS.GetCmdlineUserArgs().Contains("--capture-review"))
        {
            foreach (var id in new[] { "primary/earth", "primary/luna", "sat/saturn-I", "minor/20000004" })
            {
                Keys(F3);
                var body = BodyCatalog.Get(id);
                foreach (char c in body.Name.ToLowerInvariant())
                {
                    var key = (Key)char.ToUpperInvariant(c);
                    Send(key, true, unicode: c);
                    Send(key, false);
                }
                _game.SelectResult(Array.FindIndex(_game.Results, n => n.Body?.Id == id));
                Check(_game.Selected?.Id == id, "Find " + body.Name);
                Keys(F4);
                Check(_game.Page == Screen.Navigation, "Preview " + body.Name);
                using (var frame = await CaptureFrame()) ReviewFrame(frame, body.Name + "-planner");
                Keys(Escape, Enter);
                Check(_game.Page == Screen.Telescope, "Point at " + body.Name);
                Wheel(MouseButton.WheelUp, id == "primary/luna" ? 11 : 40);
                using (var frame = await CaptureFrame()) ReviewFrame(frame, body.Name + "-scope");
                Keys(Escape, Escape);
            }
        }
        Keys(I, Down, Down, Down, Enter);
        Check(_game.Article == World.Mars && Flight.Visible(World.Mars), "Aim at Mars from the initial berth");
        Field(12);
        Wheel(MouseButton.WheelUp);
        Field(9.6f);
        Wheel(MouseButton.WheelDown);
        Field(12);
        Wheel(MouseButton.WheelUp, 40);
        Field(.01f);
        Keys(F10);
        Wheel(MouseButton.WheelDown);
        Keys(Escape, F1, Escape);
        Field(.01f);
        if (Graphics)
        {
            await CheckReticle(false, "Keep the telescope image clear at maximum zoom");
            // Predict the lit limb from the simulation range and camera projection.
            using var image = await CaptureFrame();
            var size = image.GetSize();
            ReviewFrame(image, "mars-telescope");
            var mars = World.Host(World.Mars);
            double range = (World.Center(mars, Flight.Seconds).Position - Flight.Ship.Position).Length;
            double radius = size.Y / 2.0 * Math.Tan(Math.Asin(mars.Radius / range)) / Math.Tan(.005 * Frames.Degrees);
            int dy = (int)(radius * .3);
            double expected = Math.Sqrt(radius * radius - dy * dy);
            int edge = (int)(radius * 1.5);
            while (edge > 0 && image.GetPixel(size.X / 2 - edge, size.Y / 2 + dy).R < .3f) edge--;
            GD.Print($"Telescope Mars at 0.01 deg, expected limb {expected:F2} px, measured {edge} px.");
            Check(Math.Abs(edge - expected) <= 3, "Resolve the lit limb of Mars at maximum zoom");
        }
        Keys(Up);
        Field(.01f);
        Check(_game.Article == World.Moon, "Keep the zoom when changing targets");
        Wheel(MouseButton.WheelDown, 50);
        Field(95);
        Keys(Escape, Enter);
        Field(12);
        Keys(Escape, Escape);
        Check(_game.Page == Screen.Flight && Flight.Tick == start && Flight.Log.Count == 0 &&
            _game.View.MountAim == mount, "Zoom leaves flight time, observations and hull cameras unchanged");
    }

    private async Task CheckReader()
    {
        for (int i = 0; i < 2; i++)
        {
            var books = _game.Books;
            Keys(End, Pageup);
            Check(_game.Choice == books.Count - 11, "Page up from the last entry");
            Keys(Home);
            await Click(245, 204);
            Check(_game.Choice == 1, "Select a reference entry by pointer");
            foreach (var book in books.Where(b => b.CatalogId != null))
            {
                _game.ReadBook(books.ToList().IndexOf(book));
                await Click(782, 415 + book.Links.Length * 34);
                Check(_game.Page == Screen.Catalog && _game.Selected?.Id == book.CatalogId, "Open " + book.Title);
                await Click(431, 618);
                Check(_game.Page == Screen.Library && _game.Book.Id == book.Id, "Read " + book.Title);
                Keys(Escape, Escape);
                Check(_game.Page == Screen.Library && _game.Book.Id == book.Id, "Restore the outer reader");
            }
            if (OS.GetCmdlineUserArgs().Contains("--capture-review"))
                foreach (var book in new[] { books.MaxBy(b => b.Text.Length)!, books.MaxBy(b => b.Links.Length)! })
                {
                    _game.ReadBook(books.ToList().IndexOf(book));
                    using var frame = await CaptureFrame();
                    ReviewFrame(frame, book.Id + "-" + TranslationServer.GetLocale());
                }
            Keys(F10, Up, Up, Enter, Enter, Escape, Escape);
        }
    }

    private async Task CheckSources()
    {
        foreach (var report in SurveyReport.S17)
        {
            Check(Typography.SemiBold.GetStringSize(report.Source, fontSize: 16).X <= 398, report.Source);
            foreach (var copy in new[] { report.Pl, report.En })
            {
                Check(Typography.SemiBold.GetStringSize(copy.Headline, fontSize: 21).X <= 799, copy.Headline);
                Check(Typography.Regular.GetStringSize(copy.Evidence, fontSize: 16).X <= 799, copy.Evidence);
                Check(Typography.Regular.GetStringSize(copy.Finding, fontSize: 16).X <= 799, copy.Finding);
            }
        }
        Keys(F3);
        Check(!_game.SearchCaret, "Show the prompt on an empty search");
        foreach (char c in "i b") { Send((Key)char.ToUpperInvariant(c), true, unicode: c); Send((Key)char.ToUpperInvariant(c), false); }
        Send(A, true, ctrl: true, alt: true, unicode: 'ą'); Send(A, false);
        Check(_game.Query == "i bą" && _game.Paused && Flight.Pins.Count == 0, "Text takes priority over flight and planner keys");
        Check(_game.SearchCaret, "Start a visible caret on input");
        _game.UpdateFrame(.6);
        Check(!_game.SearchCaret, "Hide the caret while paused");
        _game.UpdateFrame(.4);
        Check(_game.SearchCaret, "Blink without advancing the simulation");
        Send(Home, true, ctrl: true); Send(Home, false);
        Check(_game.Query == "" && !_game.SearchCaret, "Restore the prompt after clearing the query");
        foreach (char c in "mars") { Send((Key)char.ToUpperInvariant(c), true, unicode: c); Send((Key)char.ToUpperInvariant(c), false); }
        Keys(F4, Escape);
        Check(_game.Query == "mars" && _game.Selected?.Id == "primary/mars" && Flight.Pins.Count == 0, "Keep independent catalog search");
        if (Graphics)
        {
            await Click(413, 618);
            Check(_game.Page == Screen.Library, "Click the catalog reader button");
            await CheckReader();
            Keys(Escape);
            Check(_game.Query == "mars" && _game.Selected?.Id == "primary/mars", "Restore the filtered catalog");
        }
        Keys(F6);
        Check(_game.Page == Screen.Library && _game.Book.Id == "prlx.mars_body", "Open Mars by catalogue ID");
        Keys(Enter, Up);
        int link = _game.LinkIndex;
        Keys(F1);
        Check(_game.Page == Screen.Help && _game.HelpContext == "library", "Show help for the reader");
        Keys(Escape);
        for (int i = 0; i < 2; i++)
        {
            Keys(F10, Up, Up, Enter, Enter, Escape, Escape);
            Check(_game.Page == Screen.Library && _game.Book.Id == "prlx.mars_body" && _game.LinkIndex == link,
                "Preserve the selected article and link across language changes");
        }
        Keys(Enter);
        Check(_game.Page == Screen.Catalog && _game.Selected?.Id == "primary/mars", "Return to Mars in the unfiltered tree");
        Keys(Escape, Enter, Enter);
        Check(_game.Page == Screen.Library && _game.Book.Id == "prlx.sun", "Follow a related article");
        Keys(Escape);
        Check(_game.Query == "mars", "Restore the original search");
        Keys(Escape);
        Keys(F4, F3, Right, Down, Down, Down, Down, F4);
        Check(_game.Purpose == VisitPurpose.Land && _game.LandingBody == World.Mars &&
            _game.ProposedPort == null && _game.OperationalPort == null, "Mars landing bypasses station assignment");
        async Task CapturePlanner(string name)
        {
            if (Graphics && OS.GetCmdlineUserArgs().Contains("--capture-planner"))
            {
                var panel = _game.FindChildren("*", "", true, false).OfType<SessionPanel>().Single();
                bool polish = TranslationServer.GetLocale().StartsWith("pl", StringComparison.Ordinal);
                if (polish) panel.ToggleLanguage();
                using var image = await CaptureFrame();
                if (polish) panel.ToggleLanguage();
                image.SavePng(Path.Combine(OS.GetEnvironment("PRLX_CHECK_DATA"), name + ".png"));
            }
        }
        await CapturePlanner("mars");
        Keys(B);
        await WaitForPreview();
        Check(_game.Plan is { Destination: null, Orbit: null } &&
            _game.Plan.Events[^1].Leg == StationLeg.Landed, "Land directly from orbit");
        await CapturePlanner("surface-plan");
        Keys(Escape, Tab, Right, Tab, Enter, Tab, Right, Right, T, I, Escape);
        Check(_game.Page == Screen.Navigation && _game.Duration == 120 && _game.ProposedPort == new Berth(World.Mars, 2), "Planner return");
        Check(Flight.Target == EarthStations.Outpost && Flight.DurationPercent == 100, "Draft isolation");
        Keys(Escape);
        Send(Tab, true, shift: true); Send(Tab, false);
        Keys(Right);
        Check(_game.Field == PlanField.Mode && _game.DraftOrbit?.BodyId == "primary/mars", "Orbit mode");
        Keys(Left);
        Check(_game.Field == PlanField.Mode && _game.ProposedPort?.Number == 2, "Restore compatible port");
        Send(Tab, true, shift: true); Send(Tab, false);
        Check(_game.Field == PlanField.Target, "Previous field");
        Keys(I, Up, Up, Enter, Down);
        Check(_game.Page == Screen.Telescope && _game.Article == World.Moon && Flight.Log.Count == 0, "Information scope snapshot");
        Keys(F10, Up, Up, Enter, F10);
        Check(_game.Page == Screen.Menu, "Settings parent");
        Keys(F10, F1, F10, Escape, F1);
        Check(_game.Page == Screen.Telescope && _game.Article == World.Moon && _game.Paused, "Nested modal return");
        Keys(Escape);
        Check(_game.Article == World.Phobos, "Preserve article");
        Keys(F3, Tab);
        Send(Pageup, true, ctrl: true); Send(Pageup, false);
        Check(_game.Categories && _game.FilterType == BodyType.Comet, "Previous category");
        Keys(Right);
        Send(A, true, ctrl: true, alt: true, unicode: 'ą'); Send(A, false);
        Keys(Left);
        Check(_game.Query == "ą" && !_game.Categories, "Polish text and empty search");
        Send(Home, true, ctrl: true); Send(Home, false);
        foreach (char c in "deimos") { Send((Key)char.ToUpperInvariant(c), true, unicode: c); Send((Key)char.ToUpperInvariant(c), false); }
        Check(_game.Selected?.Name == "Deimos", "Catalog search");
        Keys(Enter, Down);
        Check(_game.Page == Screen.Telescope && _game.Article == "sat/mars-II" && Flight.Log.Count == 0, "One telescope and no leaked Enter");
        Keys(Escape);
        Check(_game.Query == "deimos" && _game.Selected?.Name == "Deimos", "Preserve query");
        Keys(Right);
        Check(!_game.Searching && _game.Selected?.Name == "Deimos", "Reveal result before branch");
        Keys(Enter, Escape, Escape, Escape);
        Check(_game.Page == Screen.Navigation && _game.Duration == 120, "Restore planner from both sources");
        Keys(F3, Right, Down, Down, Down, Down, Right, Down, Enter, Down, F4);
        Check(_game.Depth == 2 && _game.DraftOrbit?.BodyId == "sat/mars-II" && _game.Duration == 120, "Insert current scope object");
        Keys(F4, F3, Right, Down, Down, Down, Down);
        Send(F4, true, shift: true); Send(F4, false);
        Check(_game.Depth == 3 && _game.DraftOrbit?.BodyId == "primary/mars", "Shift forces orbit");
        Keys(F3, F4);
        Check(_game.Depth == 3 && _game.DraftOrbit?.BodyId == "primary/sun", "Single waiting planner");
        Keys(Escape);
        Check(_game.Page == Screen.Catalog && _game.Selected?.Id == "primary/mars", "Independent parent catalog");
        Keys(F3, I, F4);
        Check(_game.Page == Screen.Information && _game.Notice != null, "Non-destination stays in source");
        Keys(I);
        while (!Flight.Visible(World.Mars) && Flight.Seconds < 6000) Flight.Advance(Flight.Rate * 15);
        Check(Flight.Visible(World.Mars), "Mars visible for both instruments");
        Keys(I);
        for (int i = 0; i < _game.Articles.Length && _game.Article != World.Mars; i++) Keys(Down);
        Keys(Enter, Enter);
        Check(_game.Notice == "RECORDED" && Flight.Log[^1].Id == World.Mars, "Record Mars from Information");
        Keys(Escape, F3, Right, Down, Down, Down, Down, Enter, Enter);
        Check(_game.Notice == "RECORDED" && Flight.Log[^1] == Flight.Log[^2], "Record the same Mars observation from Catalog");
        Keys(F4);
        Check(_game.Place?.Id == "primary/mars" && _game.DraftOrbit?.BodyId == "primary/mars", "Restore Mars orbit draft from telescope");
        Keys(Escape, Escape, Escape, Escape);
        Check(_game.Depth == 1, "Restore flight after nested planning");
    }

    private async Task CheckFocus()
    {
        Check(_game.Operations().Any(a => a.Operation == "ship.exit" && !a.Primary), "Keep docked EVA in Operations");
        if (Graphics)
        {
            await Click(32, 116);
            await Click(1240, 690);
            Check(_game.Paused && _game.Context == "docked", "Outside click is consumed");
            await Click(1240, 690);
            await Click(1080, 690);
            Check(_game.Paused && _game.Context == "docked", "No menu or resume hit areas on pause");
            Keys(Space);
            await Click(1240, 690);
            Check(_game.Running && _game.Context == "docked", "No spacewalk hit area at the berth");
            Keys(Space);
        }
        await Operate(G, "world.interact");
        Check(_game.WorldContext == "eva" && _game.Running, "Start EVA");
        Keys(F4, F3, F4, Insert);
        Check(!Flight.CanNavigate && !_game.WaitingPlanner && Flight.Pins.Count == 0, "EVA blocks planner entry through the catalog");
        if (_game.Page == Screen.Catalog) Keys(Escape);
        Send(Shift, true, location: KeyLocation.Left);
        Send(Shift, true, location: KeyLocation.Right);
        Send(Shift, false, location: KeyLocation.Left);
        Check(_game.PilotCommand() == default, "Shift alone");
        Send(W, true, shift: true);
        Check(Math.Abs(_game.PilotCommand().Force.Length - Spacewalk.Pack.ForceLimit.Z * .1) < 1e-6, "Two shifts");
        Send(Space, true, shift: true); Send(Space, false);
        Send(Shift, false, location: KeyLocation.Right);
        Check(_game.Paused && _game.PilotCommand() == default, "Precision pause");
        Keys(Space);
        Check(_game.PilotCommand() == default, "No thrust after resume");
        Send(W, false); Send(W, true);
        Keys(Tab, Right, P, F4, G, Up);
        Check(_game.Context == "list" && _game.PilotCommand() == default && Flight.Assist && _game.Running, "HUD shields all flight actions");
        Keys(F10, F10, F1, F1);
        Check(_game.Context == "list", "Modal over HUD");
        Keys(Escape, Escape);
        Send(W, true, echo: true);
        Check(_game.Context == "eva" && _game.PilotCommand() == default, "Held through HUD");
        Send(W, false); Send(W, true);
        Check(_game.PilotCommand() != default, "Fresh press");
        GetWindow().EmitSignal(Window.SignalName.FocusExited);
        Check(_game.PilotCommand() == default, "Window blur");
        Send(W, false);
        for (int i = 0; i < 2; i++)
        {
            Until(() => Flight.ReadyForTask);
            await Operate(G, "world.interact");
        }
        Check(Flight.Control == Activity.Cabin && _game.Running, "Reboarding keeps the clock running");
        CheckFieldHardware();
        Keys(Space);
    }

    private void FieldKey(Key key)
    {
        Send(key, true, ctrl: true);
        Send(key, false);
    }

    private void CheckFieldHardware()
    {
        Keys(G);
        Until(() => Flight.Lock == LockStep.Outside);
        Keys(Key1);
        _game.UpdateFrame(0);
        Check(_game.Camera == 1 && Flight.Control == Activity.Suit, "Helmet view");
        Keys(Key4);
        FieldKey(J);
        Until(() => Flight.ReadyForTask);
        _game.UpdateFrame(0);
        FieldKey(N);
        Check(_game.Page == Screen.DeviceName, "Rename instrument without applying pilot input");
        Send(X, true, unicode: 'X');
        Send(X, false);
        Keys(Enter);
        Check(Flight.Equipment?.Name == "LyraX", "Remember instrument name");
        Keys(G);
        Until(() => Flight.ReadyForTask);
        _game.UpdateFrame(0);
        Check(Flight.Carrying, "Carry optics to station mount");
        Keys(G, G);
        _game.UpdateFrame(0);
        Check(Flight.Equipment is { Commissioned: true, Site: DeviceSite.Station }, "Commission mounted telescope");
        FieldKey(K);
        Check(Flight.Equipment!.Calibrations?.Length == 2, "Service station telescope");
        FieldKey(U);
        Until(() => Flight.ReadyForTask);
        Keys(G);
        Until(() => Flight.ReadyForTask);
        Keys(G);
        Check(Flight.Control == Activity.Cabin && Flight.Devices[0].Site == DeviceSite.Rack, "Recover telescope and board");
    }

    private void Until(Func<bool> done)
    {
        for (int i = 0; i < 240000 && !done() && !Flight.Failed; i++)
            if (Flight.Advance(Flight.Cycling ? 1 : 100000000) == 0) break;
        Check(done(), "Simulation progression " + Flight.Leg);
    }


    private void CheckSaves(string data)
    {
        Keys(F10, Down, Enter, Home, Enter);
        Check(_game.Page == Screen.Menu && File.Exists(Path.Combine(data, "earth.json")), "Manual save");
        Check(FlightSession.Load(Main.LoadScenario(), Path.Combine(data, "earth.json")).Affiliation == PlayerAffiliation.Nasa,
            "The manual slot stores the affiliation");
        Keys(Escape, Space);
        Flight.Advance(10);
        GetWindow().EmitSignal(Window.SignalName.CloseRequested);
        Check(_game.Page == Screen.Confirm && _game.Choice == 0 && !_game.ReturningToMenu && _game.Unsaved, "Window confirmation");
        Keys(Escape, F10, Up, Enter, Down, Enter, Home, Enter);
        Check(_game.Page == Screen.Overwrite && _game.Choice == 0, "Overwrite defaults to cancel");
        Keys(F10, Escape);
        Check(_game.Page == Screen.Confirm && _game.ReturningToMenu && _game.Choice == 1, "Preserve exit intent");
        Directory.CreateDirectory(Path.Combine(data, "flight-30.json"));
        Keys(Enter, End, Enter);
        Check(_game.Page == Screen.Save && _game.ReturningToMenu && _game.Notice == "SAVE_ERROR", "Write failure preserves session and exit");
        Keys(Home, Enter, Down, Enter);
        Check(_game.Page == Screen.Title, "Save and return");
        Keys(Enter);
        Check(_game.Running && _game.Camera == 1 && _game.Speed == 1 && _game.Depth == 1, "Continue in the live cockpit");
        Check(Flight.Affiliation == PlayerAffiliation.Nasa, "Continue preserves affiliation");
        CheckShipFinish(PlayerAffiliation.Nasa);
        Keys(F4, O, T, B, F10, Down, Down, Enter, Home, Enter);
        Check(_game.Page == Screen.Flight && _game.Paused && _game.Depth == 1, "Load clears stack");
        Check(Flight.Affiliation == PlayerAffiliation.Nasa, "Load preserves affiliation");
        CheckShipFinish(PlayerAffiliation.Nasa);
        Keys(F4);
        Check(_game.Duration == 100 && _game.ProposedPort == EarthStations.Outpost, "Load clears draft");
    }

    private async Task Commit()
    {
        Check(_game.Page == Screen.Preview && _game.Plan == null, "Pending preview");
        Keys(Enter);
        Check(_game.Page == Screen.Preview, "No commit before ready");
        await WaitForPreview();
        int camera = _game.Camera;
        if (Graphics) await Click(825, 610);
        else Keys(Enter);
        Check(_game.Depth == 1 && _game.Page == Screen.Flight && _game.Paused, "Commit preserves pause");
        Check(_game.Camera == camera, "Approval keeps the selected camera");
    }

    private async Task WaitForPreview()
    {
        ulong limit = Time.GetTicksMsec() + 25000;
        while (_game.Page == Screen.Preview && _game.Plan == null && Time.GetTicksMsec() < limit)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        Check(_game.Plan != null, "Calculated preview");
    }

    private async Task CheckJourney()
    {
        Send(Enter, true);
        await WaitForPreview();
        Send(Enter, true, echo: true);
        Check(_game.Page == Screen.Preview && Flight.Attached != null, "Held Enter cannot approve the offer");
        Send(Enter, false);
        Keys(F10, Enter, B);
        Check(_game.Plan?.Destination == EarthStations.Outpost && _game.Paused, "Ready after F10, B cannot commit");
        Check(Flight.ChangeClearance(EarthStations.Outpost), "Withdraw automatic offer");
        Keys(Enter);
        Check(_game.Page == Screen.Navigation && _game.Notice == "STALE" && Flight.Attached != null &&
            Flight.Reserved == null && _game.ProposedPort?.Number == 2, "Reject stale auto offer, suggest on the next preview");
        Keys(C, H, B, Escape, O, T);
        Check(_game.Page == Screen.Navigation && _game.Plan == null && _game.Duration == 120, "Edit after pending calculation");
        Keys(O, Tab, Enter, Tab, Right, Escape, C, B);
        Check(Flight.Closed == EarthStations.Outpost && _game.Page == Screen.Navigation, "Closed port blocks preview");
        Keys(C, B);
        await WaitForPreview();
        Check(Flight.ChangeClearance(EarthStations.Outpost), "Withdraw manual offer");
        Keys(Enter);
        Check(_game.ManualPort == EarthStations.Outpost && !_game.CanPreview && Flight.Reserved == null, "Keep manual selection");
        Keys(C, B);
        await Commit();
        Keys(F4);
        Check(Flight.Cycling && _game.Page == Screen.Flight, "No planner during release");
        Keys(F3, F4, Insert);
        Check(!_game.WaitingPlanner && Flight.Pins.Count == 0, "No planner from catalog during release");
        if (_game.Page == Screen.Catalog) Keys(Escape);
        Until(() => Flight.Leg == StationLeg.Hold);
        Send(Key5, true, alt: true);
        Send(Key5, false);
        Check(_game.Page == Screen.Information && _game.Article == "earth" && _game.Notice == "HOST_ONLY",
            "At the 20 m hold the telescope offers Earth without reporting a berth fault");
        Keys(Escape);
        Keys(F4, C, Escape, P, Enter);
        Check(Flight.Leg == StationLeg.Hold && Flight.Closed == Flight.Target, "No fallback under closed hold");
        Keys(F4, C, Escape, P);
        Check(Flight.Leg == StationLeg.Hold, "P cannot leave hold");
        await Operate(Enter, "dock.proceed");
        Check(Flight.Leg == StationLeg.Approach, "Continue docking");
        Until(() => Flight.Attached != null);
        Keys(Key1, I);
        for (int i = 0; i < _game.Articles.Length && _game.Article != World.Moon; i++) Keys(Down);
        Keys(F4, Tab, Right, O, B);
        await Commit();
        Until(() => !Flight.Cycling);
        Keys(F4);
        Check(_game.Camera == 1, "Planned release keeps cabin view");
        Check(_game.ActiveRoute && _game.CanEdit && Flight.Reserved == Flight.Target, "Keep the active transfer while offering a diversion");
        Keys(Escape);
        Send(Key5, true, alt: true);
        Send(Key5, false);
        Check(_game.Page == Screen.Information && _game.Article == World.Moon, "Offer the host separately");
        Keys(Enter);
        Check(_game.Page == Screen.Telescope && _game.Article == World.Moon, "Accept lunar telescope");
        Keys(Escape, Escape, P);
        Check(_game.Context == "transfer" && _game.Paused && Flight.ManualRoute, "Take over a transfer while paused");
        var released = Flight.Ship;
        Keys(P);
        Check(Flight.Automatic && Flight.Ship == released, "Resume from the release state");
        Until(() => Flight.Review);
        Keys(Pageup, Tab, Right, Enter);
        Check(Flight.Review && Flight.OrbitOffsetKm == 120 && _game.Proposed == 145, "HUD cannot apply correction");
        Keys(Escape, Escape, Escape);
        Check(_game.Context == "review" && _game.Proposed == 120, "Discard correction");
        Keys(Pageup, Pagedown);
        Check(_game.Context == "review", "Return to baseline");
        await Operate(Pagedown, "orbit.lower");
        await Operate(Enter, "orbit.apply");
        Check(!Flight.Review && Flight.OrbitOffsetKm == 95, "Apply correction");
        Until(() => Flight.Review);
        Keys(Key3);
        await Operate(L, "flight.land");
        _game.UpdateFrame(0);
        Check(Flight.Landing && _game.Camera == 3 && _game.View.ViewedStation == World.Moon,
            "Starting descent keeps the lunar station view");
        Keys(F4);
        Check(_game.ActiveRoute && _game.OperationalPort == null && !_game.CanEdit, "Landing has no station commands");
        Keys(Escape);
        Keys(P);
        Check(Flight.ManualRoute && _game.Context == "vertical" && _game.Speed == 1, "Take control of the descent");
        if (_game.Paused) Keys(Space);
        long start = Flight.Tick;
        Send(R, true);
        _game.UpdateFrame(.05);
        Check(Flight.Tick > start && Flight.LastCommand.Force.Y > 0, "Manual vertical thrust advances the simulation");
        Send(R, false);
        if (Graphics && OS.GetCmdlineUserArgs().Contains("--capture-manual"))
        {
            using var image = await CaptureFrame();
            image.SavePng(Path.Combine(OS.GetEnvironment("PRLX_CHECK_DATA"), "manual.png"));
        }
        var actual = Flight.Ship;
        Keys(P);
        Check(Flight.Automatic && Flight.Ship == actual, "Resume descent from the pilot's state");
        CheckDescent();
        Until(() => Flight.Landed);
        _game.UpdateFrame(0);
        Check(_game.Camera == 3 && _game.View.ViewedStation == World.Moon,
            "The station view keeps its subject through touchdown");
        Check(!Flight.HasFlightTarget && Flight.ScopeDestination == null, "Touchdown clears the flight destination");
        Send(Key5, true, alt: true);
        Send(Key5, false);
        Check(_game.Page == Screen.Flight && _game.Notice == "NO_DESTINATION", "A completed landing cannot redirect the telescope");
        Keys(Key1);
        Check(_game.Notice == null, "A new camera selection clears the telescope notice");
        await Operate(G, "world.interact");
        Check(Flight.Control == Activity.Walk, "Leave for sample");
        Until(() => Flight.ReadyForTask);
        await Operate(G, "world.interact");
        Until(() => Flight.ReadyForTask);
        await Operate(G, "world.interact");
        Keys(G);
        Until(() => Flight.Lock == LockStep.Outside);
        FieldKey(J);
        FieldKey(J);
        for (int i = 0; i < 3; i++)
        {
            Until(() => Flight.ReadyForTask);
            Keys(G);
        }
        Check(Flight.Equipment is { Id: "camera-01", Site: DeviceSite.Surface, Commissioned: true }, "Commission the surface camera");
        FieldKey(G);
        Until(() => Flight.ReadyForTask);
        Keys(G);
        Send(Key4, true, alt: true);
        Send(Key4, false);
        await Operate(L, "flight.ascent");
        Check(Flight.Control == Activity.Cabin && Flight.OnSite && !Flight.Landed, "Board and lift off");
        Check(_game.Camera == 8, "Lift-off keeps the selected hull camera");
        Keys(Key4);
        Check(Flight.HasFlightTarget && Flight.ScopeDestination == World.Moon, "Ascent restores the station destination");
        Until(() => Flight.Attached != null);
        Check(Flight.Attached?.StationId == World.Moon && Flight.CanUndock, "Ready to leave lunar D01");
        Check(Flight.AscentFrames.Count == 31, "Record the first 30 s at one-second intervals");
        _game.View.ShowAscent(Flight, Flight.AscentFrames[0]);
        _game.UpdateFrame(0);
        if (Graphics)
        {
            Keys(Key1);
            await CheckReticle(false, "Clear cockpit after lunar docking");
        }
        Keys(I);
        Check(_game.Article == "K27", "Kuiper report remains available");
        Keys(N, Down, W, S, F, F);
        Check(_game.Page == Screen.News && _game.NewsItems.Length == 3 &&
            _game.NewsItems.All(item => item.Story == "S17"), "Follow the full report sequence");
        Keys(F, Enter);
        Check(_game.Article == "S17" && _game.Bulletin == 3, "Open the saved revision");
        Keys(Escape);
        Check(_game.FilterNews == NewsFilter.Saved && _game.NewsItems.Length == 1 && Flight.IsRead(_game.NewsItems[0]),
            "Restore filters after reading");
        Keys(Escape);
        Keys(Down, Right);
        Check(_game.Article == "S17" && _game.Bulletin == 3, "Open the latest S-17 report");
        await ReviewPair("report");
        Keys(Left, Left, Left);
        Check(_game.Bulletin == 1, "Stop at the initial candidate");
        await ReviewPair("candidate");
        Keys(Right, Enter, Escape);
        Check(_game.Article == "S17" && _game.Bulletin == 2, "Keep the follow-up after returning from the telescope");
        await ReviewPair("follow-up");
        Keys(I);
        _game.UpdateFrame(0);
        var lines = new[] { "FeedA", "FeedB", "ElbowA", "ElbowB" }
            .Select(name => (Node3D)_game.FindChild(name, true, false)).ToArray();
        var parked = lines.Select(n => n.Transform).ToArray();
        Flight.Advance(13 * Flight.Rate);
        _game.UpdateFrame(0);
        Check(parked.SequenceEqual(lines.Select(n => n.Transform)), "Keep lunar transfer lines stationary");
        Send(Key4, true, alt: true);
        Send(Key4, false);
        using var drag = new InputEventMouseMotion { ButtonMask = MouseButtonMask.Right, Relative = new(25, -12) };
        using var zoom = new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Pressed = true };
        GetViewport().PushInput(drag, true);
        GetViewport().PushInput(zoom, true);
        var aim = _game.View.MountAim;
        Check(aim.Yaw != 0 && aim.Pitch != 0 && aim.Fov < 65, "Pan, tilt and zoom");
        Keys(U);
        Check(_game.Camera == 8 && _game.View.MountAim == aim, "Manual undock keeps mount and aim");
        Check(Flight.Cycling && _game.Running && _game.Speed == 1, "Manual release from the lunar station");
        Until(() => !Flight.Cycling);
        Check(_game.Camera == 8 && _game.View.MountAim == aim, "Release completed without resetting the camera");
        using var reset = new InputEventMouseButton { ButtonIndex = MouseButton.Middle, Pressed = true };
        GetViewport().PushInput(reset, true);
        Check(_game.View.MountAim == (0, 0, 65), "Reset aim");
        Keys(Key1);
        if (Graphics)
        {
            await CheckReticle(false, "Keep the cockpit clear after release");
            Keys(Key2);
            await CheckReticle(true, "Show the docking axis in free flight");
            Keys(Key1);
            await CheckReticle(false, "Clear the axis when returning to the cockpit");
        }
        await CheckManualFlight();
        Keys(Space, F4);
        Check(Flight.FreeFlight && !_game.ActiveRoute && _game.CanEdit, "Open destinations after release");
        Keys(F3);
        foreach (char c in "mars") { Send((Key)char.ToUpperInvariant(c), true, unicode: c); Send((Key)char.ToUpperInvariant(c), false); }
        Keys(F4, B);
        await Commit();
        Check(Flight.Powered && !Flight.Cycling && Flight.Target.StationId == World.Mars, "Start a new transfer without another release");
        Until(() => Flight.Leg == StationLeg.Transfer);
        Keys(F4, F3);
        foreach (char c in "deimos") { Send((Key)char.ToUpperInvariant(c), true, unicode: c); Send((Key)char.ToUpperInvariant(c), false); }
        Keys(F4, B);
        await WaitForPreview();
        Check(_game.Plan?.Orbit?.BodyId == "sat/mars-II" && Flight.Target.StationId == World.Mars &&
            Flight.Leg == StationLeg.Transfer, "Inspect a new orbit without changing the transfer");
        Check(Flight.ScopeDestination == World.Mars, "The Deimos draft cannot retarget the scope");
        Keys(Escape, Escape);
        Check(_game.ActiveRoute && Flight.Target.StationId == World.Mars, "Keep flying the approved route after Esc");
        Keys(Tab);
        Check(_game.Field == PlanField.CancelRoute, "Reach route cancellation from the keyboard");
        var ship = Flight.Ship;
        Keys(Enter);
        Check(_game.Page == Screen.Flight && _game.Running && _game.Speed == 1 && Flight.Ship == ship &&
            Flight.FreeFlight && Flight.Reserved == null, "Cancel into free flight at normal speed");
        Keys(Space);
    }

    private async Task CheckTimeModes(string data)
    {
        string path = Path.Combine(data, "earth-checkpoint.json");
        void Load(FlightSession sample)
        {
            sample.Save(path);
            Keys(F10, Down, Down, Enter, Home, Enter, Space);
            Check(_game.Running && Flight.Tick == sample.Tick, "Load a test flight and start the clock");
        }

        void Settings()
        {
            Keys(F10, Up, Up, Enter, Up, Up, Up, Up);
            Check(_game.Page == Screen.Settings && _game.Options[_game.Choice] == "TIME_CONTROL",
                "Reach time acceleration from the flight menu");
        }

        var review = LandingReview(World.Moon);
        Load(review);
        Check(_game.TimeControl == TimeMode.Automatic && _game.Speed == 1, "Default to automatic time");
        _game.UpdateFrame(.25);
        Check(Flight.Review && Flight.Tick > review.Tick && Flight.Ship != review.Ship, "Keep moving during review");
        long tick = Flight.Tick;
        Keys(Space);
        _game.UpdateFrame(.25);
        Check(_game.Paused && Flight.Tick == tick, "An explicit pause still stops a review");
        Settings();
        Keys(Left);
        using var display = new ConfigFile();
        Check(_game.TimeControl == TimeMode.Manual && display.Load("user://display.cfg") == Error.Ok &&
            display.GetValue("flight", "time_mode").AsString() == "Manual", "Store the manual time preference");
        Keys(Escape, Escape);
        Check(_game.Paused, "Changing the time mode preserves pause");
        Load(new FlightSession(Main.LoadScenario(), HullType.Gemini));
        Keys(X, X);
        foreach (int factor in new[] { 1000, 10000, 100000, 1000000 })
        {
            Keys(X);
            long previous = Flight.Tick;
            _game.UpdateFrame(.5);
            Check(_game.Speed == factor && Flight.Tick - previous == factor * (long)Flight.Rate / 2,
                $"Preserve a half-second frame at ×{factor} in a berth");
        }
        Load(new FlightSession(Main.LoadScenario(), HullType.Gemini));
        CheckFreeFlightClocks();
        Load(review);
        Keys(X, X, L);
        Check(Flight.Landing && _game.Speed == 100, "Manual speed survives the landing command");
        void Seek(int seconds)
        {
            long left = seconds * Flight.Rate + 1;
            while (Flight.UntilTouchdown > left)
                Check(Flight.Advance(Flight.UntilTouchdown - left) > 0, "Seek to the next landing event");
        }
        Seek(240);
        _game.UpdateFrame(.1);
        Check(_game.Speed == 100 && Flight.UntilTouchdown < 240 * Flight.Rate, "Manual mode crosses the braking limit");
        Seek(15);
        _game.UpdateFrame(.1);
        Check(_game.Speed == 100 && Flight.UntilTouchdown < 15 * Flight.Rate, "Manual mode crosses the final speed limit");
        _game.UpdateFrame(.1);
        Check(Flight.Landed && _game.Running && _game.Speed == 100, "Manual speed survives touchdown");
        Check(FlightSession.Load(Main.LoadScenario(), path).Landed, "Save contact without pausing");
        Settings();
        if (Graphics) { await Click(510, 456); await Click(510, 456); }
        else Keys(Left);
        Check(_game.TimeControl == TimeMode.Events, "Select real time at events");
        Keys(Escape, Escape);

        Load(review);
        Keys(L);
        Check(Flight.Landing && _game.Speed == 1, "Events mode never accelerates on its own");
        Keys(X, X);
        Seek(240);
        _game.UpdateFrame(.25);
        Check(Flight.UntilTouchdown == 240 * Flight.Rate && _game.Speed == 1 && _game.Running,
            "Return to real time exactly four minutes before touchdown");
        Keys(X);
        _game.UpdateFrame(.1);
        Check(_game.Speed == 10, "The pilot can accelerate again after an event");
        Seek(15);
        _game.UpdateFrame(.25);
        Check(Flight.UntilTouchdown == 15 * Flight.Rate && _game.Speed == 1, "Restore real time for final descent");
        Keys(X, X);
        _game.UpdateFrame(.25);
        Check(Flight.Landed && _game.Speed == 1 && _game.Running, "Return to real time at ground contact");
        tick = Flight.Tick;
        _game.UpdateFrame(.1);
        Check(Flight.Tick > tick, "Keep the landed clock running");

        var trip = new FlightSession(Main.LoadScenario(), HullType.Kepler);
        Check(trip.Configure(120, 100, true) && trip.Select(new(World.Mars, 1)) && trip.Release(true), "Start Mars flight");
        Load(trip);
        Keys(X, X);
        _game.UpdateFrame(.25);
        Check(Flight.Leg == StationLeg.Depart && _game.Speed == 1 && _game.Running, "Unlocking ends at real time");
        while (!Flight.Review)
        {
            Check(Flight.UntilEvent > 0, "Reach another maneuver");
            long end = Flight.Tick + Flight.UntilEvent;
            Keys(X, X, X, X, X, X);
            while (Flight.Tick < end && !Flight.Failed && _game.Running && _game.Speed > 1) _game.UpdateFrame(.25);
            Check(Flight.Tick == end && _game.Running && _game.Speed == 1, "Stop acceleration on each arc boundary");
        }
        _game.UpdateFrame(.25);
        Check(Flight.Review && Flight.Tick > Flight.Route[Flight.ArcIndex].Start, "Keep the parking orbit live");
        Settings();
        Keys(Right, Enter, Escape, Escape);
        Check(_game.TimeControl == TimeMode.Automatic, "Cycle forward and restore automatic time");

        var local = new FlightSession(Main.LoadScenario(), HullType.Kepler);
        Check(local.StartTrip(false, false), "Start the automatic trip to Zenith");
        while (local.Leg != StationLeg.Locking && local.Seconds < 1200 && !local.Failed) local.Step();
        Check(local.Leg == StationLeg.Locking, "Reach the latches");
        Load(local);
        Flight.Advance(Flight.UntilEvent - 1);
        _game.UpdateFrame(.1);
        Check(Flight.Attached == EarthStations.Outpost && _game.Running && _game.Speed == 1,
            "The docked clock runs after the latches close");

        var orbit = new FlightSession(Main.LoadScenario(), HullType.Kepler);
        Check(orbit.StartOrbit(new("sat/mars-II", OrbitKind.Low)), "Plan a Deimos orbit");
        while (orbit.Leg != StationLeg.Capture)
            Check(orbit.Advance(100000000) > 0, "Fly to Deimos");
        orbit.Advance(orbit.UntilEvent - 1);
        Load(orbit);
        Keys(X, X);
        _game.UpdateFrame(.2);
        Check(Flight.Orbiting && _game.Running && _game.Speed == 1, "Orbit insertion keeps the clock running");
        tick = Flight.Tick;
        _game.UpdateFrame(.1);
        Check(Flight.Tick > tick, "Keep moving after arrival");
        Load(new FlightSession(Main.LoadScenario(), HullType.Kepler));
        await CheckMeasurements();
    }

    private async Task CheckMeasurements()
    {
        Keys(Space, I, Up, Enter, W, E);
        _game.UpdateFrame(0);
        Check(_game.Article == "55CNC" && _game.ScopeEv == 1 && !_game.ScopeCentered &&
            _game.PilotCommand() == default, "Pan and adjust gain without thrust");
        await ReviewPair("science-telescope");
        Keys(Home, Enter, R, Down, Right, Right);
        Check(_game.Page == Screen.Science && _game.Desk.Request.Mode == SurveyMode.Burst &&
            _game.Desk.Request.Ev == 1 && Flight.Log.Count == 1 && Flight.ScienceOrders == 0,
            "Prepare the campaign with the telescope settings on a paused clock");
        await ReviewPair("science-plan");
        Keys(F1, Escape, Enter);
        Check(_game.Desk.Tab == 1 && Flight.ScienceOrders == 1 &&
            !Flight.ScienceReports.Any(r => r.Order == 1 && r.Plate != null), "Hide undelivered observations");
        await ReviewPair("science-waiting");
        Keys(Space);
        _game.UpdateFrame(.125);
        Check(_game.Page == Screen.Flight && _game.Paused && Flight.Log.Count == 2,
            "Fly to first data return and stop at the forecast tick");
        Keys(I, R, Key2, Space);
        _game.UpdateFrame(.125);
        Check(Flight.ScienceReports.Any(r => r.Result == ScienceResult.Complete && r.Metadata.Length == 200),
            "Survey while the pilot flies");
        Keys(I, R, Key2, F, Enter);
        Check(_game.Desk.History.Last().Result == ScienceResult.FetchSent, "Request flagged segment by radio");
        Flight.Step();
        Check(_game.Desk.History.Last().Result == ScienceResult.Preserved, "Receive protected segment");
        await ReviewPair("science-archive");
        Keys(Escape, Escape, I, R, Key3, Down, Down, Right);
        var manual = _game.Desk.Fit;
        Keys(M, B);
        Check(manual != null && _game.Desk.Fit == manual && _game.Desk.Assisted && _game.Desk.Blink,
            "Compare the same measured point by hand and with automatic selection");
        Keys(B);
        await ReviewPair("science-comparison");
        Keys(R, Down, Down, Right, Enter);
        Check(_game.Desk.Selected?.Status == ScienceResult.Late, "Show missed deadline");
        Flight.Step();
        Check(_game.Desk.History.Last().Result == ScienceResult.Late, "Receive rejection");
        await ReviewPair("science-late");
        Keys(Escape, Escape);
        Keys(I, Down, Down, Down, Down, Down, Down, Enter);
        _game.UpdateFrame(0);
        Check(_game.Article == "jupiter" && _game.View.ScopeTargets.Any(t => t.Id.StartsWith("sat/jupiter-")),
            "Resolve the Jovian system in one field");
        Keys(Tab, T);
        long start = Flight.Tick;
        _game.UpdateFrame(.1);
        Check(_game.ScopeLive && _game.ScopeCentered && Flight.Tick > start && _game.Article != "jupiter",
            "Select a satellite in the image and track it while the ship moves");
        Keys(T);
        using var zoom = new InputEventMouseButton { ButtonIndex = MouseButton.WheelUp, Position = new(640, 360) };
        for (int i = 0; i < 17; i++)
        {
            zoom.Pressed = true;
            GetViewport().PushInput(zoom, true);
            zoom.Pressed = false;
            GetViewport().PushInput(zoom, true);
        }
        _game.UpdateFrame(0);
        await ReviewPair("science-tracking");
        Keys(Escape, Escape);
    }

    private void CheckFreeFlightClocks()
    {
        var longFlight = new FlightSession(Main.LoadScenario(), HullType.Gemini);
        longFlight.Advance((125 * 3600 + 20 * 60 + 10) * longFlight.Rate);
        Check(SessionPanel.ElapsedFlight(longFlight) == "125h20'10\"", "Show total hours across days");
        Keys(F4, M, A, Tab, Right, Insert, H);
        Check(_game.TraceVisible && _game.Stops.Count == 2 && _game.Stops[0].Edits.Single().Start == 25,
            "Edit a burn, append a stop and inspect the trace");
        Keys(H, Escape, Escape);
        Check(Flight.Attached == EarthStations.Home && Flight.ReturnPort == null && Flight.Tick == 0,
            "Discard itinerary without changing the flight");
        Keys(U);
        Until(() => Flight.FreeFlight);
        var freeShip = Flight.Ship;
        Send(D, true, ctrl: true); Send(D, false);
        Check(_game.Page == Screen.Ports && _game.Ports.Length == 14, "Find Atlas ports without a route");
        Keys(Down, C, Enter);
        Check(_game.Notice == "PORT_CLOSED" && Flight.FreeFlight, "Deny closed port");
        Keys(C, Down, O, Enter);
        Check(_game.Notice == "PORT_OCCUPIED" && Flight.FreeFlight, "Deny occupied port");
        Keys(Up, Enter, Key2);
        Check(_game.Camera == 2 && Flight.Reserved == new Berth(EarthStations.A, 2) &&
            Flight.Ship == freeShip && !Flight.Automatic, "Reserve D02 without moving the ship");
        Keys(Key1);
        Send(R, true, ctrl: true); Send(R, false);
        Check(Flight.FreeFlight && Flight.Reserved == null && Flight.Ship == freeShip, "Cancel local clearance");
        Check(SessionPanel.ElapsedFlight(Flight) == "0h00'06\"", "Count the six seconds of release");
        ulong now = 0;
        _game.UpdateFrame(0, now);
        var shuttle = _game.FindChild("Shuttle_D03", true, false) as Node3D;
        Check(shuttle is { Visible: true } && Flight.TrafficAt(new(EarthStations.A, 3))?.Phase == TrafficPhase.Arriving,
            "Show the service craft on the D03 axis");
        foreach (int speed in new[] { 1, 10, 100 })
        {
            if (speed > 1) Keys(X);
            long start = Flight.Tick;
            var date = Flight.StoryTime;
            double played = Flight.PlaySeconds;
            // The renderer reports only 1/8 s even when a frame takes half a second.
            for (int i = 0; i < 25; i++) _game.UpdateFrame(.125, now += 500_000);
            Check(_game.Speed == speed && Flight.FreeFlight && Flight.Tick - start == 12.5 * speed * Flight.Rate &&
                Flight.StoryTime == date.AddSeconds(12.5 * speed), $"Advance both flight readouts at ×{speed}");
            Check(Flight.PlaySeconds - played == 12.5, $"Keep real play time in the save at ×{speed}");
        }
        Check(SessionPanel.ElapsedFlight(Flight) == "0h23'13\"", "Show elapsed simulation time after release and all three intervals");
        long tick = Flight.Tick;
        double active = Flight.PlaySeconds;
        Keys(Space);
        _game.UpdateFrame(.125, now += 2_000_000);
        Keys(Space, F10);
        _game.UpdateFrame(.125, now += 3_000_000);
        Keys(Escape);
        _game.UpdateFrame(0, now);
        Check(Flight.Tick == tick && Flight.PlaySeconds == active, "Exclude pauses and menus from both clocks");
        Keys(X);
        _game.UpdateFrame(.02);
        for (int i = 0; i < 3; i++) _game.UpdateFrame(0);
        Check(Flight.Tick == tick + 20 * Flight.Rate, "Carry the remaining ×1000 free-flight ticks across frames");
    }

    private void CheckDescent()
    {
        void Before(int seconds)
        {
            long left = seconds * Flight.Rate + 1;
            while (Flight.UntilTouchdown > left)
                Check(Flight.Advance(Flight.UntilTouchdown - left) > 0, "Seek along the approved descent");
        }

        int edge = LandingSite.Extent / LandingSite.Cell;
        var (atEdge, along) = LandingSite.Coordinates(edge, -1);
        Check(atEdge == LandingSite.Extent && along == -LandingSite.Cell, "Keep the original walking grid");
        var (outer, spacing) = LandingSite.Coordinates(edge + LandingSite.Outer, 1);
        Check(outer == 64000 && spacing > 250, "Expand both axes away from the landing site");
        foreach (bool mars in new[] { false, true })
        {
            string id = mars ? World.Mars : World.Moon;
            Check(LandingSite.Vertex(id, atEdge, 0) == LandingSite.Height(id, atEdge, 0),
                "Match the walking mesh at the site boundary");
            Check(LandingSite.Height(id, 0, 0) == 0, "Keep the landing pad at the origin");
        }
        Keys(Key4, X);
        Check(_game.Speed == 100, "Accelerate early descent");
        Before(240);
        _game.UpdateFrame(.25);
        Check(Flight.UntilTouchdown == 240 * Flight.Rate && _game.Speed == 10, "Respect braking boundary");
        var camera = GetViewport().GetCamera3D();
        Check(camera.Fov == 50 && _game.Camera == 4, "Keep chase lens during braking");
        Before(68);
        _game.UpdateFrame(0);
        var pose = camera.Basis;
        Check(Flight.SurfaceHeight > 500, "Above the former camera cut");
        _game.UpdateFrame(.2);
        Check(Flight.SurfaceHeight < 500 && camera.Fov == 50 && pose.Z.Dot(camera.Basis.Z) > .99f,
            "Same chase view below 500 metres");
        Keys(Key3);
        _game.UpdateFrame(0);
        Check(_game.View.ViewedStation == World.Moon, "Station camera remains at the station");
        Keys(Key4);
        Before(15);
        _game.UpdateFrame(.25);
        Check(Flight.UntilTouchdown == 15 * Flight.Rate && _game.Speed == 1, "Enter real time at touchdown minus 15");
        Keys(X);
        Check(_game.Speed == 1, "Cannot skip contact by increasing the clock");
        var other = new FlightSession(Main.LoadScenario(), HullType.Polaris);
        Check(other.Configure(120, 100, true) && other.Select(new(World.Mars, 1)) && other.Release(true),
            "Set up Mars descent");
        while (!other.Review) Check(other.Advance(100000000) > 0, "Reach Mars");
        Check(other.SurfaceFlight(), "Land Polaris on Mars");
        while (other.Landing)
        {
            Check(other.Advance(other.UntilEvent) > 0, "Finish Mars descent arc");
            _game.View.Render(other, 4);
            Check(camera.Fov == 50 && _game.View.Project(other.Ship.Position) is { } p &&
                p.DistanceTo(new(640, 360)) < .01f, "Keep Polaris centered through Mars touchdown");
            _game.View.Render(other, 3);
            Check(_game.View.ViewedStation == World.Mars, "Keep the station over Mars throughout descent");
        }
        Keys(Key3);
        _game.UpdateFrame(0);
    }

    private async Task CheckManualFlight()
    {
        Check(_game.Operations().Count(a => (a.Id is "pilot.stop" or "pilot.damping") && !a.Primary) == 2,
            "Keep both stabilization commands in Operations");
        if (Graphics)
        {
            await Click(1240, 690);
            await Click(950, 690);
            Check(_game.Running && !Flight.FlightAssist && !Flight.Stabilizing, "No stabilization hit areas over telemetry");
        }
        Keys(X, B);
        Check(_game.Speed == 1 && Flight.Stabilizing && Flight.Motion.Station == World.Moon, "Stop in the lunar frame");
        Until(() => !Flight.Stabilizing);
        Send(B, true, shift: true);
        Send(B, true, shift: true, echo: true);
        Send(B, false);
        Check(Flight.FlightAssist && !Flight.Automatic, "Toggle manual assistance once");
        Send(Up, true);
        _game.UpdateFrame(.2);
        Send(Up, false);
        _game.UpdateFrame(.05);
        Check(Flight.LastCommand.Torque.X < 0, "Counter pitch after key release");
        _game.UpdateFrame(.25);
        Check(Flight.Motion.AngularRate.Length < 1e-6, "Match station rotation");
        if (Graphics) await Operate(B, "pilot.damping");
        else { Send(B, true, shift: true); Send(B, false); }
        Check(!Flight.FlightAssist, "Return to manual flight");
        Send(W, true);
        _game.UpdateFrame(.1);
        Send(W, false);
        Send(S, true);
        _game.UpdateFrame(.2);
        Check(Flight.ReverseHeld && Math.Abs(Flight.Motion.Velocity.Z) < .00001, "Stop before reversing");
        Send(S, false);
        Send(S, true);
        _game.UpdateFrame(.05);
        Check(!Flight.ReverseHeld && Flight.Motion.Velocity.Z > .01, "Second press between frames");
        Send(S, false);
        Send(W, true);
        _game.UpdateFrame(.2);
        Check(Flight.ForwardHeld && !Flight.ReverseHeld && Math.Abs(Flight.Motion.Velocity.Z) < .00001, "Stop before moving forward");
        Send(W, true, echo: true);
        _game.UpdateFrame(.1);
        Check(Flight.ForwardHeld, "Key repeat cannot release the zero-speed hold");
        Send(W, false);
        Send(W, true);
        _game.UpdateFrame(.05);
        Check(!Flight.ForwardHeld && Flight.Motion.Velocity.Z < -.01, "Second forward press between frames");
        Send(W, false);
        await Operate(B, "pilot.stop");
        Until(() => !Flight.Stabilizing);
        Check(Flight.Motion.Velocity.Length < .00001 && _game.Running, "Brake through operations and keep the clock running");
    }
}
