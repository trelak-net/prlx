// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

/// <summary>Nested grids centered on the inspection path. All resolutions are resident.</summary>
internal sealed class AtlasMesh
{
    public const double RockVisibility = 480;
    private const int Half = 128;
    private const int OuterStep = 2048;
    private const int Extent = OuterStep * Half;
    private readonly AtlasSurface _surface;
    private readonly ShaderMaterial _material;
    private readonly Node3D _root = new();
    private readonly List<Level> _levels = [];
    private readonly Node3D _rocks = new();
    private readonly Vec3 _origin;
    private int _active;
    private record Level(MeshInstance3D Ring, MeshInstance3D Center, float Error, int Step);

    public AtlasMesh(Node3D scene, AtlasSurface surface, string directory)
    {
        _surface = surface;
        _origin = surface.Point(0, 0);
        _material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Regolith.gdshader") };
        using var image = Image.LoadFromFile(Path.Combine(directory, "moon.jpg"));
        if (image == null || image.IsEmpty()) throw new InvalidDataException("Invalid lunar albedo map.");
        image.GenerateMipmaps();
        _material.SetShaderParameter("moon", ImageTexture.CreateFromImage(image));
        byte[] grain = new byte[256 * 256];
        new Random(703).NextBytes(grain);
        using var dust = Image.CreateFromData(256, 256, false, Image.Format.R8, grain);
        dust.GenerateMipmaps();
        _material.SetShaderParameter("dust", ImageTexture.CreateFromImage(dust));
        scene.AddChild(_root);
        BuildGlobe();
        for (int step = OuterStep; step >= 2; step /= 2)
        {
            double[] axis = Range(-Half * step, Half * step, 2 * Half);
            Grid(axis, axis, step);
        }
        BuildRocks();
    }

    // Generated detail stays fixed in map coordinates as the camera moves.
    private void BuildRocks()
    {
        var random = new Random(4719);
        var rock = new SphereMesh
        {
            RadialSegments = 6,
            Rings = 2,
            Material = new StandardMaterial3D { AlbedoColor = new("746f69"), Roughness = 1 }
        };
        _root.AddChild(_rocks);
        for (int tile = -6; tile < 4; tile++)
        {
            var group = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = rock,
                InstanceCount = 540
            };
            for (int i = 0; i < group.InstanceCount; i++)
            {
                double x = random.NextDouble() * 240 - 120;
                double z = (tile + random.NextDouble()) * 64;
                float size = 0.12f + (float)Math.Pow(random.NextDouble(), 7) * 1.8f;
                var axis = Basis.FromEuler(new(random.NextSingle() - 0.5f, random.NextSingle() * 6, random.NextSingle() - 0.5f));
                var shape = axis * Basis.FromScale(new Vector3(1, 0.4f + random.NextSingle() * 0.45f, 0.7f) * size);
                group.SetInstanceTransform(i, new(shape, Render(_surface.Point(x, z) - _origin)));
            }
            _rocks.AddChild(new MultiMeshInstance3D { Multimesh = group });
        }
    }

    private static double[] Range(double min, double max, int cells) =>
        Enumerable.Range(0, cells + 1).Select(i => min + (max - min) * i / cells).ToArray();

    private void BuildGlobe()
    {
        double half = Math.PI * AtlasSurface.LongitudeScale;
        double north = (_surface.Latitude - 90) * AtlasSurface.Radius / AtlasSurface.Degrees;
        double south = (_surface.Latitude + 90) * AtlasSurface.Radius / AtlasSurface.Degrees;
        double[] middle = Range(-Extent, Extent, 2 * Half);
        double[][] columns = [Range(-half, -Extent, 192), middle, Range(Extent, half, 192)];
        double[][] rows = [Range(north, -Extent, 64), middle, Range(Extent, south, 160)];
        foreach (var xs in columns)
            foreach (var zs in rows)
                if (xs != middle || zs != middle) Grid(xs, zs, 0);
    }

    internal static Vector3 Render(Vec3 v) => new((float)v.X, (float)v.Y, (float)v.Z);

    private void Grid(double[] xs, double[] zs, int step)
    {
        int width = xs.Length, height = zs.Length;
        var vertices = new Vector3[width * height];
        var normals = new Vector3[vertices.Length];
        var uv = new Vector2[vertices.Length];
        var ring = new List<int>();
        var center = new List<int>();
        float error = 0;
        for (int j = 0; j < height; j++)
            for (int i = 0; i < width; i++)
            {
                int k = j * width + i;
                vertices[k] = Render(_surface.Point(xs[i], zs[j]) - _origin);
                uv[k] = new((float)(0.5 + _surface.Longitude / 360 + xs[i] / (Math.Tau * AtlasSurface.LongitudeScale)),
                    (float)(0.5 - _surface.Latitude / 180 + zs[j] / (Math.PI * AtlasSurface.Radius)));
            }

        // Collapse odd outer vertices onto the coarser neighbor's shared samples.
        int Index(int i, int j)
        {
            if (step > 0 && step < OuterStep)
            {
                if (i == 0 || i == width - 1) j -= j % 2;
                if (j == 0 || j == height - 1) i -= i % 2;
            }
            return j * width + i;
        }

        for (int j = 0; j < height; j++)
            for (int i = 0; i < width; i++)
            {
                int k = j * width + i;
                Vector3 dx = vertices[k + (i == width - 1 ? 0 : 1)] - vertices[k - (i == 0 ? 0 : 1)];
                Vector3 dz = vertices[k + (j == height - 1 ? 0 : width)] - vertices[k - (j == 0 ? 0 : width)];
                Vector3 normal = dz.Cross(dx).Normalized();
                normals[k] = normal.IsZeroApprox() ? Render(_surface.Radial(xs[i], zs[j])) : normal;
                if (step != 0 && ((i | j) & 1) != 0)
                {
                    // Compare a new vertex with the edge or diagonal it would replace.
                    int offset = (j % 2) * width - i % 2;
                    Vector3 middle = (vertices[k + offset] + vertices[k - offset]) / 2;
                    error = Math.Max(error, vertices[k].DistanceTo(middle));
                }
                if (i == width - 1 || j == height - 1) continue;
                bool inside = step > 0 && i >= Half / 2 && i < Half * 3 / 2 && j >= Half / 2 && j < Half * 3 / 2;
                var indices = inside ? center : ring;
                int a = Index(i, j), b = Index(i + 1, j), c = Index(i, j + 1), d = Index(i + 1, j + 1);
                indices.Add(a); indices.Add(b); indices.Add(c);
                indices.Add(b); indices.Add(d); indices.Add(c);
            }

        MeshInstance3D Build(List<int> indices)
        {
            using var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = vertices;
            arrays[(int)Mesh.ArrayType.Normal] = normals;
            arrays[(int)Mesh.ArrayType.TexUV] = uv;
            arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            var part = new MeshInstance3D { Mesh = mesh, MaterialOverride = _material };
            _root.AddChild(part);
            return part;
        }
        var outer = Build(ring);
        if (step > 0) _levels.Add(new(outer, Build(center), Math.Max(error, step * 0.5f), step));
    }

    public int Show(Vec3 eye, double clearance, double focalPixels)
    {
        _root.Position = Render(_origin - eye);
        _rocks.Visible = clearance < RockVisibility;
        double pixelsPerMetre = focalPixels / clearance;
        while (_active + 1 < _levels.Count && _levels[_active + 1].Error * pixelsPerMetre > 2) _active++;
        while (_active > 0 && _levels[_active].Error * pixelsPerMetre < 1.5) _active--;
        for (int i = 0; i < _levels.Count; i++)
        {
            _levels[i].Ring.Visible = i <= _active;
            _levels[i].Center.Visible = i == _active;
        }
        return _levels[_active].Step;
    }
}
