// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;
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

    public override void _Ready()
    {
        Typography.Prepare();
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
        button.AddThemeFontOverride("font", Typography.SemiBold);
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

    protected void HideLanguageButtons() => _polish.Visible = _english.Visible = false;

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
        var font = color == Fault || color == Warn && bold ? Typography.Bold :
            bold ? Typography.SemiBold : Typography.Regular;
        Paint(x, y, text, font, size, color, width, align);
    }

    private protected void Styled(float x, float y, string text, TextRole role, Color color,
        float width = -1, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var style = Typography.For(role);
        // Godot scales the 1280 × 720 canvas. Keep small roles readable at the minimum window size.
        float scale = 720f / 1080;
        if (role != TextRole.Logo)
        {
            float zoom = GetViewport().GetFinalTransform().Scale.X;
            scale = Math.Max(scale, 12 / (style.Pixels * Math.Max(1, zoom)));
        }
        Paint(x, y, style.Uppercase ? text.ToUpper(Culture) : text, style.Font, style.Pixels, color, width, align, scale);
    }

    private void Paint(float x, float y, string text, Font font, int size, Color color, float width,
        HorizontalAlignment align, float scale = 1)
    {
        if (width > 0)
        {
            float measured = font.GetStringSize(text, fontSize: size).X;
            if (measured * scale > width) scale = width / measured;
        }
        DrawSetTransform(new(x, y), 0, Vector2.One * scale);
        DrawString(font, Vector2.Zero, text, align, width > 0 ? width / scale : -1, size, color);
        DrawSetTransformMatrix(Transform2D.Identity);
    }

    // The value and unit share a baseline. The unit origin depends only on the field width.
    protected void Reading(float x, float y, float width, string number, string unit, Color color)
    {
        float unitX = Typography.UnitX(x, width);
        Styled(x, y, number, TextRole.Telemetry, color, unit.Length == 0 ? width : unitX - x - 5, HorizontalAlignment.Right);
        if (unit.Length != 0) Styled(unitX, y, unit, TextRole.Coordinates, color.Lerp(Soft, .65f), 32);
    }

    protected void ReadoutField(float x, float y, float width, string value, Color color)
    {
        int split = value.IndexOfAny([' ', '°', '%']);
        if (split > 0 && (char.IsDigit(value[0]) || value[0] is '+' or '-' or '−'))
            Reading(x, y, width, value[..split], value[split..].TrimStart(), color);
        else Styled(x, y, value, value.Length > 0 && char.IsDigit(value[0]) ? TextRole.Telemetry : TextRole.Body,
            color, width, HorizontalAlignment.Right);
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

    protected static readonly Vector2 Center = new(640, 360);

    protected void Canopy()
    {
        foreach (int side in new[] { -1, 1 })
        {
            float Edge(float offset) => 640 + side * (640 - offset);
            Vector2[] rim = [new(Edge(0), 72), new(Edge(0), 648), new(Edge(270), 648),
                new(Edge(245), 602), new(Edge(76), 538), new(Edge(31), 195), new(Edge(193), 72)];
            DrawColoredPolygon(rim, new Color("091421"));
            DrawPolyline(rim, new Color("38485c"), 6, true);
            Line(Edge(12), 168, Edge(153), 61, Frame, 11);
            Line(Edge(105), 566, Edge(224), 612, Frame, 12);
            Line(Edge(116), 571, Edge(177), 595, Aqua, 2);
        }
    }

    protected void Reticle()
    {
        for (int i = 0; i < 4; i++)
        {
            float a = Mathf.Pi * 0.5f * i;
            Vector2 d = Vector2.Right.Rotated(a);
            foreach (bool outline in new[] { true, false })
            {
                Color color = outline ? new("001523ce") : White;
                float weight = outline ? 3.5f : 1.5f;
                DrawLine(Center + d * 9, Center + d * 21, color, weight, true);
                DrawArc(Center, 75, a - 0.22f, a + 0.22f, 18, color, weight, true);
                DrawLine(Center + d * 75, Center + d * 89, color, weight, true);
            }
        }
        DrawCircle(Center, 2.4f, Aqua);
    }

    protected void Thrusters(Craft craft, Command command)
    {
        Vec3 force = command.Force / craft.ForceLimit;
        Vec3 torque = command.Torque / craft.TorqueLimit;
        Panel(301, 582, 678, 42);
        AxisGauge(360, "A", "D", force.X);
        AxisGauge(472, "F", "R", force.Y);
        AxisGauge(584, "W", "S", force.Z);
        AxisGauge(696, "↑", "↓", -torque.X);
        AxisGauge(808, "←", "→", -torque.Y);
        AxisGauge(920, "Q", "E", -torque.Z);
    }

    private void AxisGauge(float x, string negative, string positive, double fraction)
    {
        float amount = (float)fraction;
        Text(x - 53, 609, negative, 15, amount < -0.001f ? Aqua : Soft, true, 20, HorizontalAlignment.Center);
        Text(x + 33, 609, positive, 15, amount > 0.001f ? Aqua : Soft, true, 20, HorizontalAlignment.Center);
        DrawRect(new(x - 29, 600, 58, 6), Frame);
        if (Math.Abs(amount) > 0.001f)
        {
            float w = Math.Max(2, 29 * Math.Abs(amount));
            DrawRect(new(amount < 0 ? x - w : x, 600, w, 6), Aqua);
        }
        Line(x, 596, x, 610, White);
    }

    protected void Identity(string milestone, string scenario)
    {
        for (int i = 0; i < 3; i++)
            Line(28 + i * 8, 48, 40 + i * 8, 24, i == 2 ? White : Aqua, 4);
        Styled(66, 45, "PRLX", TextRole.Logo, White, 80);
        Line(152, 20, 152, 54, Frame);
        Text(172, 34, milestone, 16, Aqua, true);
        Text(172, 55, scenario, 13, Soft);
    }
}
