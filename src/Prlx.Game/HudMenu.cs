// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

internal partial class SessionPanel
{
    private enum Group { Mission, Navigation, Operations, Information, Cameras, Time, Menu }

    // Coordinates use the existing 1280 × 720 canvas. Godot scales the complete canvas once.
    private const float IconX = 32, CaptionX = 56;
    private static readonly float[] IconY = [36, 81.333f, 116, 150.667f, 185.333f, 220, 265.333f];
    private readonly Dictionary<Group, (Texture2D Shape, Texture2D Outline)> _icons = [];
    private readonly List<(Rect2 Area, HudAction Action)> _rows = [], _hints = [];
    private Group? _open, _focus;
    private Vector2 _pointer = new(-1, -1);
    private HudAction? _selectedRow;
    private bool _keyboard, _showingTask;

    private void LoadHudIcons()
    {
        if (!Scene.Controls.Spec.HudOrder.SequenceEqual(Enum.GetNames<Group>().Select(n => n.ToLowerInvariant())))
            throw new InvalidDataException("HUD order differs from control profile.");
        TextureFilter = TextureFilterEnum.LinearWithMipmaps;
        foreach (Group group in Enum.GetValues<Group>())
        {
            string file = "hud." + group.ToString().ToLowerInvariant() + ".svg";
            using var stream = typeof(SessionPanel).Assembly.GetManifestResourceStream(file)
                ?? throw new InvalidDataException($"Missing HUD icon {file}.");
            using var reader = new StreamReader(stream);
            string svg = reader.ReadToEnd();
            // The supplied artwork uses a shared 24-unit view box and a 1.75-unit stroke.
            _icons[group] = (Raster(svg), Raster(svg.Replace("stroke-width=\"1.75\"", "stroke-width=\"3.75\"")));
        }

        static ImageTexture Raster(string svg)
        {
            using var image = new Image();
            if (image.LoadSvgFromString(svg, 2) != Error.Ok) throw new InvalidDataException("Invalid HUD icon.");
            image.GenerateMipmaps();
            return ImageTexture.CreateFromImage(image);
        }
    }

    private static Group? IconAt(Vector2 point)
    {
        if (Math.Abs(point.X - IconX) > 15) return null;
        for (int i = 0; i < IconY.Length; i++)
            if (Math.Abs(point.Y - IconY[i]) <= 15) return (Group)i;
        return null;
    }

    internal void ResetHudInput()
    {
        ClearButtons();
        _focus = _open = null;
        _selectedRow = null;
        _keyboard = false;
        _pointer = new(-1, -1);
    }

    internal string? HudContext => _open != null ? "list" : _focus != null ? "hud" : null;

    internal void ClearButtons()
    {
        _buttons.Clear();
        _rows.Clear();
        _hints.Clear();
    }

    internal void HoverHud(Vector2 point) => _pointer = point;

    private void CloseGroup(bool keyboard)
    {
        _focus = keyboard ? _open : null;
        _keyboard = keyboard;
        _open = null;
        _selectedRow = null;
        _rows.Clear();
    }

    private void SelectGroup(Group group, bool keyboard)
    {
        if (_open == group) { CloseGroup(keyboard); return; }
        if (group == Group.Information || group == Group.Navigation && Scene.CanOpenNavigation)
        {
            ResetHudInput();
            Scene.Dispatch(group == Group.Information ? "info.toggle" : "nav.toggle");
            return;
        }
        _rows.Clear();
        _keyboard = keyboard;
        _open = _focus = group;
        _selectedRow = GroupActions(group).Select(a => (HudAction?)a).FirstOrDefault();
    }

    private void Invoke(HudAction action)
    {
        if (_open.HasValue ? !GroupActions(_open.Value).Contains(action) :
            !PrimaryActions().Contains(action) && !Scene.Operations().Contains(action)) return;
        ResetHudInput();
        if (action.Operation != null) Scene.RunOperation(action);
        else Scene.Dispatch(action.Id);
    }

    internal bool ClickHud(Vector2 point)
    {
        HoverHud(point);
        if (IconAt(point) is { } icon) SelectGroup(icon, false);
        else if (_open != null || _focus != null)
        {
            int row = _rows.FindIndex(item => item.Area.HasPoint(point));
            if (row >= 0) Invoke(_rows[row].Action);
            else ResetHudInput();
        }
        else
        {
            int index = _hints.FindIndex(item => item.Area.HasPoint(point));
            if (index < 0) return false;
            Invoke(_hints[index].Action);
        }
        return true;
    }

    internal void HandleHud(string id)
    {
        _keyboard = true;
        if (id is "hud.next" or "hud.previous")
        {
            int move = id == "hud.next" ? 1 : -1;
            int current = (int)(_open ?? _focus ?? (move == 1 ? Group.Menu : Group.Mission));
            CloseGroup(true);
            _focus = (Group)((current + move + IconY.Length) % IconY.Length);
        }
        else if (id is "ui.back" or "hud.collapse") CloseGroup(true);
        else if (id is "ui.previous" or "ui.next")
        {
            int move = id == "ui.next" ? 1 : -1;
            if (_open == null) _focus = (Group)(((int)_focus!.Value + move + IconY.Length) % IconY.Length);
            else
            {
                var actions = GroupActions(_open.Value).ToArray();
                if (actions.Length == 0) return;
                int index = Array.FindIndex(actions, a => a == _selectedRow);
                if (index < 0 && move < 0) index = 0;
                _selectedRow = actions[(index + move + actions.Length) % actions.Length];
            }
        }
        else if (id is "ui.activate" or "hud.expand")
        {
            if (_open == null && _focus is { } group) SelectGroup(group, true);
            else if (_selectedRow is { } selected) Invoke(selected);
        }
    }

    private string Shortcut(string id) => Scene.Shortcut(id);
    private string ActionLabel(HudAction action) => T(action.Label) + (action.Id == "orbit.apply" ?
        $" {Scene.Proposed - Flight.OrbitOffsetKm:+#;-#;0} km" : "");

    private IEnumerable<HudAction> GroupActions(Group group)
    {
        switch (group)
        {
            case Group.Operations:
                foreach (var action in Scene.Operations()) yield return action;
                break;
            case Group.Cameras:
                for (int n = 1; n <= 5; n++)
                    yield return new("camera.view_" + n, Flight.Orbiting && n == 3 ? "ORBIT_CAM" : "CAM" + n);
                if (Flight.Profile != null) yield return new("camera.mount", "KEY_CAMERA_MOUNT");
                yield return new("camera.destination", "KEY_CAMERA_DESTINATION");
                yield return new("camera.atlas", "KEY_CAMERA_ATLAS");
                break;
            case Group.Time:
                if (!Flight.Failed && !Flight.EndOfData)
                {
                    yield return new("clock.pause", Scene.Paused ? "RESUME" : "HALT");
                    if (Scene.CanChangeSpeed)
                    {
                        yield return new("clock.slower", "SLOWER");
                        yield return new("clock.faster", "FASTER");
                    }
                }
                break;
            case Group.Menu:
                yield return new("ui.help", "HELP");
                yield return new("ui.menu", "GAME_MENU");
                break;
        }
    }

    private bool HasTask => Flight.Control != Activity.Cabin;

    private void HudMenu()
    {
        if (_showingTask && !HasTask && _open == Group.Mission) CloseGroup(false);
        _showingTask = HasTask;
        Group? active = _open ?? _focus ?? IconAt(_pointer);
        foreach (var (group, icon) in _icons)
        {
            float y = IconY[(int)group];
            bool highlight = active == group;
            Rect2 area = new(IconX - 9.333f, y - 9.333f, 18.667f, 18.667f);
            DrawTextureRect(icon.Outline, area, false, Shadow);
            DrawTextureRect(icon.Shape, area, false, highlight || group == Group.Mission && HasTask ? Accent : Snow);
            if (!highlight) continue;
            Line(14, y - 7, 14, y + 7, Shadow, 4);
            Line(14, y - 6, 14, y + 6, Accent, 2);
        }

        if (HasTask) Mission();
        if (active == null) return;
        Group g = active.Value;
        if (g == Group.Mission)
        {
            if (!HasTask && _open == g) LabelAt(CaptionX, IconY[0] + 5, T("NO_MISSION"), Snow);
            return;
        }
        string name = T(g switch
        {
            Group.Navigation => "NAV",
            Group.Operations => "OPERATIONS",
            Group.Information => "INFO",
            Group.Cameras => "VIEWS",
            Group.Time => "HUD_TIME",
            _ => "HUD_MENU"
        });
        string shortcut = g switch { Group.Navigation when Scene.CanOpenNavigation => Shortcut("nav.toggle"), Group.Information => Shortcut("info.toggle"), _ => "" };
        HudAction[] actions = _open.HasValue ? GroupActions(g).ToArray() : [];
        float titleY = Math.Min(IconY[(int)g] + 5, 490 - 26 * actions.Length);
        float end = LabelAt(CaptionX, titleY, name, _open == g ? Accent : Snow);
        if (shortcut != "") Mono(end + 10, titleY, shortcut, Accent);
        if (_open == null) return;
        if (actions.Length == 0) LabelAt(CaptionX, titleY + 26, T("UNAVAILABLE"), Muted);
        else if (_keyboard && _selectedRow is { } selectedAction && !actions.Contains(selectedAction))
            LabelAt(CaptionX, titleY + 26 * (actions.Length + 1), T("TARGET_MISSING"), Amber);
        if (g == Group.Time)
        {
            float y = titleY + 26 * (Math.Max(1, actions.Length) + 1);
            Mono(CaptionX, y, "T+ " + Clock(Flight.Seconds), Muted);
            LabelAt(CaptionX, y + 24, T(Flight.FarSide ? "CENTAURI" : "SOL") + " / " + (Flight.Profile == null ? FlightSession.VehicleId : Flight.Hull.ToString()).ToUpperInvariant(), Muted);
            if (Flight.Affiliation != PlayerAffiliation.Legacy)
                LabelAt(CaptionX, y + 48, AffiliationName(Flight.Affiliation), Muted);
        }

        float right = CaptionX + Math.Max(212, actions.Select(a => Width(ActionLabel(a)) + Width(Shortcut(a.Id), Digits) + 52).DefaultIfEmpty().Max());
        for (int i = 0; i < actions.Length; i++)
        {
            var action = actions[i];
            float y = titleY + 26 * (i + 1);
            Rect2 area = new(CaptionX - 4, y - 17, right - CaptionX + 8, 26);
            _rows.Add((area, action));
            bool current = g == Group.Cameras && action.Id == (Scene.Camera switch { 7 => "camera.atlas", 8 => "camera.mount", _ => "camera.view_" + Scene.Camera });
            bool selected = _keyboard ? _selectedRow == action : area.HasPoint(_pointer);
            if (current)
            {
                foreach (float w in new[] { 4f, 2f })
                    DrawPolyline([new(CaptionX, y - 5), new(CaptionX + 4, y - 1), new(CaptionX + 11, y - 10)],
                        w == 4 ? Shadow : Accent, w, true);
            }
            float last = LabelAt(CaptionX + 19, y, ActionLabel(action), current || selected ? Accent : Snow);
            if (selected) Line(CaptionX + 19, y + 4, last, y + 4, Accent);
            Mono(right, y, Shortcut(action.Id), current || selected ? Accent : Muted, rightAlign: true);
        }
    }

    private void Mission()
    {
        bool walking = Flight.Control == Activity.Walk;
        string name = T("MISSION") + " / " + (walking ? T("SURFACE_TASK") + " · " + NameOf(Flight.Target.StationId) : T("NOZZLE"));
        string goal = T(Flight.Returning ? "RETURN_SHIP" : walking ? "COLLECT_SAMPLE" : "CHECK_NOZZLE");
        if (Flight.Equipment is { } device)
        {
            name = T("MISSION") + " / " + device.Name;
            goal = T(SessionScene.WorkLabel(Flight.Work));
        }
        if (Flight.Lock != LockStep.Outside)
        {
            name = T("SUIT") + " / " + T("HATCH");
            goal = T("LOCK_" + Flight.Lock.ToString().ToUpperInvariant());
        }
        bool expanded = _open == Group.Mission;
        float width = expanded ? 1150 : 384;
        Caption(CaptionX, 32, name, Accent, width);
        LabelAt(CaptionX, 50, Fit(goal, width), Snow);
        if (expanded && !Flight.Returning)
        {
            float end = Caption(CaptionX, 78, T("NEXT"), Muted);
            LabelAt(end + 15, 78, T("RETURN_SHIP"), Snow);
        }
    }
}
