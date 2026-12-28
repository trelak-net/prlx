// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

internal sealed partial class SessionView
{
    private readonly SurveyView _view;
    private readonly FleetView _fleet;
    private readonly DirectionalLight3D _inspectionLight = new()
    {
        RotationDegrees = new(-28, 27, 0),
        LightEnergy = .86f,
        Visible = false
    };
    private readonly Node _owner;
    private SurveyView? _other;
    private SubViewport? _window;
    private Node3D? _cargo, _exitCargo;
    private MeshInstance3D? _aperture;
    private readonly List<MeshInstance3D> _slices = [];
    private readonly Node3D _terminal, _outpost, _ship, _gate, _gear;
    private readonly Dictionary<string, Node3D> _ports = [];
    internal string? Focus { get; private set; }
    private static Vec3 RemoteOffset
    {
        get
        {
            var star = Star.Catalog.Single(x => x.Hd == 128620);
            return star.Direction * star.Parsecs!.Value;
        }
    }
    private readonly Thrusters _jets;
    private readonly Models.Suit _suit;
    private LandingTerrain? _ground;
    internal Vector2? Marker { get; private set; }
    internal bool MoonHidden { get; private set; }
    internal double? MoonClearAt { get; private set; }
    private (string Station, int Second)? _forecast;
    internal string? ViewedStation { get; private set; }
    internal Vector2? Project(Vec3 point) => _view.Project(point - _view.Eye);
    internal Rotation TelescopePose => _view.Pose;
    internal IReadOnlyList<(string Id, Vector2 Pixel)> ScopeTargets => _view.ScopeTargets;

    internal SessionView(Node owner, Scenario basis)
    {
        _owner = owner;
        _view = new(owner, planetInFront: true);
        _fleet = new(_view);
        _view.UseLocalShadows();
        _view.Camera.AddChild(_inspectionLight);
        _terminal = Models.Add(_view.Root);
        _outpost = Models.Add(_view.Root);
        _ship = Models.Add(_view.Root);
        Models.Terminal(_terminal);
        Models.Station(_outpost, 8);
        Models.BerthSign(_outpost, EarthStations.Outpost, new(0, -2.95f, 7.45f), .33f);
        _gate = Models.Add(_view.Root);
        Models.Gateway(_gate);
        _ports[EarthStations.A] = _terminal;
        _ports[EarthStations.B] = _outpost;
        _suit = new(_view.Root);
        Models.Airlock(_ship);
        _gear = Models.LandingGear(_ship);
        _jets = new(_ship, basis.Craft);
        Models.Vehicle(_ship, _jets, (float)basis.ShipPort.Offset.Z);
    }

    // While docked, place the external camera beyond the station on the side facing the Moon.
    private static Vec3 LunarEye(string station, double time, Vec3 moon)
    {
        Vec3 center = World.Station(station, time).Position;
        double radius = station == EarthStations.A ? 260 : 160;
        return center + (moon - center).Unit() * radius;
    }

    private static bool EarthCoversMoon(Vec3 eye, Vec3 moon)
    {
        Vec3 ray = moon - eye;
        double earthAngle = Math.Asin(Math.Min(1, LunarSystem.EarthRadius / eye.Length));
        double moonAngle = Math.Asin(Math.Min(1, LunarSystem.MoonRadius / ray.Length));
        return (-eye).Unit().Dot(ray.Unit()) > Math.Cos(earthAngle + moonAngle);
    }

    private static int? NextClearSecond(string station, int now)
    {
        // Check the next orbit, bounded by the ephemeris coverage.
        int end = Math.Min(now + 6000, World.Duration);
        for (int t = now + 1; t <= end; t++)
        {
            var moon = World.Center(World.Sites[1], t).Position;
            if (!EarthCoversMoon(LunarEye(station, t, moon), moon)) return t;
        }
        return null;
    }

    private static void PlaceNear(SurveyView view, Node3D model, Body body)
    {
        model.Visible = (body.Position - view.Eye).Length < 100000;
        if (model.Visible) view.Place(model, body.Position, body.Attitude);
    }

    private void Geometry(FlightSession f)
    {
        foreach (var port in _ports.Values) port.Visible = false;
        if (f.Profile == null)
        {
            foreach (var id in f.AvailableStations.Append(f.Attached?.StationId).Distinct())
            {
                if (id == null || (id == World.Far) != f.FarSide) continue;
                var body = World.Station(id, f.Seconds);
                if ((body.Position - _view.Eye).Length >= 100000) continue;
                if (!_ports.TryGetValue(id, out var model))
                {
                    _ports[id] = model = Models.Add(_view.Root);
                    Models.Station(model, 8);
                    Models.BerthSign(model, new(id, 1), new(0, -2.95f, 7.45f), .33f);
                }
                PlaceNear(_view, model, body);
            }
        }
        if (f.Identified) PlaceNear(_view, _gate, World.Gate(f.FarSide, f.Seconds));
        else _gate.Visible = false;
    }

    private void PassageWindow(FlightSession f)
    {
        if (!_gate.Visible || !(f.InTransit || f.Cargo != null))
        {
            if (_window != null)
            {
                _window.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
                _aperture!.Visible = _cargo!.Visible = false;
            }
            return;
        }
        if (_window == null)
        {
            _window = new SubViewport { Size = new(960, 540), OwnWorld3D = true };
            _owner.AddChild(_window);
            _other = new(_window, planetInFront: true);
            _cargo = Models.Freighter(_view.Root);
            _exitCargo = Models.Freighter(_other.Root);
            Models.SliceMaterials(_exitCargo, _slices);
            var shader = new ShaderMaterial { Shader = GD.Load<Shader>("res://Aperture.gdshader") };
            shader.SetShaderParameter("far_image", _window.GetTexture());
            _aperture = new()
            {
                Mesh = new QuadMesh { Size = new(1800, 1800) },
                MaterialOverride = shader,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            _gate.AddChild(_aperture);
        }
        _window.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
        _aperture!.Visible = true;
        var here = World.Gate(f.FarSide, f.Seconds);
        var there = World.Gate(!f.FarSide, f.Seconds);
        var eye = Passage.Map(here, there, new(_view.Eye, default, _view.Pose, default));
        _other!.Aim(eye.Position, eye.Attitude, _view.Camera.Fov);
        Illuminate(_other, f.Seconds, !f.FarSide, null);
        _cargo!.Visible = _exitCargo!.Visible = f.Cargo != null;
        if (f.Cargo is { } cargo)
        {
            double sign = cargo.FromFar ? -1 : 1;
            var offset = Vec3.Back * (sign * cargo.Z);
            _view.Place(_cargo, here.Position + offset, here.Attitude);
            _other.Place(_exitCargo, there.Position + offset, there.Attitude);
            var plane = new Vector4(0, 0, (float)-sign, (float)(sign * (there.Position.Z - eye.Position.Z)));
            foreach (var mesh in _slices) mesh.SetInstanceShaderParameter("boundary", plane);
        }
    }

    private static string Illuminate(SurveyView view, double time, bool far, string? instrument, CatalogOrbit? orbit = null,
        bool flightCamera = false, string? blocker = null, int ev = 0, SciencePlate? archive = null)
    {
        Vec3 eye = view.Eye;
        view.SetSystem(far ? RemoteOffset : default);
        var bodies = new List<(string Id, Vec3 D, double R, Color Color)>();
        foreach (var site in World.Sites)
        {
            if (site.Radius == 0 || (site.Id == World.Far) != far) continue;
            bodies.Add((site.Id, World.Center(site, time).Position - eye, site.Radius, new Color(site.Tint)));
        }
        if (!far)
            bodies.Add((World.Phobos, World.PhobosAt(time).Position - eye, MarsSystem.PhobosRadius, new Color("827975")));
        void AddCatalogDisc(string? id)
        {
            if (far || id == null || BodyCatalog.Find(id) is not { } body ||
                body.Kind == "primary" || body.Destination != null || bodies.Any(d => d.Id == id)) return;
            bodies.Add((id, body.Center(time).Position - eye, body.Radius, new Color("afa79e")));
        }
        AddCatalogDisc(orbit?.BodyId);
        AddCatalogDisc(instrument);
        AddCatalogDisc(blocker);
        if (archive != null && bodies.FindIndex(b => b.Id == instrument) is int index && index >= 0)
        {
            var target = bodies[index];
            target.D = archive.Direction * target.D.Length;
            bodies[index] = target;
        }
        if (instrument != null)
        {
            foreach (var moon in VisibleSatellites.Value)
            {
                var ray = moon.Center(time).Position - eye;
                if (ScienceOptics.InField(view.Pose, ray, view.Camera.Fov) && !bodies.Any(b => b.Id == moon.Instrument))
                    bodies.Add((moon.Instrument, ray, moon.Radius, new Color("b0a599")));
            }
        }
        if (blocker == "sun") bodies.RemoveAll(x => x.Id == instrument);
        // A body smaller than a pixel needs a point source. Once resolved,
        // draw only its disc so the point cannot shine through the surface.
        double pixel = 2 * Math.Tan(view.Camera.Fov * Math.PI / 360) /
            Math.Max(1, view.Camera.GetViewport().GetVisibleRect().Size.Y);
        var nose = view.Pose.Apply(-Vec3.Back);
        double halfDiagonal = Math.Atan(2.04 * Math.Tan(view.Camera.Fov * Math.PI / 360));
        var discs = bodies.Where(x => x.Id == blocker || x.R / x.D.Length >= pixel &&
                (instrument == null || ScienceOptics.Angle(nose, x.D) <= halfDiagonal + Math.Asin(Math.Min(1, x.R / x.D.Length))))
            .OrderByDescending(x => x.Id == blocker || x.Id == instrument)
            .ThenByDescending(x => x.R / x.D.Length).Take(instrument == null ? 2 : 8).OrderBy(x => x.D.Length).ToArray();
        view.ExtraDiscs([.. discs.Skip(2).Select(x => SurveyView.Disc(x.D, x.R))]);
        view.ScopeTargets.Clear();
        if (instrument != null)
        {
            foreach (var b in bodies.OrderByDescending(b => b.R / b.D.Length))
                if (view.Project(b.D) is { X: > 8 and < 1272, Y: > 85 and < 548 } point &&
                    !discs.Any(d => d.Id != b.Id && d.D.Length < b.D.Length && d.D.Dot(b.D) > 0 &&
                        d.D.Cross(b.D.Unit()).Length < d.R))
                    view.ScopeTargets.Add((b.Id, point));
        }
        var lights = bodies.Where(x => !discs.Contains(x) && (blocker == null || x.Id != instrument))
            .Select(x => (x.D.Unit(), x.Id == instrument ? -1.0 : 1.8, .45)).ToList();
        if (instrument == "S17" && blocker == null) lights.Add((Frames.Equatorial(137.22, -11.63), 2, .35));
        if (archive?.Candidate is { } candidate) lights.Add((candidate, archive.Flash ? -1 : 3.2, .2));
        view.WanderingLights(lights);
        var primary = discs.FirstOrDefault();
        var secondary = discs.Length >= 2 ? discs[1] : default;
        Vec3 sun = far ? new Vec3(-.4, .44, -.87) * World.Au : World.Sun(time).Position - eye;
        double distance = sun.Length;
        double radius = Math.Asin(Math.Min(1, 6.96e8 / distance));
        double visible = 1;
        if (flightCamera)
        {
            // Sky bodies do not write depth. Use the same angular overlap as the observatory.
            foreach (var body in bodies)
            {
                double range = body.D.Length;
                double projection = body.D.Dot(sun);
                if (range >= distance || projection <= 0) continue;
                double separation = Math.Acos(Math.Min(1, projection / (range * distance)));
                double angle = Math.Asin(Math.Min(1, body.R / range));
                visible = Math.Min(visible, Eclipse.VisibleFraction(radius, angle, separation));
                if (visible == 0) break;
            }
        }
        static bool Air(string? id) => id is "earth" or "venus" or "mars" or "jupiter" or "saturn" or "uranus" or "neptune";
        view.MapDiscs(primary.Id, secondary.Id, time, pixel, sun - primary.D, sun - secondary.D);
        view.Light(sun, SurveyView.Disc(primary.D, primary.R), primary.Color, SurveyView.Disc(secondary.D, secondary.R),
            radius: radius, visible: visible, satelliteTint: secondary.Color, planetAir: Air(primary.Id), satelliteAir: Air(secondary.Id),
            flightCamera: flightCamera, exposure: Math.Pow(2, ev));
        return bodies.MaxBy(x => x.R / x.D.Length).Id;
    }

    private static readonly Lazy<CatalogBody[]> VisibleSatellites = new(() =>
        BodyCatalog.All.Where(b => b.Category == BodyType.Moon && b.Kind == "sat" &&
            b.Destination == null && b.CanPoint && b.Radius >= 50000).ToArray());

    private void Sky(FlightSession f, Vec3 eye, Vec3 moon, int camera, string? instrument, int ev = 0)
    {
        Focus = Illuminate(_view, f.Seconds, f.FarSide, instrument, f.Orbit, flightCamera: camera is >= 1 and <= 5 or 8,
            blocker: instrument == null ? null : f.Occluder(instrument), ev: ev);
        PassageWindow(f);
        MoonHidden = camera == 5 && !f.FarSide && EarthCoversMoon(eye, moon);
        if (MoonHidden && f.Attached is { } port)
        {
            int now = (int)f.Seconds;
            if (_forecast != (port.StationId, now))
            {
                MoonClearAt = NextClearSecond(port.StationId, now);
                _forecast = (port.StationId, now);
            }
        }
        else { MoonClearAt = null; _forecast = null; }
    }

    internal void Showcase(HullType hull, double time, int playthrough, PlayerAffiliation affiliation, bool steady, ExteriorOptions options)
    {
        HideInstruments();
        _inspectionLight.Visible = true;
        if (_ground != null) _ground.Visible = false;
        _fleet.Hide(hull);
        foreach (var model in _ports.Values) model.Visible = false;
        _ship.Visible = _gate.Visible = _suit.Body.Visible = false;
        var station = EarthStations.At(EarthStations.A, 0);
        var body = station with
        {
            Position = station.Position + station.Attitude.Apply(Vec3.Back * 900),
            Attitude = station.Attitude * Rotation.FromRadians(Vec3.Up * (.125 * time))
        };
        var eye = body.Position + station.Attitude.Apply(new Vec3(-38, 17, -37) * (hull == HullType.Polaris ? 1.34 : 1.1));
        var pose = Frames.Look(body.Position - eye, station.Attitude.Apply(Vec3.Up));
        _view.Aim(eye, Frames.Look(body.Position - eye + pose.Apply(-Vec3.Up * 4 - Vec3.Right * (hull == HullType.Polaris ? 17 : 13)), station.Attitude.Apply(Vec3.Up)), 46);
        _view.Root.GetViewport().MeshLodThreshold = 1;
        _fleet.Inspect(hull, body, time, playthrough, affiliation, steady, options);
        Illuminate(_view, 0, false, null);
    }

    // Metres from the model's pilot marker. Clip the opaque canopy just ahead of
    // the eye. The port seats on Manta and Gemini clear the central adapter lamp.
    private static (Vec3 Offset, float Near) Cockpit(HullType hull) => hull switch
    {
        HullType.Kepler => (new(0, .93, .55), 2.25f),
        HullType.Polaris => (new(0, .1, 1.3), 2.25f),
        HullType.Manta => (new(-1.9, .84, -.55), .06f),
        HullType.Gemini => (new(-1.8, 1.35, .55), 2.3f),
        _ => throw new ArgumentOutOfRangeException(nameof(hull))
    };

    private SubViewport? _plate;
    private SurveyView? _optics;
    private ReceivedImage? _displayed;
    private (SciencePlate Frame, SciencePlate Reference)? _registered;

    internal Texture2D? Plate => _plate?.GetTexture();

    private void PrepareOptics()
    {
        if (_plate == null)
        {
            _plate = new SubViewport { Size = new(1280, 720), OwnWorld3D = true };
            _owner.AddChild(_plate);
            _optics = new(_plate, planetInFront: true);
        }
    }

    internal void RegisterImage(SciencePlate image, SciencePlate reference)
    {
        if (_registered == (image, reference)) return;
        PrepareOptics();
        _optics!.Aim(image.Observer.Position, reference.Pose, reference.Field);
        Illuminate(_optics, image.Epoch, false, image.Target, ev: image.Ev, archive: image);
        _plate!.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        _registered = (image, reference);
        _displayed = null;
    }

    internal void Photograph(ReceivedImage image, int rate)
    {
        PrepareOptics();
        if (_displayed != image)
        {
            _optics!.Aim(image.Eye, image.Pose, 135);
            Illuminate(_optics, image.Acquisition / (double)rate, false, image.Target);
            _plate!.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
            _displayed = image;
            _registered = null;
        }
    }

    internal int Mount { get; private set; } = -1;
    private double _yaw, _pitch, _fov = 65;
    internal (double Yaw, double Pitch, double Fov) MountAim => (_yaw, _pitch, _fov);

    internal void ResetMount(int mount = -1)
    {
        Mount = mount;
        _yaw = _pitch = 0;
        _fov = 65;
    }

    internal bool AdjustMount(InputEvent input)
    {
        switch (input)
        {
            case InputEventMouseMotion move when move.ButtonMask.HasFlag(MouseButtonMask.Right):
                _yaw -= move.Relative.X * _fov / 32000;
                _pitch = Math.Clamp(_pitch - move.Relative.Y * _fov / 32000, -1.55, 1.55);
                return true;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Middle }:
                ResetMount(Mount);
                return true;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel:
                _fov = Math.Clamp(_fov * (wheel.ButtonIndex == MouseButton.WheelUp ? .8 : 1.25), 5, 95);
                return true;
            default: return false;
        }
    }

    private void Landscape(FlightSession flight)
    {
        // Prepare the local models here, before the flight clock starts the maneuver.
        string body = flight.Attached?.StationId ?? flight.Target.StationId;
        bool ready = (flight.Review || flight.Attached != null || flight.SurfaceDestination && flight.Leg == StationLeg.Correction) && body is World.Moon or World.Mars;
        if (!flight.OnSite && !ready)
        {
            if (_ground != null) _ground.Visible = false;
            return;
        }
        bool mars = body == World.Mars;
        if (_ground == null || _ground.Mars != mars)
        {
            _ground?.Dispose();
            _ground = new(_view.Root, mars);
        }
        if (flight.OnSite) _ground.Place(_view, flight);
        else _ground.Visible = false;
    }

    internal void Render(FlightSession flight, int camera, string? instrument = null, bool steady = false,
        double scopeField = SessionScene.DefaultScopeField, Rotation? manual = null, int ev = 0)
    {
        HideInstruments();
        _inspectionLight.Visible = false;
        var a = EarthStations.At(EarthStations.A, flight.Seconds);
        var ship = flight.Ship;
        var moon = World.Center(World.Sites[1], flight.Seconds).Position;
        var target = flight.PortAt(flight.Target, flight.Seconds);
        bool modern = flight.Profile != null;
        if (!modern)
        {
            _fleet.Hide();
            _view.Root.GetViewport().MeshLodThreshold = 1;
        }
        ViewedStation = null;
        Vec3 eye;
        switch (camera)
        {
            case 0:
                eye = a.Position + a.Attitude.Apply(new(-235, 155, 530));
                var aim = a.Position + a.Attitude.Apply(new(-130, 0, 0));
                _view.Aim(eye, Frames.Look(aim - eye, a.Attitude.Apply(Vec3.Up)), 45);
                break;
            case 1 when flight.Profile is { } profile:
                var cockpit = Cockpit(flight.Hull);
                eye = ship.Position + ship.Attitude.Apply(profile.Eye + cockpit.Offset);
                _view.Aim(eye, ship.Attitude, 70, cockpit.Near);
                break;
            case 2 when modern:
                var receiver = flight.Receiver.At(ship);
                eye = receiver.Point - receiver.Normal * .32;
                _view.Aim(eye, Frames.Look(receiver.Normal, receiver.Up), 50);
                break;
            case 1:
            case 2:
                eye = ship.Position + ship.Attitude.Apply(new(0, 0, camera == 1 ? -.75 : -3.82));
                _view.Aim(eye, ship.Attitude, camera == 1 ? 70 : 50);
                break;
            case 3:
                if (flight.Orbiting)
                {
                    var center = BodyCatalog.Get(flight.Orbit!.BodyId).Center(flight.Seconds);
                    var radial = (ship.Position - center.Position).Unit();
                    var along = (ship.Velocity - center.Velocity).Unit();
                    eye = ship.Position + (radial * 12 - along * 22) * (modern ? 3 : 1);
                    _view.Aim(eye, Frames.Look(ship.Position - eye, radial), 55);
                    break;
                }
                if (flight.AtGate || flight.InTransit)
                {
                    var center = World.Gate(flight.FarSide, flight.Seconds).Position;
                    double z = flight.FarSide ? -1 : 1;
                    eye = center + (flight.Cargo != null ? new Vec3(3350, 1250, 3350 * z) : new Vec3(1650, 750, 2350 * z));
                    _view.Aim(eye, Frames.Look(center + Vec3.Back * (flight.Cargo != null ? 850 * z : 0) - eye, Vec3.Up), 55);
                    break;
                }
                ViewedStation = flight.OnSite ? flight.Target.StationId : flight.Connected?.StationId ?? flight.AvailableStations
                    .Where(id => (id == World.Far) == flight.FarSide).MinBy(id => (World.Station(id, flight.Seconds).Position - ship.Position).Length);
                var station = World.Station(ViewedStation ?? flight.Target.StationId, flight.Seconds);
                if (modern)
                {
                    var near = flight.Connected ?? (flight.Origin.StationId == ViewedStation && flight.Target.StationId != ViewedStation ? flight.Origin : flight.Target);
                    var socket = flight.Socket(near.StationId == ViewedStation ? near : new(ViewedStation!, 1));
                    double distance = ViewedStation == EarthStations.A ? 515 : 266;
                    eye = station.Position + station.Attitude.Apply((socket.Normal + socket.Up * .34 + socket.Normal.Cross(socket.Up) * .42).Unit() * distance);
                }
                else eye = station.Position + station.Attitude.Apply(ViewedStation == EarthStations.A ? new(-155, 110, 385) : new Vec3(-25, 16, 54));
                _view.Aim(eye, Frames.Look(station.Position - eye, station.Attitude.Apply(Vec3.Up)), 50);
                break;
            case 8 when flight.Profile is { } hull:
                // Offset each boom beyond the measured envelope, looking back along the hull.
                var offset = Mount switch
                {
                    0 => new Vec3(hull.Min.X - 3, 1, hull.Max.Z + 5),
                    1 => new Vec3(hull.Max.X + 3, 1, hull.Max.Z + 5),
                    _ => new Vec3(0, 3, hull.Max.Z + 18)
                };
                eye = ship.Position + ship.Attitude.Apply(offset);
                var aimPose = Frames.Look(-offset, Vec3.Up) *
                    Rotation.FromRadians(Vec3.Up * _yaw) * Rotation.FromRadians(Vec3.Right * _pitch);
                _view.Aim(eye, ship.Attitude * aimPose, _fov);
                break;
            case 4:
                if (modern && flight.Leg == StationLeg.Locking && flight.Connected is { } paired)
                {
                    var port = flight.PortAt(paired, flight.Seconds);
                    eye = port.Point + port.Right * 5.7 + port.Up * 2.35 + port.Normal * 1.35;
                    _view.Aim(eye, Frames.Look(port.Point - eye, port.Up), 47);
                    break;
                }
                var chase = SurfaceView.Chase(flight);
                eye = chase.Eye;
                _view.Aim(eye, chase.Pose, 50);
                break;
            default:
                var ray = instrument != null ? flight.Bearing(instrument) : flight.FarSide ? -ship.Position.Unit() : (moon - ship.Position).Unit();
                eye = instrument == null && flight.Attached is { } berth ? LunarEye(berth.StationId, flight.Seconds, ship.Position + ray * 1e10) : ship.Position;
                _view.Aim(eye, manual ?? Frames.Look(instrument == null && !flight.FarSide ? moon - eye : ray, TransferPlan.Pole),
                    instrument == null ? flight.FarSide ? 62 : 1.4 : scopeField);
                break;
        }
        _gear.Visible = !modern && flight.OnSite && flight.SurfaceHeight < 225;
        if (_gear.Visible) _gear.Scale = new(1, (float)Math.Clamp((225 - flight.SurfaceHeight) / 200, .001, 1), 1);
        _suit.Body.Visible = flight.Control != Activity.Cabin;
        if (_suit.Body.Visible)
        {
            bool walking = flight.Control == Activity.Walk;
            var pose = walking ? flight.SurfaceFrame : ship.Attitude;
            var point = walking ? flight.SurfaceOrigin + pose.Apply(flight.Pilot.Position + Vec3.Up * .95) :
                ship.Position + pose.Apply(flight.RailPosition);
            if (camera == 1 && !walking && flight.Lock == LockStep.Outside)
            {
                var helmet = pose * flight.Pilot.Attitude;
                eye = point + helmet.Apply(new(0, .64, -.32));
                _view.Aim(eye, helmet, 78);
                _suit.Body.Visible = false;
            }
            else if (camera != 6)
            {
                eye = point + pose.Apply(modern ? walking ? new Vec3(-3, 4, 7) : flight.Hull == HullType.Polaris ?
                    new Vec3(-6, -4, 4) : new Vec3(-6, 3, 6) : walking ? new(2, 3, 7) : new Vec3(6, 3, 5));
                _view.Aim(eye, Frames.Look(point - eye, pose.Apply(Vec3.Up)), 56);
            }
            _view.Place(_suit.Body, point, pose * flight.Pilot.Attitude);
            _suit.Animate(walking ? (float)Math.Sin(flight.Seconds * 6) * .4f : 0, flight.PackCommand != default);
        }
        // The onboard optics share the simulation observer at the ship origin.
        // Local models enclose that point and are outside the sky visibility model.
        if (camera == 6)
        {
            _fleet.Hide();
            foreach (var model in _ports.Values) model.Visible = false;
            _ship.Visible = _suit.Body.Visible = _gate.Visible = _gear.Visible = false;
            if (_ground != null) _ground.Visible = false;
            Sky(flight, eye, moon, camera, instrument, ev);
            Marker = null;
            return;
        }
        ShowEquipment(flight, camera);
        Landscape(flight);
        Geometry(flight);
        _view.Place(_ship, ship.Position, ship.Attitude);
        bool visible = (camera is 3 or 4 or 8 || modern && camera == 1 || _suit.Body.Visible) && (ship.Position - eye).Length < 100000;
        _ship.Visible = !modern && visible;
        if (modern) _fleet.Render(flight, visible, steady, instrument);
        else _jets.Show(flight.LastCommand, flight.Powered ? flight.Craft with { ForceLimit = new(480000, 480000, 480000) } : null);
        Sky(flight, eye, moon, camera, instrument);
        if (flight.Control != Activity.Cabin)
        {
            Vec3 task = flight.Landed ? flight.SurfaceOrigin + flight.SurfaceFrame.Apply(flight.TaskPoint + Vec3.Up) :
                ship.Position + ship.Attitude.Apply(flight.TaskPoint);
            Marker = _view.Project(task - eye);
            return;
        }
        Marker = (flight.Target.StationId == World.Far) == flight.FarSide ? _view.Project(target.Point - eye) : null;
    }
}
