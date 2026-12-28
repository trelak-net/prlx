// SPDX-License-Identifier: MIT
using Godot;

namespace Prlx.Game;

internal partial class SessionPanel
{
    private string ContextName(string context) => T("CONTEXT_" + context.ToUpperInvariant());
    private string BindingName(string id) => T("KEY_" + id.Replace('.', '_').ToUpperInvariant());

    private void Interaction()
    {
        Panel(320, 170, 640, 380);
        Styled(374, 234, T("OPERATIONS"), TextRole.PanelTitle, White);
        for (int i = 0; i < Scene.Interactions.Length; i++)
        {
            int row = i;
            ButtonAt(376, 270 + i * 58, 528, ActionLabel(Scene.Interactions[i]),
                () => Scene.SelectRow(row, true), i == Scene.Choice);
        }
        ButtonAt(376, 464, 528, KeyLabel("ui.back", "BACK"), () => Scene.Dispatch("ui.back"));
    }

    private void BindingMenu()
    {
        Panel(240, 100, 800, 520);
        Styled(285, 164, BindingName(Scene.BindingId), TextRole.PanelTitle, White, 700);
        Text(285, 208, Scene.Shortcut(Scene.BindingId, true), 18, Aqua, true, 710);
        int i = 0;
        foreach (string option in Scene.Options)
        {
            int row = i++;
            ButtonAt(285, 246 + row * 56, 706, T(option), () => Scene.SelectRow(row, true), Scene.Choice == row);
        }
        Text(285, 572, MenuKeys, 17, Soft);
    }

    private void Bindings()
    {
        Panel(74, 34, 1132, 652);
        Styled(110, 93, T("BINDINGS"), TextRole.PanelTitle, White);
        var map = Scene.Controls;
        string selected = Scene.BindingId;
        if (Scene.Capturing)
        {
            Text(110, 245, BindingName(selected), 26, Aqua, true, 1050);
            Text(110, 325, T("BIND_CAPTURE"), 20, White, false, 1050);
            ButtonAt(110, 430, 262, "Esc   " + T("CANCEL"), Scene.CancelCapture);
            return;
        }
        ButtonAt(956, 60, 211, KeyLabel("ui.back", "BACK"), () => Scene.Dispatch("ui.back"));
        int first = Scene.Choice / 10 * 10;
        Text(680, 87, $"{Scene.Choice + 1} / {map.Spec.Actions.Length}", 17, Soft);
        ButtonAt(785, 60, 74, Shortcut("ui.page_up"), () => Scene.Dispatch("ui.page_up"));
        ButtonAt(869, 60, 74, Shortcut("ui.page_down"), () => Scene.Dispatch("ui.page_down"));
        for (int i = first; i < Math.Min(map.Spec.Actions.Length, first + 10); i++)
        {
            int index = i;
            string id = map.Spec.Actions[i].Id;
            float y = 124 + (i - first) * 40;
            Rect2 area = new(110, y, 1057, 37);
            bool active = i == Scene.Choice, conflict = map.Conflicts.Any(pair => pair.Id == id);
            DrawRect(area, active ? Aqua : new Color("142d41"));
            Text(128, y + 25, BindingName(id), 17, active ? Ink : White, true, 650);
            Text(790, y + 25, (conflict ? "!  " : "") + Scene.Shortcut(id, true), 17,
                active ? Ink : conflict ? Warn : Aqua, true, 354, HorizontalAlignment.Right);
            _buttons.Add((area, () => Scene.SelectRow(index, true)));
        }
        var context = map.Contexts(selected).Select(ContextName).ToArray();
        Text(110, 554, string.Join(" · ", context.Take(10)), 15, Soft, true, 1050);
        Text(110, 579, string.Join(" · ", context.Skip(10)), 15, Soft, true, 1050);
        string? note = Scene.Notice ?? Scene.BindingWarning;
        var collision = map.Conflicts.FirstOrDefault(p => p.Id == selected);
        if (collision.Other != null) Text(110, 617, T("CONFLICT_WITH") + " " + BindingName(collision.Other), 16, Warn, true, 1050);
        else if (note != null) Text(110, 617, T(note), 16, note == "SAVED" ? Aqua : Warn, true, 1050);
        Text(110, 655, MenuKeys, 17, White, false, 1050);
    }

    private void Help()
    {
        Panel(32, 24, 1216, 672);
        var context = Scene.HelpContext;
        Styled(64, 77, T("HELP") + "    /    " + ContextName(context), TextRole.PanelTitle, White, 840);
        ButtonAt(972, 44, 236, Pair("ui.help", "ui.back") + "    " + T("CLOSE"), () => Scene.Dispatch("ui.back"));
        Line(64, 98, 1210, 98, Frame);
        var map = Scene.Controls;
        var actions = map.Spec.Actions.Where(a => map.Applies(a.Id, context)).ToArray();
        var operations = Scene.Operations().ToArray();
        int half = (actions.Length + 1) / 2;
        for (int i = 0; i < actions.Length; i++)
        {
            string id = actions[i].Id;
            float x = 64 + i / half * 584, y = 126 + i % half * 21;
            var current = operations.Where(o => o.Id == id).ToArray();
            string label = BindingName(id);
            if (context == Scene.WorldContext && current.Length > 0) label = current.Length == 1 ? ActionLabel(current[0]) : T("INTERACT_CHOICE");
            if (id == "clock.pause") label = T(Scene.Paused ? "RESUME" : "HALT");
            if (id == "nav.target" && Scene.WaitingPlanner) label = T("INSERT");
            bool unavailable = Scene.HelpInactive(id);
            Text(x, y, Scene.Shortcut(id, true), 15, unavailable ? Soft : Aqua, true, 156);
            Text(x + 162, y, label, 15, unavailable ? Soft : White, false, 405);
        }
        string reason = context switch
        {
            "hud" or "list" => "HUD_RULE",
            "catalog" => "TREE_RULE",
            "scope" => "SCOPE_ZOOM_RULE",
            "info" => "SCOPE_RULE",
            "preview" => "PREVIEW_RULE",
            "nav" => "PLAN_RULE",
            "local" => "MANUAL_RULE",
            "hold" => "HOLD_RULE",
            "review" or "adjust" => "REVIEW_RULE",
            "eva" or "walk" => "EVA_RULE",
            "docked" => "PORT_RULE",
            _ => "FLIGHT_RULE"
        };
        Text(64, 528, T(reason), 16, Warn, true, 1146);
        Line(64, 546, 1210, 546, Frame);
        Text(64, 574, T("CHANGES"), 16, Aqua, true);
        string[] changes =
        [
            KeyLabel("clock.pause", "NEW_PAUSE"), KeyLabel("pilot.assist", "NEW_ASSIST"),
            KeyLabel("dock.proceed", "NEW_ENTER"), Pair("orbit.lower", "orbit.raise") + "   " + T("NEW_REVIEW"),
            KeyLabel("catalog.toggle", "CATALOG") + "   ·   " + Pair("catalog.category_previous", "catalog.category_next") + "   " + T("CATEGORY"),
            KeyLabel("nav.target", "NEW_NAV") + "   ·   " + KeyLabel("nav.preview", "PREVIEW"),
            KeyLabel("ui.focus_next", "NEW_FIELDS"), KeyLabel("ui.back", "NEW_BACK") + "   ·   " + KeyLabel("ui.menu_back", "NEW_MENU")
        ];
        for (int i = 0; i < changes.Length; i++)
            Text(64 + i / 4 * 584, 601 + i % 4 * 22, changes[i], 15, White, false, 565);
    }
}
