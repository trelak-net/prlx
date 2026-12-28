// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;
namespace Prlx.Game;

internal static partial class Models
{
    internal static void Beam(Node3D parent, Vector3 start, Vector3 end, float radius, Material material)
    {
        Vector3 diff = end - start;
        parent.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { Height = diff.Length(), TopRadius = radius, BottomRadius = radius, RadialSegments = 8 },
            MaterialOverride = material,
            Position = (start + end) / 2,
            Quaternion = new(Vector3.Up, diff.Normalized())
        });
    }

    internal static Node3D Lander(Node3D root)
    {
        var module = Add(root);
        module.Rotation = new(Mathf.Pi / 2, 0, 0);
        Tube(module, new(0, 0, -.7f), 1.37f, 1.9f, Hull, 1.08f, 8);
        Tube(module, new(0, 0, -1.62f), 1.34f, .32f, Dark, 1.36f, 8);
        Tube(module, new(0, 0, .35f), 1.48f, .78f, Copper, 1.52f, 8);
        Tube(module, new(0, 0, 1.05f), .34f, .76f, Carbon, .69f);
        Ring(module, new(0, 0, 1.42f), .69f, .04f, Steel);
        Box(root, new(0, 1.12f, 1.18f), new(1.63f, .57f, .17f), Glass);
        Box(root, new(0, 1.12f, 1.28f), new(.09f, .64f, .08f), Steel);
        Box(root, new(1.26f, .58f, 0), new(.12f, 1.23f, .8f), Dark);
        for (int i = 0; i < 8; i++) Box(root, new(1.52f + i * .105f, -.2f - i * .24f, 0), new(.21f, .045f, .51f), Steel);
        for (int i = 0; i < 4; i++)
        {
            float x = i % 2 == 0 ? 1 : -1, z = i < 2 ? 1 : -1;
            var point = new Vector3(2 * x, -2.14f, 2 * z);
            Beam(root, new(.82f * x, .25f, .82f * z), point, .088f, Hull);
            Beam(root, new(1.38f * x, -.39f, 0), point, .042f, Steel);
            Beam(root, new(0, -.39f, 1.38f * z), point, .042f, Steel);
            Box(root, point, new(.63f, .12f, .63f), Copper);
            Ball(root, new(x, .4f, z), new(.8f, 1.3f, .8f), Steel);
            Box(root, new(x, .68f, z), new(.66f, .077f, .66f), x > 0 ? Ice : Amber);
        }
        var flame = Add(module);
        Tube(flame, new(0, 0, 2.1f), .51f, 1.4f, new ShaderMaterial { Shader = GD.Load<Shader>("res://Exhaust.gdshader") }, .07f);
        return flame;
    }

    internal static Node3D LandingGear(Node3D ship)
    {
        var gear = Add(ship);
        foreach (float side in new[] { -1f, 1f })
            foreach (float end in new[] { -1f, 1f })
            {
                var foot = new Vector3(side * 2.85f, -3.0f, end * 2.45f);
                Beam(gear, new(side * 2.26f, -.2f, end * 1.35f), foot, .116f, Steel);
                Beam(gear, new(side * .65f, -.78f, end * 1.83f), foot, .069f, Dark);
                Beam(gear, new(side * 2.26f, -.18f, .31f), foot, .054f, Hull);
                Box(gear, foot, new(.89f, .2f, .96f), Copper);
            }
        return gear;
    }

    internal static void Ground(Node3D site, bool mars = false)
    {
        const int edge = LandingSite.Extent, step = LandingSite.Cell;
        const int count = 2 * edge / step + 1;
        using var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        for (int z = -edge; z <= edge; z += step)
            for (int x = -edge; x <= edge; x += step)
            {
                float y = (float)LandingSite.Node(x, z);
                tool.SetColor(new Color(mars ? "852e11" : "444448").Lightened(.048f * (float)Math.Cos(z * 5 + x * 13)));
                tool.AddVertex(new(x, y, z));
            }
        for (int z = 0; z < count - 1; z++)
            for (int x = 0; x < count - 1; x++)
            {
                int i = z * count + x;
                tool.AddIndex(i); tool.AddIndex(i + 1); tool.AddIndex(i + count);
                tool.AddIndex(i + 1); tool.AddIndex(i + count + 1); tool.AddIndex(i + count);
            }
        tool.GenerateNormals();
        site.AddChild(new MeshInstance3D { Mesh = tool.Commit(), MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 1 } });
        GroundDetails(site, mars);
    }

    internal static void GroundDetails(Node3D site, bool mars, bool regional = false)
    {
        var rock = Paint(mars ? "592b20" : "52515b");
        // The same mesh and material serve every rock. Keep the individual site transforms.
        var stones = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = new SphereMesh { RadialSegments = 24, Rings = 12, Material = rock },
            InstanceCount = 160
        };
        for (int i = 0; i < stones.InstanceCount; i++)
        {
            float a = i * 2.39f, r = 30 + i * .51f;
            float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
            var scale = new Vector3(1, .74f, .77f) * (.38f + i % 7 * .23f);
            double ground = regional ? LandingSite.Height(mars ? World.Mars : World.Moon, x, z) : LandingSite.Height(x, z);
            stones.SetInstanceTransform(i, new(Basis.Identity.Scaled(scale), new(x, (float)ground, z)));
        }
        site.AddChild(new MultiMeshInstance3D { Multimesh = stones });
        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.Tau / 16;
            Vector3 p = new(7 * Mathf.Cos(a), .045f, 7 * Mathf.Sin(a));
            Box(site, p, new(.4f, .09f, .4f), i % 4 == 0 ? Amber : Steel);
        }
        var sample = SurveyView.Render(LunarLanding.SamplePoint);
        Ball(site, sample + new Vector3(0, 0, -.8f), new(.88f, .72f, 1.14f), rock);
        Beam(site, sample + Vector3.Right, sample + new Vector3(1, 1.45f, 0), .026f, Steel);
        Box(site, sample + new Vector3(1, 1.45f, 0), new(.12f, .19f, .12f), Ice);
    }
}
