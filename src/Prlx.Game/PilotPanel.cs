// SPDX-License-Identifier: MIT
using Godot;
using System.Globalization;

namespace Prlx.Game;

public abstract partial class PilotPanel : Control
{
    protected static readonly Color Ink = new("06121ef1"), Frame = new("355168");
    protected static readonly Color White = new("f3faff"), Soft = new("a5bfd0");
    protected static readonly Color Aqua = new("64f1df"), Warn = new("ffc278"), Fault = new("ff866b");
    private const string SettingsPath = "user://settings.cfg";
    private readonly ConfigFile _settings = new();
    protected CultureInfo Culture { get; private set; } = null!;
    private Button _polish = null!;
    private Button _english = null!;
    private Font _font = null!;
    private Font _bold = null!;

    public override void _Ready()
    {
        _font = ThemeDB.FallbackFont;
        _bold = new FontVariation { BaseFont = _font, VariationEmbolden = 0.65f };
        _polish = LanguageButton(300, "pl");
        _english = LanguageButton(342, "en");
        Error error = _settings.Load(SettingsPath);
        if (error is not (Error.Ok or Error.FileNotFound))
            GD.PushWarning($"Could not load {SettingsPath} ({error}). Using Polish.");
        bool english = error == Error.Ok && _settings.GetValue("interface", "language", "pl").AsString() == "en";
        SetLanguage(english ? "en" : "pl", save: false);
    }

    private Button LanguageButton(float x, string code)
    {
        var button = new Button
        {
            Text = code.ToUpperInvariant(),
            Position = new(x, 24),
            Size = new(39, 26),
            FocusMode = FocusModeEnum.None,
            MouseDefaultCursorShape = CursorShape.PointingHand
        };
        button.AddThemeFontOverride("font", _bold);
        button.AddThemeFontSizeOverride("font_size", 14);
        button.AddThemeStyleboxOverride("normal", new StyleBoxFlat { BgColor = new("192d3e") });
        var highlight = new StyleBoxFlat { BgColor = Frame };
        button.AddThemeStyleboxOverride("hover", highlight);
        button.AddThemeStyleboxOverride("pressed", highlight);
        button.AddThemeStyleboxOverride("hover_pressed", highlight);
        button.AddThemeStyleboxOverride("disabled", new StyleBoxFlat { BgColor = Aqua });
        button.AddThemeColorOverride("font_disabled_color", Ink);
        button.Pressed += () => SetLanguage(code);
        AddChild(button);
        return button;
    }

    public void ToggleLanguage() => SetLanguage(Culture.Name == "pl" ? "en" : "pl");

    private void SetLanguage(string code, bool save = true)
    {
        Culture = CultureInfo.GetCultureInfo(code);
        TranslationServer.SetLocale(code);
        _polish.Disabled = code == "pl";
        _english.Disabled = code == "en";
        QueueRedraw();
        if (!save) return;
        _settings.SetValue("interface", "language", code);
        Error error = _settings.Save(SettingsPath);
        if (error != Error.Ok) GD.PushWarning($"Could not save the language in {SettingsPath} ({error}).");
    }

    protected string Number(double value, int decimals = 2, bool sign = false)
    {
        double rounded = Math.Round(value, decimals);
        return (sign && rounded > 0 ? "+" : "") + (rounded == 0 ? 0 : rounded).ToString($"F{decimals}", Culture);
    }

    protected void Text(float x, float y, string text, int size, Color color,
        bool bold = false, float width = -1, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        Font font = bold ? _bold : _font;
        while (width > 0 && size > 11 && font.GetStringSize(text, fontSize: size).X > width) size--;
        DrawString(font, new(x, y), text, align, width, size, color);
    }

    protected void Centered(float y, string text, int size, Color color, bool bold = false, float width = 680) =>
        Text(640 - width / 2, y, text, size, color, bold, width, HorizontalAlignment.Center);

    protected void Line(float x, float y, float endX, float endY, Color color, float weight = 1) =>
        DrawLine(new(x, y), new(endX, endY), color, weight, true);

    protected void Panel(float x, float y, float w, float h)
    {
        Rect2 rect = new(x, y, w, h);
        DrawRect(rect, Ink);
        DrawRect(rect, Frame, false, 1);
        Line(x, y, x + 24, y, Aqua, 2);
    }

    protected void Keycap(float x, float y, float width, string label, bool active = false)
    {
        DrawRect(new(x, y, width, 26), active ? Aqua : new Color("192d3e"));
        DrawRect(new(x, y, width, 26), active ? Aqua : Frame, false);
        Text(x, y + 18, label, 14, active ? Ink : White, true, width, HorizontalAlignment.Center);
    }

    protected void Identity(string milestone, string scenario)
    {
        for (int i = 0; i < 3; i++)
            Line(28 + i * 8, 48, 40 + i * 8, 24, i == 2 ? White : Aqua, 4);
        Text(68, 47, "prlx", 31, White, true);
        Line(152, 20, 152, 54, Frame);
        Text(172, 34, milestone, 16, Aqua, true);
        Text(172, 55, scenario, 13, Soft);
    }
}
