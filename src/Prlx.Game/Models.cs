// SPDX-License-Identifier: MIT
using Godot;

namespace Prlx.Game;

internal static partial class Models
{
    private static StandardMaterial3D Paint(string hex, float metal = 0.15f, float glow = 0)
    {
        Color color = new(hex);
        return new()
        {
            AlbedoColor = color,
            Roughness = 0.56f,
            Metallic = metal,
            EmissionEnabled = glow > 0,
            Emission = color,
            EmissionEnergyMultiplier = glow
        };
    }

    private static readonly Material Hull = Paint("dce1de");
    private static readonly Material Steel = Paint("8898ad", 0.5f);
    private static readonly Material Dark = Paint("293446", 0.32f);
    private static readonly Material Carbon = Paint("111924");
    private static readonly Material Copper = Paint("e38632", 0.28f);
    private static readonly Material Glass = Paint("14436a", 0.3f);
    private static readonly Material Ice = Paint("6fffee", 0, 3.2f);
    private static readonly Material Amber = Paint("ffaf33", 0, 2.8f);
    private static readonly Material Red = Paint("ff4034", 0, 2.3f);

    private static void Part(Node3D root, PrimitiveMesh mesh, Material surface, Vector3 position, Vector3 rotation)
    {
        root.AddChild(new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = surface,
            Position = position,
            Rotation = rotation
        });
    }

    private static void Box(Node3D root, Vector3 position, Vector3 size, Material surface, float roll = 0) =>
        Part(root, new BoxMesh { Size = size }, surface, position, new(0, 0, roll));

    // The top face of each cylinder points along local +Z.
    private static void Tube(Node3D root, Vector3 center, float radius, float length, Material surface,
        float? front = null, int sides = 32) =>
        Part(root, new CylinderMesh
        {
            BottomRadius = radius,
            TopRadius = front ?? radius,
            Height = length,
            RadialSegments = sides
        }, surface, center, new(Mathf.Pi / 2, 0, 0));

    private static void Ring(Node3D root, Vector3 center, float radius, float thickness, Material surface) =>
        Part(root, new TorusMesh
        {
            InnerRadius = radius - thickness,
            OuterRadius = radius + thickness,
            Rings = 64,
            RingSegments = 10
        }, surface, center, new(Mathf.Pi / 2, 0, 0));

    private static Vector3 Radial(float angle, float radius, float z) =>
        new(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, z);

    public static void Station(Node3D station, float portZ)
    {
        Tube(station, new(0, 0, -1), 4.65f, 9.5f, Hull, sides: 12);
        Tube(station, new(0, 0, 4.5f), 4.65f, 1.5f, Steel, 3.6f, 12);
        Tube(station, new(0, 0, 5.34f), 3.65f, 0.24f, Dark, sides: 12);
        Tube(station, new(0, 0, 5.64f), 3.3f, 0.38f, Hull, 2.96f, 12);
        Tube(station, new(0, 0, 6), 2.45f, 0.6f, Carbon, sides: 16);
        Tube(station, new(0, 0, 6.45f), 2.1f, 0.54f, Hull, 1.81f);
        Tube(station, new(0, 0, 7.15f), 1.65f, 0.88f, Dark);
        for (int i = 0; i < 12; i++)
        {
            float a = i * Mathf.Tau / 12;
            Box(station, Radial(a, 4.09f, 3.85f), new(1.13f, 1.95f, 2.4f), i % 3 == 0 ? Steel : Hull, a);
            Box(station, Radial(a, 4.16f, 5.09f), new(0.44f, 1.44f, 0.12f), Dark, a);
            Box(station, Radial(a, 4.16f, 5.16f), new(0.16f, 0.95f, 0.03f), i % 3 == 0 ? Ice : Glass, a);
            Box(station, Radial(a, 2.85f, 5.86f), new(0.36f, 0.63f, 0.12f), i % 2 == 0 ? Copper : Steel, a);
            Box(station, Radial(a, 1.7f, 7.2f), new(0.31f, 0.28f, 1.18f), Steel, a);
        }

        DockingRing(station, portZ);
        Arrays(station);
        Box(station, new(0, 5.4f, -1), new(1.8f, 2.1f, 2.3f), Steel);
        Box(station, new(0, 6.92f, -1), new(0.24f, 2.5f, 0.24f), Dark);
        Box(station, new(0, 8.29f, -1), new(0.18f, 0.22f, 0.18f), Red);
        Box(station, new(0, 6.4f, -1), new(3.1f, 0.16f, 0.26f), Hull);
        Tube(station, new(-2.2f, -4.7f, -1), 1.66f, 6.5f, Steel, sides: 10);
        Tube(station, new(-2.2f, -4.7f, 2.6f), 1.65f, 0.73f, Hull, 1.22f);
        Tube(station, new(-2.2f, -4.7f, 3.01f), 0.85f, 0.1f, Glass);
        Ring(station, new(-2.2f, -4.7f, 3), 0.98f, 0.08f, Copper);
    }

    private static void DockingRing(Node3D station, float portZ)
    {
        // Recess the hatch. The contact annulus ends exactly at the simulated plane.
        Tube(station, new(0, 0, portZ - 0.36f), 1.45f, 0.19f, Carbon);
        Tube(station, new(0, 0, portZ - 0.25f), 1.1f, 0.08f, Steel);
        Tube(station, new(0, 0, portZ - 0.155f), 0.99f, 0.12f, Dark, sides: 8);
        Box(station, new(0, 0, portZ - 0.08f), new(0.045f, 1.96f, 0.03f), Carbon);
        Ring(station, new(0, 0, portZ - 0.14f), 1.35f, 0.14f, Hull);
        Ring(station, new(0, 0, portZ - 0.072f), 1.16f, 0.058f, Ice);
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.Tau / 8;
            Box(station, Radial(a, 1.48f, portZ - 0.1f), new(0.31f, 0.34f, 0.2f), Dark, a);
            Box(station, Radial(a, 1.7f, portZ - 0.12f), new(0.12f, 0.3f, 0.08f), Ice, a);
        }
        foreach (int side in new[] { -1, 1 })
            Box(station, new(side * 0.18f, 1.94f, portZ - 0.1f), new(0.58f, 0.15f, 0.1f), Amber, -side * 0.74f);
    }

    private static void Arrays(Node3D station)
    {
        var cells = new ShaderMaterial { Shader = GD.Load<Shader>("res://Cells.gdshader") };
        Box(station, new(0, 0, -0.5f), new(34, 0.36f, 0.6f), Steel);
        foreach (int side in new[] { -1, 1 })
        {
            for (int i = 0; i < 5; i++)
            {
                float x = side * (4.8f + i * 0.75f);
                Box(station, new(x, 0, 0), new(0.11f, 1.55f, 0.16f), Hull, i % 2 == 0 ? 0.53f : -0.53f);
            }
            foreach (int row in new[] { -1, 1 })
            {
                Box(station, new(side * 6.42f, row * 0.68f, 0), new(4.44f, 0.16f, 0.2f), Hull);
                Tube(station, new(side * 5.4f, row * 1.47f, 0.4f), 0.9f, 5.1f, Hull, sides: 12);
                Tube(station, new(side * 5.4f, row * 1.47f, 3), 0.85f, 0.24f, Copper, 0.63f);
                Tube(station, new(side * 5.4f, row * 1.47f, 3.15f), 0.55f, 0.15f, Dark);
                for (int i = 0; i < 4; i++)
                {
                    float x = side * (9.13f + i * 2.85f);
                    Box(station, new(x, row * 3.38f, -0.4f), new(2.78f, 6.17f, 0.16f), Steel);
                    Box(station, new(x, row * 3.38f, -0.4f), new(2.64f, 6.01f, 0.19f), cells);
                    Box(station, new(x, row * 0.35f, -0.22f), new(0.34f, 0.53f, 0.45f), Copper);
                }
            }
        }
    }

    public static void Vehicle(Node3D ship, Thrusters thrusters, float portZ)
    {
        Tube(ship, new(0, 0, -0.5f), 1.12f, 5.6f, Hull, 1.61f, 8);
        Tube(ship, new(0, 0, 1.13f), 1.58f, 0.41f, Copper, sides: 8);
        Tube(ship, new(0, 0, 2.4f), 1.69f, 0.56f, Dark, 1.46f, 8);
        Tube(ship, new(0, 0, -3.55f), 1.03f, 0.52f, Steel);
        Ring(ship, new(0, 0, portZ + 0.11f), 1.12f, 0.11f, Dark);
        Ring(ship, new(0, 0, portZ + 0.06f), 0.93f, 0.05f, Ice);
        Tube(ship, new(0, 0, -3.84f), 0.82f, 0.05f, Glass);
        Box(ship, new(0, 1.05f, -1.35f), new(1.76f, 0.88f, 2.04f), Dark);
        Box(ship, new(0, 1.24f, -2.41f), new(1.53f, 0.43f, 0.12f), Glass);
        Box(ship, new(0, 1.55f, -1.32f), new(1.54f, 0.13f, 1.63f), Hull);
        foreach (int side in new[] { -1, 1 })
        {
            Box(ship, new(1.61f * side, 0, 0.26f), new(1.81f, 0.45f, 3.05f), Steel);
            Tube(ship, new(side * 2.26f, 0, 0.52f), 0.41f, 4.3f, Hull, 0.63f, 8);
            Tube(ship, new(side * 2.26f, 0, 1.51f), 0.64f, 0.46f, Copper, sides: 8);
            Vector3 brake = new(side * 2.26f, 0, -1.67f);
            Tube(ship, brake, 0.32f, 0.12f, Carbon);
            Ring(ship, brake + Vector3.Forward * 0.06f, 0.27f, 0.04f, Steel);
            thrusters.Add(brake + Vector3.Forward * 0.07f, Vector3.Forward, 0.25f, 2.3f);
            Box(ship, new(side * 2.75f, 0, 0.34f), new(0.1f, 0.15f, 0.8f), side < 0 ? Red : Ice);
            foreach (int end in new[] { -1, 1 })
            {
                Vector3 p = new(side * 2.26f, 0, 0.55f + end * 1.37f);
                Vector3 lever = new(side, 0, end);
                Box(ship, p, new(1.18f, 1.18f, 0.52f), Dark);
                Vector3 outward = Vector3.Right * side;
                Box(ship, p + outward * 0.61f, new(0.07f, 0.51f, 0.38f), Carbon);
                thrusters.Add(p + outward * 0.65f, outward, 0.18f, 2.5f, lever);
                foreach (int sign in new[] { -1, 1 })
                {
                    Vector3 vertical = Vector3.Up * sign;
                    Box(ship, p + vertical * 0.61f, new(0.51f, 0.07f, 0.38f), Carbon);
                    thrusters.Add(p + vertical * 0.65f, vertical, 0.18f, 1.85f, lever);
                }
            }
        }
        foreach (float x in new[] { -2.26f, -0.68f, 0.68f, 2.26f })
        {
            Vector3 p = new(x, 0, 3);
            Tube(ship, p, 0.42f, 0.88f, Steel, 0.62f);
            Tube(ship, p + Vector3.Back * 0.45f, 0.54f, 0.04f, Carbon);
            Ring(ship, p + Vector3.Back * 0.48f, 0.36f, 0.038f, Steel);
            thrusters.Add(p + Vector3.Back * 0.49f, Vector3.Back, 0.36f, 3.5f);
        }
    }
}
