// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

/// <summary>A generated landscape fixed to the rotating landing site. Dimensions are in metres.</summary>
internal sealed class LandingTerrain : IDisposable
{
    private readonly Node3D _root, _details;
    private readonly StandardMaterial3D _soil = new()
    {
        VertexColorUseAsAlbedo = true,
        Roughness = 1,
        Transparency = BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass
    };
    internal bool Mars { get; }
    internal bool Visible { set => _root.Visible = value; }

    internal LandingTerrain(Node3D parent, bool mars)
    {
        Mars = mars;
        _root = Models.Add(parent);
        _details = Models.Add(_root);
        Models.GroundDetails(_details, mars);
        _root.AddChild(new MeshInstance3D { Mesh = MeshForSite(mars), MaterialOverride = _soil });
    }

    public void Dispose()
    {
        Visible = false;
        _root.QueueFree();
        _soil.Dispose();
    }

    internal void Place(SurveyView view, FlightSession flight)
    {
        Vec3 delta = flight.SurfaceOrigin - view.Eye;
        var frame = flight.SurfaceFrame;
        // Fade in at the limb. At close range the local terrain itself determines the skyline.
        double distance = delta.Length;
        double elevation = -delta.Dot(frame.Apply(Vec3.Up));
        double fade = SurfaceView.Ease(elevation / 30000 + 1 - SurfaceView.Ease(distance / 100000));
        Visible = fade > 0;
        if (fade <= 0) return;
        _soil.AlbedoColor = new(1, 1, 1, (float)fade);
        _details.Visible = distance < 8000;
        // Keep the entire patch inside the camera's far plane without changing its angular size.
        // Return to a 1:1 scale before the final approach and local shadow pass.
        double scale = Math.Min(1, (view.Camera.Far - 1000) / (distance + Range * 1.42));
        _root.Transform = new(SurveyView.Axes(frame).Scaled(Vector3.One * (float)scale), SurveyView.Render(delta * scale));
    }

    private const int Range = 64000;
    private const int Inner = LandingSite.Extent / LandingSite.Cell;
    private const int Outer = 96;

    // Keep every vertex and triangle under the walking area identical to LandingSite.Height.
    internal static double Coordinate(int i)
    {
        int n = Math.Abs(i) - Inner;
        return i * LandingSite.Cell + Math.Sign(i) * (Range - LandingSite.Extent - Outer * LandingSite.Cell) *
            Math.Pow(Math.Max(0, n) / (double)Outer, 3);
    }

    internal static double Relief(double x, double z, bool mars)
    {
        double edge = Math.Max(Math.Abs(x), Math.Abs(z));
        if (edge <= LandingSite.Extent) return LandingSite.Node(x, z);
        double radius = mars ? MarsSystem.Radius : LunarSystem.MoonRadius;
        double curvature = Math.Sqrt(radius * radius - x * x - z * z) - radius;
        double rim = Math.Sqrt(Math.Pow(x + 22000, 2) + Math.Pow(z + (mars ? 9200 : 5100), 2)) / 14600;
        double basin = 1100 * Math.Exp(-90 * (rim - 1) * (rim - 1)) - 1550 * Math.Max(0, 1 - rim * rim);
        double ridges = 85 * Math.Sin(.00078 * x + .00021 * z) * Math.Cos(.00048 * z) +
            20 * Math.Sin(.0031 * z - .0025 * x) + 35;
        double weight = SurfaceView.Ease((edge - LandingSite.Extent) / 700);
        double region = curvature + basin + ridges;
        return weight == 1 ? region : (1 - weight) * LandingSite.Node(x, z) + weight * region;
    }

    private static ArrayMesh MeshForSite(bool mars)
    {
        const int half = Inner + Outer, count = 2 * half + 1;
        var axis = Enumerable.Range(-half, count).Select(Coordinate).ToArray();
        var soil = new Color(mars ? "852e11" : "444448");
        // Build in managed memory and upload once. Adjacent triangles share the same seam vertices.
        var points = new Vector3[count * count];
        var normals = new Vector3[points.Length];
        var colors = new Color[points.Length];
        var indices = new int[6 * (count - 1) * (count - 1)];
        int vertex = 0;
        foreach (double z in axis)
            foreach (double x in axis)
            {
                double h = Relief(x, z, mars);
                double r = Math.Sqrt(x * x + z * z);
                float alpha = (float)SurfaceView.Ease((Range - r) / 25000);
                var color = soil.Lightened(.045f * (float)Math.Cos(z * 5 + x * 13));
                colors[vertex] = new(color, alpha);
                points[vertex++] = new((float)x, (float)h, (float)z);
            }
        int index = 0;
        for (int z = 0; z < count; z++)
            for (int x = 0; x < count; x++)
            {
                int i = z * count + x;
                var dx = points[x == count - 1 ? i : i + 1] - points[x == 0 ? i : i - 1];
                var dz = points[z == count - 1 ? i : i + count] - points[z == 0 ? i : i - count];
                normals[i] = dz.Cross(dx).Normalized();
                if (x == count - 1 || z == count - 1) continue;
                indices[index++] = i;
                indices[index++] = i + 1;
                indices[index++] = i + count;
                indices[index++] = i + 1;
                indices[index++] = i + count + 1;
                indices[index++] = i + count;
            }
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
