// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;
using Rotation = Prlx.Simulation.Rotation;

namespace Prlx.Game;

internal static partial class Models
{
    internal static void SliceMaterials(Node3D root, List<MeshInstance3D> slices)
    {
        var materials = new Dictionary<StandardMaterial3D, ShaderMaterial>();
        foreach (var node in root.GetChildren())
        {
            if (node is not MeshInstance3D { MaterialOverride: StandardMaterial3D original } mesh) continue;
            if (!materials.TryGetValue(original, out var material))
            {
                material = new() { Shader = GD.Load<Shader>("res://HullSlice.gdshader") };
                material.SetShaderParameter("paint", original.AlbedoColor);
                material.SetShaderParameter("metal", original.Metallic);
                material.SetShaderParameter("glow", original.EmissionEnabled ? original.EmissionEnergyMultiplier : 0f);
                materials.Add(original, material);
            }
            mesh.MaterialOverride = material;
            slices.Add(mesh);
        }
    }

    internal static Node3D Gateway(Node parent)
    {
        var gate = Add(parent);
        var basalt = Paint("263441", .76f);
        var brass = Paint("bb884a", .73f);
        var silver = Paint("b9ccd1", .84f);
        Ring(gate, default, 12.5f, 1.45f, basalt);
        for (int s = -1; s <= 1; s += 2)
        {
            Ring(gate, new(0, 0, s * .75f), 11.46f, .22f, brass);
            Ring(gate, new(0, 0, s * .85f), 11.26f, .047f, Ice);
            Ring(gate, new(0, 0, s * 1.47f), 12.37f, .08f, silver);
            Ring(gate, new(0, 0, s * 1.15f), 13.42f, .09f, brass);
        }
        for (int i = 0; i < 48; i++)
        {
            float a = Mathf.Tau * i / 48;
            bool spine = i % 4 == 0;
            Box(gate, Radial(a, 12.76f, 0), new(spine ? 2.55f : 1.52f, 1.51f, spine ? 3.64f : 2.92f), spine ? brass : basalt, a);
            for (int s = -1; s <= 1; s += 2)
            {
                float z = s * (spine ? 1.85f : 1.49f);
                Box(gate, Radial(a, 12.79f, z), new(spine ? 2.11f : 1.36f, 1.28f, .16f), spine ? basalt : silver, a);
                if (spine)
                {
                    Box(gate, Radial(a, 12.74f, z + s * .12f), new(1.51f, .32f, .12f), Ice, a);
                    Box(gate, Radial(a, 13.66f, z + s * .1f), new(.16f, 1.02f, .18f), brass, a);
                }
                else Box(gate, Radial(a, 12.74f, z + s * .1f), new(.78f, .84f, .14f), Dark, a);
            }
            if (i % 3 == 0) Tube(gate, Radial(a, 11.7f, 0), .115f, 3.15f, Amber);
        }
        return gate;
    }

    internal static Node3D Instrument(Node parent)
    {
        var probe = Add(parent);
        Ball(probe, default, new(.64f, .64f, .64f), Copper);
        Ring(probe, default, .33f, .05f, Ice);
        Box(probe, default, new(1.75f, .31f, .08f), Glass);
        Tube(probe, default, .11f, .85f, Ice);
        return probe;
    }
}

internal sealed class PassageView
{
    private readonly Node3D _gate, _probe, _otherShip, _otherProbe;
    private readonly SubViewport _window;
    private readonly SurveyView _other;
    private readonly MeshInstance3D _aperture;
    private readonly List<MeshInstance3D> _slices = [];
    public int EyeSystem { get; private set; }

    public PassageView(Node parent)
    {
        _gate = Models.Gateway(parent);
        _probe = Models.Instrument(parent);
        _window = new SubViewport { Size = new(960, 540), OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled };
        parent.AddChild(_window);
        _other = new(_window);
        _otherProbe = Models.Instrument(_other.Root);
        _otherShip = Models.Add(_other.Root);
        Models.Vehicle(_otherShip, new Thrusters(_otherShip, Voyage.ShipType), -4);
        Models.SliceMaterials(_otherShip, _slices);
        var shader = new ShaderMaterial { Shader = GD.Load<Shader>("res://Aperture.gdshader") };
        shader.SetShaderParameter("far_image", _window.GetTexture());
        _aperture = new()
        {
            Mesh = new QuadMesh { Size = new(22.18f, 22.18f) },
            MaterialOverride = shader,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        _gate.AddChild(_aperture);
    }

    private static void Light(SurveyView view, Voyage f, int id)
    {
        var site = f.Site(id);
        var eye = view.Eye;
        view.SetSystem(site.Parsecs);
        view.Light(id == 0 ? f.Sky.Sun - eye : site.Sun, SurveyView.Disc(-eye, site.Radius), new Color(site.Tint),
            id == 0 ? SurveyView.Disc(f.Sky.Phobos.Position - eye, MarsSystem.PhobosRadius) : default,
            1.65, id == 0 ? .0031 : .0065, satelliteTint: new("79685c"));
    }

    public void Render(Voyage f, SurveyView view, Node3D model, Vec3 eye, Rotation pose)
    {
        var link = f.Link;
        var ship = f.Ship;
        EyeSystem = f.CurrentId;
        _probe.Visible = _otherProbe.Visible = false;
        _window.RenderTargetUpdateMode = f.Open ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
        _aperture.Visible = f.Open;
        _gate.Visible = f.Fix.HasValue;
        if (link is { Open: true })
        {
            var camera = new Body(eye, default, pose, default);
            bool before = Passage.Local(f.Contact, eye).Z * link.Side >= 0;
            EyeSystem = before ? link.From : link.To;
            int otherId = before ? link.To : link.From;
            var here = f.Gate(EyeSystem);
            var there = f.Gate(otherId);
            if (EyeSystem != f.CurrentId)
            {
                camera = Passage.Map(there, here, camera);
                ship = Passage.Map(there, here, ship);
            }
            eye = camera.Position;
            pose = camera.Attitude;
            var farEye = Passage.Map(here, there, camera);
            _other.Aim(farEye.Position, farEye.Attitude, 54);
            Light(_other, f, otherId);
            var farHull = Passage.Map(here, there, ship);
            _other.Place(_otherShip, farHull.Position, farHull.Attitude);
            Vec3 normal = there.Attitude.Apply(Vec3.Back) * (before ? -link.Side : link.Side);
            var plane = new Vector4((float)normal.X, (float)normal.Y, (float)normal.Z, (float)normal.Dot(farEye.Position - there.Position));
            foreach (var mesh in _slices) mesh.SetInstanceShaderParameter("boundary", plane);
            if (link.Probe is { } probe)
            {
                bool near = (link.ProbeAcross ? link.To : link.From) == EyeSystem;
                var icon = near ? _probe : _otherProbe;
                icon.Visible = true;
                (near ? view : _other).Aim(near ? eye : farEye.Position, near ? pose : farEye.Attitude, 54);
                (near ? view : _other).Place(icon, probe.Position, probe.Attitude);
            }
        }
        view.Aim(eye, pose, 54);
        Light(view, f, EyeSystem);
        view.Place(model, ship.Position, ship.Attitude);
        if (_gate.Visible)
        {
            var gate = f.Gate(EyeSystem);
            view.Place(_gate, gate.Position, gate.Attitude);
            _gate.Scale = Vector3.One * (float)(f.Ring.Radius / 11);
        }
    }
}
