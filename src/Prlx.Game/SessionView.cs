// SPDX-License-Identifier: MIT
using Godot;
using Prlx.Simulation;

namespace Prlx.Game;

internal sealed class SessionView
{
    private readonly SurveyView _view;
    private readonly Node3D _terminal, _outpost, _ship;
    private readonly Thrusters _jets;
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
        _jets = new(_ship, basis.Craft);
        Models.Vehicle(_ship, _jets, (float)basis.ShipPort.Offset.Z);
    }

    // While docked, place the external camera beyond the station on the side facing the Moon.
    private static Vec3 LunarEye(string station, double time, Vec3 moon)
    {
        Vec3 center = EarthStations.At(station, time).Position;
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
        int end = Math.Min(now + 6000, LunarSystem.Duration);
        for (int t = now + 1; t <= end; t++)
        {
            var moon = LunarSystem.At(t).Moon;
            if (!EarthCoversMoon(LunarEye(station, t, moon), moon)) return t;
        }
        return null;
    }

    internal void Render(FlightSession flight, int camera)
    {
        var a = EarthStations.At(EarthStations.A, flight.Seconds);
        var b = EarthStations.At(EarthStations.B, flight.Seconds);
        var ship = flight.Ship;
        var sky = LunarSystem.At(Math.Min(LunarSystem.Duration, flight.Seconds));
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
                bool nearA = (ship.Position - a.Position).Length < (ship.Position - b.Position).Length;
                ViewedStation = nearA ? EarthStations.A : EarthStations.B;
                var station = nearA ? a : b;
                eye = station.Position + station.Attitude.Apply(nearA ? new(-155, 110, 385) : new Vec3(-25, 16, 54));
                _view.Aim(eye, Frames.Look(station.Position - eye, station.Attitude.Apply(Vec3.Up)), 50);
                break;
            case 4:
                eye = ship.Position + ship.Attitude.Apply(new(4, 5, 15));
                _view.Aim(eye, Frames.Look(ship.Position - eye, up), 50);
                break;
            default:
                eye = flight.Attached is { } berth ? LunarEye(berth.StationId, flight.Seconds, sky.Moon) : ship.Position;
                _view.Aim(eye, Frames.Look(sky.Moon - eye, TransferPlan.Pole), 1.4);
                break;
        }

        _view.Place(_terminal, a.Position, a.Attitude);
        _view.Place(_outpost, b.Position, b.Attitude);
        _view.Place(_ship, ship.Position, ship.Attitude);
        _ship.Visible = camera is 3 or 4;
        _jets.Show(flight.LastCommand, null);
        var planet = SurveyView.Disc(-eye, LunarSystem.EarthRadius);
        var moon = flight.Seconds <= LunarSystem.Duration ? SurveyView.Disc(sky.Moon - eye, LunarSystem.MoonRadius) : default;
        MoonHidden = camera == 5 && flight.Seconds <= LunarSystem.Duration && EarthCoversMoon(eye, sky.Moon);
        if (MoonHidden && flight.Attached is { } port)
        {
            int now = (int)flight.Seconds;
            if (_forecast != (port.StationId, now))
            {
                MoonClearAt = NextClearSecond(port.StationId, now);
                _forecast = (port.StationId, now);
            }
        }
        else
        {
            MoonClearAt = null;
            _forecast = null;
        }
        _view.Light(sky.Sun - eye, planet, new Color("1a64cf"), moon, satelliteTint: new Color("b7b3b0"));
        Marker = _view.Project(target.Point - eye);
    }
}
