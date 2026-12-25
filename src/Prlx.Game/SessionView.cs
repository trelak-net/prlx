// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

internal sealed class SessionView
{
    private readonly SurveyView _view;
    private readonly Node3D _terminal, _outpost, _ship, _gate;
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
    private Node3D? _ground;
    internal Vector2? Marker { get; private set; }
    internal bool MoonHidden { get; private set; }
    internal double? MoonClearAt { get; private set; }
    private (string Station, int Second)? _forecast;
    internal string? ViewedStation { get; private set; }
    internal Vector2? Project(Vec3 point) => _view.Project(point - _view.Eye);

    internal SessionView(Node owner, Scenario basis)
    {
        _view = new(owner, planetInFront: true);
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
        _jets = new(_ship, basis.Craft);
        Models.Vehicle(_ship, _jets, (float)basis.ShipPort.Offset.Z);
    }

    // While docked, place the external camera beyond the station on the side facing the Moon.
    private static Vec3 LunarEye(string station, double time, Vec3 moon)
    {
        Vec3 center = World.Station(station, time).Position;
        double radius = station == EarthStations.A ? 260 : 40;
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
        if (f.Identified) PlaceNear(_view, _gate, World.Gate(f.FarSide, f.Seconds));
        else _gate.Visible = false;
    }

    private void Sky(FlightSession f, Vec3 eye, Vec3 moon, int camera)
    {
        _view.SetSystem(f.FarSide ? RemoteOffset : default);
        var bodies = new List<(string Id, Vec3 D, double R, Color Color)>();
        foreach (var site in World.Sites)
        {
            if (site.Radius == 0 || (site.Id == World.Far) != f.FarSide) continue;
            bodies.Add((site.Id, World.Center(site, f.Seconds).Position - eye, site.Radius, new Color(site.Tint)));
        }
        if (!f.FarSide)
            bodies.Add((World.Phobos, World.PhobosAt(f.Seconds).Position - eye, MarsSystem.PhobosRadius, new Color("827975")));
        var discs = bodies.OrderByDescending(x => x.R / x.D.Length).Take(2).OrderBy(x => x.D.Length).ToArray();
        var primary = discs[0];
        var secondary = discs.Length == 2 ? discs[1] : default;
        Vec3 sun = f.FarSide ? new Vec3(-.4, .44, -.87) * World.Au : World.Sun(f.Seconds).Position - eye;
        _view.Light(sun, SurveyView.Disc(primary.D, primary.R), primary.Color, SurveyView.Disc(secondary.D, secondary.R),
            radius: 6.96e8 / sun.Length, satelliteTint: secondary.Color);
        Focus = bodies.MaxBy(x => x.R / x.D.Length).Id;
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

    internal void Render(FlightSession flight, int camera, string? instrument = null)
    {
        var a = EarthStations.At(EarthStations.A, flight.Seconds);
        var ship = flight.Ship;
        var moon = World.Center(World.Sites[1], flight.Seconds).Position;
        var target = flight.Target.At(flight.Seconds);
        var up = ship.Attitude.Apply(Vec3.Up);
        ViewedStation = null;
        Vec3 eye;
        switch (camera)
        {
            case 0:
                eye = a.Position + a.Attitude.Apply(new(-190, 120, 420));
                var aim = a.Position + a.Attitude.Apply(new(-130, 0, 0));
                _view.Aim(eye, Frames.Look(aim - eye, a.Attitude.Apply(Vec3.Up)), 45);
                break;
            case 1:
            case 2:
                eye = ship.Position + ship.Attitude.Apply(new(0, 0, camera == 1 ? -.75 : -3.82));
                _view.Aim(eye, ship.Attitude, camera == 1 ? 70 : 50);
                break;
            case 3:
                ViewedStation = flight.Attached?.StationId ?? flight.AvailableStations
                    .Where(id => (id == World.Far) == flight.FarSide).MinBy(id => (World.Station(id, flight.Seconds).Position - ship.Position).Length);
                var station = World.Station(ViewedStation ?? flight.Target.StationId, flight.Seconds);
                eye = station.Position + station.Attitude.Apply(ViewedStation == EarthStations.A ? new(-155, 110, 385) : new Vec3(-25, 16, 54));
                _view.Aim(eye, Frames.Look(station.Position - eye, station.Attitude.Apply(Vec3.Up)), 50);
                break;
            case 4:
                eye = ship.Position + ship.Attitude.Apply(new(4, 5, 15));
                _view.Aim(eye, Frames.Look(ship.Position - eye, up), 50);
                break;
            default:
                var ray = instrument != null ? flight.Bearing(instrument) : flight.FarSide ? -ship.Position.Unit() : (moon - ship.Position).Unit();
                eye = flight.Attached is { } berth ? LunarEye(berth.StationId, flight.Seconds, ship.Position + ray * 1e10) : ship.Position;
                _view.Aim(eye, Frames.Look(instrument == null && !flight.FarSide ? moon - eye : ray, TransferPlan.Pole),
                    instrument == null ? flight.FarSide ? 62 : 1.4 : 12);
                break;
        }
        bool site = flight.OnSite && flight.SurfaceHeight < 500;
        if (site)
        {
            if (_ground == null)
            {
                _ground = Models.Add(_view.Root);
                Models.Ground(_ground);
            }
            if (camera is 3 or 4)
            {
                eye = ship.Position + flight.SurfaceFrame.Apply(new(14, 7, 18));
                _view.Aim(eye, Frames.Look(ship.Position + flight.SurfaceFrame.Apply(Vec3.Right * 4) - eye, flight.SurfaceFrame.Apply(Vec3.Up)), 52);
            }
            _ground.Visible = true;
            _view.Place(_ground, flight.SurfaceOrigin, flight.SurfaceFrame);
        }
        else if (_ground != null) _ground.Visible = false;
        _suit.Body.Visible = flight.Control != Activity.Cabin;
        if (_suit.Body.Visible)
        {
            bool walking = flight.Control == Activity.Walk;
            var pose = walking ? flight.SurfaceFrame : ship.Attitude;
            var point = walking ? flight.SurfaceOrigin + pose.Apply(flight.Pilot.Position + Vec3.Up * .95) :
                ship.Position + pose.Apply(flight.Pilot.Position);
            if (camera != 6)
            {
                eye = point + pose.Apply(walking ? new(2, 3, 7) : new Vec3(6, 3, 5));
                _view.Aim(eye, Frames.Look(point - eye, pose.Apply(Vec3.Up)), 56);
            }
            _view.Place(_suit.Body, point, pose * flight.Pilot.Attitude);
            _suit.Animate(walking ? (float)Math.Sin(flight.Seconds * 6) * .4f : 0, flight.PackCommand != default);
        }
        Geometry(flight);
        _view.Place(_ship, ship.Position, ship.Attitude);
        _ship.Visible = (camera is 3 or 4 || _suit.Body.Visible) && (ship.Position - eye).Length < 100000;
        _jets.Show(flight.LastCommand, flight.Powered ? flight.Craft with { ForceLimit = new(480000, 480000, 480000) } : null);
        Sky(flight, eye, moon, camera);
        Marker = (flight.Target.StationId == World.Far) == flight.FarSide ? _view.Project(target.Point - eye) : null;
    }
}
