// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;
using Rotation = Prlx.Simulation.Rotation;

namespace Prlx.Game;

internal sealed class SurveyView
{
    internal readonly Node3D Root = new();
    private const float DefaultNear = .06f;
    public readonly Camera3D Camera = new() { Current = true, Near = DefaultNear, Far = 120000 };
    private readonly ShaderMaterial _sky = new() { Shader = GD.Load<Shader>("res://DeepSky.gdshader") };
    private readonly ShaderMaterial _points = new() { Shader = GD.Load<Shader>("res://Stars.gdshader") };
    private readonly DirectionalLight3D _sun = new() { LightEnergy = 1.8f, LightColor = new("fff0d9"), ShadowEnabled = true, DirectionalShadowMaxDistance = 120 };
    private readonly MeshInstance3D _stars = new()
    {
        IgnoreOcclusionCulling = true,
        ExtraCullMargin = 10000,
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
    };
    private readonly MeshInstance3D _wandering = new()
    {
        IgnoreOcclusionCulling = true,
        ExtraCullMargin = 10000,
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
    };
    private readonly ArrayMesh _movingPoints = new();
    private MeshInstance3D? _glare;
    private Vec3? _location;
    public Vec3 Eye { get; private set; }
    public Rotation Pose { get; private set; }
    internal readonly List<(string Id, Vector2 Pixel)> ScopeTargets = [];
    private bool _extras;

    internal void ExtraDiscs(Vector4[] discs)
    {
        if (discs.Length == 0 && !_extras) return;
        _extras = discs.Length > 0;
        int count = discs.Length;
        Array.Resize(ref discs, 6);
        foreach (var shader in new[] { _sky, _points })
        {
            shader.SetShaderParameter("extra_count", count);
            shader.SetShaderParameter("other_discs", discs);
        }
    }
    public static Vector3 Render(Vec3 d) => new((float)d.X, (float)d.Y, (float)d.Z);
    public static Basis Axes(Rotation a) => new(Render(a.Apply(Vec3.Right)), Render(a.Apply(Vec3.Up)), Render(a.Apply(Vec3.Back)));

    public SurveyView(Node parent, bool planetInFront = false)
    {
        parent.AddChild(Root);
        Root.AddChild(Camera);
        Root.AddChild(_stars);
        Root.AddChild(_wandering);
        Root.AddChild(_sun);
        Root.AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Sky,
                Sky = new Sky { SkyMaterial = _sky },
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new("abbfd6"),
                AmbientLightEnergy = .35f,
                AmbientLightSkyContribution = 0,
                ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled,
                TonemapMode = Godot.Environment.ToneMapper.Filmic,
                TonemapWhite = 4,
                GlowEnabled = true,
                GlowIntensity = .42f
            }
        });
        _sky.SetShaderParameter("planet_in_front", planetInFront);
        _sky.SetShaderParameter("north", Render(Frames.Equatorial(192.85948, 27.12825)));
        _sky.SetShaderParameter("center", Render(Frames.Equatorial(266.405, -28.936)));
        SetSystem(default);
    }

    public void SetSystem(Vec3 offset)
    {
        if (_location == offset) return;
        _location = offset;
        _stars.Mesh = PointMesh(Star.From(offset).Select(s => (s.Direction, s.Magnitude, s.ColorIndex ?? .46)));
        _stars.MaterialOverride = _points;
    }

    public void WanderingLights(List<(Vec3 Direction, double Magnitude, double ColorIndex)> points)
    {
        _wandering.Visible = points.Count > 0;
        if (!_wandering.Visible) return;
        _movingPoints.ClearSurfaces();
        PointMesh(points, _movingPoints);
        _wandering.Mesh = _movingPoints;
        _wandering.MaterialOverride = _points;
    }

    private static ArrayMesh PointMesh(IEnumerable<(Vec3 Direction, double Magnitude, double ColorIndex)> points, ArrayMesh? mesh = null)
    {
        using var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        Vector2[] corners = [new(-1, -1), new(-1, 1), new(1, -1), new(-1, 1), new(1, 1), new(1, -1)];
        foreach (var star in points)
        {
            tool.SetUV2(new((float)star.Magnitude, (float)star.ColorIndex));
            foreach (var uv in corners)
            {
                tool.SetUV(uv);
                tool.AddVertex(Render(star.Direction));
            }
        }
        return tool.Commit(mesh);
    }

    public static Vector4 Disc(Vec3 relative, double radius)
    {
        if (radius <= 0) return default;
        var d = Render(relative.Unit());
        double ratio = Math.Min(1, radius / relative.Length);
        // Store the squared chord to the limb. For distant planets the cosine
        // of the angular radius rounds to 1 in the shader, even at high zoom.
        double chordSquared = 2 * ratio * ratio / (1 + Math.Sqrt(1 - ratio * ratio));
        return new(d.X, d.Y, d.Z, (float)chordSquared);
    }

    // A single shadow map covers the local vehicle and its docking apparatus.
    internal void UseLocalShadows()
    {
        _sun.DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal;
        _sun.DirectionalShadowMaxDistance = 88;
        _sun.ShadowBias = .045f;
    }

    public void Aim(Vec3 eye, Rotation pose, double fov = 55, float near = DefaultNear)
    {
        Eye = eye;
        Pose = pose;
        Camera.Basis = Axes(pose);
        Camera.Fov = (float)fov;
        Camera.Near = near;
    }

    public void Place(Node3D model, Vec3 center, Rotation pose)
    {
        model.Transform = new(Axes(pose), Render(center - Eye));
    }

    public Vector2? Project(Vec3 direction)
    {
        Vec3 p = Pose.Inverse.Apply(direction);
        if (p.Z >= 0) return null;
        float focal = 360 / Mathf.Tan(Mathf.DegToRad(Camera.Fov * .5f));
        return new Vector2(640, 360) + new Vector2((float)p.X, (float)-p.Y) * (focal / (float)-p.Z);
    }

    private string? _primaryMap, _secondaryMap;

    internal void MapDiscs(string? primary, string? secondary, double time, double pixel,
        Vec3 primarySun, Vec3 secondarySun)
    {
        void Bind(string slot, string? id, ref string? last, Vec3 light)
        {
            if (id != last)
            {
                _sky.SetShaderParameter(slot + "_mapped", id != null);
                if (id != null) _sky.SetShaderParameter(slot + "_map", PlanetMaps.Get(id).Texture);
                var relief = id == null ? null : PlanetMaps.Slopes(id);
                _sky.SetShaderParameter(slot + "_relief", relief != null);
                if (relief != null) _sky.SetShaderParameter(slot + "_slopes", relief);
                last = id;
            }
            if (id == null) return;
            _sky.SetShaderParameter(slot + "_local", PlanetMaps.ToLocal(id, time));
            _sky.SetShaderParameter(slot + "_light", Render(light.Unit()));
        }
        Bind("planet", primary, ref _primaryMap, primarySun);
        Bind("satellite", secondary, ref _secondaryMap, secondarySun);
        _sky.SetShaderParameter("pixel_angle", (float)pixel);
    }

    public void Light(Vec3 sun, Vector4 planet, Color tint, Vector4 satellite = default, double exposure = 1,
        double radius = .0047, double visible = 1, Vec3 beta = default, Color? satelliteTint = null,
        bool planetAir = true, bool satelliteAir = false, bool flightCamera = false)
    {
        _sun.Basis = Axes(Frames.Look(-sun, Vec3.Back));
        _sun.LightEnergy = (float)(1.8 * visible);
        foreach (var shader in new[] { _sky, _points })
        {
            shader.SetShaderParameter("planet", planet);
            shader.SetShaderParameter("satellite", satellite);
            shader.SetShaderParameter("exposure", (float)exposure);
        }
        _sky.SetShaderParameter("planet_air", planetAir);
        _sky.SetShaderParameter("satellite_air", satelliteAir);
        _sky.SetShaderParameter("tint", new Vector3(tint.R, tint.G, tint.B));
        var color = satelliteTint ?? new Color(.39f, .32f, .25f);
        _sky.SetShaderParameter("moon_tint", new Vector3(color.R, color.G, color.B));
        _sky.SetShaderParameter("solar", Render(sun.Unit()));
        _sky.SetShaderParameter("sun_radius", (float)radius);
        _sky.SetShaderParameter("visible", (float)visible);
        _sky.SetShaderParameter("camera_glare", flightCamera);
        if (_glare != null || flightCamera) Glare(sun, radius, flightCamera ? visible : 0);
        _points.SetShaderParameter("beta", Render(beta));
    }

    private void Glare(Vec3 sun, double radius, double visible)
    {
        // Skip the depth texture and transparent pass while the Sun is out of view.
        if (visible <= 0 || Project(sun) is not { X: > 0 and < 1280, Y: > 0 and < 720 } pixel)
        {
            if (_glare != null) _glare.Visible = false;
            return;
        }
        if (_glare == null)
        {
            _glare = new MeshInstance3D
            {
                Name = "SolarGlare",
                Mesh = new QuadMesh { Size = new(2, 2) },
                MaterialOverride = new ShaderMaterial { Shader = GD.Load<Shader>("res://SolarGlare.gdshader"), RenderPriority = 100 },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                IgnoreOcclusionCulling = true,
                ExtraCullMargin = 2
            };
            Camera.AddChild(_glare);
        }
        _glare.Visible = true;
        var material = (ShaderMaterial)_glare.MaterialOverride;
        material.SetShaderParameter("source_uv", pixel / new Vector2(1280, 720));
        material.SetShaderParameter("angular_radius", (float)radius);
        material.SetShaderParameter("visible_fraction", (float)visible);
    }
}
