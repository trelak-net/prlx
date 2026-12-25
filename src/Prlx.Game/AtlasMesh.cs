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
        const int side = 2 * Half + 1;
        var grid = new Grid(side, side);
        var center = new Patch(side, side, Part.Center);
        var ring = new Patch(side, side, Part.Ring);
        for (int step = OuterStep; step >= 2; step /= 2)
        {
            double[] axis = Range(-Half * step, Half * step, 2 * Half);
            grid.Sample(_surface, _origin, axis, axis);
            var outer = step == OuterStep ? new Patch(side, side, Part.Ring, stitch: false) : ring;
            _levels.Add(new(Upload(grid, outer), Upload(grid, center), Math.Max(grid.Error, step * 0.5f), step));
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
                // Taper the outer rocks so the patch has no straight edge in the ridge view.
                double edge = Math.Min(120 - Math.Abs(x), 320 - Math.Abs(z + 64));
                size *= (float)Math.Min(1, edge / 48);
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
            {
                if (xs == middle && zs == middle) continue;
                var grid = new Grid(xs.Length, zs.Length);
                grid.Sample(_surface, _origin, xs, zs);
                Upload(grid, new Patch(xs.Length, zs.Length, Part.Globe, stitch: false));
            }
    }

    internal static Vector3 Render(Vec3 v) => new((float)v.X, (float)v.Y, (float)v.Z);

    // Workers write disjoint rows of plain arrays. Godot objects stay on the main thread.
    private sealed class Grid(int width, int height)
    {
        public readonly Vector3[] Points = new Vector3[width * height];
        public readonly Vector3[] Normals = new Vector3[width * height];
        public readonly Vector2[] UV = new Vector2[width * height];
        private readonly float[] _errors = new float[height];
        public float Error => _errors.Max();

        public void Sample(AtlasSurface surface, Vec3 origin, double[] xs, double[] zs)
        {
            Parallel.For(0, height, j =>
            {
                float v = (float)(0.5 - surface.Latitude / 180 + zs[j] / (Math.PI * AtlasSurface.Radius));
                for (int i = 0; i < width; i++)
                {
                    int k = j * width + i;
                    Points[k] = Render(surface.Point(xs[i], zs[j]) - origin);
                    UV[k] = new((float)(0.5 + surface.Longitude / 360 + xs[i] / (Math.Tau * AtlasSurface.LongitudeScale)), v);
                }
            });

            // Finish all rows before reading neighboring rows for the normals.
            Parallel.For(0, height, j =>
            {
                float error = 0;
                for (int i = 0; i < width; i++)
                {
                    int k = j * width + i;
                    Vector3 dx = Points[k + (i == width - 1 ? 0 : 1)] - Points[k - (i == 0 ? 0 : 1)];
                    Vector3 dz = Points[k + (j == height - 1 ? 0 : width)] - Points[k - (j == 0 ? 0 : width)];
                    Vector3 normal = dz.Cross(dx).Normalized();
                    Normals[k] = normal.IsZeroApprox() ? Render(surface.Radial(xs[i], zs[j])) : normal;
                    if (((i | j) & 1) == 0) continue;
                    // Compare a new vertex with the edge or diagonal it would replace.
                    int offset = (j % 2) * width - i % 2;
                    Vector3 midpoint = (Points[k + offset] + Points[k - offset]) / 2;
                    error = Math.Max(error, Points[k].DistanceTo(midpoint));
                }
                _errors[j] = error;
            });
        }
    }

    private enum Part { Globe, Ring, Center }

    // Every nested level has the same topology. Reuse its compact vertex map
    // and upload buffers after ArrayMesh has copied the previous level.
    private sealed class Patch
    {
        public readonly int[] Indices;
        public readonly int[] Samples;
        public readonly Vector3[] Points, Normals;
        public readonly Vector2[] UV;

        public Patch(int width, int height, Part part, bool stitch = true)
        {
            int cells = (width - 1) * (height - 1);
            int count = part switch
            {
                Part.Center => cells / 4,
                Part.Ring => cells * 3 / 4,
                _ => cells
            };
            Indices = new int[count * 6];
            var mapping = new int[width * height];
            var samples = new List<int>(count + width + height);
            int next = 0;

            int Index(int i, int j)
            {
                if (stitch)
                {
                    if (i == 0 || i == width - 1) j -= j % 2;
                    if (j == 0 || j == height - 1) i -= i % 2;
                }
                int k = j * width + i;
                if (mapping[k] == 0)
                {
                    samples.Add(k);
                    mapping[k] = samples.Count;
                }
                return mapping[k] - 1;
            }

            for (int j = 0; j < height - 1; j++)
                for (int i = 0; i < width - 1; i++)
                {
                    bool inside = i >= Half / 2 && i < Half * 3 / 2 && j >= Half / 2 && j < Half * 3 / 2;
                    if (part != Part.Globe && (part == Part.Center) != inside) continue;
                    int a = Index(i, j), b = Index(i + 1, j), c = Index(i, j + 1), d = Index(i + 1, j + 1);
                    Indices[next++] = a;
                    Indices[next++] = b;
                    Indices[next++] = c;
                    Indices[next++] = b;
                    Indices[next++] = d;
                    Indices[next++] = c;
                }
            Samples = samples.ToArray();
            Points = new Vector3[Samples.Length];
            Normals = new Vector3[Samples.Length];
            UV = new Vector2[Samples.Length];
        }
    }

    private MeshInstance3D Upload(Grid grid, Patch patch)
    {
        for (int i = 0; i < patch.Samples.Length; i++)
        {
            int k = patch.Samples[i];
            patch.Points[i] = grid.Points[k];
            patch.Normals[i] = grid.Normals[k];
            patch.UV[i] = grid.UV[k];
        }
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = patch.Points;
        arrays[(int)Mesh.ArrayType.Normal] = patch.Normals;
        arrays[(int)Mesh.ArrayType.TexUV] = patch.UV;
        arrays[(int)Mesh.ArrayType.Index] = patch.Indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        var part = new MeshInstance3D { Mesh = mesh, MaterialOverride = _material };
        _root.AddChild(part);
        return part;
    }

    public int Show(Vec3 eye, AtlasTrack track, double focalPixels)
    {
        _root.Position = Render(_origin - eye);
        _rocks.Visible = track.Clearance < RockVisibility;
        double pixelsPerMetre = focalPixels / track.Clearance;
        while (_active + 1 < _levels.Count && _levels[_active + 1].Error * pixelsPerMetre > 2) _active++;
        while (_active > 0 && _levels[_active].Error * pixelsPerMetre < 1.5) _active--;
        for (int i = 0; i < _levels.Count; i++)
        {
            _levels[i].Ring.Visible = i <= _active;
            _levels[i].Center.Visible = i == _active;
        }
        // The ridge pass extends beyond the finest grid. Report the ring below the camera.
        int level = _active;
        while (level > 0 && track.MapDistance > _levels[level].Step * Half) level--;
        return _levels[level].Step;
    }
}
