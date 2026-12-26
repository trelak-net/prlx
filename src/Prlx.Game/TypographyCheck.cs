// SPDX-License-Identifier: MIT
using Godot;

namespace Prlx.Game;

/// <summary>Standalone visual fixture for the font and layout checks in docs/prlx-typography.md.</summary>
public partial class TypographyCheck : PilotPanel
{
    private static readonly string[] Values = ["−100.000", "−9.999", "0.000", "9.999", "100.000"];
    private const string Polish = "Zażółć gęślą jaźń — Łódź, Ziemia, Księżyc";
    private const string Symbols = "0 O   1 I l   5 S   8 B   ->   !=   <=";
    private const string Units = "−12.345 km/s     +89.125°     9.807 m/s²     ×1000";
    private double _elapsed;

    public override void _Ready()
    {
        base._Ready();
        HideLanguageButtons();
        int[] weights = [600, 500, 600, 500, 400, 400, 500, 400, 400, 700];
        foreach (var role in Enum.GetValues<TextRole>())
        {
            var font = Typography.For(role).Font;
            bool mono = role is TextRole.Telemetry or TextRole.Coordinates or TextRole.Diagnostics;
            string family = mono ? "JetBrains Mono" : "Oxanium";
            if (!font.GetFontName().StartsWith(family, StringComparison.Ordinal) || font.GetFontWeight() != weights[(int)role])
                throw new InvalidDataException($"Unexpected font for {role}: {font.GetFontName()} {font.GetFontWeight()}.");
            foreach (char c in "ĄĆĘŁŃÓŚŹŻąćęłńóśźż" + (mono ? Units + Symbols + "Δ←↑→↓" : Polish))
                if (!font.HasChar(c)) throw new InvalidDataException($"Missing {c} in {role}.");
        }
        var style = Typography.For(TextRole.Telemetry);
        float Width(string s) => style.Font.GetStringSize(s, fontSize: style.Pixels).X;
        if (Typography.UnitX(114, 96) != 178 || Values.Any(s => Width(s[^4..]) != Width(".000")) ||
            Width("->!=<=") != Width("000000"))
            throw new InvalidDataException("Telemetry columns moved.");
        GD.Print("Verified interface fonts and telemetry.");
    }

    public override void _Process(double delta)
    {
        _elapsed += delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new(640, 0, 640, 720), White);
        foreach (int side in new[] { 0, 640 })
        {
            int x = side + 112;
            Panel(x - 40, 60, 496, 600);
            Styled(x, 160, "PRLX", TextRole.Logo, White);
            Styled(x, 214, "Prędkość względna", TextRole.PanelTitle, Aqua);
            Styled(x, 248, "Odległość     Wysokość", TextRole.HudLabel, Soft);
            Styled(x, 282, Polish, TextRole.Body, White);
            Styled(x, 320, Symbols, TextRole.Diagnostics, White);
            Styled(x, 354, Units, TextRole.Coordinates, White);
            for (int i = 0; i < Values.Length; ++i)
                Reading(x, 406 + i * 32, 150, Values[i], "km/s", White);
            Reading(x, 606, 150, Values[(int)(_elapsed * 2) % Values.Length], "km/s", Warn);
        }
    }
}
