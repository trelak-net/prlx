// SPDX-License-Identifier: MIT
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Prlx.Game;

internal sealed record InputAction(string Id, string[] Keys, string[] InContexts, string Trigger, bool WithPrecision = false);
internal sealed record KeyboardRules(Dictionary<string, string> Equivalent, string[] ModifierOrder,
    string[] Reserved, string[] TextContexts, string[] PrecisionContexts, string PrecisionModifier, int MaxSearchLength);
internal sealed record ControlSpec(int SchemaVersion, string ProfileId, string[] Contexts, Dictionary<string, string[]> Groups,
    KeyboardRules Keyboard, InputAction[] Actions, string[] HudOrder)
{
    internal static ControlSpec Load()
    {
        using var stream = typeof(ControlSpec).Assembly.GetManifestResourceStream("input.v1.json")!;
        return JsonSerializer.Deserialize<ControlSpec>(stream, JsonSerializerOptions.Web)!;
    }
}

// Store only explicit choices. An empty array unbinds an action across upgrades.
internal sealed record InputProfile(int SchemaVersion, Dictionary<string, Dictionary<string, string[]>> Devices)
{
    public InputProfile With(string id, string[]? keys)
    {
        var keyboard = new Dictionary<string, string[]>(Devices.GetValueOrDefault("keyboard") ?? []);
        if (keys == null) keyboard.Remove(id);
        else keyboard[id] = keys;
        return new(1, new(Devices) { ["keyboard"] = keyboard });
    }

    public static InputProfile Read(string path)
    {
        if (!File.Exists(path)) return new(1, []);
        var data = JsonSerializer.Deserialize<InputProfile>(File.ReadAllText(path), JsonSerializerOptions.Web);
        if (data is not { SchemaVersion: 1, Devices: not null } ||
            data.Devices.Values.Any(device => device == null || device.Values.Any(keys => keys == null || keys.Any(string.IsNullOrEmpty))))
            throw new InvalidDataException("Invalid input profile.");
        return data;
    }

    public void Save(string path)
    {
        string temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(this, JsonSerializerOptions.Web));
        File.Move(temporary, path, true);
    }
}

internal sealed class ControlMap
{
    internal static readonly ControlSpec Default = ControlSpec.Load();
    private readonly Dictionary<(string Context, string Chord), InputAction> _map = [];
    private readonly Dictionary<string, HashSet<string>> _contexts = [];
    private readonly Dictionary<string, string[]> _bindings = [];
    public readonly List<(string Id, string Other)> Conflicts = [];
    public readonly ControlSpec Spec;
    public readonly InputProfile Profile;
    public int Count => _map.Count;
    public InputAction? Find(string context, string chord) => _map.GetValueOrDefault((context, chord));
    public string[] Keys(string id) => _bindings[id];
    public bool Applies(string id, string context) => _contexts[id].Contains(context);
    public IEnumerable<string> Contexts(string id) => _contexts[id];
    private static readonly Regex KeyName = new(@"^(Key[A-Z]|Digit[0-9]|F([1-9]|1[0-2])|Shift|Enter|Escape|Space|Tab|Arrow(Up|Down|Left|Right)|Home|End|PageUp|PageDown|Backspace|Delete|Insert|Comma|Period|Slash|Semicolon|Quote|Backquote|BracketLeft|BracketRight|Backslash|Minus|Equal)$");
    private static readonly Regex Printable = new("^(Key|Digit|Space|Comma|Period|Slash|Semicolon|Quote|Backquote|Bracket|Backslash|Minus|Equal)");

    public string Normalize(string raw)
    {
        string[] parts = raw.Split('+');
        var rules = Spec.Keyboard;
        var key = rules.Equivalent.GetValueOrDefault(parts[^1], parts[^1]);
        var mods = parts[..^1];
        if (!KeyName.IsMatch(key) || mods.Any(m => m == key || !rules.ModifierOrder.Contains(m)) || mods.Distinct().Count() != mods.Length)
            throw new InvalidDataException("Invalid chord " + raw);
        if (rules.Reserved.Contains(key) || (key == "F4" && mods.Contains("Alt")))
            throw new InvalidDataException("Reserved key " + raw);
        return string.Join('+', rules.ModifierOrder.Where(mods.Contains).Append(key));
    }

    private HashSet<string> Expand(string[] names, HashSet<string>? path = null)
    {
        path ??= [];
        HashSet<string> result = [];
        foreach (var name in names)
        {
            if (!name.StartsWith('@'))
            {
                if (!Spec.Contexts.Contains(name)) throw new InvalidDataException("Unknown context " + name);
                result.Add(name);
                continue;
            }
            if (!path.Add(name) || !Spec.Groups.TryGetValue(name[1..], out var members))
                throw new InvalidDataException("Invalid group " + name);
            result.UnionWith(Expand(members, path));
            path.Remove(name);
        }
        return result;
    }

    public ControlMap(InputProfile? profile = null, ControlSpec? spec = null)
    {
        Spec = spec ?? Default;
        Profile = profile ?? new(1, []);
        if (Spec.SchemaVersion != 1 || Spec.Contexts.Distinct().Count() != Spec.Contexts.Length)
            throw new InvalidDataException("Invalid input specification.");
        foreach (string group in Spec.Groups.Keys) Expand(["@" + group]);
        var text = Expand(Spec.Keyboard.TextContexts);
        var precision = Expand(Spec.Keyboard.PrecisionContexts);
        var user = Profile.Devices.GetValueOrDefault("keyboard") ?? [];
        // Migrate explicit bindings first. A new default never displaces a player's command.
        foreach (var a in Spec.Actions.OrderByDescending(a => user.ContainsKey(a.Id)))
        {
            if (!Regex.IsMatch(a.Id, @"^[a-z][a-z0-9_]*(\.[a-z][a-z0-9_]*)+$") ||
                a.Trigger is not ("press" or "hold" or "repeat") || a.InContexts.Length == 0 ||
                !_contexts.TryAdd(a.Id, Expand(a.InContexts)))
                throw new InvalidDataException("Invalid action " + a.Id);
            var active = new List<string>();
            foreach (string raw in user.GetValueOrDefault(a.Id, a.Keys))
            {
                string key = Normalize(raw);
                var slots = new List<(string Context, string Chord)>();
                foreach (string context in _contexts[a.Id])
                {
                    if (text.Contains(context) && Printable.IsMatch(key.Split('+')[^1]))
                        throw new InvalidDataException("Text input conflict " + a.Id);
                    slots.Add((context, key));
                    if (a.WithPrecision && precision.Contains(context) && !key.StartsWith("Shift+") && !key.Contains('+') && key != "Shift")
                        slots.Add((context, Spec.Keyboard.PrecisionModifier + "+" + key));
                }
                var busy = slots.FirstOrDefault(_map.ContainsKey);
                if (busy.Context != null)
                {
                    var existing = _map[busy].Id;
                    if (!user.ContainsKey(a.Id) && user.ContainsKey(existing))
                    {
                        Conflicts.Add((a.Id, existing));
                        continue;
                    }
                    throw new InvalidDataException($"Collision in {busy.Context} on {busy.Chord} between {existing} and {a.Id}.");
                }
                foreach (var slot in slots) _map.Add(slot, a);
                active.Add(key);
            }
            _bindings.Add(a.Id, [.. active]);
        }
    }

    public ControlMap Edit(string id, string[]? keys)
    {
        var candidate = new ControlMap(Profile.With(id, keys), Spec);
        if (candidate.Conflicts.Any(c => !Conflicts.Contains(c)))
            throw new InvalidDataException("The binding conflicts with another command.");
        return candidate;
    }
}

// Keep physical key ownership until release, even if a panel takes focus.
internal sealed class InputOwner
{
    private readonly Dictionary<string, InputAction?> _down = [];
    public bool Held(string id) => _down.Values.Any(a => a is { Trigger: "hold" } && a.Id == id);
    public void Release(string code) => _down.Remove(code);
    public void Blur() => _down.Clear();
    public void Suspend()
    {
        foreach (string key in _down.Keys) _down[key] = null;
    }

    public bool Accept(string code, InputAction? action, bool echo, bool axesEnabled)
    {
        if (echo) return action?.Trigger == "repeat" && _down.GetValueOrDefault(code) == action;
        if (action?.Trigger == "hold" && !axesEnabled) action = null;
        return _down.TryAdd(code, action) && action != null;
    }
}
