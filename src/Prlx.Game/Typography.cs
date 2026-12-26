// SPDX-License-Identifier: MIT
using Godot;

namespace Prlx.Game;

internal enum TextRole
{
    Logo, MainMenu, PanelTitle, HudLabel, ObjectName, Body, Telemetry, Coordinates, Diagnostics, Warning
}

internal readonly record struct TextStyle(Font Font, int Pixels, bool Uppercase = false);

/// <summary>Pixel sizes refer to 1920 × 1080. All panels use the same embedded resources.</summary>
internal static class Typography
{
    private static FontFile Load(string name, bool mono = false)
    {
        using var stream = typeof(Typography).Assembly.GetManifestResourceStream(name + ".ttf")
            ?? throw new InvalidDataException($"Missing font resource {name}.");
        byte[] bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        var file = new FontFile { Data = bytes, AllowSystemFallback = false };
        if (mono)
        {
            // OpenType contextual alternates and standard and contextual ligatures.
            file.OpentypeFeatureOverrides = new Godot.Collections.Dictionary
            {
                [0x63616c74] = 0,
                [0x6c696761] = 0,
                [0x636c6967] = 0
            };
        }
        else file.Fallbacks = [RegularMono];
        return file;
    }

    private static readonly FontFile RegularMono = Load("JetBrainsMono-Regular", true);
    private static readonly FontFile MediumMono = Load("JetBrainsMono-Medium", true);
    internal static readonly FontFile Regular = Load("Oxanium-Regular");
    internal static readonly FontFile Medium = Load("Oxanium-Medium");
    internal static readonly FontFile SemiBold = Load("Oxanium-SemiBold");
    internal static readonly FontFile Bold = Load("Oxanium-Bold");

    private static TextStyle Spaced(Font font, int pixels, float em) =>
        new(new FontVariation { BaseFont = font, SpacingGlyph = Mathf.RoundToInt(pixels * em) }, pixels, true);

    private static readonly TextStyle[] Styles =
    [
        Spaced(SemiBold, 96, .25f),
        new(Medium, 28),
        Spaced(SemiBold, 18, .08f),
        Spaced(Medium, 14, .08f),
        new(Regular, 16),
        new(Regular, 16),
        new(MediumMono, 16),
        new(RegularMono, 14),
        new(RegularMono, 12),
        new(Bold, 20)
    ];
    internal static TextStyle For(TextRole role) => Styles[(int)role];

    internal static float UnitX(float x, float width) => x + width - 32;

    internal static void Prepare()
    {
        foreach (var style in Styles.Distinct())
        {
            const string sample = "0123456789−+,.°²× /mksMWN%:ĄĆĘŁŃÓŚŹŻąćęłńóśźż←↑→↓";
            style.Font.GetStringSize(sample, fontSize: style.Pixels);
        }
    }
}
