// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

public partial class AtlasPanel : PilotPanel
{
    private static readonly string[] Labels = ["5000 km", "100 km", "10 km", "1 km", "20 m"];
    private double _height, _time, _latitude, _longitude;
    private bool _moving, _grazing, _ridge;
    private double _mapDistance;
    private int _step;

    public void Update(AtlasSurface surface, AtlasTrack track, double time, bool moving, bool grazing, bool ridge, int step)
    {
        _height = track.Clearance;
        _latitude = surface.Latitude - track.South * AtlasSurface.Degrees / AtlasSurface.Radius;
        _longitude = surface.Longitude + track.East * AtlasSurface.Degrees / AtlasSurface.LongitudeScale;
        _time = time;
        _moving = moving;
        _grazing = grazing;
        _ridge = ridge;
        _mapDistance = track.MapDistance;
        _step = step;
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new(0, 0, 1280, 74), Ink);
        Line(0, 74, 1280, 74, Frame);
        Identity("T1", "ATLAS");
        Keycap(257, 24, 36, "F2");
        Centered(32, Tr("ATLAS").ToUpperInvariant(), 20, Aqua, true);
        DrawRect(new(0, 640, 1280, 80), Ink);
        Text(1100, 686, "F3   /   " + Tr("DOCKING"), 16, White, true);
        if (_step == 0)
        {
            Centered(342, Tr("ATLAS_MISSING"), 20, Warn, true);
            Centered(385, "python3 tools/prepare_atlas.py", 18, White);
            return;
        }
        Styled(500, 55, Number(_latitude, 4) + "° N    ·    " + Number(_longitude, 4) + "° E", TextRole.Coordinates, Soft, 280, HorizontalAlignment.Center);
        if (_ridge)
        {
            string source = _mapDistance switch
            {
                <= AtlasSurface.LocalBlendStart => "LROC NAC",
                < AtlasSurface.LocalEdge => "NAC + SLDEM2015",
                _ => "SLDEM2015"
            };
            Text(793, 30, Tr("TERRAIN_DATA"), 13, Soft);
            Text(793, 56, source, 16, White, true, 150);
        }
        Text(959, 30, Tr("ALTITUDE"), 13, Soft);
        ReadoutField(959, 56, 138, _height >= 1000 ? Number(_height / 1000, 1) + " km" : Number(_height, 1) + " m", White);
        Text(1120, 30, Tr("GRID"), 13, Soft);
        Reading(1120, 56, 115, _step.ToString(Culture), "m", White);
        Line(0, 640, 1280, 640, Frame, 3);
        Line(0, 640, (float)(_time * 1280 / AtlasTrack.Duration), 640, Aqua, 3);
        Panel(1024, 590, 230, 30);
        Text(1036, 610, "←  →   ±1 s", 14, Soft, true);
        Styled(1132, 610, Number(_time, 1) + " / " + AtlasTrack.Duration + " s", TextRole.Diagnostics, Aqua, 110, HorizontalAlignment.Right);
        if (_height < AtlasMesh.RockVisibility)
        {
            Panel(26, 590, 258, 30);
            Text(38, 610, Tr("GENERATED_DETAIL"), 14, Soft, false, 234);
        }
        for (int i = 0; i < 5; i++)
        {
            int x = 26 + i * 101;
            Keycap(x, 667, 28, (i + 1).ToString(), !_ridge && Math.Min((int)(_time / 8), 4) == i);
            Text(x + 36, 686, Labels[i], 14, White);
        }
        Keycap(531, 667, 28, "6", _ridge);
        Text(567, 686, Tr("RIDGE"), 14, White);
        Text(672, 686, "Space   /   " + Tr(_moving ? "PAUSE" : "FLY"), 16, Aqua, true);
        Text(868, 686, "L   /   " + Tr(_grazing ? "LOW_SUN" : "HIGH_SUN"), 16, White, true);
    }
}
