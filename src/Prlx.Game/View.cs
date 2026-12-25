// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;
using Rotation = Prlx.Simulation.Rotation;
using Environment = Godot.Environment;

namespace Prlx.Game;

internal sealed class View
{
    private readonly Scenario _scenario;
    private readonly bool _orbital;
    private readonly Camera3D _lens = new() { Near = 0.025f, Far = 5000, Current = true };
    private readonly Node3D _station = new();
    private readonly Node3D _ship = new();
    private readonly Thrusters _thrusters;
    private readonly DirectionalLight3D _bounce = new() { LightEnergy = 0.62f, LightColor = new("aacfff") };
    private readonly DirectionalLight3D _sun = new()
    {
        LightEnergy = 1.65f,
        LightColor = new("fff3db"),
        ShadowEnabled = true,
        DirectionalShadowMaxDistance = 70,
        ShadowBias = 0.05f
    };
    private readonly ShaderMaterial _sky = new() { Shader = GD.Load<Shader>("res://Earth.gdshader") };

    public View(Node root, Scenario scenario, bool orbital = false)
    {
        _scenario = scenario;
        _orbital = orbital;
        if (orbital) _lens.Far = 250000;
        root.AddChild(new WorldEnvironment
        {
            Environment = new Environment
            {
                BackgroundMode = Environment.BGMode.Sky,
                Sky = new Sky { SkyMaterial = _sky },
                AmbientLightSource = Environment.AmbientSource.Color,
                AmbientLightColor = new("b9d6ff"),
                AmbientLightEnergy = 0.44f,
                AmbientLightSkyContribution = 0,
                ReflectedLightSource = Environment.ReflectionSource.Disabled,
                TonemapMode = Environment.ToneMapper.Filmic,
                TonemapWhite = 5,
                GlowEnabled = true,
                GlowIntensity = 0.6f
            }
        });
        root.AddChild(_lens);
        root.AddChild(_sun);
        root.AddChild(_bounce);
        root.AddChild(_station);
        root.AddChild(_ship);
        _thrusters = new(_ship, scenario.Craft);
        Models.Station(_station, (float)scenario.StationPort.Offset.Z);
        Models.Vehicle(_ship, _thrusters, (float)scenario.ShipPort.Offset.Z);
    }

    private static Vector3 Render(Vec3 v) => new((float)v.X, (float)v.Y, (float)v.Z);
    private static Basis BasisOf(Rotation q) =>
        new(Render(q.Apply(Vec3.Right)), Render(q.Apply(Vec3.Up)), Render(q.Apply(Vec3.Back)));

    public Vector2? StationMarker()
    {
        Vector3 p = _station.Position;
        if (p.Z >= 0 || p.Length() > _lens.Far) return null;
        float focal = 360 / Mathf.Tan(Mathf.DegToRad(_lens.Fov / 2));
        return new Vector2(640, 360) + new Vector2(p.X, -p.Y) * (focal / -p.Z);
    }

    public void Show(Snapshot frame, int camera, Command command, LunarSky? sky = null, Craft? drive = null, bool watchEarth = false)
    {
        Body ship = frame.Ship, station = frame.Station;
        Vec3 eye;
        Rotation look;
        switch (camera)
        {
            case 2:
                eye = _scenario.ShipPort.At(ship).Point + ship.Attitude.Apply(Vec3.Back * 0.18);
                look = ship.Attitude;
                _lens.Fov = _orbital ? 63 : 49;
                break;
            case 3:
                eye = _scenario.StationPort.At(station).Point + station.Attitude.Apply(new(5.2, 3.2, 0.1));
                Vec3 target = station.Attitude.Inverse.Apply(ship.Position - eye);
                double yaw = Math.Atan2(-target.X, -target.Z);
                double pitch = Math.Atan2(target.Y, Math.Sqrt(target.X * target.X + target.Z * target.Z));
                look = station.Attitude * Rotation.FromRadians(Vec3.Up * yaw) * Rotation.FromRadians(Vec3.Right * pitch);
                // Track a 60 m field around the distant ship with the station camera.
                _lens.Fov = _orbital ? (float)Math.Clamp(Math.Atan2(30, target.Length) * 360 / Math.PI, 2, 47) : 47;
                break;
            case 4:
                eye = ship.Position + ship.Attitude.Apply(new(3.9, 5.2, 14.4));
                look = ship.Attitude * Rotation.FromRadians(Vec3.Up * 0.23) * Rotation.FromRadians(Vec3.Right * -0.29);
                _lens.Fov = 56;
                break;
            case 5 when sky is { } system:
                eye = ship.Position;
                Vec3 axis = watchEarth ? -eye : system.Moon - eye;
                double radius = watchEarth ? LunarSystem.EarthRadius : LunarSystem.MoonRadius;
                var tracking = Basis.LookingAt(Render(axis.Unit()), Render(TransferPlan.Pole)).GetRotationQuaternion();
                look = new Rotation(tracking.X, tracking.Y, tracking.Z, tracking.W).Unit();
                _lens.Fov = (float)Math.Clamp(Math.Asin(Math.Min(1, radius / axis.Length)) * 600 / Math.PI, 1, 150);
                break;
            default:
                eye = ship.Position + ship.Attitude.Apply(new(0, 0, -0.75));
                look = ship.Attitude;
                _lens.Fov = _orbital ? 68 : 54;
                break;
        }

        // Keep the lens at the origin. Complete both frame operations before conversion to float.
        Rotation inverse = look.Inverse;
        Transform3D Local(Body b) => new(BasisOf(inverse * b.Attitude), Render(inverse.Apply(b.Position - eye)));
        _station.Transform = Local(station);
        _ship.Transform = Local(ship);
        _station.Visible = camera != 5 && (station.Position - eye).Length < _lens.Far;
        _ship.Visible = camera is 3 or 4 && (ship.Position - eye).Length < _lens.Far;
        if (_ship.Visible) _thrusters.Show(command, drive);
        _sun.Basis = BasisOf(inverse * Rotation.FromRadians(new(-0.57, -0.6, -0.2)));
        _bounce.Basis = BasisOf(inverse * Rotation.FromRadians(Vec3.Up * 2.45));
        double earthRadius = sky.HasValue ? LunarSystem.EarthRadius : _scenario.Radius;
        double ratio = Math.Min(1, earthRadius / eye.Length);
        _sky.SetShaderParameter("earth_axis", Render(inverse.Apply((-eye).Unit())));
        _sky.SetShaderParameter("horizon", (float)Math.Sqrt(1 - ratio * ratio));
        _sky.SetShaderParameter("inertial", BasisOf(look));
        if (sky is not { } bodies) return;
        Vec3 moon = bodies.Moon - eye;
        Vec3 sun = (bodies.Sun - eye).Unit();
        double fraction = Math.Min(1, LunarSystem.MoonRadius / moon.Length);
        _sky.SetShaderParameter("transfer", true);
        _sky.SetShaderParameter("moon_axis", Render(inverse.Apply(moon.Unit())));
        _sky.SetShaderParameter("moon_horizon", (float)Math.Sqrt(1 - fraction * fraction));
        _sky.SetShaderParameter("distance_ratio", (float)(moon.Length / eye.Length));
        _sky.SetShaderParameter("moon_fixed", BasisOf(bodies.MoonFixed));
        _sky.SetShaderParameter("earth_fixed", BasisOf(bodies.EarthFixed));
        _sky.SetShaderParameter("sun_direction", Render(sun));
        _sun.Basis = Basis.LookingAt(Render(inverse.Apply(-sun)), Render(inverse.Apply(TransferPlan.Pole)));
    }
}
