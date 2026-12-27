// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

/// <summary>A generated landscape fixed to the rotating landing site. Dimensions are in metres.</summary>
internal sealed class LandingTerrain : IDisposable
{
    private readonly Node3D _root, _details;
    private readonly ArrayMesh _mesh;
    private readonly StandardMaterial3D _soil, _blend;
    private bool _solid = true;
    internal bool Mars { get; }
    internal bool Visible { set => _root.Visible = value; }

    internal LandingTerrain(Node3D parent, bool mars)
    {
        Mars = mars;
        _root = Models.Add(parent);
        _details = Models.Add(_root);
        Models.GroundDetails(_details, mars);
        var tint = new Color(mars ? "b76949" : "a5a4a8");
        _soil = new() { VertexColorUseAsAlbedo = true, Roughness = 1, AlbedoColor = tint, AlbedoTexture = Grain() };
        _blend = (StandardMaterial3D)_soil.Duplicate();
        _blend.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        _mesh = MeshForSite(mars);
        _mesh.SurfaceSetMaterial(0, _soil);
        _mesh.SurfaceSetMaterial(1, _blend);
        _root.AddChild(new MeshInstance3D { Name = "LandingSurface", Mesh = _mesh });
        if (DisplayServer.GetName() != "headless") PrepareMaterials(parent);
    }

    // OpenGL compiles each material on its first draw. Draw the site once at the orbit
    // review so that neither the horizon nor the rocks interrupt an active descent.
    private void PrepareMaterials(Node3D parent)
    {
        var preview = new SubViewport
        {
            Size = new(32, 32),
            OwnWorld3D = true,
            Msaa3D = parent.GetViewport().Msaa3D,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Once
        };
        parent.AddChild(preview);
        preview.AddChild(new Camera3D
        {
            Position = Vector3.Up * 60,
            RotationDegrees = new(-90, 0, 0),
            Environment = parent.GetWorld3D().Environment
        });
        preview.AddChild(new DirectionalLight3D
        {
            RotationDegrees = new(-45, 0, 0),
            ShadowEnabled = true,
            DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal
        });
        preview.AddChild(new MeshInstance3D { Mesh = _mesh });
        preview.AddChild(_details.Duplicate());
        RenderingServer.Singleton.Connect(RenderingServer.SignalName.FramePostDraw,
            new Callable(preview, Node.MethodName.QueueFree), (uint)GodotObject.ConnectFlags.OneShot);
    }

    // Sample a fixed patch of soil with mipmaps. Vertex stripes alias at orbital distances.
    private static ImageTexture Grain()
    {
        const int size = 512;
        byte[] grain = new byte[size * size];
        new Random(703).NextBytes(grain);
        for (int i = 0; i < grain.Length; i++) grain[i] = (byte)(196 + grain[i] * 59 / 255);
        using var image = Image.CreateFromData(size, size, false, Image.Format.L8, grain);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    public void Dispose()
    {
        Visible = false;
        _root.QueueFree();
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
        // Only the distant rim blends with the planet once the site is in view.
        // Opaque ground writes depth and hides stars and farther slopes behind the skyline.
        _blend.AlbedoColor = new(_soil.AlbedoColor, (float)fade);
        bool solid = fade >= 1;
        if (solid != _solid)
        {
            _solid = solid;
            _mesh.SurfaceSetMaterial(0, solid ? _soil : _blend);
        }
        _details.Visible = distance < 8000;
        // Keep the entire patch inside the camera's far plane without changing its angular size.
        // Return to a 1:1 scale before the final approach and local shadow pass.
        double scale = Math.Min(1, (view.Camera.Far - 1000) / (distance + Range * 1.42));
        _root.Transform = new(SurveyView.Axes(frame).Scaled(Vector3.One * (float)scale), SurveyView.Render(delta * scale));
    }

    private const int Range = 64000;
    private const int Inner = LandingSite.Extent / LandingSite.Cell;
    internal const int Outer = 96;

    // Keep every vertex and triangle under the walking area identical to LandingSite.Height.
    internal static (double X, double Z) Coordinates(int x, int z)
    {
        // Grow both axes on the same square ring. Independent axes leave thin strips
        // of three-metre cells running through the entire regional mesh.
        int ring = Math.Max(Math.Abs(x), Math.Abs(z));
        if (ring <= Inner) return (x * LandingSite.Cell, z * LandingSite.Cell);
        double extra = (Range - LandingSite.Extent - Outer * LandingSite.Cell) *
            Math.Pow((ring - Inner) / (double)Outer, 3);
        double spacing = LandingSite.Cell + extra / ring;
        return (x * spacing, z * spacing);
    }

    internal static FastNoiseLite RegionalNoise(bool mars) =>
        new() { Seed = mars ? 4 : 301, Frequency = .00034f, FractalOctaves = 5 };

    internal static double Relief(double x, double z, bool mars, FastNoiseLite noise)
    {
        double edge = Math.Max(Math.Abs(x), Math.Abs(z));
        if (edge <= LandingSite.Extent) return LandingSite.Node(x, z);
        double radius = mars ? MarsSystem.Radius : LunarSystem.MoonRadius;
        double curvature = Math.Sqrt(radius * radius - x * x - z * z) - radius;
        double rim = Math.Sqrt(Math.Pow(x + 22000, 2) + Math.Pow(z + (mars ? 9200 : 5100), 2)) / 14600;
        double basin = 1100 * Math.Exp(-90 * (rim - 1) * (rim - 1)) - 1550 * Math.Max(0, 1 - rim * rim);
        double ridges = 230 * noise.GetNoise2D((float)x, (float)z) + 35;
        double weight = SurfaceView.Ease((edge - LandingSite.Extent) / 700);
        double region = curvature + basin + ridges;
        return weight == 1 ? region : (1 - weight) * LandingSite.Node(x, z) + weight * region;
    }

    private static ArrayMesh MeshForSite(bool mars)
    {
        const int half = Inner + Outer, count = 2 * half + 1;
        double radius = mars ? MarsSystem.Radius : LunarSystem.MoonRadius;
        using var regional = RegionalNoise(mars);
        using var dust = new FastNoiseLite { Seed = mars ? 2 : 5, Frequency = .018f, FractalOctaves = 4 };
        // Build in managed memory and upload once. Adjacent triangles share the same seam vertices.
        var points = new Vector3[count * count];
        var normals = new Vector3[points.Length];
        var colors = new Color[points.Length];
        var uv = new Vector2[points.Length];
        var indices = new int[6 * (count - 1) * (count - 1)];
        int vertex = 0;
        for (int row = -half; row <= half; row++)
            for (int column = -half; column <= half; column++)
            {
                var (x, z) = Coordinates(column, row);
                double h = Relief(x, z, mars, regional);
                double r = Math.Sqrt(x * x + z * z);
                float alpha = (float)SurfaceView.Ease((Range - r) / 25000);
                double height = h + radius - Math.Sqrt(radius * radius - r * r);
                float local = (float)SurfaceView.Ease(1 - r / 1600);
                float shade = (float)(.73 + .22 * Math.Tanh(height / 240));
                shade += local * .24f * dust.GetNoise2D((float)x, (float)z);
                colors[vertex] = new(shade, shade, shade, alpha);
                uv[vertex] = new((float)x / 64, (float)z / 64);
                points[vertex++] = new((float)x, (float)h, (float)z);
            }
        int center = 0, rim = indices.Length;
        for (int z = 0; z < count; z++)
            for (int x = 0; x < count; x++)
            {
                int i = z * count + x;
                // Average the local slope over three cells to suppress shading from sub-cell ripples.
                int step = Math.Max(Math.Abs(x - half), Math.Abs(z - half)) < Inner ? 3 : 1;
                var dx = points[x == count - 1 ? i : i + step] - points[x == 0 ? i : i - step];
                var dz = points[z == count - 1 ? i : i + count * step] - points[z == 0 ? i : i - count * step];
                var normal = dz.Cross(dx).Normalized();
                normals[i] = normal;
                // Darken steep slopes where the ground receives less light from the sky.
                float ambient = .35f + .65f * normal.Y;
                colors[i] *= new Color(ambient, ambient, ambient);
                if (x == count - 1 || z == count - 1) continue;
                bool opaque = colors[i].A == 1 && colors[i + 1].A == 1 &&
                    colors[i + count].A == 1 && colors[i + count + 1].A == 1;
                int index = opaque ? center : rim - 6;
                if (opaque) center += 6;
                else rim -= 6;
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
        arrays[(int)Mesh.ArrayType.TexUV] = uv;
        var mesh = new ArrayMesh();
        arrays[(int)Mesh.ArrayType.Index] = indices[..center];
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        arrays[(int)Mesh.ArrayType.Index] = indices[rim..];
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
