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
    private readonly HashSet<Key> _steeringKeys = [];
    private Group? _open, _focus;
    private Vector2 _pointer = new(-1, -1);
    private int _row = -1;
    private bool _keyboard, _showingTask;

    private void LoadHudIcons()
    {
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
        _buttons.Clear();
        _rows.Clear();
        _hints.Clear();
        _focus = _open = null;
        _row = -1;
        _keyboard = false;
        _pointer = new(-1, -1);
    }

    internal void HoverHud(Vector2 point)
    {
        _pointer = point;
        _keyboard = false;
        _focus = IconAt(point);
        _row = _rows.FindIndex(row => row.Area.HasPoint(point));
    }

    private void CloseGroup(bool keyboard)
    {
        _focus = keyboard ? _open : IconAt(_pointer);
        _keyboard = keyboard;
        _open = null;
        _row = -1;
        _rows.Clear();
    }

    private void SelectGroup(Group group, bool keyboard)
    {
        if (_open == group)
        {
            CloseGroup(keyboard);
            return;
        }
        _rows.Clear();
        _keyboard = keyboard;
        _open = _focus = group;
        _row = keyboard ? 0 : -1;
        if (group == Group.Navigation && Scene.CanOpenNavigation) Scene.Press(Key.F4);
        if (group == Group.Information) Scene.Press(Key.I);
    }

    private void Invoke(HudAction action)
    {
        // A live flight can change phase between drawing a row and accepting the click.
        if (_open.HasValue ? !GroupActions(_open.Value).Contains(action) :
            !PrimaryActions().Contains(action) && !Scene.Operations().Contains(action)) return;
        ResetHudInput();
        Scene.Press(action.Key);
    }

    internal bool ClickHud(Vector2 point)
    {
        HoverHud(point);
        if (_focus is { } icon) SelectGroup(icon, false);
        else if (_open != null)
        {
            if (_row >= 0) Invoke(_rows[_row].Action);
            else CloseGroup(false);
        }
        else
        {
            int index = _hints.FindIndex(item => item.Area.HasPoint(point));
            if (index < 0) return false;
            Invoke(_hints[index].Action);
        }
        return true;
    }

    internal void ReleaseHudKey(Key key) => _steeringKeys.Remove(key);

    internal bool HandleHudKey(Key key, bool shift)
    {
        if (key == Key.Tab)
        {
            int move = shift ? -1 : 1;
            int current = (int)(_open ?? _focus ?? (shift ? Group.Mission : Group.Menu));
            CloseGroup(true);
            _focus = (Group)((current + move + IconY.Length) % IconY.Length);
            return true;
        }
        if (_open == null && (!_keyboard || _focus == null)) return false;
        if (key == Key.Escape)
        {
            CloseGroup(true);
            return true;
        }
        if (key is Key.Up or Key.Down or Key.Left or Key.Right)
        {
            _steeringKeys.Add(key);
            _keyboard = true;
            if (key == Key.Left && _open != null) CloseGroup(true);
            else if (key == Key.Right && _open == null && _focus is { } focus) SelectGroup(focus, true);
            else if (key is Key.Up or Key.Down)
            {
                int move = key == Key.Down ? 1 : -1;
                if (_open == null)
                    _focus = (Group)(((int)_focus!.Value + move + IconY.Length) % IconY.Length);
                else if (_rows.Count > 0)
                    _row = _row < 0 ? (move > 0 ? 0 : _rows.Count - 1) : (_row + move + _rows.Count) % _rows.Count;
            }
            return true;
        }
        if (key == Key.Enter)
        {
            if (_open != null && _row >= 0 && _row < _rows.Count) Invoke(_rows[_row].Action);
            else if ((_open ?? _focus) is { } group) SelectGroup(group, true);
            return true;
        }
        return false;
    }

    // Godot polls the flight axes independently of handled UI events. Only suppress a
    // direction pressed for keyboard navigation, until that particular key is released.
    internal Command ExcludeHudKeys(Command pilot)
    {
        if (_steeringKeys.Count == 0) return pilot;
        _steeringKeys.RemoveWhere(key => !Input.IsPhysicalKeyPressed(key));
        Vec3 torque = pilot.Torque;
        if (_steeringKeys.Contains(torque.X > 0 ? Key.Up : Key.Down)) torque = torque with { X = 0 };
        if (_steeringKeys.Contains(torque.Y > 0 ? Key.Left : Key.Right)) torque = torque with { Y = 0 };
        return pilot with { Torque = torque };
    }

    private IEnumerable<HudAction> GroupActions(Group group)
    {
        switch (group)
        {
            case Group.Operations:
                foreach (var action in Scene.Operations()) yield return action;
                break;
            case Group.Cameras:
                for (int n = 1; n <= 5; n++)
                    yield return new(Key.Key1 + (n - 1), Flight.Orbiting && n == 3 ? "ORBIT_CAM" : "CAM" + n);
                break;
            case Group.Time:
                if (!Flight.Failed && !Flight.EndOfData && !Flight.Review)
                {
                    yield return new(Key.Space, Scene.Paused ? "RESUME" : "HALT");
                    if (Flight.Control == Activity.Cabin)
                    {
                        yield return new(Key.Z, "SLOWER");
                        yield return new(Key.X, "FASTER");
                    }
                }
                break;
            case Group.Menu:
                yield return new(Key.F1, "HELP");
                yield return new(Key.F10, "GAME_MENU");
                break;
        }
    }

    private string Shortcut(Key key) => key switch
    {
        Key.Space => T("SPACE"),
        Key.Pageup => "PgUp",
        Key.Pagedown => "PgDn",
        >= Key.Key1 and <= Key.Key5 => (1 + key - Key.Key1).ToString(),
        _ => key.ToString()
    };

    private bool HasTask => Flight.Control != Activity.Cabin;

    private void HudMenu()
    {
        if (_showingTask && !HasTask && _open == Group.Mission) CloseGroup(false);
        _showingTask = HasTask;
        Group? active = _open ?? _focus;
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
        string shortcut = g switch { Group.Navigation => "F4", Group.Information => "I", _ => "" };
        HudAction[] actions = _open.HasValue ? GroupActions(g).ToArray() : [];
        float titleY = Math.Min(IconY[(int)g] + 5, 490 - 26 * actions.Length);
        float end = LabelAt(CaptionX, titleY, name, _open == g ? Accent : Snow);
        if (shortcut != "") Mono(end + 10, titleY, shortcut, Accent);
        if (_open == null) return;
        if (actions.Length == 0) LabelAt(CaptionX, titleY + 26, T("UNAVAILABLE"), Muted);
        if (g == Group.Time)
        {
            float y = titleY + 26 * (Math.Max(1, actions.Length) + 1);
            Mono(CaptionX, y, "T+ " + Clock(Flight.Seconds), Muted);
            LabelAt(CaptionX, y + 24, T(Flight.FarSide ? "CENTAURI" : "SOL") + " / " + (Flight.Profile == null ? FlightSession.VehicleId : Flight.Hull.ToString()).ToUpperInvariant(), Muted);
        }

        float right = CaptionX + Math.Max(212, actions.Select(a => Width(T(a.Label)) + Width(Shortcut(a.Key), Digits) + 52).DefaultIfEmpty().Max());
        for (int i = 0; i < actions.Length; i++)
        {
            var action = actions[i];
            float y = titleY + 26 * (i + 1);
            Rect2 area = new(CaptionX - 4, y - 17, right - CaptionX + 8, 26);
            _rows.Add((area, action));
            bool current = g == Group.Cameras && i + 1 == Scene.Camera;
            bool selected = _keyboard ? _row == i : area.HasPoint(_pointer);
            if (current)
            {
                foreach (float w in new[] { 4f, 2f })
                    DrawPolyline([new(CaptionX, y - 5), new(CaptionX + 4, y - 1), new(CaptionX + 11, y - 10)],
                        w == 4 ? Shadow : Accent, w, true);
            }
            float last = LabelAt(CaptionX + 19, y, T(action.Label), current || selected ? Accent : Snow);
            if (selected) Line(CaptionX + 19, y + 4, last, y + 4, Accent);
            Mono(right, y, Shortcut(action.Key), current || selected ? Accent : Muted, rightAlign: true);
        }
    }

    private void Mission()
    {
        bool walking = Flight.Control == Activity.Walk;
        string name = T("MISSION") + " / " + (walking ? T("SURFACE_TASK") + " · " + NameOf(Flight.Target.StationId) : T("NOZZLE"));
        string goal = T(Flight.Returning ? "RETURN_SHIP" : walking ? "COLLECT_SAMPLE" : "CHECK_NOZZLE");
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
