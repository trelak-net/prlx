// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

internal static partial class Models
{
    internal static void BerthSign(Node3D root, Berth berth, Vector3 position, float scale)
    {
        Box(root, position, new Vector3(8, 3.4f, .18f) * scale, Carbon);
        root.AddChild(new Label3D
        {
            Text = berth.Code,
            Position = position + new Vector3(0, 0, .13f * scale),
            PixelSize = .032f * scale,
            FontSize = 84,
            OutlineSize = 0,
            Modulate = new Color("d7fffa"),
            DoubleSided = false
        });
    }

    internal static void Terminal(Node3D root)
    {
        Tube(root, new(0, 0, -12), 26, 78, Steel, sides: 16);
        Tube(root, new(0, 0, 26), 27, 8, Hull, 20, 16);
        Tube(root, new(0, 0, 31), 19, 3, Carbon, sides: 16);
        Ring(root, new(0, 0, 33), 15, .55f, Ice);
        Tube(root, new(0, 0, 33), 12, 4, Copper, 8, 12);
        Tube(root, new(0, 0, 35), 7, 1, Glass, sides: 12);
        Ring(root, default, 96, 9.5f, Steel);
        Ring(root, new(0, 0, 4), 108, 3, Hull);
        Ring(root, new(0, 0, -3), 117, 3, Dark);
        Ring(root, new(0, 0, -2), 119, .48f, Amber);

        for (int i = 1; i <= EarthStations.Towers; i++)
        {
            var id = new Berth(EarthStations.A, i);
            float a = Mathf.Pi / 2 - (i - 1) * Mathf.Tau / EarthStations.Towers;
            Box(root, Radial(a, 70, 0), new(98, 6, 8), Steel, a);
            Box(root, Radial(a, 61, 4), new(66, 3, 3), Hull, a);
            Box(root, Radial(a, 34, 5), new(16, 11, 12), Hull, a);
            Box(root, Radial(a, 34, 12), new(11, 6, 2), Glass, a);
            Box(root, Radial(a, 80, 5), new(10, 8, 6), Copper, a);
            float mid = a + Mathf.Pi / EarthStations.Towers;
            Box(root, Radial(mid, 96, 8), new(12, 24, 8), Hull, mid);
            Box(root, Radial(mid, 96, 12), new(6, 21, .5f), Dark, mid);
            Box(root, Radial(mid, 96, 12.5f), new(1, 17, .5f), Ice, mid);
            var tower = Add(root);
            tower.Position = SurveyView.Render(id.Port.Offset);
            Tube(tower, new(0, 0, -25), 8.5f, 35, Hull, sides: 12);
            Tube(tower, new(0, 0, -14), 9, 4, Dark, sides: 12);
            Tube(tower, new(0, 0, -9), 9, 3, Copper, sides: 12);
            Tube(tower, new(0, 0, -5), 8, 5, Steel, 5, 12);
            Tube(tower, new(0, 0, -1.6f), 5, 1.8f, Dark, sides: 12);
            Ring(tower, new(0, 0, -.74f), 4, .14f, Ice);
            Tube(tower, new(0, 0, -.6f), 2, .45f, Steel);
            DockingRing(tower, 0);
            BerthSign(tower, id, new(0, 7.5f, -5), 1.1f);
            BerthSign(tower, id, new(0, -2.95f, -.55f), .33f);
        }

        var cells = new ShaderMaterial { Shader = GD.Load<Shader>("res://Cells.gdshader") };
        Box(root, new(0, 0, -17), new(480, 4, 5), Steel);
        foreach (int side in new[] { -1, 1 })
        {
            for (int i = 0; i < 7; i++)
            {
                float x = side * (133 + 16 * i);
                foreach (int row in new[] { -1, 1 })
                {
                    Box(root, new(x, 20 * row, -17), new(15.7f, 36, 1.5f), Steel);
                    Box(root, new(x, 20 * row, -17), new(15, 35, 1.8f), cells);
                    Box(root, new(x, 2 * row, -14), new(8, 1, 2), Copper);
                }
            }
            Box(root, new(side * 239, 0, -17), new(2, 5, 6), Red);
        }
    }

    internal static Node3D Freighter(Node parent)
    {
        var root = Add(parent);
        Tube(root, default, 785, 2990, Steel, sides: 96);
        for (int i = -7; i <= 7; i++)
            Tube(root, new(0, 0, i * 200), 800, 24, i % 3 == 0 ? Copper : Dark, sides: 96);
        foreach (float side in new[] { -1f, 1f })
        {
            Tube(root, new(0, 0, 1497 * side), 680, 6, Dark, sides: 96);
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.Tau / 24;
                Tube(root, Radial(a, 570, 1498 * side), 28, 4, i % 6 == 0 ? Amber : Ice);
                Box(root, Radial(a, 788, 700 * side), new(14, 32, 1150), i % 3 == 0 ? Hull : Carbon, a);
            }
        }
        return root;
    }

    internal static void Gateway(Node3D root)
    {
        const int pieces = 160;
        for (int i = 0; i < pieces; i++)
        {
            float angle = i * Mathf.Tau / pieces;
            Box(root, Radial(angle, 950, 0), new(100, 40, 100), i % 8 == 0 ? Copper : Dark, angle);
            foreach (float side in new[] { -1f, 1f })
            {
                Box(root, Radial(angle, 915, 49 * side), new(3, 37, 2), Ice, angle);
                Box(root, Radial(angle, 986, 49 * side), new(5, 38, 2), Steel, angle);
            }
        }
    }
}
