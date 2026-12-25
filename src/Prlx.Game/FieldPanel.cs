// SPDX-License-Identifier: MIT
using Godot;

namespace Prlx.Game;

public partial class FieldPanel : PilotPanel
{
    private FieldMission? _current;
    private bool _help;
    internal void Display(FieldMission? mission, bool help)
    {
        _current = mission;
        _help = help;
        QueueRedraw();
    }
    public string N(double value, int decimals = 1) => Number(value, decimals);
    public string Distance(double m) => m >= 1000 ? N(m / 1000, 2) + " km" : N(m, 2) + " m";
    public void Card(float x, float y, float width, string label, params (string Name, string Value)[] rows)
    {
        Panel(x, y, width, 58 + rows.Length * 28);
        Text(x + 16, y + 29, Tr(label).ToUpperInvariant(), 15, Aqua, true, width - 32);
        Line(x + 16, y + 41, x + width - 16, y + 41, Frame);
        foreach (var row in rows)
        {
            y += 28;
            Text(x + 16, y + 38, Tr(row.Name), 15, Soft, false, (width - 32) * .51f);
            Text(x + 16 + (width - 32) * .51f, y + 38, row.Value, 16, White, true, (width - 32) * .49f, HorizontalAlignment.Right);
        }
    }
    public void Label(float x, float y, string value, Color color, int size = 15, float width = 300) =>
        Text(x, y, value, size, color, true, width);

    public void Mark(Vector2? pixel, string label, bool active = false)
    {
        if (pixel is not { } p) return;
        var pos = p.Clamp(new Vector2(30, 97), new Vector2(1240, 582));
        Color color = active ? Warn : Aqua;
        DrawArc(pos, 12, 0, Mathf.Tau, 32, color, 1.5f, true);
        Text(pos.X > 1010 ? pos.X - 190 : pos.X + 18, pos.Y + 5, label, 14, color, true, 170, pos.X > 1010 ? HorizontalAlignment.Right : HorizontalAlignment.Left);
    }
    public void Guide(string action, string controls)
    {
        Centered(664, Tr(action), 19, Aqua, true, 960);
        Centered(696, Tr(controls), 15, White, false, 965);
    }

    public override void _Draw()
    {
        var mission = _current;
        DrawRect(new(0, 0, 1280, 73), Ink);
        Line(0, 73, 1280, 73, Frame);
        Identity(mission?.Id ?? "prlx", Tr("FIELD"));
        Keycap(257, 24, 36, "F2");
        Centered(44, Tr(mission?.Title ?? "FIELD_MENU").ToUpperInvariant(), 22, Aqua, true, 475);
        DrawRect(new(0, 633, 1280, 87), Ink);
        Line(0, 633, 1280, 633, Frame);
        if (mission == null)
        {
            Text(1040, 45, "J2000    /    2027", 15, Soft, true);
            for (int i = 0; i < Expedition.Missions.Length; i++)
            {
                string name = Expedition.Missions[i];
                float y = 121 + i * 119;
                Panel(70, y, 514, 98);
                Keycap(88, y + 35, 47, (i + 1).ToString(), true);
                Text(156, y + 39, Tr(name), 21, White, true, 412);
                Text(156, y + 70, Tr(name + "_INTRO"), 15, Soft, false, 412);
            }
            Centered(684, Tr("FIELD_SELECT"), 18, Aqua, true, 1064);
            return;
        }
        var t = (long)mission.Seconds;
        Text(943, 44, _help || mission.Paused ? Tr("PAUSED") : "×" + mission.Speed, 17, Warn, true, 130);
        Text(1080, 44, $"T + {t / 3600:00}:{t / 60 % 60:00}:{t % 60:00}", 17, White, true, 185);
        Keycap(25, 659, 40, "F1"); Text(74, 678, Tr("HELP"), 14, Soft, true, 80);
        Keycap(1134, 659, 47, "Esc"); Text(1188, 678, Tr("RETURN"), 14, Soft, true, 84);
        mission.Draw(this);
        if (mission.Notice is { } notice)
        {
            Panel(400, 89, 480, 38);
            Centered(114, Tr(notice), 15, Warn, true, 463);
        }
        if (!_help) return;
        DrawRect(new(0, 74, 1280, 646), new Color("010712ce"));
        Panel(205, 94, 870, 508);
        Centered(133, Tr(mission.Title), 22, Aqua, true);
        int n = 0;
        foreach (var (key, label) in mission.Help)
        {
            int y = 154 + 37 * n++;
            Keycap(243, y, 150, key);
            Text(414, y + 19, Tr(label), 16, White, false, 629);
        }
        Centered(578, Tr("FIELD_HELP"), 15, Soft, true, 828);
    }
}
