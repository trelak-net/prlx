// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

/// <summary>Visualize the last physics command on the ship's local nozzles.</summary>
internal sealed class Thrusters(Node3D ship, Craft craft)
{
    private readonly ShaderMaterial _exhaust = new() { Shader = GD.Load<Shader>("res://Exhaust.gdshader") };
    private readonly List<Jet> _jets = [];

    private record Jet(MeshInstance3D Mesh, Vector3 Mouth, Vector3 Direction, float Length,
        Vector3 Force, Vector3 Torque);

    // The maneuvering pods use the signs of their lever arms to select opposing pairs.
    // The simulation still limits each body force and torque axis independently.
    public void Add(Vector3 mouth, Vector3 exhaust, float radius, float length, Vector3 lever = default, Node3D? nozzle = null)
    {
        var direction = nozzle == null ? exhaust : Vector3.Forward;
        var mesh = new MeshInstance3D
        {
            Mesh = new CylinderMesh { Height = 1, BottomRadius = radius, TopRadius = 0.01f, RadialSegments = 16 },
            MaterialOverride = _exhaust,
            Quaternion = new Quaternion(Vector3.Up, direction),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false
        };
        (nozzle ?? ship).AddChild(mesh);
        _jets.Add(new(mesh, mouth, direction, length, -exhaust, lever.Cross(-exhaust)));
    }

    public void Hide()
    {
        foreach (var jet in _jets) jet.Mesh.Visible = false;
    }

    public void Show(Command command, Craft? drive)
    {
        static Vector3 Render(Vec3 v) => new((float)v.X, (float)v.Y, (float)v.Z);
        Vector3 force = Render(command.Force / (drive ?? craft).ForceLimit);
        Vector3 torque = Render(command.Torque / (drive ?? craft).TorqueLimit);
        foreach (var jet in _jets)
        {
            float level = Math.Min(1, jet.Force.Dot(force) + jet.Torque.Dot(torque));
            jet.Mesh.Visible = level > 0.001f;
            if (level <= 0.001f) continue;
            float size = MathF.Sqrt(level);
            float length = jet.Length * size;
            float width = 0.5f + 0.5f * size;
            jet.Mesh.Scale = new(width, length, width);
            jet.Mesh.Position = jet.Mouth + jet.Direction * (length / 2);
        }
    }
}
