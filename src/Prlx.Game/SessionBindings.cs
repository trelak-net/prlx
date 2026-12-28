// SPDX-License-Identifier: MIT
using Godot;

namespace Prlx.Game;

public partial class SessionScene
{
    internal ControlMap Controls { get; private set; } = new();
    private readonly string _profile = ProjectSettings.GlobalizePath("user://controls.json");
    private bool _capturing, _append, _invalidProfile, _shiftCandidate;
    internal record BindingRow(string Context, string? Id);
    internal List<BindingRow> BindingRows { get; } = [];
    private readonly HashSet<string> _expandedContexts = [];
    internal string BindingId => BindingRows[Page == Screen.EditBinding ? _layers[^2].Choice : Choice].Id ?? "";

    private void BuildBindings()
    {
        BindingRows.Clear();
        foreach (var context in Controls.Spec.Contexts)
        {
            BindingRows.Add(new(context, null));
            if (!_expandedContexts.Contains(context)) continue;
            foreach (var action in Controls.Spec.Actions)
                if (!action.Id.StartsWith("hangar.ship_", StringComparison.Ordinal) && Controls.Applies(action.Id, context))
                    BindingRows.Add(new(context, action.Id));
        }
    }

    private void ToggleBinding()
    {
        var row = BindingRows[Choice];
        if (row.Id != null) { Open(Screen.EditBinding); return; }
        if (!_expandedContexts.Add(row.Context)) _expandedContexts.Remove(row.Context);
        BuildBindings();
    }
    internal bool Capturing => _capturing && Page == Screen.Bindings;
    internal string? BindingWarning => _invalidProfile ? "PROFILE_READ" : Controls.Conflicts.Count > 0 ? "PROFILE_CONFLICT" : null;

    private void LoadControls()
    {
        try { Controls = new(InputProfile.Read(_profile)); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            _invalidProfile = true;
            GD.PushWarning(ex.Message);
        }
    }

    internal void BeginCapture(bool append = false)
    {
        if (Page != Screen.Bindings) return;
        _append = append;
        _shiftCandidate = false;
        _capturing = true;
        Notice = null;
        SuspendInput();
    }

    internal void CancelCapture()
    {
        _capturing = _shiftCandidate = false;
        SuspendInput();
    }

    private void Capture(string chord)
    {
        if (chord == "Escape") { CancelCapture(); return; }
        string id = BindingId;
        SetBinding(_append ? [.. Controls.Keys(id), chord] : [chord]);
    }

    internal void SetBinding(string[]? keys)
    {
        if (Page != Screen.Bindings) return;
        CancelCapture();
        if (_invalidProfile) { Notice = "PROFILE_READ"; return; }
        try
        {
            var next = Controls.Edit(BindingId, keys);
            next.Profile.Save(_profile);
            Controls = next;
            Notice = "SAVED";
        }
        catch (InvalidDataException) { Notice = "PROFILE_INVALID"; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { Notice = "SAVE_ERROR"; GD.PushWarning(ex.Message); }
    }

    internal string Shortcut(string id, bool all = false)
    {
        string Label(string code)
        {
            if (code is "ArrowUp" or "ArrowDown" or "ArrowLeft" or "ArrowRight")
                return code switch { "ArrowUp" => "↑", "ArrowDown" => "↓", "ArrowLeft" => "←", _ => "→" };
            if (code == "Space") return Tr("SESSION_SPACE");
            if (code == "PageUp") return "PgUp";
            if (code == "PageDown") return "PgDn";
            if (code == "Escape") return "Esc";
            var position = Positions.FirstOrDefault(p => p.Value == code).Key;
            if (position == Key.None || (long)position > 127) return code;
            Key local = DisplayServer.GetName() == "headless" ? position : DisplayServer.KeyboardGetKeycodeFromPhysical(position);
            return OS.GetKeycodeString(local == Key.None ? position : local);
        }
        string[] keys = Controls.Keys(id);
        if (keys.Length == 0) return "—";
        return string.Join(" / ", keys.Take(all ? keys.Length : 1).Select(c => string.Join('+', c.Split('+').Select(Label))));
    }
}
