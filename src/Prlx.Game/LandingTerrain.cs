// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

/// <summary>A sampled landscape fixed to the rotating landing site. Dimensions are in metres.</summary>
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
        Models.GroundDetails(_details, mars, regional: true);
        _soil = new()
        {
            VertexColorUseAsAlbedo = true,
            Roughness = 1,
            AlbedoTexture = PlanetMaps.Get(mars ? World.Mars : World.Moon).Texture,
            DetailEnabled = true,
            DetailAlbedo = Grain(),
            DetailUVLayer = BaseMaterial3D.DetailUV.UV2,
            DetailBlendMode = BaseMaterial3D.BlendModeEnum.Mul
        };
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
        // Include the first powered frame and the semitransparent terrain variant.
        preview.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { Height = 1, BottomRadius = .72f, TopRadius = .01f, RadialSegments = 16 },
            MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://Exhaust.gdshader") },
            Position = Vector3.Up * 24,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        preview.AddChild(new MeshInstance3D { Mesh = _mesh });
        preview.AddChild(new MeshInstance3D { Mesh = _mesh, MaterialOverride = _blend, Position = Vector3.Up * 5 });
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

    internal void Place(SurveyView view, FlightSession flight) =>
        Place(view, flight.SurfaceOrigin, flight.SurfaceFrame, flight.Seconds);

    internal void Place(SurveyView view, Vec3 origin, Rotation frame, double seconds)
    {
        Vec3 delta = origin - view.Eye;
        // Anchor the local albedo to the same meridian as the sky disc. The two
        // frames co-rotate, so only a new landing site changes the offset.
        var normal = PlanetMaps.ToLocal(Mars ? World.Mars : World.Moon, seconds) *
            SurveyView.Render(frame.Apply(Vec3.Up));
        float u = .5f + MathF.Atan2(-normal.X, normal.Y) / MathF.Tau;
        if (_soil.Uv1Offset.Y == 0 || Math.Abs(_soil.Uv1Offset.X - u) > 1e-6f)
            _soil.Uv1Offset = _blend.Uv1Offset = new(u, .5f, 0);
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

    private const int Range = LandingSite.Range, Inner = LandingSite.Inner, Outer = LandingSite.Outer;

    private static ArrayMesh MeshForSite(bool mars)
    {
        const int half = Inner + Outer, count = 2 * half + 1;
        double radius = mars ? MarsSystem.Radius : LunarSystem.MoonRadius;
        string id = mars ? World.Mars : World.Moon;
        using var dust = new FastNoiseLite { Seed = mars ? 2 : 5, Frequency = .018f, FractalOctaves = 4 };
        // Build in managed memory and upload once. Adjacent triangles share the same seam vertices.
        var points = new Vector3[count * count];
        var normals = new Vector3[points.Length];
        var colors = new Color[points.Length];
        var uv = new Vector2[points.Length];
        var grain = new Vector2[points.Length];
        var indices = new int[6 * (count - 1) * (count - 1)];
        int vertex = 0;
        for (int row = -half; row <= half; row++)
            for (int column = -half; column <= half; column++)
            {
                var (x, z) = LandingSite.Coordinates(column, row);
                double h = LandingSite.Vertex(id, x, z);
                double r = Math.Sqrt(x * x + z * z);
                float alpha = (float)SurfaceView.Ease((Range - r) / 25000);
                double height = h + radius - Math.Sqrt(radius * radius - r * r);
                float local = (float)SurfaceView.Ease(1 - r / 1600);
                float shade = (float)(.73 + .22 * Math.Tanh(height / 240));
                shade += local * .24f * dust.GetNoise2D((float)x, (float)z);
                colors[vertex] = new(shade, shade, shade, alpha);
                double radial = Math.Sqrt(radius * radius - r * r);
                uv[vertex] = new((float)(-Math.Atan2(x, radial) / Math.Tau), (float)(-Math.Asin(z / radius) / Math.PI));
                grain[vertex] = new((float)x / 64, (float)z / 64);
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
        arrays[(int)Mesh.ArrayType.TexUV2] = grain;
        var mesh = new ArrayMesh();
        arrays[(int)Mesh.ArrayType.Index] = indices[..center];
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        arrays[(int)Mesh.ArrayType.Index] = indices[rim..];
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
